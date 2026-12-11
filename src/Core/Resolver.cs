namespace Ent.Core;

public record OwnedFile(string Path, string Sha256);

public record Installed(Component Component, Release Release, Release? Previous, bool Enabled,
    OwnedFile[] Files, string[] Configs);

public record Receipt(Dictionary<string, Installed> Packages)
{
    public static Receipt Empty() => new(new Dictionary<string, Installed>(StringComparer.Ordinal));
}

public record ExternalPlugin(string Name, string Path);

internal sealed class Plan(Catalog catalog, Game game, Receipt receipt, string? externalLoader,
    ExternalPlugin[] external, bool experimental, bool unvalidated = false)
{
    public Dictionary<string, Release> Resolve(IEnumerable<string> requested, bool upgrade, string? rollback = null)
    {
        var wanted = requested.ToHashSet(StringComparer.Ordinal);
        if (wanted.Any(id => !catalog.Components.Any(c => c.Id == id)))
            throw new InvalidOperationException("Composant inconnu / Unknown component");

        var needs = receipt.Packages.Keys.Concat(wanted).Distinct().ToList();
        if (needs.Count != 0 && !needs.Contains(Catalog.LoaderId)) needs.Insert(0, Catalog.LoaderId);
        if (externalLoader is not null) needs.Remove(Catalog.LoaderId);

        var selected = new Dictionary<string, Release>(StringComparer.Ordinal);
        string explanation = "Catalogue / Catalog";
        int attempts = 0;
        if (Solve(needs)) return selected;
        throw new InvalidOperationException("Versions incompatibles ou indisponibles / Incompatible or unavailable versions: " + explanation);

        bool Solve(List<string> pending)
        {
            if (++attempts > 25000) throw new InvalidOperationException("Dépendances trop complexes / Dependency search limit");
            if (pending.Count == 0)
                return Acyclic() && SelectedDependenciesEnabled();
            string id = pending[0];
            var remaining = pending.Skip(1).ToList();
            var installed = receipt.Packages.GetValueOrDefault(id);
            var component = catalog.Components.FirstOrDefault(c => c.Id == id) ?? installed?.Component;

            IEnumerable<Release> choices = [];
            if (id == rollback)
            {
                if (installed?.Previous is Release previous && (previous.Supports(game, experimental) ||
                    unvalidated && component is not null && component.Eligible(game, experimental, true).Any(r => r.Version == previous.Version)))
                    choices = [previous];
            }
            else
            {
                var available = (component?.Eligible(game, experimental, unvalidated) ?? [])
                    .OrderByDescending(r => Versions.Parse(r.Version));
                choices = installed is null ? available :
                    upgrade && (wanted.Contains(id) || component?.Kind is "loader" or "library") ?
                        available.Where(r => Versions.Parse(r.Version) > Versions.Parse(installed.Release.Version))
                            .Append(installed.Release) : [installed.Release];

                if (id == Catalog.LoaderId && installed is not null && external.Length > 0)
                    choices = [installed.Release];
            }

            var plugins = external.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var release in choices)
            {
                if ((!ReferenceEquals(release, installed?.Release) && release.Assemblies.Any(plugins.Contains)) ||
                    release.Conflicts.Any(plugins.Contains) ||
                    selected.Any(pair => release.Conflicts.Contains(pair.Key, StringComparer.OrdinalIgnoreCase) ||
                        pair.Value.Conflicts.Contains(id, StringComparer.OrdinalIgnoreCase) ||
                        release.Assemblies.Intersect(pair.Value.Assemblies, StringComparer.OrdinalIgnoreCase).Any()))
                    continue;

                selected[id] = release;
                if (selected.Values.SelectMany(r => r.Dependencies).All(requirement =>
                    requirement.Id == Catalog.LoaderId && externalLoader is not null ? requirement.Accepts(externalLoader) :
                    !selected.TryGetValue(requirement.Id, out var value) || requirement.Accepts(value.Version)))
                {
                    var next = remaining.Concat(release.Dependencies.Select(d => d.Id))
                        .Where(dep => !selected.ContainsKey(dep) && (dep != Catalog.LoaderId || externalLoader is null))
                        .Distinct().ToList();
                    if (Solve(next)) return true;
                }
                selected.Remove(id);
            }
            explanation = $"{id} · Steam {game.Build ?? "?"}";
            return false;
        }

        bool Acyclic()
        {
            var completed = new HashSet<string>(StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            return selected.Keys.All(Visit);

            bool Visit(string id)
            {
                if (!selected.TryGetValue(id, out var release) || completed.Contains(id)) return true;
                if (!visiting.Add(id)) { explanation = $"Cycle · {id}"; return false; }
                if (!release.Dependencies.All(dependency => Visit(dependency.Id))) return false;
                visiting.Remove(id);
                completed.Add(id);
                return true;
            }
        }

        bool SelectedDependenciesEnabled()
        {
            foreach (var (id, release) in selected)
            {
                if (receipt.Packages.TryGetValue(id, out var package) && !package.Enabled) continue;
                var disabled = release.Dependencies.FirstOrDefault(d =>
                    receipt.Packages.TryGetValue(d.Id, out var dependency) && !dependency.Enabled);
                if (disabled is null) continue;
                explanation = $"Dépendance inactive / Dependency inactive: {id} → {disabled.Id}";
                return false;
            }
            return true;
        }
    }
}

