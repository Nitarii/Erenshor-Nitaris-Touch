using System.Globalization;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Ent.Core;

/// <summary>One setting of a BepInEx configuration file.</summary>
public sealed record ModSetting(string Section, string Key, string Value, string? Type, string? Default,
    string Description, string[] Choices, double? Min, double? Max)
{
    public bool IsBoolean => Type == "Boolean";

    /// <summary>The value written to the file, or null when <paramref name="value"/> does not fit the setting.</summary>
    public string? Normalize(string value)
    {
        value = value.Trim();
        if (value.Contains('\n') || value.Contains('\r')) return null;
        if (IsBoolean)
            return bool.TryParse(value, out var flag) ? (flag ? "true" : "false") : null;
        if (Choices.Length > 0)
            return Choices.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase));
        if (Type is "Int32" or "Int64" or "Byte" or "Int16" or "UInt32" or "UInt16")
        {
            if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var whole) || !InRange(whole)) return null;
            return whole.ToString(CultureInfo.InvariantCulture);
        }
        if (Type is "Single" or "Double" or "Decimal")
        {
            // A comma is accepted for French users; BepInEx reads the invariant format.
            if (!double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                double.IsNaN(number) || double.IsInfinity(number) || !InRange(number)) return null;
            return number.ToString(CultureInfo.InvariantCulture);
        }
        return value;
    }

    private bool InRange(double number) => (Min is null || number >= Min) && (Max is null || number <= Max);
}

/// <summary>A BepInEx 5 configuration file, edited in place: only the value of a changed setting is rewritten.</summary>
public sealed class ModSettingsFile
{
    public string Path { get; }
    public string? Plugin { get; private set; }
    public IReadOnlyList<ModSetting> Settings { get; private set; } = [];

    private ModSettingsFile(string path) => Path = path;

    public static ModSettingsFile Load(string path)
    {
        var file = new ModSettingsFile(path);
        file.Parse(File.ReadAllText(path), null);
        return file;
    }

    /// <summary>
    /// Writes the changed values, keyed by (section, key). The file is read again first, so a value the game
    /// saved meanwhile is kept for every setting that was not changed here. Returns the settings that were written.
    /// </summary>
    public IReadOnlyList<ModSetting> Save(IReadOnlyDictionary<(string Section, string Key), string> values)
    {
        var current = Load(Path);
        var invalid = values.Where(v => current.Settings.FirstOrDefault(s => s.Section == v.Key.Section && s.Key == v.Key.Key)
            is not { } setting || setting.Normalize(v.Value) is null).Select(v => $"[{v.Key.Section}] {v.Key.Key}").ToArray();
        if (invalid.Length > 0) throw new InvalidDataException(string.Join(", ", invalid));

        // BepInEx writes UTF-8 with a byte order mark: keep whatever the file had.
        var bytes = File.ReadAllBytes(Path);
        bool bom = bytes is [0xEF, 0xBB, 0xBF, ..];
        string text = new System.Text.UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        string newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToArray();
        var written = new List<ModSetting>();
        Parse(text, (setting, index) =>
        {
            if (!values.TryGetValue((setting.Section, setting.Key), out var value)) return;
            string normalized = setting.Normalize(value)!;
            if (normalized == setting.Value) return;
            lines[index] = $"{setting.Key} = {normalized}";
            written.Add(setting with { Value = normalized });
        });
        if (written.Count > 0) Storage.WriteText(Path, string.Join(newline, lines), bom);
        Parse(File.ReadAllText(Path), null);
        return written;
    }

