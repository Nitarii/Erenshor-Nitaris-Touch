using System.Diagnostics;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using Ent.Core;

namespace Ent.Desktop;

internal record UpdateJob(string Target, int Pid, long StartTicks, string OriginalHash, string Hash);
internal record RemovalJob(string Target, int Pid, long StartTicks, string Data);

internal static class Updater
{
    private static string Updates => Path.Combine(App.Data, "updates");

    internal static async Task Start(ManagerRelease release, Downloads downloads,
        IProgress<ProgressInfo> progress, CancellationToken token)
    {
        string target = CurrentExe();
        string id = Guid.NewGuid().ToString("N");
        string directory = JobPath(id);
        Directory.CreateDirectory(directory);
        var probe = Path.Combine(Path.GetDirectoryName(target)!, $".ent-write-{id}");
        try
        {
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            File.Delete(probe);
            string archive = await downloads.Verified(release.Url, release.Sha256, "ENT Mod Manager", progress, token)
                .ConfigureAwait(false);
            Storage.CopyFile(archive, Path.Combine(directory, "payload.exe"));
            string worker = Path.Combine(directory, "ENT.exe");
            Storage.CopyFile(target, worker);
            using var self = Process.GetCurrentProcess();
            Storage.Write(Path.Combine(directory, "job.json"),
                new UpdateJob(target, self.Id, self.StartTime.ToUniversalTime().Ticks,
                    Storage.Digest(target), release.Sha256.ToLowerInvariant()));
            using var process = Launch(worker, "--update-worker", id);
        }
        catch
        {
            TryRemoveJob(directory);
            throw;
        }
    }

    internal static void Apply(string id)
    {
        string directory = JobPath(id);
        string payload = Storage.SafePath(directory, "payload.exe");
        var job = Storage.Read<UpdateJob>(Storage.SafePath(directory, "job.json")) ??
            throw new InvalidDataException("Update job");
        if (!string.Equals(CurrentExe(), Storage.SafePath(directory, "ENT.exe"), StringComparison.OrdinalIgnoreCase) ||
            !Storage.ValidHash(job.OriginalHash) || !Storage.ValidHash(job.Hash) ||
            Storage.Digest(payload) != job.Hash)
            throw new InvalidDataException("Update SHA-256");
        string target = ValidateExe(job.Target);
        WaitForExit(job.Pid, job.StartTicks);
        if (Storage.Digest(target) != job.OriginalHash)
            throw new IOException("ENT.exe a changé / ENT.exe changed");

        string backup = Storage.SafePath(Path.GetDirectoryName(target)!, $".ent-update-{id}.bak");
        string next = Storage.SafePath(Path.GetDirectoryName(target)!, $".ent-update-{id}.exe");
        string ready = Storage.SafePath(directory, "ready");
        bool replaced = false;
        Process? child = null;
        try
        {
            Storage.CopyFile(payload, next);
            if (Storage.Digest(next) != job.Hash || !Game.IsWindowsX64(next))
                throw new InvalidDataException("Mise à jour Windows x64 invalide / Invalid Windows x64 update");
            // Suppress OS error boxes in the unattended worker and in processes it starts.
            SetErrorMode(0x0001 | 0x0002 | 0x8000);
            File.Replace(next, target, backup);
            replaced = true;
            child = Launch(target, "--updated", id);
            var timeout = Stopwatch.StartNew();
            while (timeout.Elapsed < TimeSpan.FromSeconds(35))
            {
                if (File.Exists(ready)) break;
                if (child.WaitForExit(200)) break;
            }
            if (!File.Exists(ready))
                throw new IOException("La nouvelle version n’a pas démarré / The update failed to start.");
        }
        catch (Exception error)
        {
            Downloads.Log(App.Data, error);
            if (replaced)
            {
                if (child is { HasExited: false })
                {
                    child.Kill();
                    if (!child.WaitForExit(5000)) throw new IOException("ENT.exe is busy");
                }
                File.Replace(backup, target, null);
            }
            using var restored = Launch(target, "--update-failed");
            return;
        }
        finally
        {
            child?.Dispose();
            TryDelete(next);
            File.Delete(payload);
        }
        TryDelete(backup);
    }

    internal static void Confirm(string id)
    {
        var path = Storage.SafePath(JobPath(id), "ready");
        File.WriteAllText(path, "ENT");
    }

    internal static void CleanupFinished()
    {
        if (!Directory.Exists(Updates)) return;
        Storage.NoLink(Updates);
        foreach (var directory in Directory.EnumerateDirectories(Updates))
        {
            if (!Guid.TryParseExact(Path.GetFileName(directory), "N", out _)) continue;
            Storage.NoLink(directory);
            if (Directory.GetCreationTimeUtc(directory) > DateTime.UtcNow.AddMinutes(-2)) continue;
            try
            {
                // A worker still running has its executable mapped and holds the file.
                File.Delete(Storage.SafePath(directory, "ENT.exe"));
                TryRemoveJob(directory);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    internal static void RemoveManager()
    {
        string target = CurrentExe();
        string folder = Path.GetDirectoryName(target)!;
        string probe = Storage.SafePath(folder, $".ent-remove-{Guid.NewGuid():N}");
        using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        File.Delete(probe);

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
            if ([IO.Path]::GetFileName($job.Target) -ine 'ENT.exe') { exit 1 }
            $p = Get-Process -Id $job.Pid -ErrorAction SilentlyContinue
            if ($p -and $p.StartTime.ToUniversalTime().Ticks.ToString() -eq $job.StartTicks.ToString()) {
              if (!$p.WaitForExit(35000)) { exit 2 }
            }
            Remove-Item -LiteralPath $job.Target -Force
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
              if (!$unsafe) { Remove-Item -LiteralPath $data -Recurse -Force }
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

    private static void TryRemoveJob(string directory)
    {
        foreach (string file in new[] { "ENT.exe", "payload.exe", "job.json", "ready" })
            TryDelete(Storage.SafePath(directory, file));
        try { Directory.Delete(directory); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void WaitForExit(int pid, long ticks)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            if (process.StartTime.ToUniversalTime().Ticks == ticks && !process.WaitForExit(35000))
                throw new IOException("ENT.exe is busy");
        }
        catch (ArgumentException) { }
    }

    private static string JobPath(string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Update job");
        return Storage.SafePath(App.Data, $"updates/{id}");
    }

    private static string CurrentExe() => ValidateExe(Environment.ProcessPath ?? "");
    private static string ValidateExe(string path)
    {
        string full = Path.GetFullPath(path);
        if (!Path.GetFileName(full).Equals("ENT.exe", StringComparison.OrdinalIgnoreCase))
            throw new IOException("L’exécutable doit s’appeler ENT.exe / Executable must be named ENT.exe");
        Storage.NoLink(full);
        Storage.NoLink(Path.GetDirectoryName(full)!);
        return full;
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetErrorMode(uint mode);

    private static Process Launch(string exe, params string[] args)
    {
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new IOException($"Impossible de lancer / Unable to launch: {exe}");
    }
}

