namespace Ent.Core;

public sealed class Installation(Game game, Catalog catalog, Downloads downloads, bool experimental)
{
    private readonly Transaction transaction = new(game);

    /// <summary>
    /// After an Erenshor update, when no release lists the new Steam build yet, allow the releases made for
    /// earlier builds (see <see cref="Component.Eligible"/>), so mods can still be installed and updated.
    /// </summary>
    public bool Unvalidated { get; init; }

    /// <summary>
    /// Overwrite installed files that were modified outside ENT (see <see cref="ModifiedFileException"/>) instead
    /// of stopping. A locked file still stops the change, which the transaction rolls back.
    /// </summary>
    public bool ReplaceModified { get; init; }

    public Receipt Inspect()
    {
        var receipt = Storage.Read<Receipt>(transaction.FileAt(Transaction.ReceiptPath)) ?? Receipt.Empty();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, installed) in receipt.Packages)
        {
            Storage.CheckId(id);
            if (installed.Component.Id != id || installed.Files.Length == 0)
                throw new InvalidDataException(id);
            string prefix = $"{(installed.Enabled ? Game.PluginRoot : Game.DisabledRoot)}/{id}/";
            foreach (var file in installed.Files)
            {
                Transaction.Authorize(file.Path);
                if ((id == Catalog.LoaderId ? !Package.AllowedLoaderPath(file.Path) :
                    !file.Path.StartsWith(prefix, StringComparison.Ordinal)) ||
                    !Storage.ValidHash(file.Sha256) || !paths.Add(file.Path))
                    throw new InvalidDataException(file.Path);
            }
        }
        return receipt;
    }

    public ExternalPlugin[] External(Receipt receipt)
    {
        var owned = receipt.Packages.Values.SelectMany(p => p.Files)
            .ToDictionary(f => f.Path, f => f.Sha256, StringComparer.OrdinalIgnoreCase);
        var external = new List<ExternalPlugin>();
        foreach (string relative in new[] { "BepInEx/plugins", "BepInEx/patchers" })
        {
            var root = transaction.FileAt(relative);
            if (!Directory.Exists(root)) continue;
            Scan(root);
        }
        return external.ToArray();

        void Scan(string directory)
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                string path = Path.GetRelativePath(game.Root, entry).Replace('\\', '/');
                var attributes = File.GetAttributes(entry);
                if (attributes.HasFlag(FileAttributes.ReparsePoint))
                    external.Add(new(Path.GetFileNameWithoutExtension(entry), path));
                else if (attributes.HasFlag(FileAttributes.Directory))
                    Scan(entry);
                // A file ENT installed stays its mod's even when modified outside ENT (a test build copied over
                // it): installing reports it as a ModifiedFileException rather than as a conflicting external mod.
                else if (entry.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !owned.ContainsKey(path))
                    external.Add(new(Game.AssemblyId(entry) ?? Path.GetFileNameWithoutExtension(entry), path));
            }
        }
    }

    public string? Incompatibility(Component component, Release release, Receipt receipt, ExternalPlugin[] external)
    {
        if (!component.Eligible(game, experimental, Unvalidated).Contains(release))
            return game.Build is null ? "Build Steam inconnu / Unknown Steam build" :
                release.Channel == "experimental" && !experimental ? "Canal expérimental / Experimental channel" :
                $"Build Steam {game.Build}";
        try
        {
            var loader = game.Loader();
            if (receipt.Packages.ContainsKey(Catalog.LoaderId)) loader = null;
            var planned = Without(receipt, Replaced([component.Id], receipt));
            new Plan(catalog, game, planned, loader, external, experimental, Unvalidated).Resolve([component.Id], upgrade: true);
            return null;
        }
        catch (InvalidOperationException ex) { return ex.Message; }
    }

    /// <summary>An installed mod that is no longer in the catalog (ENT keeps showing it from the receipt).</summary>
    public bool Retired(string id) => id != Catalog.LoaderId && !catalog.Components.Any(c => c.Id == id);

    /// <summary>The catalog mod whose releases list a retired mod in their conflicts: it takes that mod's place.</summary>
    public Component? Replacement(string id) => catalog.Components.FirstOrDefault(c => c.Kind == "mod" &&
        c.Releases.Any(r => r.Conflicts.Contains(id, StringComparer.OrdinalIgnoreCase)));

    /// <summary>
    /// Installed retired mods that the given catalog mods replace. Installing them removes these in the same
    /// transaction, so nothing is lost if the download fails; their settings files are kept.
    /// </summary>
    public string[] Replaced(IEnumerable<string> ids, Receipt receipt)
    {
        var wanted = ids.ToHashSet(StringComparer.Ordinal);
        var conflicts = catalog.Components.Where(c => wanted.Contains(c.Id)).SelectMany(c => c.Releases)
            .SelectMany(r => r.Conflicts).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return receipt.Packages.Keys.Where(id => Retired(id) && conflicts.Contains(id)).ToArray();
    }

    private static Receipt Without(Receipt receipt, string[] ids) => ids.Length == 0 ? receipt :
        new(receipt.Packages.Where(p => !ids.Contains(p.Key, StringComparer.Ordinal))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal));

    public async Task Install(IEnumerable<string> ids, bool upgrade, string? rollback,
        IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        using var gate = transaction.Lock();
        transaction.Recover();
        var receipt = Inspect();
        var external = External(receipt);
        var loader = game.Loader();
        string? borrowed = receipt.Packages.ContainsKey(Catalog.LoaderId) ? null : loader;
        var requested = ids.ToArray();
        var retiring = Replaced(requested, receipt);
        var selections = new Plan(catalog, game, Without(receipt, retiring), borrowed, external, experimental, Unvalidated)
            .Resolve(requested, upgrade, rollback);
        var changes = new List<Mutation>();
        var verification = new List<OwnedFile>();
        string stage = CreateStage();
        try
        {
            foreach (var id in retiring)
            {
                var gone = receipt.Packages[id];
                foreach (var file in gone.Files) RemoveOwned(file, changes);
                RemoveArchives(id, [], Known(id, gone), changes);
                receipt.Packages.Remove(id);
            }
            foreach (var (id, release) in selections)
            {
                var old = receipt.Packages.GetValueOrDefault(id);
                string? packagePath = id == Catalog.LoaderId ? null : $"{Game.DownloadRoot}/{id}-{release.Version}.zip";
                string? archiveHash = packagePath is null ? null : Transaction.HashOrMissing(transaction.FileAt(packagePath));
                var expectedHash = release.Sha256.ToLowerInvariant();
                if (archiveHash is not null && archiveHash != expectedHash) throw Transaction.Changed(packagePath!);
                if (ReferenceEquals(old?.Release, release) && FilesHealthy(old) &&
                    (packagePath is null || archiveHash == expectedHash)) continue;

                var component = catalog.Components.FirstOrDefault(c => c.Id == id) ?? old!.Component;
                bool enabled = old?.Enabled ?? true;
                var archive = archiveHash is not null ? transaction.FileAt(packagePath!) :
                    await downloads.Verified(release.Url, release.Sha256, component.Name, progress, token).ConfigureAwait(false);
                if (packagePath is not null)
                {
                    verification.Add(new(packagePath, expectedHash));
                    if (archiveHash is null) changes.Add(new(packagePath, archive, null, expectedHash));
                }
                var staged = Package.Extract(archive, Storage.SafePath(stage, id), id, release, enabled, token);
                var owned = new List<OwnedFile>();

                foreach (var (path, file) in staged)
                {
                    var current = Transaction.HashOrMissing(transaction.FileAt(path));
                    var previous = old?.Files.FirstOrDefault(f => f.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
                    var hash = Storage.Digest(file);
                    if (previous is null && current is not null)
                    {
                        if (id == Catalog.LoaderId && current == hash)
                        {
                            verification.Add(new(path, hash));
                            continue;
                        }
                        // Updating a BepInEx that ENT manages: the Doorstop files at the game root that ENT found
                        // identical and left unowned at install belong to that BepInEx and change with it. The
                        // transaction keeps the old file (current) to restore it if the update fails.
                        bool adoptShim = id == Catalog.LoaderId && old is not null && !path.Contains('/');
                        if (!adoptShim)
                            throw new IOException($"Fichier externe préservé / Existing external file preserved: {path}");
                    }
                    if (previous is not null && current is not null && current != previous.Sha256 && !ReplaceModified)
                        throw Transaction.Modified(path);
                    owned.Add(new(path, hash));
                    verification.Add(new(path, hash));
                    if (current != hash) changes.Add(new(path, file, current, hash));
                }

                foreach (var obsolete in old?.Files.Where(f => !staged.ContainsKey(f.Path)) ?? [])
                    RemoveOwned(obsolete, changes);

                if (owned.Count == 0)
                    throw new IOException("Chargeur présent mais non fonctionnel / Existing loader is incomplete");

                var configs = (old?.Configs ?? []).Concat(release.Configs.Where(name =>
                    !File.Exists(transaction.FileAt("BepInEx/config/" + name))))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var previousRelease = old?.Release.Version == release.Version ? old.Previous : old?.Release;
                receipt.Packages[id] = new(component, release, previousRelease, enabled, owned.ToArray(), configs);
            }
            // Each mod keeps at most two archives in the game's ENT folder: the installed one and the
            // version that "Restore" goes back to. Older archives are replaced, not accumulated.
            foreach (var id in selections.Keys)
                if (id != Catalog.LoaderId && receipt.Packages.TryGetValue(id, out var current))
                    RemoveArchives(id, KeptVersions(current), Known(id, current), changes);
            if (receipt.Packages.Values.Any(p => p.Component.Kind == "mod" && p.Enabled))
                ProtectLoader(changes, stage);
            if (changes.Count != 0 || verification.Count != 0)
                Save(receipt, changes, stage, () =>
                {
                    if (selections.Count != 0 && game.Loader() is null)
                        throw new IOException("Chargeur incomplet / Loader verification failed");
                    foreach (var file in verification)
                        if (Transaction.HashOrMissing(transaction.FileAt(file.Path)) != file.Sha256)
                            throw Transaction.Changed(file.Path);
                }, progress, token);
            else if (selections.Count != 0 && game.Loader() is null)
                throw new IOException("Chargeur incomplet / Loader verification failed");
            Tidy();
            downloads.Prune(Needed(receipt));
        }
        finally { DropStage(stage); }
    }

    /// <summary>
    /// Startup housekeeping: finishes an interrupted transaction, turns on the BepInEx setting the mods need,
    /// removes empty ENT folders and drops cached downloads that are no longer needed.
    /// </summary>
    public void Maintain()
    {
        using var gate = transaction.Lock();
        transaction.Recover();
        var receipt = Inspect();
        if (receipt.Packages.Values.Any(p => p.Component.Kind == "mod" && p.Enabled) && game.Loader() is not null)
        {
            var changes = new List<Mutation>();
            string stage = CreateStage();
            try
            {
                ProtectLoader(changes, stage);
                transaction.Commit(changes, () => { }, null, CancellationToken.None);
            }
            finally { DropStage(stage); }
        }
        RefreshReleases(receipt);
        Tidy();
        downloads.Prune(Needed(receipt));
    }

    /// <summary>
    /// Brings the receipt's copy of each installed release up to date with the catalog (same version and SHA-256):
    /// after a game update the catalog adds the new Steam build to releases already installed, and ENT and the
    /// in-game Mods menu read the receipt. Call with the lock held, or through <see cref="SyncReleases"/>.
    /// </summary>
    private void RefreshReleases(Receipt receipt)
    {
        bool changed = false;
        foreach (var (id, package) in receipt.Packages.ToArray())
        {
            var releases = catalog.Components.FirstOrDefault(c => c.Id == id)?.Releases ?? [];
            Release Current(Release stored) => releases.FirstOrDefault(r => r.Version == stored.Version &&
                r.Sha256.Equals(stored.Sha256, StringComparison.OrdinalIgnoreCase)) ?? stored;
            var release = Current(package.Release);
            var previous = package.Previous is { } p ? Current(p) : null;
            if (Same(release, package.Release) && (previous is null || Same(previous, package.Previous!))) continue;
            receipt.Packages[id] = package with { Release = release, Previous = previous };
            changed = true;
        }
        if (!changed) return;
        string stage = CreateStage();
        try { Save(receipt, [], stage, () => { }, null, CancellationToken.None); }
        finally { DropStage(stage); }

        static bool Same(Release a, Release b) =>
            System.Text.Json.JsonSerializer.Serialize(a) == System.Text.Json.JsonSerializer.Serialize(b);
    }

    /// <summary>See <see cref="RefreshReleases"/>; for a catalog loaded after start-up.</summary>
    public void SyncReleases()
    {
        using var gate = transaction.Lock();
        transaction.Recover();
        RefreshReleases(Inspect());
    }

    /// <summary>
    /// Queues <c>[Chainloader] HideManagerGameObject = true</c> in BepInEx.cfg (see <see cref="LoaderSettings"/>),
    /// changing only that line, or creating the file BepInEx then completes on its first start.
    /// </summary>
    private void ProtectLoader(List<Mutation> changes, string stage)
    {
        string path = transaction.FileAt(Game.LoaderConfig);
        var before = File.Exists(path) ? File.ReadAllBytes(path) : null;
        if (LoaderSettings.Protected(before) is not { } updated) return;
        string staged = Storage.SafePath(stage, "BepInEx.cfg");
        File.WriteAllBytes(staged, updated);
        changes.Add(new(Game.LoaderConfig, staged, before is null ? null : Storage.Digest(path), Storage.Digest(staged)));
    }

    private static IEnumerable<string> Needed(Receipt receipt) =>
        receipt.Packages.Values.Where(p => p.Component.Id == Catalog.LoaderId)
            .SelectMany(p => p.Previous is { } previous ? [p.Release.Sha256, previous.Sha256] : new[] { p.Release.Sha256 });

    private static string[] KeptVersions(Installed package) =>
        package.Previous is { } previous ? [package.Release.Version, previous.Version] : [package.Release.Version];

    private IEnumerable<Release> Known(string id, Installed package) =>
        (catalog.Components.FirstOrDefault(c => c.Id == id)?.Releases ?? [])
            .Append(package.Release).Concat(package.Previous is { } previous ? [previous] : []);

    /// <summary>Deletes the ENT-verified archives of a mod in the game's ENT folder, except the versions kept.</summary>
    private void RemoveArchives(string id, string[] keep, IEnumerable<Release> known, List<Mutation> changes)
    {
        string folder = transaction.FileAt(Game.DownloadRoot);
        if (!Directory.Exists(folder)) return;
        foreach (string file in Directory.EnumerateFiles(folder, id + "-*.zip"))
        {
            string name = Path.GetFileName(file);
            string version = name[(id.Length + 1)..^4];
            if (keep.Contains(version, StringComparer.OrdinalIgnoreCase)) continue;
            // Only files whose content matches a release of this mod are ENT's: anything else is left alone.
            var release = known.FirstOrDefault(r => r.Version.Equals(version, StringComparison.OrdinalIgnoreCase));
            string path = $"{Game.DownloadRoot}/{name}";
            if (release is null || changes.Any(c => c.Path.Equals(path, StringComparison.OrdinalIgnoreCase))) continue;
            string hash = Storage.Digest(file);
            if (hash == release.Sha256.ToLowerInvariant()) changes.Add(new(path, null, hash, null));
        }
    }

    /// <summary>Removes the empty folders left in ENT's own directories after files move or disappear.</summary>
    private void Tidy()
    {
        if (Game.Running()) return;
        try
        {
            RemoveEmptyTree(transaction.FileAt(Game.PluginRoot));
            RemoveEmptyTree(transaction.FileAt(Game.DisabledRoot));
            Downloads.RemoveIfEmpty(transaction.FileAt(Game.DownloadRoot));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        static void RemoveEmptyTree(string directory)
        {
            if (!Directory.Exists(directory) || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) return;
            foreach (string child in Directory.EnumerateDirectories(directory))
                RemoveEmptyTree(child);
            Downloads.RemoveIfEmpty(directory);
        }
    }

    public void Toggle(string id, IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        using var gate = transaction.Lock();
        transaction.Recover();
        var receipt = Inspect();
        var old = receipt.Packages[id];
        if (old.Component.Kind != "mod") throw new InvalidOperationException(id);
        if (old.Enabled) RequireUnused(receipt, id);
        else
        {
            if (!old.Release.Supports(game, experimental) && !(Unvalidated && game.Build is not null &&
                    (catalog.Components.FirstOrDefault(c => c.Id == id) ?? old.Component).Eligible(game, experimental, true)
                        .Any(r => r.Version == old.Release.Version)))
                throw new InvalidOperationException($"Build Steam {game.Build ?? "?"} · {old.Component.Name}");
            if (game.Loader() is null) throw new IOException("BepInEx");
            var external = External(receipt).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (old.Release.Assemblies.Concat(old.Release.Conflicts).Any(external.Contains))
                throw new InvalidOperationException("Conflit avec un mod externe / External mod conflict");
            foreach (var dependency in old.Release.Dependencies)
            {
                string? version = dependency.Id == Catalog.LoaderId ? game.Loader() :
                    receipt.Packages.TryGetValue(dependency.Id, out var package) && package.Enabled ? package.Release.Version : null;
                if (version is null || !dependency.Accepts(version))
                    throw new InvalidOperationException("Dépendance inactive / Dependency inactive: " + dependency.Id);
            }
        }

        string source = old.Enabled ? Game.PluginRoot : Game.DisabledRoot;
        string destination = old.Enabled ? Game.DisabledRoot : Game.PluginRoot;
        var changes = new List<Mutation>();
        var files = new List<OwnedFile>();
        string stage = CreateStage();
        try
        {
            foreach (var file in old.Files)
            {
                string original = transaction.FileAt(file.Path);
                if (Transaction.HashOrMissing(original) != file.Sha256) throw Transaction.Changed(file.Path);
                string relative = destination + file.Path[source.Length..];
                string target = transaction.FileAt(relative);
                if (File.Exists(target) || Directory.Exists(target)) throw Transaction.Changed(relative);
                string snapshot = Storage.SafePath(stage, $"move-{files.Count}");
                Storage.CopyFile(original, snapshot);
                changes.Add(new(relative, snapshot, null, file.Sha256));
                changes.Add(new(file.Path, null, file.Sha256, null));
                files.Add(new(relative, file.Sha256));
            }
            receipt.Packages[id] = old with { Enabled = !old.Enabled, Files = files.ToArray() };
            if (!old.Enabled) ProtectLoader(changes, stage);
            Save(receipt, changes, stage, () => { }, progress, token);
            Tidy();
        }
        finally { DropStage(stage); }
    }

    public string[] Uninstall(string? id, bool removeConfigs, IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        using var gate = transaction.Lock();
        transaction.Recover();
        var receipt = Inspect();
        var preserved = new List<string>();
        var external = External(receipt);
        if (id is not null)
        {
            RequireUnused(receipt, id);
            if (id == Catalog.LoaderId && (external.Length > 0 || receipt.Packages.Count > 1))
                throw new InvalidOperationException("BepInEx est utilisé / BepInEx is in use");
        }

        var changes = new List<Mutation>();
        foreach (var (key, installed) in receipt.Packages.ToArray())
        {
            if (id is not null && key != id) continue;
            if (external.Length > 0 && installed.Component.Kind != "mod") continue;

            foreach (var file in installed.Files)
            {
                var current = Transaction.HashOrMissing(transaction.FileAt(file.Path));
                if (current is null) continue;
                if (current == file.Sha256) changes.Add(new(file.Path, null, current, null));
                else preserved.Add(file.Path);
            }
            if (removeConfigs)
            {
                foreach (var name in installed.Configs)
                {
                    Storage.CheckSegment(name);
                    string path = "BepInEx/config/" + name;
                    Transaction.Authorize(path);
                    var current = Transaction.HashOrMissing(transaction.FileAt(path));
                    if (current is not null && !changes.Any(c => c.Path.Equals(path, StringComparison.OrdinalIgnoreCase)))
                        changes.Add(new(path, null, current, null));
                }
            }
            if (key != Catalog.LoaderId) RemoveArchives(key, [], Known(key, installed), changes);
            receipt.Packages.Remove(key);
        }

        if (receipt.Packages.Count > 0 && id is null)
            preserved.AddRange(receipt.Packages.Values.Select(p => p.Component.Name));
        string stage = CreateStage();
        try
        {
            Save(receipt, changes, stage, () => { }, progress, token);
            Tidy();
            downloads.Prune(Needed(receipt));
        }
        finally { DropStage(stage); }
        return preserved.ToArray();
    }

    private bool FilesHealthy(Installed? package) => package is not null &&
        package.Files.All(f => Transaction.HashOrMissing(transaction.FileAt(f.Path)) == f.Sha256);

    private void RemoveOwned(OwnedFile file, List<Mutation> changes)
    {
        string path = transaction.FileAt(file.Path);
        var current = Transaction.HashOrMissing(path);
        if (current is null) return;
        if (current != file.Sha256 && !ReplaceModified) throw Transaction.Modified(file.Path);
        changes.Add(new(file.Path, null, current, null));
    }

    private static void RequireUnused(Receipt receipt, string id)
    {
        var dependent = receipt.Packages.Values.FirstOrDefault(p => p.Component.Id != id &&
            p.Release.Dependencies.Any(d => d.Id == id));
        if (dependent is not null)
            throw new InvalidOperationException("Dépendance utilisée par / Dependency used by: " + dependent.Component.Name);
    }

    private void DropStage(string stage)
    {
        Transaction.TryPurge(stage);
        Downloads.RemoveIfEmpty(downloads.Staging);
    }

    private string CreateStage()
    {
        return Directory.CreateDirectory(Storage.SafePath(downloads.Staging, Guid.NewGuid().ToString("N"))).FullName;
    }

    private void Save(Receipt receipt, List<Mutation> changes, string stage, Action verify,
        IProgress<ProgressInfo>? progress, CancellationToken token)
    {
        string? staged = null;
        if (receipt.Packages.Count != 0)
        {
            staged = Storage.SafePath(stage, "new-receipt.json");
            Storage.Write(staged, receipt);
        }
        changes.Add(new(Transaction.ReceiptPath, staged,
            Transaction.HashOrMissing(transaction.FileAt(Transaction.ReceiptPath)),
            staged is null ? null : Storage.Digest(staged)));
        transaction.Commit(changes, verify, progress, token);
    }
}

