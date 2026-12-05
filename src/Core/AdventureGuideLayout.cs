using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Ent.Core;

/// <summary>
/// Keeps Adventure Guide's window positions across launches.
/// </summary>
/// <remarks>
/// Adventure Guide resets every window to its default position whenever its automatic UI scale
/// (UiScale = -1, screen height / 1080) changes. Erenshor starts at Unity's default resolution and
/// only switches to the player's resolution afterwards, so the automatic scale changes when the
/// first zone loads and the quest tracker goes back to its default position on every launch.
/// A fixed scale equal to the one the automatic mode picks keeps the same look without the reset.
/// A scale the player chose is never changed.
/// </remarks>
internal static partial class AdventureGuideLayout
{
    internal const string Id = "adventure-guide";
    internal const string Config = "wow-much.adventure-guide.cfg";
    internal const string ConfigPath = "BepInEx/config/" + Config;

    /// <summary>The scale Adventure Guide's automatic mode resolves for a screen height.</summary>
    internal static float Scale(int height) => Math.Clamp(height / 1080f, 0.5f, 4f);

    /// <summary>
    /// Returns the config text with a fixed UI scale, or null when nothing needs to change:
    /// the player already chose a scale, or the file is not one ENT can read safely.
    /// </summary>
    internal static string? Fix(string? current, float scale)
    {
        string value = scale.ToString("0.##", CultureInfo.InvariantCulture);
        if (current is null) return $"[General]{Environment.NewLine}{Environment.NewLine}UiScale = {value}{Environment.NewLine}";

        string newline = current.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = current.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        int general = -1;
        bool inGeneral = false;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim();
            if (line.StartsWith('['))
            {
                inGeneral = line.Equals("[General]", StringComparison.Ordinal);
                if (inGeneral) general = i;
                continue;
            }
            if (!inGeneral) continue;
            var match = Setting().Match(line);
            if (!match.Success) continue;
            if (!float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float existing) ||
                existing != -1f)
                return null;
            lines[i] = $"UiScale = {value}";
            return string.Join(newline, lines);
        }

        if (general < 0)
        {
            if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
            lines.AddRange(["", "[General]", "", $"UiScale = {value}", ""]);
        }
        else lines.InsertRange(general + 1, ["", $"UiScale = {value}"]);
        return string.Join(newline, lines);
    }

    /// <summary>
    /// The height Erenshor renders at: the resolution saved by the game, or the main display's.
    /// </summary>
    internal static int? ScreenHeight()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Burgee Media\Erenshor");
            if (key is not null)
            {
                int? Read(string name) =>
                    key.GetValueNames().FirstOrDefault(n => n.StartsWith(name + "_h", StringComparison.Ordinal)) is { } found &&
                    key.GetValue(found) is int number && number > 0 ? number : null;
                // Unity fullscreen mode 3 is a plain window, whose height is saved separately.
                int? height = Read("Screenmanager Fullscreen mode") == 3
                    ? Read("Screenmanager Resolution Window Height")
                    : Read("Screenmanager Resolution Height");
                if (height is not null) return height;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }

        var mode = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        return EnumDisplaySettings(null, -1, ref mode) && mode.PelsHeight > 0 ? mode.PelsHeight : null;
    }

    [GeneratedRegex(@"\AUiScale\s*=\s*(.*?)\s*\z")]
    private static partial Regex Setting();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")]
    private static extern bool EnumDisplaySettings(string? device, int mode, ref DevMode devMode);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields, PositionX, PositionY, DisplayOrientation, DisplayFixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
        public int IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }
}
