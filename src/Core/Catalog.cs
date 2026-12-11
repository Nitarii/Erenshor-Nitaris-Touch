using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ent.Core;

public record Copy(string Fr, string En)
{
    public string In(bool french) => french ? Fr : En;
}

public record Requirement(string Id, string Min, string? Before)
{
    public bool Accepts(string value) =>
        Versions.Parse(value) >= Versions.Parse(Min) &&
        (Before is null || Versions.Parse(value) < Versions.Parse(Before));
}

public record Release(string Version, string Url, string Sha256, string Channel, string[] Builds,
    Requirement[] Dependencies, string[] Conflicts, string Format, string[] Assemblies,
    string[] Configs, Copy Notes)
{
    public bool Supports(Game game, bool experimental) =>
        (Channel == "stable" || experimental) &&
        (Builds.Contains("*") || (game.Build is not null && Builds.Contains(game.Build)));
}

public record Component(string Id, string Name, string Author, string Icon, string Kind,
    string? Homepage, string? License, Copy Description, Release[] Releases)
{
    public string? SourcePage { get; init; }

    /// <summary>
    /// The releases that may be installed on this game. With <paramref name="unvalidated"/>, when no release lists
    /// the game's Steam build yet (just after an Erenshor update), the releases made for earlier builds are
    /// allowed too: the installed one is not validated for the new build either, and the newest is usually better.
    /// </summary>
    public Release[] Eligible(Game game, bool experimental, bool unvalidated = false)
    {
        var validated = Releases.Where(r => r.Supports(game, experimental)).ToArray();
        if (validated.Length > 0 || !unvalidated || game.Build is null) return validated;
        return Releases.Where(r => r.Channel == "stable" || experimental).ToArray();
    }
}

public record ManagerRelease(string Version, string Url, string Sha256, Copy Notes);

public record Catalog(int Schema, ManagerRelease? Manager, Component[] Components)
{
    public const string Repository = "Nitarii/Erenshor-Nitaris-Touch";
    public const string Feed = "https://github.com/" + Repository + "/releases/download/catalog/catalog.json";
    public const string LoaderId = "bepinex";

    public static Catalog Embedded()
    {
        // Offline fallback only: mods themselves are always downloaded from their GitHub release.
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ENT.catalog.json")!;
        return Read(stream);
    }

    public static Catalog Read(Stream stream)
    {
        var catalog = JsonSerializer.Deserialize<Catalog>(stream, Storage.CatalogJson) ??
            throw new InvalidDataException("Catalogue vide / Empty catalog");
        catalog.Validate();
        // The public entry omits this settings file because the first ENT versions reject its name; this version
        // still knows it belongs to Buff & Debuff Tooltips, so uninstalling can offer to remove it.
        return catalog with
        {
            Components = catalog.Components.Select(c => c.Id == "buff-debuff-tooltips"
                ? c with { Releases = c.Releases.Select(r => r.Configs.Length == 0 ? r with { Configs = [Storage.BuffTooltipConfig] } : r).ToArray() }
                : c).ToArray()
        };
    }

    public void Validate()
    {
        if (Schema != 1 || Components is null || Components.Length > 250 ||
            Components.Select(c => c.Id).Distinct().Count() != Components.Length)
            throw new InvalidDataException("Catalogue ENT invalide / Invalid ENT catalog");

        foreach (var component in Components)
        {
            var id = component.Id;
            Storage.CheckId(id);
            if (string.IsNullOrWhiteSpace(component.Name) || string.IsNullOrWhiteSpace(component.Author) ||
                string.IsNullOrWhiteSpace(component.Icon) ||
                component.Kind != (id == LoaderId ? "loader" : component.Kind == "mod" ? "mod" : "library") ||
                component.Releases is null || component.Releases.Length > 30 ||
                component.Releases.Select(r => Versions.Parse(r.Version)).Distinct().Count() != component.Releases.Length)
                throw new InvalidDataException(id);

            CheckCopy(component.Description);
            if (component.Homepage is not null)
                Storage.Https(component.Homepage);
            if (component.SourcePage is not null)
                Storage.Https(component.SourcePage);
            if (component.Releases.Length != 0 && string.IsNullOrWhiteSpace(component.License))
                throw new InvalidDataException($"Licence / License: {id}");

            foreach (var release in component.Releases)
            {
                CheckAsset(release.Url, release.Sha256, id == LoaderId);
                CheckCopy(release.Notes);
                if (release.Channel is not ("stable" or "experimental") ||
                    release.Format != (id == LoaderId ? "bepinex5-win-x64" : "plugin-zip") ||
                    release.Builds.Length == 0 || release.Builds.Any(b => b != "*" && !Regex.IsMatch(b, @"\A[0-9]{1,16}\z")) ||
                    (id != LoaderId && release.Assemblies.Length == 0) ||
                    (id == LoaderId && (release.Assemblies.Length != 0 || release.Configs.Length != 0)))
                    throw new InvalidDataException($"{id} {release.Version}");

                foreach (var name in release.Assemblies)
                    Storage.CheckSegment(name);
                foreach (var name in release.Configs)
                {
                    Storage.CheckSegment(name);
                    if (!Storage.IsEntConfig(name) ||
                        id != "buff-debuff-tooltips" && name.Equals(Storage.BuffTooltipConfig, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(name);
                }

                foreach (var requirement in release.Dependencies)
                {
                    if (requirement.Id == id || !Components.Any(c => c.Id == requirement.Id) ||
                        Versions.Parse(requirement.Min) >= (requirement.Before is null ?
                            new Version(int.MaxValue, 0) : Versions.Parse(requirement.Before)))
                        throw new InvalidDataException($"Dépendance / Dependency: {id} → {requirement.Id}");
                }
                foreach (var conflict in release.Conflicts)
                {
                    Storage.CheckSegment(conflict);
                    if (conflict == id) throw new InvalidDataException(conflict);
                }
            }
        }

        if (Manager is not null)
        {
            Versions.Parse(Manager.Version);
            CheckAsset(Manager.Url, Manager.Sha256, false);
            CheckCopy(Manager.Notes);
            if (!new Uri(Manager.Url).AbsolutePath.EndsWith("/ENT.exe", StringComparison.Ordinal))
                throw new InvalidDataException("ENT.exe");
        }
    }

    private static void CheckCopy(Copy copy)
    {
        if (string.IsNullOrWhiteSpace(copy.Fr) || string.IsNullOrWhiteSpace(copy.En))
            throw new InvalidDataException("FR / EN");
    }

    private static void CheckAsset(string url, string hash, bool loader)
    {
        var uri = Storage.Https(url);
        var prefix = "/" + Repository + "/releases/download/";
        bool trusted = uri.Host == "github.com" &&
            (uri.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal) ||
             loader && uri.AbsolutePath.StartsWith("/BepInEx/BepInEx/releases/download/", StringComparison.Ordinal));
        if (!trusted || !Storage.ValidHash(hash))
            throw new InvalidDataException($"Source ou SHA-256 invalide / Invalid source or SHA-256: {url}");
    }
}

public static class Versions
{
    public static Version Parse(string value)
    {
        if (!Version.TryParse(value, out var version) || version.Build < 0)
            throw new InvalidDataException($"Version invalide / Invalid version: {value}");
        return new Version(version.Major, version.Minor, version.Build, Math.Max(0, version.Revision));
    }
}

