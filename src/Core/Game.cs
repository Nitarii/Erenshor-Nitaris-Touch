using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Ent.Core;

public record Game(string Root, string? Build, string Unity)
{
    public const string AppId = "2382520";
    public const string SteamUri = "steam://rungameid/" + AppId;
    public const string DownloadRoot = "ENT";
    public const string PluginRoot = "BepInEx/plugins/ENT";
    public const string DisabledRoot = ".ent/disabled";
    public const string LoaderConfig = "BepInEx/config/BepInEx.cfg";

    public static Game Open(string path)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
        // Junctions anywhere in the selected path can redirect operations to a different install.
        for (var directory = new DirectoryInfo(root); directory is not null; directory = directory.Parent)
            Storage.NoLink(directory.FullName);

        var executable = Storage.SafePath(root, "Erenshor.exe");
        var unity = Storage.SafePath(root, "UnityPlayer.dll");
        if (!File.Exists(executable) || !File.Exists(unity) ||
            !File.Exists(Storage.SafePath(root, "Erenshor_Data/globalgamemanagers")) ||
            !File.Exists(Storage.SafePath(root, "Erenshor_Data/Managed/Assembly-CSharp.dll")) ||
            !File.Exists(Storage.SafePath(root, "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll")) ||
            !IsWindowsX64(executable) || !IsWindowsX64(unity))
            throw new InvalidDataException("Dossier Erenshor Unity Mono x64 requis / Erenshor Unity Mono x64 directory required.");

        var apps = Directory.GetParent(root)?.Parent;
        string? build = null;
        if (apps?.Name.Equals("steamapps", StringComparison.OrdinalIgnoreCase) == true)
        {
            var manifest = SteamManifest(apps.FullName);
            if (string.Equals(manifest.Directory, Path.GetFileName(root), StringComparison.OrdinalIgnoreCase))
                build = manifest.Build;
        }

        return new(root, build, FileVersionInfo.GetVersionInfo(unity).ProductVersion ?? "Unity Mono x64");
    }

    public static Game? Detect()
    {
        if (!OperatingSystem.IsWindows()) return null;

        var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, name) in new[]
        {
            (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            (@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath")
        })
        {
            try
            {
                if (Registry.GetValue(key, name, null) is string steamPath && Path.IsPathFullyQualified(steamPath))
                    roots.Add(steamPath);
            }
            catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        }
        foreach (var process in Process.GetProcessesByName("steam"))
        {
            using (process)
            {
                try
                {
                    if (process.MainModule?.FileName is string steamExe && Path.GetDirectoryName(steamExe) is string root)
                        roots.Add(root);
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            }
        }
        roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));

        var libraries = new HashSet<string>(roots, StringComparer.OrdinalIgnoreCase);
        foreach (string root in roots)
        {
            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            try
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(vdf), "\"(?:path|[0-9]+)\"\\s*\"([^\"]+)\""))
                {
                    string value = match.Groups[1].Value.Replace(@"\\", @"\");
                    if (Path.IsPathFullyQualified(value)) libraries.Add(value);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        foreach (string library in libraries)
        {
            try
            {
                string apps = Path.Combine(library, "steamapps");
                string? directory = SteamManifest(apps).Directory;
                if (directory is null) continue;
                Storage.CheckSegment(directory);
                return Open(Path.Combine(apps, "common", directory));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
        return null;
    }

    private static (string? Directory, string? Build) SteamManifest(string apps)
    {
        var manifest = Path.Combine(apps, $"appmanifest_{AppId}.acf");
        if (!File.Exists(manifest)) return (null, null);
        var text = File.ReadAllText(manifest);
        if (Value(text, "appid") != AppId) return (null, null);
        return (Value(text, "installdir"), Value(text, "buildid"));
    }

    private static string? Value(string text, string key)
    {
        var match = Regex.Match(text, $"\"{key}\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static bool IsWindowsX64(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        if (stream.Length < 64 || reader.ReadUInt16() != 0x5a4d) return false;
        stream.Position = 60;
        int offset = reader.ReadInt32();
        if (offset < 64 || offset > stream.Length - 6) return false;
        stream.Position = offset;
        return reader.ReadUInt32() == 0x4550 && reader.ReadUInt16() == 0x8664;
    }

    internal static string? AssemblyId(string path)
    {
        try { return AssemblyName.GetAssemblyName(path).Name; }
        catch (BadImageFormatException) { return null; }
    }

    public string? Loader()
    {
        var config = Storage.SafePath(Root, "doorstop_config.ini");
        var core = Storage.SafePath(Root, "BepInEx/core/BepInEx.dll");
        var preloader = Storage.SafePath(Root, "BepInEx/core/BepInEx.Preloader.dll");
        var shim = Storage.SafePath(Root, "winhttp.dll");
        if (!File.Exists(config) || !File.Exists(core) || !File.Exists(preloader) ||
            !File.Exists(Storage.SafePath(Root, "BepInEx/core/0Harmony.dll")) ||
            !File.Exists(shim) || !IsWindowsX64(shim))
            return null;

        var general = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool inGeneral = false;
        foreach (var raw in File.ReadLines(config))
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
                inGeneral = line.Equals("[General]", StringComparison.OrdinalIgnoreCase);
            else if (inGeneral && line.Length > 0 && line[0] is not ('#' or ';'))
            {
                var parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
                if (parts.Length == 2) general[parts[0]] = parts[1];
            }
        }

        if (!string.Equals(general.GetValueOrDefault("enabled"), "true", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(general.GetValueOrDefault("target_assembly")?.Replace('\\', '/'),
                "BepInEx/core/BepInEx.Preloader.dll", StringComparison.OrdinalIgnoreCase))
            return null;
        try
        {
            var name = AssemblyName.GetAssemblyName(core);
            return name.Name == "BepInEx" && name.Version?.Major == 5 &&
                AssemblyId(preloader) == "BepInEx.Preloader" ? name.Version.ToString() : null;
        }
        catch (BadImageFormatException) { return null; }
    }

    public static bool Running()
    {
        var processes = Process.GetProcessesByName("Erenshor");
        try { return processes.Length > 0; }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    public static void RequireStopped()
    {
        if (Running()) throw new IOException("Fermez Erenshor avant de modifier les mods / Close Erenshor before changing mods.");
    }
}

