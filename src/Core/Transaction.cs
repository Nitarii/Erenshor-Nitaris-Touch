namespace Ent.Core;

internal record Mutation(string Path, string? Staged, string? Before, string? After);
internal record JournalEntry(string Path, string? Before, string? After);
internal record Journal(JournalEntry[] Entries);

internal sealed class Transaction(Game game)
{
    internal const string ReceiptPath = ".ent/receipt.json";

    private string Pending => Storage.SafePath(game.Root, ".ent/pending");
    internal string FileAt(string relative) => Storage.SafePath(game.Root, relative);

    internal static void Authorize(string path)
    {
        if (path == ReceiptPath || path == Game.LoaderConfig || Package.AllowedLoaderPath(path)) return;
        if (path.StartsWith(Game.DownloadRoot + "/", StringComparison.Ordinal) &&
            path.Count(c => c == '/') == 1 && path.EndsWith(".zip", StringComparison.Ordinal))
            return;
        if (path.StartsWith(Game.PluginRoot + "/", StringComparison.Ordinal) ||
            path.StartsWith(Game.DisabledRoot + "/", StringComparison.Ordinal))
        {
            var rest = path.Split('/').Skip(path.StartsWith(".ent/", StringComparison.Ordinal) ? 2 : 3).ToArray();
            if (rest.Length >= 2)
            {
                Storage.CheckId(rest[0]);
                return;
            }
        }
        const string config = "BepInEx/config/";
        if (path.StartsWith(config, StringComparison.OrdinalIgnoreCase) &&
            Storage.IsEntConfig(path[config.Length..]) &&
            path.Count(c => c == '/') == 2)
            return;
        throw new InvalidDataException($"Destination interdite / Unsafe destination: {path}");
    }

    internal IDisposable Lock()
    {
        Game.RequireStopped();
        var path = FileAt(".ent/operation.lock");
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        // The lock file only exists while an operation runs.
        var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1,
            FileOptions.DeleteOnClose);
        return new Gate(stream, folder);
    }

    private sealed class Gate(FileStream stream, string folder) : IDisposable
    {
        public void Dispose()
        {
            stream.Dispose();
            Downloads.RemoveIfEmpty(folder);
        }
    }

    private FileStream LockGame()
    {
        Game.RequireStopped();
        var handle = new FileStream(FileAt("Erenshor.exe"), FileMode.Open, FileAccess.Read, FileShare.None);
        try { Game.RequireStopped(); }
        catch { handle.Dispose(); throw; }
        return handle;
    }

    internal void Recover()
    {
        if (!Directory.Exists(Pending)) return;
        var journal = Storage.Read<Journal>(Storage.SafePath(Pending, "journal.json"));
        if (journal is not null)
        {
            using var executable = LockGame();
            Restore(journal);
        }
        Purge(Pending);
    }

    internal void Commit(IEnumerable<Mutation> changes, Action verify, IProgress<ProgressInfo>? progress,
        CancellationToken token)
    {
        var mutations = changes.ToArray();
        if (mutations.Length == 0) return;
        using var executable = LockGame();
        Directory.CreateDirectory(Pending);
        var journal = new Journal(mutations.Select(m => new JournalEntry(m.Path, m.Before, m.After)).ToArray());
        var journalFile = Storage.SafePath(Pending, "journal.json");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            for (int i = 0; i < mutations.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                var change = mutations[i];
                Authorize(change.Path);
                if (!paths.Add(change.Path)) throw new InvalidDataException(change.Path);
                var target = FileAt(change.Path);
                if (HashOrMissing(target) != change.Before) throw Changed(change.Path);
                if (change.Before is not null)
                {
                    var backup = Backup(i);
                    Storage.CopyFile(target, backup);
                    if (Storage.Digest(backup) != change.Before) throw Changed(change.Path);
                }
            }

            Storage.Write(journalFile, journal);
            for (int i = 0; i < mutations.Length; i++)
            {
                token.ThrowIfCancellationRequested();
                Game.RequireStopped();
                var change = mutations[i];
                var target = FileAt(change.Path);
                if (HashOrMissing(target) != change.Before) throw Changed(change.Path);
                if (change.Staged is null) File.Delete(target);
                else Storage.CopyFile(change.Staged, target);
                if (HashOrMissing(target) != change.After) throw Changed(change.Path);
                progress?.Report(new(change.Path, i + 1, mutations.Length));
            }
            verify();
            File.Delete(journalFile);
        }
        catch
        {
            if (File.Exists(journalFile))
            {
                Restore(journal);
                File.Delete(journalFile);
            }
            throw;
        }
        finally
        {
            if (!File.Exists(journalFile)) TryPurge(Pending);
        }
    }

    private void Restore(Journal journal)
    {
        Game.RequireStopped();
        for (int i = journal.Entries.Length - 1; i >= 0; i--)
        {
            var entry = journal.Entries[i];
            Authorize(entry.Path);
            var target = FileAt(entry.Path);
            var actual = HashOrMissing(target);
            if (actual == entry.Before) continue;
            if (actual != entry.After) throw Changed(entry.Path);
            if (entry.Before is null) File.Delete(target);
            else
            {
                var backup = Backup(i);
                if (Storage.Digest(backup) != entry.Before) throw Changed(backup);
                Storage.CopyFile(backup, target);
            }
        }
    }

    private string Backup(int index) => Storage.SafePath(Pending, $"backup-{index}");
    internal static string? HashOrMissing(string path) => File.Exists(path) ? Storage.Digest(path) : null;

    internal static IOException Changed(string path) =>
        new($"Fichier modifié ou occupé / File changed or busy: {path}");

    /// <summary>A file ENT installed was replaced outside ENT (not locked): the caller may choose to overwrite it.</summary>
    internal static IOException Modified(string path) => new ModifiedFileException(path);

    internal static void Purge(string absoluteDirectory)
    {
        Storage.NoLink(absoluteDirectory);
        if (!Directory.Exists(absoluteDirectory)) return;
        foreach (var child in Directory.EnumerateFileSystemEntries(absoluteDirectory))
        {
            Storage.NoLink(child);
            if (Directory.Exists(child)) Purge(child);
            else File.Delete(child);
        }
        Directory.Delete(absoluteDirectory);
    }

    internal static void TryPurge(string absoluteDirectory)
    {
        try { Purge(absoluteDirectory); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}


/// <summary>
/// An installed mod file whose content no longer matches what ENT installed (copied over by hand or by a tool).
/// Installing again with <see cref="Installation.ReplaceModified"/> puts the catalog's file back; the transaction keeps
/// the modified one until the change succeeds.
/// </summary>
public sealed class ModifiedFileException(string path)
    : IOException($"Fichier modifié hors d'ENT / File modified outside ENT: {path}")
{
    public string FilePath { get; } = path;
}
