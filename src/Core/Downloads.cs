using System.Net;
using System.IO.Compression;

namespace Ent.Core;

public record ProgressInfo(string Item, long Done = 0, long? Total = null)
{
    public double? Percent => Total > 0 ? Math.Clamp(100d * Done / Total.Value, 0, 100) : null;
}

public sealed class Downloads(string data, HttpMessageHandler? handler = null, bool bundledPackages = true) : IDisposable
{
    private readonly HttpClient client = new(handler ?? new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(30) };

    public string Cache => Storage.SafePath(data, "packages");
    internal string Staging => Storage.SafePath(data, "staging");

    private static readonly (string Id, string Version)[] Bundles =
        [("quest-item-advisor", "0.1.3"), ("enhanced-chat", "1.0.1"), ("buff-debuff-tooltips", "1.0.1"), ("spell-queue", "1.0.2")];
    private static readonly Lazy<Catalog> bundledCatalog = new(Core.Catalog.Embedded);

    private static Catalog WithBundledMods(Catalog catalog)
    {
        if (!catalog.Components.Any(c => c.Id == Core.Catalog.LoaderId)) return catalog;
        foreach (var (id, version) in Bundles)
        {
            var bundled = bundledCatalog.Value.Components.Single(c => c.Id == id);
            var release = bundled.Releases.Single(r => r.Version == version);
            var current = catalog.Components.FirstOrDefault(c => c.Id == id);
            if (current is null)
                catalog = catalog with { Components = [.. catalog.Components, bundled with { Releases = [release] }] };
            else if (release.Configs.Length > 0 && current.Releases.Any(r => MatchesBundle(r) && r.Configs.Length == 0))
            {
                // Older clients can read the public entry without the bundled package's config names.
                catalog = catalog with
                {
                    Components = catalog.Components.Select(c => c.Id == id
                        ? c with { Releases = c.Releases.Select(r => MatchesBundle(r) && r.Configs.Length == 0
                            ? r with { Configs = release.Configs } : r).ToArray() }
                        : c).ToArray()
                };
            }
            else if (current.Releases.Length < 30 &&
                !current.Releases.Any(r => Versions.Parse(r.Version) == Versions.Parse(release.Version)))
                catalog = catalog with
                {
                    Components = catalog.Components.Select(c => c.Id == id
                        ? c with { License = c.License ?? bundled.License, Releases = [.. c.Releases, release] }
                        : c).ToArray()
                };

            bool MatchesBundle(Release candidate) => candidate.Url == release.Url &&
                candidate.Sha256.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase);
        }
        return catalog;
    }

    private static Stream? OpenBundledMod(string url, string hash)
    {
        foreach (var (id, version) in Bundles)
        {
            var release = bundledCatalog.Value.Components.Single(c => c.Id == id)
                .Releases.Single(r => r.Version == version);
            if (release.Url == url && hash.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                return typeof(Downloads).Assembly.GetManifestResourceStream($"ENT.{id}.zip");
        }
        return null;
    }
    public async Task<(Catalog Catalog, string Source)> CatalogAsync(CancellationToken token)
    {
        string path = Path.Combine(data, "catalog.json");
        using var buffer = new MemoryStream();
        try
        {
            await Fetch(Core.Catalog.Feed, buffer, 2 * 1024 * 1024, "Catalogue / Catalog", null, token);
            buffer.Position = 0;
            var catalog = Core.Catalog.Read(buffer);
            // Cache only successfully validated catalogs.
            Storage.Write(path, catalog);
            return (WithBundledMods(catalog), "GitHub");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            Log(data, ex);
            try
            {
                if (File.Exists(path))
                {
                    using var saved = File.OpenRead(path);
                    return (WithBundledMods(Core.Catalog.Read(saved)), "cache");
                }
            }
            catch (Exception cacheError) when (cacheError is IOException or System.Text.Json.JsonException or
                ArgumentException or NullReferenceException or UnauthorizedAccessException)
            {
                Log(data, cacheError);
            }
            return (Core.Catalog.Embedded(), "ENT");
        }
    }

    public async Task<string> Verified(string url, string hash, string name, IProgress<ProgressInfo>? progress,
        CancellationToken token)
    {
        if (!Storage.ValidHash(hash)) throw new InvalidDataException("SHA-256");
        Directory.CreateDirectory(Cache);
        string destination = Path.Combine(Cache, hash.ToLowerInvariant());
        if (File.Exists(destination) && Storage.Digest(destination).Equals(hash, StringComparison.OrdinalIgnoreCase))
        {
            progress?.Report(new(name, 1, 1));
            return destination;
        }
        await DownloadTo(url, hash, destination, name, progress, token);
        return destination;
    }

    /// <summary>Downloads a verified file straight to its destination, without keeping a cached copy.</summary>
    public async Task DownloadTo(string url, string hash, string destination, string name,
        IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        if (!Storage.ValidHash(hash)) throw new InvalidDataException("SHA-256");
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".part";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            using (var bundled = bundledPackages ? OpenBundledMod(url, hash) : null)
            {
                if (bundled is null)
                    await Fetch(url, stream, 512L * 1024 * 1024, name, progress, token);
                else
                {
                    await bundled.CopyToAsync(stream, token);
                    progress?.Report(new(name, bundled.Length, bundled.Length));
                }
            }

            if (!Storage.Digest(temporary).Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"SHA-256 incorrect / SHA-256 mismatch: {name}");
            File.Move(temporary, destination, true);
        }
        finally { File.Delete(temporary); }
    }

    /// <summary>
    /// Keeps only the archives still needed for offline repair (the loader releases recorded in a receipt).
    /// Mod archives already live in the game's ENT folder and the manager executable is never cached.
    /// </summary>
    public void Prune(IEnumerable<string> keep)
    {
        var needed = keep.Select(h => h.ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        try
        {
            if (Directory.Exists(Cache))
            {
                foreach (string file in Directory.EnumerateFiles(Cache))
                    if (!needed.Contains(Path.GetFileName(file))) TryDelete(file);
                RemoveIfEmpty(Cache);
            }
            RemoveIfEmpty(Staging);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Removes leftovers of interrupted operations. Only call when no operation is running.</summary>
    public void ResetStaging()
    {
        Transaction.TryPurge(Staging);
        foreach (string legacy in new[] { "ent.log.1" })
            TryDelete(Path.Combine(data, legacy));
    }

    public static void PurgeFolder(string directory) => Transaction.TryPurge(directory);

    public static void RemoveIfEmpty(string directory)
    {
        try
        {
            Storage.NoLink(directory);
            if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private async Task Fetch(string url, Stream output, long limit, string label,
        IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        var uri = Storage.Https(url);
        for (int redirects = 0; redirects < 6; redirects++)
        {
            if (uri.Host is not ("github.com" or "release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                throw new InvalidDataException($"Hôte de téléchargement / Download host: {uri.Host}");
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                var location = response.Headers.Location ?? throw new InvalidDataException("Redirect");
                uri = Storage.Https(new Uri(uri, location).AbsoluteUri);
                continue;
            }

            if (response.StatusCode != HttpStatusCode.OK)
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} · {uri.Host}");
            var length = response.Content.Headers.ContentLength;
            if (length > limit) throw new InvalidDataException(label);
            progress?.Report(new(label, 0, length));

            using var body = await response.Content.ReadAsStreamAsync(token);
            byte[] buffer = new byte[65536];
            long done = 0;
            while (true)
            {
                int read = await body.ReadAsync(buffer, token).AsTask().WaitAsync(TimeSpan.FromSeconds(30), token);
                if (read == 0) break;
                done += read;
                if (done > limit) throw new InvalidDataException(label);
                await output.WriteAsync(buffer.AsMemory(0, read), token);
                progress?.Report(new(label, done, length));
            }
            if (length is not null && done != length)
                throw new IOException($"Téléchargement interrompu / Incomplete download: {label}");
            progress?.Report(new(label, done, done));
            return;
        }
        throw new HttpRequestException("Trop de redirections / Too many redirects");
    }

    public static void Log(string data, Exception error)
    {
        try
        {
            Directory.CreateDirectory(data);
            string log = Path.Combine(data, "ent.log");
            // A single bounded log file: start over instead of keeping rotated copies.
            if (File.Exists(log) && new FileInfo(log).Length > 512 * 1024)
                File.Delete(log);
            File.AppendAllText(log, $"{DateTimeOffset.Now:O} {error}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public void Dispose() => client.Dispose();
}

internal static class Package
{
    private static readonly HashSet<string> LoaderRoot = new(StringComparer.OrdinalIgnoreCase)
    {
        ".doorstop_version", "winhttp.dll", "doorstop_config.ini"
    };

    internal static Dictionary<string, string> Extract(string archive, string staging, string id, Release release,
        bool enabled, CancellationToken token)
    {
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count > 4096) throw new InvalidDataException(id);
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var assemblies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            string raw = entry.FullName.Replace('\\', '/');
            bool directory = raw.EndsWith('/');
            string relative = raw.TrimEnd('/');
            foreach (string part in relative.Split('/')) Storage.CheckSegment(part);

            int unixType = (entry.ExternalAttributes >> 16) & 0xf000;
            if (unixType is not (0 or 0x4000 or 0x8000) ||
                ((FileAttributes)entry.ExternalAttributes).HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException(raw);
            if (directory) continue;

            total = checked(total + entry.Length);
            if (entry.Length > 256L * 1024 * 1024 || total > 768L * 1024 * 1024)
                throw new InvalidDataException(raw);
            string destination;
            if (id == Catalog.LoaderId)
            {
                if (relative.Equals("changelog.txt", StringComparison.OrdinalIgnoreCase)) continue;
                if (!AllowedLoaderPath(relative)) throw new InvalidDataException(raw);
                destination = relative;
            }
            else
            {
                // A plugin ZIP is rooted at its dedicated package directory.
                destination = $"{(enabled ? Game.PluginRoot : Game.DisabledRoot)}/{id}/{relative}";
            }

            string staged = Storage.SafePath(staging, relative);
            if (!files.TryAdd(destination, staged)) throw new InvalidDataException(raw);
            Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
            entry.ExtractToFile(staged, overwrite: false);
            if (id != Catalog.LoaderId && staged.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) &&
                Game.AssemblyId(staged) is string name && !assemblies.Add(name))
                throw new InvalidDataException($"Assembly en double / Duplicate assembly: {name}");
        }

        if (id == Catalog.LoaderId)
        {
            string[] required = ["winhttp.dll", "doorstop_config.ini", "BepInEx/core/BepInEx.dll",
                "BepInEx/core/BepInEx.Preloader.dll", "BepInEx/core/0Harmony.dll"];
            if (required.Any(path => !files.ContainsKey(path)) ||
                !Game.IsWindowsX64(files["winhttp.dll"]) ||
                System.Reflection.AssemblyName.GetAssemblyName(files["BepInEx/core/BepInEx.dll"]).Version != Versions.Parse(release.Version))
                throw new InvalidDataException("BepInEx");
        }
        else if (!assemblies.SetEquals(release.Assemblies))
            throw new InvalidDataException($"Assemblies du catalogue / Catalog assemblies: {id}");
        return files;
    }

    internal static bool AllowedLoaderPath(string relative) =>
        LoaderRoot.Contains(relative) ||
        (relative.StartsWith("BepInEx/core/", StringComparison.OrdinalIgnoreCase) &&
         relative.Count(c => c == '/') == 2 &&
         (relative.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ||
          relative.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)));
}

