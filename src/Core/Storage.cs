using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ent.Core;

public static partial class Storage
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 32
    };

    /// <summary>
    /// Catalog reading ignores fields this version does not know, so a newer catalog never locks older ENT
    /// versions out of the online feed. Known fields are still validated.
    /// </summary>
    public static readonly JsonSerializerOptions CatalogJson = new(Json)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Skip
    };

    public static string Digest(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    public static bool ValidHash(string? value) => value is not null &&
        Regex.IsMatch(value, @"\A[0-9a-fA-F]{64}\z");

    public static void CheckId(string id)
    {
        if (!Regex.IsMatch(id, @"\A[a-z][a-z0-9-]{0,59}\z"))
            throw new InvalidDataException(id);
    }

    internal const string BuffTooltipConfig = "ENT.BuffDebuffTooltips.cfg";

    /// <summary>Settings file that ENT 0.1.9–0.1.14 recorded for Adventure Guide installs; still removable on uninstall.</summary>
    internal const string LegacyAdventureGuideConfig = "wow-much.adventure-guide.cfg";

    internal static bool IsEntConfig(string name) =>
        name.Equals(BuffTooltipConfig, StringComparison.OrdinalIgnoreCase) ||
        name.Equals(LegacyAdventureGuideConfig, StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("nitari.ent.", StringComparison.OrdinalIgnoreCase) &&
        name.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase);

    public static void CheckSegment(string segment)
    {
        if (!Regex.IsMatch(segment, @"\A[a-zA-Z0-9_.-]{1,128}\z") ||
            segment is "." or ".." || segment.EndsWith('.') ||
            Regex.IsMatch(segment, @"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)", RegexOptions.IgnoreCase))
            throw new InvalidDataException($"Chemin interdit / Unsafe path: {segment}");
    }

    public static string SafePath(string root, string relative)
    {
        var parts = relative.Replace('\\', '/').Split('/');
        var path = root;
        NoLink(path);
        foreach (var part in parts)
        {
            CheckSegment(part);
            path = Path.Combine(path, part);
            NoLink(path);
        }
        return path;
    }

    public static void NoLink(string path)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException($"Lien ou jonction / Link or junction: {path}");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    public static Uri Https(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.UserInfo.Length != 0 || !uri.IsDefaultPort)
            throw new InvalidDataException($"URL HTTPS requise / HTTPS URL required: {url}");
        return uri;
    }

    public static T? Read<T>(string path)
    {
        if (!File.Exists(path)) return default;
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(stream, Json);
    }

    public static void Write<T>(string path, T data) =>
        Atomic(path, stream => JsonSerializer.Serialize(stream, data, Json));

    /// <summary>Replaces a UTF-8 text file atomically, with or without a byte order mark.</summary>
    public static void WriteText(string path, string text, bool byteOrderMark = false) =>
        Atomic(path, stream =>
        {
            var encoding = new System.Text.UTF8Encoding(byteOrderMark);
            stream.Write(encoding.GetPreamble());
            stream.Write(encoding.GetBytes(text));
        });

    public static void CopyFile(string from, string to) =>
        Atomic(to, output =>
        {
            using var input = File.OpenRead(from);
            input.CopyTo(output);
        });

    private static void Atomic(string path, Action<FileStream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".ent-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }
}