    private void Parse(string text, Action<ModSetting, int>? found)
    {
        var settings = new List<ModSetting>();
        string section = "";
        var description = new List<string>();
        string? type = null, fallback = null;
        string[] choices = [];
        double? min = null, max = null;
        bool several = false;
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].TrimEnd('\r').Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("## Settings file was created by plugin ", StringComparison.Ordinal))
                Plugin ??= line["## Settings file was created by plugin ".Length..].Trim();
            else if (line.StartsWith("## Plugin GUID:", StringComparison.Ordinal)) { }
            else if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1].Trim();
                Reset();
            }
            else if (line.StartsWith("##", StringComparison.Ordinal)) description.Add(line[2..].Trim());
            else if (line.StartsWith('#'))
            {
                string note = line[1..].Trim();
                if (note.StartsWith("Multiple values", StringComparison.Ordinal)) several = true;
                else if (After(note, "Setting type:") is { } t) type = t;
                else if (After(note, "Default value:") is { } d) fallback = d;
                else if (After(note, "Acceptable values:") is { } a)
                    choices = a.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                else if (After(note, "Acceptable value range:") is { } r)
                {
                    // "From 0.5 to 2"
                    var parts = r.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts is ["From", var low, "to", var high] &&
                        double.TryParse(low, NumberStyles.Float, CultureInfo.InvariantCulture, out var lo) &&
                        double.TryParse(high, NumberStyles.Float, CultureInfo.InvariantCulture, out var hi))
                        (min, max) = (lo, hi);
                }
            }
            else if (line.IndexOf('=') is var equals and > 0 && section.Length > 0)
            {
                // Flags enums take several values ("Warn, Error"): they are edited as text.
                if (several) choices = [];
                var setting = new ModSetting(section, line[..equals].Trim(), line[(equals + 1)..].Trim(), type, fallback,
                    string.Join(Environment.NewLine, description), choices, min, max);
                settings.Add(setting);
                found?.Invoke(setting, i);
                Reset();
            }
        }
        Settings = settings;

        void Reset()
        {
            description = [];
            type = fallback = null;
            choices = [];
            min = max = null;
            several = false;
        }
    }

    private static string? After(string text, string prefix) =>
        text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..].Trim() : null;
}

public static class ModSettings
{
    /// <summary>
    /// The configuration files of an installed mod that exist now: BepInEx/config/&lt;plugin GUID&gt;.cfg for every
    /// BepInEx plug-in in its assemblies, plus the files its releases declare. BepInEx creates a plug-in's file the
    /// first time the game runs with it.
    /// </summary>
    public static string[] Files(Game game, Installed installed)
    {
        var names = new List<string>();
        foreach (var file in installed.Files.Where(f => f.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
        {
            try { names.AddRange(PluginIds(Storage.SafePath(game.Root, file.Path)).Select(id => id + ".cfg")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or BadImageFormatException) { }
        }
        names.AddRange(installed.Configs);
        names.AddRange(installed.Release.Configs);

        var paths = new List<string>();
        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                string path = Storage.SafePath(game.Root, "BepInEx/config/" + name);
                if (File.Exists(path)) paths.Add(path);
            }
            catch (InvalidDataException) { }
        }
        return [.. paths];
    }

    /// <summary>GUIDs of the [BepInPlugin] classes of an assembly, read without loading it.</summary>
    public static string[] PluginIds(string assembly)
    {
        using var stream = File.OpenRead(assembly);
        using var pe = new PEReader(stream);
        if (!pe.HasMetadata) return [];
        var reader = pe.GetMetadataReader();
        var ids = new List<string>();
        foreach (var handle in reader.CustomAttributes)
        {
            var attribute = reader.GetCustomAttribute(handle);
            if (AttributeType(reader, attribute) != "BepInEx.BepInPlugin") continue;
            var blob = reader.GetBlobReader(attribute.Value);
            if (blob.Length < 2 || blob.ReadUInt16() != 1) continue;
            if (blob.ReadSerializedString() is { Length: > 0 } id) ids.Add(id);
        }
        return [.. ids.Distinct(StringComparer.Ordinal)];
    }

    private static string? AttributeType(MetadataReader reader, CustomAttribute attribute)
    {
        EntityHandle type;
        if (attribute.Constructor.Kind == HandleKind.MemberReference)
            type = reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent;
        else if (attribute.Constructor.Kind == HandleKind.MethodDefinition)
            type = reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType();
        else return null;

        if (type.Kind == HandleKind.TypeReference)
        {
            var reference = reader.GetTypeReference((TypeReferenceHandle)type);
            return $"{reader.GetString(reference.Namespace)}.{reader.GetString(reference.Name)}";
        }
        if (type.Kind == HandleKind.TypeDefinition)
        {
            var definition = reader.GetTypeDefinition((TypeDefinitionHandle)type);
            return $"{reader.GetString(definition.Namespace)}.{reader.GetString(definition.Name)}";
        }
        return null;
    }
}
