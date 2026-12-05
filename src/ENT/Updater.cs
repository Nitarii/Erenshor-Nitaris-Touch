using System.Diagnostics;
using System.IO;
using System.Text;
using Ent.Core;

namespace Ent.Desktop;

internal record RemovalJob(string Target, int Pid, long StartTicks, string Data);

/// <summary>
/// In-place self-update. The running executable is renamed to "ENT.exe.old" (Windows allows renaming a running
/// program), the verified download takes its name and is started. Once the new window reports that it is ready
/// the old process exits and the new one deletes "ENT.exe.old". If the new version does not start, the original
/// is put back. No copy of the manager is kept anywhere else: at most two transient files exist next to ENT.exe,
/// and only during the update.
/// </summary>
internal static class Updater
{
    private const string OldSuffix = ".old";
    private const string DownloadSuffix = ".download";
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(40);

    private static string LegacyJobs => Path.Combine(App.Data, "updates");
    private static string ReadyEvent(string token) => $@"Local\Nitari.ENT.Ready.{token}";

    /// <summary>Downloads and verifies the new executable next to the current one. Returns its path.</summary>
    internal static async Task<string> Download(ManagerRelease release, Downloads downloads,
        IProgress<ProgressInfo> progress, CancellationToken token)
    {
        string target = CurrentExe();
        string folder = Path.GetDirectoryName(target)!;
        string probe = Path.Combine(folder, $".ent-write-{Guid.NewGuid():N}");
        try
        {
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IOException("Windows refuse l’écriture dans le dossier d’ENT.exe. Déplacez ENT.exe dans un dossier personnel. / " +
                "Windows denies writing to ENT.exe's folder. Move ENT.exe to a personal folder.", ex);
        }

        string staged = target + DownloadSuffix;
        TryDelete(staged);
        await downloads.DownloadTo(release.Url, release.Sha256, staged, $"ENT {release.Version}", progress, token)
            .ConfigureAwait(false);
        if (!Game.IsWindowsX64(staged))
        {
            TryDelete(staged);
            throw new InvalidDataException("Mise à jour Windows x64 invalide / Invalid Windows x64 update");
        }
        return staged;
    }

    /// <summary>Stages a local copy of a new version after checking its SHA-256 (manual update and tests).</summary>
    internal static string Stage(string file, string hash)
    {
        if (!Storage.ValidHash(hash)) throw new InvalidDataException("SHA-256");
        string staged = CurrentExe() + DownloadSuffix;
        TryDelete(staged);
        Storage.CopyFile(Path.GetFullPath(file), staged);
        if (!Storage.Digest(staged).Equals(hash, StringComparison.OrdinalIgnoreCase) || !Game.IsWindowsX64(staged))
        {
            TryDelete(staged);
            throw new InvalidDataException("Mise à jour invalide / Invalid update");
        }
        return staged;
    }

    /// <summary>
    /// Swaps the executables and starts the new version. Must start on the UI thread, which owns the
    /// single-instance mutex. Returns once the new version is running; throws after restoring the original.
    /// </summary>
    internal static async Task Swap(string staged, Action releaseInstance, Action reacquireInstance)
    {
        string target = CurrentExe();
        string old = target + OldSuffix;
        string token = Guid.NewGuid().ToString("N");
        using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, ReadyEvent(token));

        DeleteWithRetry(old, TimeSpan.FromSeconds(5));
        if (File.Exists(old)) throw new IOException($"Fichier occupé / File busy: {old}");

