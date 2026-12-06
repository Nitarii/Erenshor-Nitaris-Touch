using System.Text;
using System.Text.RegularExpressions;

namespace Ent.Core;

/// <summary>
/// The one BepInEx setting ENT mods need. With BepInEx's default entrypoint the plugins are created before
/// Erenshor's first scene, on a manager object that belongs to no scene: Unity frees it with the unused assets
/// when the login screen loads, and every mod's Update stops (only Harmony patches keep working).
/// <c>[Chainloader] HideManagerGameObject = true</c> makes BepInEx keep that object alive.
/// </summary>
public static class LoaderSettings
{
    public const string Section = "Chainloader";
    public const string Key = "HideManagerGameObject";

    private static readonly Regex Header = new(@"^\s*\[(?<name>[^\]]*)\]\s*$");
    private static readonly Regex Entry = new(@"^\s*" + Key + @"\s*=(?<value>.*)$", RegexOptions.IgnoreCase);

    /// <summary>The file's text with the setting on, or null if it already is. Only that line changes.</summary>
    public static string? Protected(string? text)
    {
        text ??= "";
        string newline = text.Contains("\r\n", StringComparison.Ordinal) || !text.Contains('\n') ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        string wanted = $"{Key} = true";

        int section = -1;
        for (int i = 0; i < lines.Count; i++)
        {
            var header = Header.Match(lines[i]);
            if (header.Success)
            {
                if (section >= 0) break;
                if (header.Groups["name"].Value.Trim().Equals(Section, StringComparison.OrdinalIgnoreCase)) section = i;
                continue;
            }
            if (section < 0 || lines[i].TrimStart().StartsWith('#') || lines[i].TrimStart().StartsWith(';')) continue;
            var entry = Entry.Match(lines[i]);
            if (!entry.Success) continue;
            if (entry.Groups["value"].Value.Trim().Equals("true", StringComparison.OrdinalIgnoreCase)) return null;
            lines[i] = wanted;
            return string.Join(newline, lines) + newline;
        }

        var added = new[] { "", "## Set by ENT: keeps the mods running after the first scene loads.", wanted };
        if (section >= 0) lines.InsertRange(section + 1, added);
        else
        {
            if (lines.Count > 0 && lines[^1].Trim().Length != 0) lines.Add("");
            lines.Add($"[{Section}]");
            lines.AddRange(added);
        }
        return string.Join(newline, lines) + newline;
    }

    /// <summary>Reads the file as BepInEx writes it (UTF-8, with or without BOM) and returns the new bytes, or null.</summary>
    internal static byte[]? Protected(byte[]? content)
    {
        bool bom = content is { Length: >= 3 } && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF;
        string? text = content is null ? null : Encoding.UTF8.GetString(content, bom ? 3 : 0, content.Length - (bom ? 3 : 0));
        if (Protected(text) is not { } updated) return null;
        var bytes = Encoding.UTF8.GetBytes(updated);
        return bom ? [0xEF, 0xBB, 0xBF, .. bytes] : bytes;
    }
}