        File.Move(target, old);
        bool swapped = false, released = false;
        Process? child = null;
        try
        {
            File.Move(staged, target);
            swapped = true;
            releaseInstance();
            released = true;
            child = Launch(target, "--updated", token);
            var process = child;
            bool started = await Task.Run(() =>
            {
                var timer = Stopwatch.StartNew();
                while (timer.Elapsed < StartTimeout)
                {
                    if (ready.WaitOne(200)) return true;
                    if (process.HasExited) return ready.WaitOne(0);
                }
                return false;
            });
            if (!started) throw new IOException("La nouvelle version n’a pas démarré / The update failed to start.");
        }
        catch
        {
            if (child is { HasExited: false })
            {
                try { child.Kill(); child.WaitForExit(5000); }
                catch (InvalidOperationException) { }
            }
            if (swapped) DeleteWithRetry(target, TimeSpan.FromSeconds(10));
            else TryDelete(staged);
            if (!File.Exists(target)) File.Move(old, target);
            if (released) reacquireInstance();
            throw;
        }
        finally { child?.Dispose(); }
    }

    /// <summary>Called by the new version once its window is shown.</summary>
    internal static void Confirm(string token)
    {
        if (!Guid.TryParseExact(token, "N", out _)) return;
        if (EventWaitHandle.TryOpenExisting(ReadyEvent(token), out var ready))
            using (ready) ready.Set();

        // ENT 0.1.4 and 0.1.5 update through a worker that waits for this file.
        string legacy = Path.Combine(LegacyJobs, token);
        if (Directory.Exists(legacy))
        {
            try { File.WriteAllText(Storage.SafePath(legacy, "ready"), "ENT"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>
    /// Removes what an update leaves behind: the previous executable once its process has exited, an abandoned
    /// download, and the job folders and caches of older ENT versions.
    /// </summary>
    internal static void Cleanup(TimeSpan patience)
    {
        string target;
        try { target = CurrentExe(); }
        catch (IOException) { return; }
        string folder = Path.GetDirectoryName(target)!;
        TryDelete(target + DownloadSuffix);
        foreach (string file in SafeFiles(folder, $"{Path.GetFileName(target)}{DownloadSuffix}.*.part"))
            TryDelete(file);

        var timer = Stopwatch.StartNew();
        while (true)
        {
            bool pending = false;
            string old = target + OldSuffix;
            TryDelete(old);
            pending |= File.Exists(old);

            // Older versions copied the whole manager into %LOCALAPPDATA%\Nitari\ENT\updates and
            // kept ".ent-update-*" files beside ENT.exe until the next start.
            foreach (string file in SafeFiles(folder, ".ent-update-*"))
                if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(file), @"\A\.ent-update-[0-9a-f]{32}\.(exe|bak)\z"))
                {
                    TryDelete(file);
                    pending |= File.Exists(file);
                }
            if (Directory.Exists(LegacyJobs))
            {
                try
                {
                    Storage.NoLink(LegacyJobs);
                    foreach (string job in Directory.EnumerateDirectories(LegacyJobs))
                    {
                        if (!Guid.TryParseExact(Path.GetFileName(job), "N", out _)) continue;
                        Downloads.PurgeFolder(job);
                        pending |= Directory.Exists(job);
                    }
                    Downloads.RemoveIfEmpty(LegacyJobs);
                }
                catch (IOException) { pending = true; }
            }

            if (!pending || timer.Elapsed > patience) return;
            Thread.Sleep(500);
        }
    }

    internal static void RemoveManager()
    {
        string target = CurrentExe();
        string folder = Path.GetDirectoryName(target)!;
        string probe = Storage.SafePath(folder, $".ent-remove-{Guid.NewGuid():N}");
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }

        using var self = Process.GetCurrentProcess();
        var job = new RemovalJob(target, self.Id, self.StartTime.ToUniversalTime().Ticks, App.Data);
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            CreateNoWindow = true,
            UseShellExecute = false
        };
        const string script = """
            $ErrorActionPreference = 'Stop'
            $job = ConvertFrom-Json $env:ENT_REMOVAL_JOB
            if ([IO.Path]::GetExtension($job.Target) -ine '.exe') { exit 1 }
            $p = Get-Process -Id $job.Pid -ErrorAction SilentlyContinue
            if ($p -and $p.StartTime.ToUniversalTime().Ticks.ToString() -eq $job.StartTicks.ToString()) {
              if (!$p.WaitForExit(35000)) { exit 2 }
            }
            Remove-Item -LiteralPath $job.Target -Force
            foreach ($leftover in @("$($job.Target).old", "$($job.Target).download")) {
              if (Test-Path -LiteralPath $leftover) { Remove-Item -LiteralPath $leftover -Force -ErrorAction SilentlyContinue }
            }
            $shortcut = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'ENT Mod Manager.lnk'
            if (Test-Path -LiteralPath $shortcut) {
              $link = (New-Object -ComObject WScript.Shell).CreateShortcut($shortcut)
              if ($link.TargetPath -ieq $job.Target) { Remove-Item -LiteralPath $shortcut }
            }
            $data = [IO.Path]::GetFullPath($job.Data)
            $expected = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Nitari\ENT'))
            if ($data -ieq $expected -and (Test-Path -LiteralPath $data)) {
              if ((Get-Item -LiteralPath $data -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { exit 3 }
              $unsafe = Get-ChildItem -LiteralPath $data -Recurse -Force -Attributes ReparsePoint | Select-Object -First 1
              if (!$unsafe) {
                Remove-Item -LiteralPath $data -Recurse -Force
                $parent = Split-Path -LiteralPath $data
                if (!(Get-ChildItem -LiteralPath $parent -Force | Select-Object -First 1)) { Remove-Item -LiteralPath $parent }
              }
            }
            """;
        start.ArgumentList.Add("-NoProfile");
        start.ArgumentList.Add("-NonInteractive");
        start.ArgumentList.Add("-EncodedCommand");
        start.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        start.Environment["ENT_REMOVAL_JOB"] = System.Text.Json.JsonSerializer.Serialize(new
        {
            job.Target, job.Pid, StartTicks = job.StartTicks.ToString(), job.Data
        });
        using var worker = Process.Start(start) ?? throw new IOException("PowerShell");
    }

    private static IEnumerable<string> SafeFiles(string folder, string pattern)
    {
        try { return Directory.GetFiles(folder, pattern); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    private static void DeleteWithRetry(string path, TimeSpan patience)
    {
        var timer = Stopwatch.StartNew();
        while (true)
        {
            TryDelete(path);
            if (!File.Exists(path) || timer.Elapsed > patience) return;
            Thread.Sleep(200);
        }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string CurrentExe()
    {
        string full = Path.GetFullPath(Environment.ProcessPath ?? "");
        if (!full.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Exécutable ENT introuvable / ENT executable not found");
        Storage.NoLink(full);
        Storage.NoLink(Path.GetDirectoryName(full)!);
        return full;
    }

    private static Process Launch(string exe, params string[] args)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new IOException($"Impossible de lancer / Unable to launch: {exe}");
    }
}
