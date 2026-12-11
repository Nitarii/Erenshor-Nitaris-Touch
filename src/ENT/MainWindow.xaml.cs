using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using Ent.Core;
using Component = Ent.Core.Component;
using Microsoft.Win32;

namespace Ent.Desktop;

public record ModRow(Component Component, Release? Available, Installed? Installed,
    string Description, string Icon, string VersionLine, string Status, bool CanSelect)
{
    public string Name => Component.Name;
    public string DisplayName { get; init; } = "";
    public string InstallLabel { get; init; } = "";
    public string ToggleLabel { get; init; } = "";
    public string ToggleHint { get; init; } = "";
    public bool CanManage => Installed is not null || CanSelect;
    // Logos found in site/assets/logos are built into ENT.exe. A mod added later uses the same file from the
    // website (assets/logos/<id>.png), drawn over its symbol, which stays visible if the image cannot load.
    private bool EmbeddedLogo => Logos.Embedded.Contains(Component.Id);
    public string Logo => EmbeddedLogo ? $"pack://application:,,,/logos/{Component.Id}.png" : $"{Logos.Site}{Component.Id}.png";
    public Visibility GlyphVisibility => EmbeddedLogo ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ToggleVisibility => Installed is null ? Visibility.Collapsed : Visibility.Visible;
    /// <summary>Newer compatible release of an installed mod, or null.</summary>
    public Release? Update { get; init; }
    public string UpdateLabel { get; init; } = "";
    public string UpdateBadge { get; init; } = "";
    public Visibility UpdateVisibility => Update is null ? Visibility.Collapsed : Visibility.Visible;
}

internal static class Logos
{
    public const string Site = "https://nitarii.github.io/Erenshor-Nitaris-Touch/assets/logos/";

    /// <summary>Mod ids whose logo is built into this executable.</summary>
    public static readonly HashSet<string> Embedded = Read();

    private static HashSet<string> Read()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var assembly = typeof(Logos).Assembly;
            using var stream = assembly.GetManifestResourceStream(assembly.GetName().Name + ".g.resources");
            if (stream is null) return ids;
            using var reader = new System.Resources.ResourceReader(stream);
            foreach (System.Collections.DictionaryEntry entry in reader)
                if (entry.Key is string key && key.StartsWith("logos/", StringComparison.Ordinal) && key.EndsWith(".png", StringComparison.Ordinal))
                    ids.Add(key["logos/".Length..^".png".Length]);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or BadImageFormatException) { }
        return ids;
    }
}

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private static string SettingsFile => Path.Combine(App.Data, "settings.json");
    private readonly Downloads downloads = new(App.Data);
    private Catalog catalog = Catalog.Embedded();
    private Settings settings;
    private Game? game;
    private Receipt receipt = Receipt.Empty();
    private ExternalPlugin[] external = [];
    private CancellationTokenSource? operation;
    private CancellationTokenSource lifetime = new();
    private string catalogSource = "ENT";
    private string? loader, loaderNewest;
    private bool initializing;
    private bool updateDismissed;
    private List<(string Id, string Name)> updates = [];
    private string? updatedNotice;

    public event PropertyChangedEventHandler? PropertyChanged;
    public ObservableCollection<ModRow> Rows { get; } = [];

    private bool Fr => settings.Language == "fr" ||
        settings.Language == "auto" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr";
    public IReadOnlyDictionary<string, string> Text => Fr ? Labels.Fr : Labels.En;
    public string GamePath => game?.Root ?? L("Aucun dossier Erenshor sélectionné", "No Erenshor folder selected");
    public string EnvironmentLine => game is null ? L("Choisissez le dossier du jeu", "Choose the game folder") :
        $"{(loader is null ? L("BepInEx à préparer", "BepInEx needs setup") :
            $"BepInEx {loader} ({(receipt.Packages.ContainsKey(Catalog.LoaderId) ? "ENT" : L("externe", "external"))}){LoaderAdvice}")}  ·  Steam {game.Build ?? "?"}";

    /// <summary>A newer BepInEx in the catalog for this build: "Update all" installs it when ENT manages BepInEx.</summary>
    private string LoaderAdvice => loaderNewest is null || loader is null || Versions.Parse(loaderNewest) <= Versions.Parse(loader) ? "" :
        receipt.Packages.ContainsKey(Catalog.LoaderId) ? $" → {loaderNewest}" : L($" · {loaderNewest} conseillé", $" · {loaderNewest} recommended");
    public string RefreshHint => L("Relit le dossier du jeu et le catalogue en ligne : nouveaux mods, mises à jour, build Steam.",
        "Reloads the game folder and the online catalog: new mods, updates, Steam build.");
    public string CatalogLine => $"{L("Catalogue", "Catalog")} · {catalogSource}  |  ENT {App.Version.ToString(3)}";
    public string ExternalLine => external.Length == 0 ? "" : L("Mods externes", "External mods") +
        " · " + string.Join(", ", external.Select(p => p.Name).Distinct().Take(8)) +
        (external.Length > 8 ? $" +{external.Length - 8}" : "");

    public MainWindow()
    {
        try { settings = Storage.Read<Settings>(SettingsFile) ?? new(); }
        catch (Exception ex) { Downloads.Log(App.Data, ex); settings = new(); }
        if (settings.Version != App.Version.ToString(3))
        {
            settings = settings with { Version = App.Version.ToString(3) };
            try { SaveSettings(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Downloads.Log(App.Data, ex); }
        }
        InitializeComponent();
        ContentRendered += CenterOnMonitor;
        // In a narrow window the game folder needs the header space more than the title does.
        SizeChanged += (_, _) => Brand.Visibility = ActualWidth < 1000 ? Visibility.Collapsed : Visibility.Visible;
        DataContext = this;
        Loaded += async (_, _) => await LoadAsync();
        Closing += (_, e) =>
        {
            if (operation is not null)
            {
                operation.Cancel();
                e.Cancel = true;
            }
        };
        Closed += (_, _) => lifetime.Cancel();
    }

    private string L(string fr, string en) => Fr ? fr : en;
    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    private Installation Engine(Game selected) => new(selected, catalog, downloads, experimental: true) { Unvalidated = true };

    private async Task LoadAsync()
    {
        initializing = true;
        SyncButtons();
        Status.Text = L("Recherche de l’installation Steam…", "Looking for the Steam installation…");
        try
        {
            game = await Task.Run(() =>
            {
                if (settings.GamePath is string saved)
                {
                    try { return Game.Open(saved); }
                    catch (Exception ex) { Downloads.Log(App.Data, ex); }
                }
                return Game.Detect();
            }, lifetime.Token);
            if (game is not null && game.Root != settings.GamePath)
            {
                settings = settings with { GamePath = game.Root };
                SaveSettings();
            }
            var selected = game;
            await Task.Run(() => Maintain(selected), lifetime.Token);
            await Refresh();
            Status.Text = updatedNotice ?? "";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { return; }
        catch (Exception ex) { ShowError(ex); }
        finally { initializing = false; SyncButtons(); }

        try
        {
            var result = await Task.Run(() => downloads.CatalogAsync(lifetime.Token), lifetime.Token);
            if (lifetime.IsCancellationRequested) return;
            // Do not change the catalog beneath an active operation.
            while (operation is not null)
                await Task.Delay(150, lifetime.Token);
            catalog = result.Catalog;
            catalogSource = result.Source;
            // Builds validated since the mods were installed reach the receipt, read by the in-game Mods menu.
            if (game is { } current)
                try { await Task.Run(() => Engine(current).SyncReleases(), lifetime.Token); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException) { }
            await Refresh();
            if (string.IsNullOrEmpty(Status.Text) || Status.Text == updatedNotice)
                Status.Text = string.Join("  ", new[] { updatedNotice, UpdatesNotice() }.Where(s => !string.IsNullOrEmpty(s)));
            if (PendingUpdate is not null && settings.AutoUpdate) await StartManagerUpdate();
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>Startup housekeeping: leftovers of updates, interrupted operations and unused downloads.</summary>
    private void Maintain(Game? selected)
    {
        // The previous executable may still be closing: keep trying in the background for a while.
        _ = Task.Run(() => Updater.Cleanup(TimeSpan.FromSeconds(45)));
        try
        {
            downloads.ResetStaging();
            if (selected is not null) Engine(selected).Maintain();
            else downloads.Prune([]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // A running game postpones the clean-up to the next start or operation.
            Downloads.Log(App.Data, ex);
        }
    }

    private ManagerRelease? PendingUpdate =>
        catalog.Manager is { } release && Versions.Parse(release.Version) > App.Version ? release : null;

    private void ShowUpdateOffer()
    {
        var update = PendingUpdate;
        UpdateBanner.Visibility = update is not null && !updateDismissed ? Visibility.Visible : Visibility.Collapsed;
        ManagerUpdate.Visibility = update is not null && updateDismissed ? Visibility.Visible : Visibility.Collapsed;
        if (update is null) return;
        ManagerUpdate.Content = L($"Mettre à jour ENT {update.Version}", $"Update ENT {update.Version}");
        UpdateTitle.Text = L($"ENT {update.Version} est disponible · version actuelle {App.Version.ToString(3)}",
            $"ENT {update.Version} is available · current version {App.Version.ToString(3)}");
        UpdateNotes.Text = update.Notes.In(Fr) + Environment.NewLine + L(
            "ENT se ferme, remplace son exécutable et redémarre tout seul. Vos mods ne sont pas modifiés.",
            "ENT closes, replaces its executable and restarts by itself. Your mods are not changed.");
        UpdateNow.Content = L("Mettre à jour maintenant", "Update now");
        UpdateLater.Content = L("Plus tard", "Later");
    }

    private void DismissUpdate(object sender, RoutedEventArgs e)
    {
        updateDismissed = true;
        ShowUpdateOffer();
    }

    private async Task CheckForUpdate()
    {
        Status.Text = L("Recherche d’une mise à jour…", "Checking for updates…");
        var result = await Task.Run(() => downloads.CatalogAsync(lifetime.Token), lifetime.Token);
        catalog = result.Catalog;
        catalogSource = result.Source;
        updateDismissed = false;
        await Refresh();
        Status.Text = PendingUpdate is { } update ? L($"ENT {update.Version} est disponible.", $"ENT {update.Version} is available.") :
            result.Source == "GitHub" ? L("ENT est à jour.", "ENT is up to date.") :
            L("GitHub est injoignable pour le moment.", "GitHub cannot be reached right now.");
    }

    /// <summary>Re-reads the game folder (Steam build, BepInEx, mods changed by hand) and the online catalog.</summary>
    private async void RefreshAll(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing) return;
        initializing = true;
        SyncButtons();
        Status.Text = L("Actualisation…", "Refreshing…");
        try
        {
            var path = game?.Root ?? settings.GamePath;
            game = await Task.Run(() =>
            {
                if (path is not null)
                {
                    try { return Game.Open(path); }
                    catch (Exception ex) { Downloads.Log(App.Data, ex); }
                }
                return Game.Detect();
            }, lifetime.Token);
            if (game is not null && game.Root != settings.GamePath)
            {
                settings = settings with { GamePath = game.Root };
                SaveSettings();
            }
            var result = await Task.Run(() => downloads.CatalogAsync(lifetime.Token), lifetime.Token);
            catalog = result.Catalog;
            catalogSource = result.Source;
            updateDismissed = false;
            await Refresh();
            var notices = new List<string?> { UpdatesNotice() };
            if (PendingUpdate is { } update) notices.Add(L($"ENT {update.Version} est disponible.", $"ENT {update.Version} is available."));
            if (result.Source != "GitHub") notices.Add(L("GitHub est injoignable : catalogue local utilisé.", "GitHub cannot be reached: using the local catalog."));
            var text = string.Join("  ", notices.Where(s => !string.IsNullOrEmpty(s)));
            Status.Text = text.Length > 0 ? text : L("Tout est à jour.", "Everything is up to date.");
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex); }
        finally { initializing = false; SyncButtons(); }
    }

    private async Task Refresh()
    {
        var selectedGame = game;
        var currentCatalog = catalog;
        var result = await Task.Run(() =>
        {
            var inventory = Receipt.Empty();
            ExternalPlugin[] detected = [];
            string? foundLoader = null;
            if (selectedGame is not null)
            {
                var engine = Engine(selectedGame);
                inventory = engine.Inspect();
                detected = engine.External(inventory);
                foundLoader = selectedGame.Loader();
            }

            var components = currentCatalog.Components.Concat(inventory.Packages.Values.Select(p => p.Component))
                .DistinctBy(c => c.Id)
                .Where(c => c.Kind == "mod" && c.Id != MenuId && (c.Releases.Length > 0 || inventory.Packages.ContainsKey(c.Id)));
            var rows = new List<ModRow>();
            var pending = new List<string>();
            foreach (var component in components)
            {
                var versions = component.Releases.OrderByDescending(r => Versions.Parse(r.Version)).ToArray();
                var eligible = selectedGame is null ? [] : component.Eligible(selectedGame, experimental: true, unvalidated: true);
                var available = versions.FirstOrDefault(eligible.Contains);
                var installed = inventory.Packages.GetValueOrDefault(component.Id);
                // A mod that left the catalog stays listed while installed; it can only be disabled or removed.
                bool retired = installed is not null && !currentCatalog.Components.Any(c => c.Id == component.Id);
                if (retired) available = null;
                var issue = selectedGame is not null && available is not null ?
                    Engine(selectedGame).Incompatibility(component, available, inventory, detected) : null;
                var replacement = retired ? currentCatalog.Components.FirstOrDefault(c => c.Kind == "mod" &&
                    c.Releases.Any(r => r.Conflicts.Contains(component.Id, StringComparer.OrdinalIgnoreCase))) : null;

                // A newer version exists but is validated only for other Steam builds (after a game update): it is
                // shown, and offered once the catalog lists this build.
                var newest = versions.FirstOrDefault();
                var waiting = installed is not null && !retired && newest is not null &&
                    Versions.Parse(newest.Version) > Versions.Parse(installed.Release.Version) &&
                    (available is null || Versions.Parse(newest.Version) > Versions.Parse(available.Version)) ? newest : null;
                if (waiting is not null) pending.Add($"{ShortName(component)} {waiting.Version}");

                string version = installed is not null ?
                    installed.Release.Version + (available is not null &&
                        Versions.Parse(available.Version) > Versions.Parse(installed.Release.Version) ? $" → {available.Version}" :
                        waiting is not null ? $" → {waiting.Version}" : "") :
                    (available ?? versions.FirstOrDefault())?.Version ?? "—";
                string status = replacement is not null ? L($"Remplacé par {ShortName(replacement)}", $"Replaced by {ShortName(replacement)}") :
                    retired ? L("Retiré du catalogue", "No longer in the catalog") :
                    issue is not null ? L("Incompatibilité · Détails", "Compatibility · Details") :
                    waiting is not null && (available is null || Versions.Parse(available.Version) <= Versions.Parse(installed!.Release.Version)) ?
                        L($"⚠ {waiting.Version} pas encore validé pour ce build", $"⚠ {waiting.Version} not yet validated for this build") :
                    installed is not null && selectedGame is not null && !Validated(installed, selectedGame, currentCatalog) ?
                        L("⚠ Non validé pour ce build", "⚠ Not validated for this build") :
                    installed is not null ? (installed.Enabled ? L("Activé", "Enabled") : L("Désactivé", "Disabled")) :
                    available is not null && selectedGame is not null && !available.Supports(selectedGame, experimental: true) ?
                        L("⚠ Disponible, non validé pour ce build", "⚠ Available, not validated for this build") :
                    available is not null ? L("Disponible", "Available") :
                    selectedGame is null ? L("Choisir le jeu", "Select game") :
                    L("Build Steam non pris en charge", "Unsupported Steam build");
                var icon = component.Icon switch { "cast" => "ϟ", "quest" => "❖", "guide" => "✧", _ => "◇" };
                bool selectable = available is not null && issue is null;
                var update = installed is not null && selectable &&
                    Versions.Parse(available!.Version) > Versions.Parse(installed.Release.Version) ? available : null;
                rows.Add(new(component, available, installed, component.Description.In(Fr), icon, version, status, selectable)
                    {
                        DisplayName = component.SourcePage is null ? component.Name :
                            $"{component.Name} · {L("par", "by")} {component.Author}",
                        InstallLabel = installed is null ? L("Télécharger", "Download") : L("Désinstaller", "Uninstall"),
                        ToggleLabel = installed?.Enabled == true ? L("Désactiver", "Disable") : L("Activer", "Enable"),
                        ToggleHint = installed?.Enabled == true ? L("Désactiver le mod", "Disable mod") : L("Activer le mod", "Enable mod"),
                        Update = update,
                        UpdateLabel = L("Mettre à jour", "Update"),
                        UpdateBadge = update is null ? "" : L($"Mise à jour {update.Version}", $"Update {update.Version}")
                    });
            }

            // The loader is not listed, but "Update all" also brings an ENT-managed BepInEx up to date.
            var updates = rows.Where(r => r.Update is not null).Select(r => (r.Component.Id, r.Name)).ToList();
            if (selectedGame is not null && inventory.Packages.TryGetValue(Catalog.LoaderId, out var managedLoader) &&
                currentCatalog.Components.FirstOrDefault(c => c.Id == Catalog.LoaderId)?
                    .Eligible(selectedGame, experimental: true, unvalidated: true)
                    .MaxBy(r => Versions.Parse(r.Version)) is { } newestLoader &&
                Versions.Parse(newestLoader.Version) > Versions.Parse(managedLoader.Release.Version))
                updates.Add((Catalog.LoaderId, $"BepInEx {newestLoader.Version}"));
            // The in-game Mods menu is part of ENT, not a listed mod: it comes with the mods (installs made before it
            // existed get it with "Update all") and is updated with them.
            var menuNewest = selectedGame is null ? null : currentCatalog.Components.FirstOrDefault(c => c.Id == MenuId)?
                .Eligible(selectedGame, experimental: true, unvalidated: true).MaxBy(r => Versions.Parse(r.Version));
            bool hasMods = inventory.Packages.Values.Any(p => p.Component.Kind == "mod" && p.Component.Id != MenuId);
            if (menuNewest is not null && hasMods)
            {
                if (!inventory.Packages.TryGetValue(MenuId, out var menu))
                    updates.Add((MenuId, L("Menu Mods en jeu (nouveau)", "In-game Mods menu (new)")));
                else if (Versions.Parse(menuNewest.Version) > Versions.Parse(menu.Release.Version))
                    updates.Add((MenuId, L($"Menu Mods en jeu {menuNewest.Version}", $"In-game Mods menu {menuNewest.Version}")));
            }

            // Mods installed for another Steam build, and a build no catalog entry knows yet.
            var stale = selectedGame is null ? [] : inventory.Packages.Values
                .Where(p => p.Component.Kind == "mod" && p.Component.Id != MenuId && !Validated(p, selectedGame, currentCatalog))
                .Select(p => ShortName(p.Component)).ToList();
            bool unknownBuild = selectedGame?.Build is { } build &&
                !currentCatalog.Components.Any(c => c.Releases.Any(r => r.Builds.Contains(build)));
            string? newestLoaderVersion = selectedGame is null ? null : currentCatalog.Components
                .FirstOrDefault(c => c.Id == Catalog.LoaderId)?
                .Eligible(selectedGame, experimental: true, unvalidated: true).MaxBy(r => Versions.Parse(r.Version))?.Version;
            return (inventory, detected, foundLoader, rows, updates, stale, unknownBuild, newestLoaderVersion, pending);
        });

        if (!ReferenceEquals(game, selectedGame) || !ReferenceEquals(catalog, currentCatalog)) return;
        receipt = result.inventory;
        external = result.detected;
        loader = result.foundLoader;
        loaderNewest = result.newestLoaderVersion;
        updates = result.updates;
        Rows.Clear();
        foreach (var row in result.rows) Rows.Add(row);
        UpdateAll.Content = updates.Count == 0 ? Text["updateAll"] : $"{Text["updateAll"]} ({updates.Count})";
        // Clearing (not nulling) the style returns to the app's dark button style.
        if (updates.Count == 0) UpdateAll.ClearValue(StyleProperty);
        else UpdateAll.Style = (Style)FindResource("Primary");
        UpdateAll.ToolTip = updates.Count == 0 ? L("Tous les mods installés sont à jour.", "All installed mods are up to date.") :
            string.Join(Environment.NewLine, updates.Select(u => u.Name));
        Changed(nameof(GamePath));
        Changed(nameof(EnvironmentLine));
        Changed(nameof(CatalogLine));
        Changed(nameof(ExternalLine));
        waitingUpdates = result.pending;
        ShowBuildWarning(result.stale, result.unknownBuild);
        ShowUpdateOffer();
        SyncButtons();
    }

    /// <summary>Warns when Erenshor was updated past what the installed mods (or the catalog) were validated for.</summary>
    private void ShowBuildWarning(List<string> stale, bool unknownBuild)
    {
        var lines = new List<string>();
        string build = game?.Build ?? "?";
        if (stale.Count > 0)
            lines.Add(L($"Erenshor a été mis à jour (build {build}). Pas encore validés pour cette version : {string.Join(", ", stale)}. Ils peuvent mal fonctionner jusqu’à leur mise à jour.",
                $"Erenshor was updated (build {build}). Not yet validated for this version: {string.Join(", ", stale)}. They may misbehave until they are updated."));
        if (unknownBuild)
            lines.Add(PendingUpdate is { } newer
                ? L($"ENT ne connaît pas encore ce build du jeu. Mettez ENT à jour vers {newer.Version}.", $"ENT does not know this game build yet. Update ENT to {newer.Version}.")
                : L("Le catalogue ne connaît pas encore ce build du jeu : les dernières versions des mods restent installables, sans garantie, en attendant d’être vérifiées.",
                    "The catalog does not know this game build yet: the latest mod versions can still be installed, without guarantee, until they are checked."));
        if (waitingUpdates.Count > 0)
            lines.Add(L($"Versions plus récentes en attente de validation pour ce build : {string.Join(", ", waitingUpdates)}.",
                $"Newer versions waiting to be validated for this build: {string.Join(", ", waitingUpdates)}."));
        if (lines.Count > 0 && updates.Count > 0)
            lines.Add(L("Des mises à jour sont prêtes : cliquez sur Tout mettre à jour.", "Updates are ready: click Update all."));
        BuildWarning.Visibility = lines.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        BuildWarningText.Text = string.Join(Environment.NewLine, lines);
    }

    private void CenterOnMonitor(object? sender, EventArgs e)
    {
        ContentRendered -= CenterOnMonitor;
        var handle = new WindowInteropHelper(this).Handle;
        var monitor = MonitorFromWindow(handle, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return;
        double scale = GetDpiForWindow(handle) / 96d;
        if (scale <= 0) return;
        var area = info.WorkArea;
        int margin = (int)Math.Round(16 * scale);
        int width = Math.Min((int)Math.Round(ActualWidth * scale), area.Right - area.Left - 2 * margin);
        int height = Math.Min((int)Math.Round(ActualHeight * scale), area.Bottom - area.Top - 2 * margin);
        if (width <= 0 || height <= 0) return;
        MinWidth = Math.Min(MinWidth, width / scale);
        MinHeight = Math.Min(MinHeight, height / scale);
        SetWindowPos(handle, IntPtr.Zero,
            area.Left + (area.Right - area.Left - width) / 2,
            area.Top + (area.Bottom - area.Top - height) / 2,
            width, height, 0x0014);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public MonitorRect MonitorArea, WorkArea;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    private void SyncButtons()
    {
        bool ready = game is not null && operation is null && !initializing;
        UpdateAll.IsEnabled = ready && updates.Count > 0;
        LaunchGame.IsEnabled = ready;
        ModList.IsEnabled = operation is null && !initializing;
        ManagerUpdate.IsEnabled = operation is null && !initializing;
        UpdateNow.IsEnabled = operation is null && !initializing;
        RefreshButton.IsEnabled = operation is null && !initializing;
    }

    private void SaveSettings() => Storage.Write(SettingsFile, settings);
    private void Cancel(object sender, RoutedEventArgs e) => operation?.Cancel();

    private async void ChooseGame(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing) return;
        var picker = new OpenFolderDialog { Title = L("Dossier d’Erenshor", "Erenshor folder"), InitialDirectory = game?.Root };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            game = await Task.Run(() => Game.Open(picker.FolderName));
            settings = settings with { GamePath = game.Root };
            SaveSettings();
            await Refresh();
            Status.Text = "";
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void Play(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Game.SteamUri) { UseShellExecute = true });
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private async void ManageMod(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing || game is not { } target ||
            ((Button)sender).Tag is not ModRow row) return;
        if (row.Installed is not null) await Uninstall(target, row.Component.Id);
        else if (row.CanSelect && ConfirmReplacing(row)) await InstallIds([row.Component.Id], upgrade: true);
    }

    private static string ShortName(Component component) =>
        component.Name.StartsWith("ENT – ", StringComparison.Ordinal) ? component.Name["ENT – ".Length..] : component.Name;

    /// <summary>Installed mods that left the catalog and that this mod takes the place of.</summary>
    private string[] ReplacedNames(ModRow row) => game is { } selected ?
        Engine(selected).Replaced([row.Component.Id], receipt)
            .Select(id => receipt.Packages.TryGetValue(id, out var p) ? p.Component.Name : id).ToArray() : [];

    private bool ConfirmReplacing(ModRow row)
    {
        var names = ReplacedNames(row);
        if (names.Length == 0) return true;
        string list = string.Join(", ", names);
        return Confirm(L($"{row.Name} remplace {list}, qui ne sont plus au catalogue. Ils seront désinstallés pendant l’installation, et leurs réglages seront conservés. Continuer ?",
            $"{row.Name} replaces {list}, which are no longer in the catalog. They will be uninstalled during the installation; their settings are kept. Continue?")) == MessageBoxResult.Yes;
    }

    private async void ToggleMod(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing || game is not { } target ||
            ((Button)sender).Tag is not ModRow { Installed: not null } row) return;
        await Run((progress, token) =>
        {
            Engine(target).Toggle(row.Component.Id, progress, token);
            return Task.CompletedTask;
        });
    }

    private async void Upgrade(object sender, RoutedEventArgs e)
    {
        var pending = updates.ToArray();
        if (pending.Length == 0) return;
        await InstallIds(pending.Select(u => u.Id).ToArray(), upgrade: true);
        if (updates.Count == 0)
            Status.Text = pending.Length == 1 ? L($"{pending[0].Name} est à jour.", $"{pending[0].Name} is up to date.") :
                L($"{pending.Length} mises à jour installées.", $"{pending.Length} updates installed.");
    }

    private async void UpdateMod(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing || ((Button)sender).Tag is not ModRow { Update: { } update } row) return;
        await InstallIds([row.Component.Id], upgrade: true);
        if (!updates.Any(u => u.Id == row.Component.Id) && receipt.Packages.TryGetValue(row.Component.Id, out var now) &&
            now.Release.Version == update.Version)
            Status.Text = L($"{row.Name} mis à jour en {update.Version}.", $"{row.Name} updated to {update.Version}.");
    }

    private List<string> waitingUpdates = [];

    /// <summary>
    /// Whether an installed release is validated for the game's build, by the catalog's copy of that release
    /// (builds are added to releases after a game update) or, for a release the catalog no longer lists, the receipt's.
    /// </summary>
    private static bool Validated(Installed package, Game game, Catalog source) =>
        (source.Components.FirstOrDefault(c => c.Id == package.Component.Id)?.Releases
            .FirstOrDefault(r => r.Version == package.Release.Version &&
                r.Sha256.Equals(package.Release.Sha256, StringComparison.OrdinalIgnoreCase)) ?? package.Release)
        .Supports(game, experimental: true);

    private string UpdatesNotice()
    {
        string ready = updates.Count switch
        {
            0 => "",
            1 => L($"Mise à jour disponible : {updates[0].Name}.", $"Update available: {updates[0].Name}."),
            _ => L($"{updates.Count} mises à jour de mods disponibles.", $"{updates.Count} mod updates available.")
        };
        string waiting = waitingUpdates.Count == 0 ? "" :
            L($"{waitingUpdates.Count} mise(s) à jour en attente de validation pour ce build.",
              $"{waitingUpdates.Count} update(s) waiting to be validated for this build.");
        // Mods not validated for this build are never "up to date" (see the banner).
        string stale = ready.Length == 0 && waiting.Length == 0 && BuildWarning.Visibility == Visibility.Visible ?
            L("Des mods ne sont pas validés pour ce build : voir le bandeau.", "Some mods are not validated for this build: see the banner.") : "";
        return string.Join("  ", new[] { ready, waiting, stale }.Where(s => s.Length > 0));
    }

    private Task InstallIds(string[] ids, bool upgrade, string? rollback = null) =>
        game is { } selected ? Run(async (progress, token) =>
        {
            var wanted = WithMenu(selected, ids);
            try { await Engine(selected).Install(wanted, upgrade, rollback, progress, token); }
            catch (ModifiedFileException modified)
            {
                // A mod file was replaced outside ENT (by hand or by a tool): offer to put the official file back.
                bool replace = await Dispatcher.InvokeAsync(() => Confirm(L(
                    $"Ce fichier a été modifié en dehors d’ENT :{Environment.NewLine}{modified.FilePath}{Environment.NewLine}{Environment.NewLine}Le remplacer par la version officielle et continuer ?",
                    $"This file was modified outside ENT:{Environment.NewLine}{modified.FilePath}{Environment.NewLine}{Environment.NewLine}Replace it with the official version and continue?"))
                    == MessageBoxResult.Yes);
                if (!replace) throw;
                await new Installation(selected, catalog, downloads, experimental: true) { Unvalidated = true, ReplaceModified = true }
                    .Install(wanted, upgrade, rollback, progress, token);
            }
        }) : Task.CompletedTask;

    /// <summary>The in-game Mods menu that ENT installs with the first mod (and offers to installs that lack it).</summary>
    internal const string MenuId = "mod-menu";

    private bool MenuMissing(Game selected) =>
        !receipt.Packages.ContainsKey(MenuId) &&
        catalog.Components.FirstOrDefault(c => c.Id == MenuId)?.Eligible(selected, experimental: true, unvalidated: true).Length > 0;

    /// <summary>
    /// Installing or updating mods brings the menu along: installed if missing, and (with upgrade) updated, since
    /// the resolver only upgrades the ids it is given.
    /// </summary>
    private string[] WithMenu(Game selected, string[] ids) =>
        ids.Any(id => id != MenuId && id != Catalog.LoaderId) && !ids.Contains(MenuId) &&
        (MenuMissing(selected) || receipt.Packages.ContainsKey(MenuId)) ? [.. ids, MenuId] : ids;

    private async Task Run(Func<IProgress<ProgressInfo>, CancellationToken, Task> work, bool closing = false)
    {
        if (operation is not null || initializing) return;
        using var cancellation = new CancellationTokenSource();
        operation = cancellation;
        SyncButtons();
        CancelAction.Visibility = Visibility.Visible;
        Progress.IsIndeterminate = true;
        Status.Text = L("Préparation…", "Preparing…");
        var tracker = new Progress<ProgressInfo>(value =>
        {
            if (operation != cancellation) return;
            Progress.IsIndeterminate = value.Percent is null;
            Progress.Value = value.Percent ?? 0;
            Status.Text = value.Percent is double percent ? $"{value.Item} · {percent:0} %" : value.Item;
        });
        bool completed = false;
        try
        {
            await Task.Run(() => work(tracker, cancellation.Token), cancellation.Token);
            Status.Text = L("Opération terminée.", "Operation complete.");
            completed = true;
        }
        catch (OperationCanceledException) { Status.Text = L("Opération annulée.", "Operation cancelled."); }
        catch (Exception ex) { ShowError(ex); }
        finally
        {
            operation = null;
            CancelAction.Visibility = Visibility.Collapsed;
            Progress.IsIndeterminate = false;
            Progress.Value = completed ? 100 : 0;
            SyncButtons();
        }
        if (completed && closing) { Close(); return; }
        try { await Refresh(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private void ShowError(Exception ex)
    {
        Downloads.Log(App.Data, ex);
        Status.Text = L("Échec de l’opération. Consultez le journal dans Paramètres.", "Operation failed. See the log in Settings.");
        MessageBox.Show(this, ex.Message, "ENT Mod Manager", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    internal void ReportUpdated()
    {
        updatedNotice = L($"ENT a été mis à jour en version {App.Version.ToString(3)}.",
            $"ENT was updated to version {App.Version.ToString(3)}.");
        Status.Text = updatedNotice;
    }

    private async void UpdateManager(object sender, RoutedEventArgs e) => await StartManagerUpdate();

    private async Task StartManagerUpdate()
    {
        if (PendingUpdate is not { } release || operation is not null || initializing) return;
        string? staged = null;
        await Run(async (progress, token) => staged = await Updater.Download(release, downloads, progress, token));
        if (staged is null) return;

        var app = (App)Application.Current;
        using var busy = new CancellationTokenSource();
        operation = busy;
        SyncButtons();
        Progress.IsIndeterminate = true;
        Status.Text = L("Redémarrage d’ENT…", "Restarting ENT…");
        try
        {
            await Updater.Swap(staged, app.ReleaseInstance, () => app.ReacquireInstance());
            operation = null;
            Close();
            return;
        }
        catch (Exception ex)
        {
            ShowError(ex);
            Status.Text = L("Mise à jour annulée. La version actuelle d’ENT est conservée.",
                "Update cancelled. The current ENT version was kept.");
        }
        finally
        {
            operation = null;
            Progress.IsIndeterminate = false;
            SyncButtons();
        }
    }

    private async void OpenDetails(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing || ((Button)sender).Tag is not ModRow row) return;
        var (dialog, body, buttons) = Dialog(row.Name);
        AddText(body, row.Component.Author, "Gold");
        AddText(body, row.Description);
        AddText(body, $"{L("Installé", "Installed")}  {row.Installed?.Release.Version ?? "—"}     " +
            $"{L("Disponible", "Available")}  {row.Available?.Version ?? "—"}", "Muted");
        AddText(body, row.Status, "Gold");

        if (game is { } selected && row.Available is { } available)
        {
            string? issue = Engine(selected).Incompatibility(row.Component, available, receipt, external);
            if (issue is not null) AddText(body, issue, "Error");
        }
        if (row.Installed is not null && !catalog.Components.Any(c => c.Id == row.Component.Id))
        {
            var replacement = catalog.Components.FirstOrDefault(c => c.Kind == "mod" &&
                c.Releases.Any(r => r.Conflicts.Contains(row.Component.Id, StringComparer.OrdinalIgnoreCase)));
            AddText(body, replacement is null
                ? L("Ce mod n’est plus au catalogue. Il reste utilisable et peut être désinstallé.",
                    "This mod is no longer in the catalog. It still works and can be uninstalled.")
                : L($"Ce mod n’est plus au catalogue : {replacement.Name} le remplace. Installer {ShortName(replacement)} le désinstalle automatiquement, en conservant ses réglages.",
                    $"This mod is no longer in the catalog: {replacement.Name} replaces it. Installing {ShortName(replacement)} uninstalls it automatically and keeps its settings."));
        }
        if (row.Installed is null && ReplacedNames(row) is { Length: > 0 } replacedNames)
            AddText(body, L($"Remplace {string.Join(", ", replacedNames)}, qui seront désinstallés pendant l’installation (réglages conservés).",
                $"Replaces {string.Join(", ", replacedNames)}, which will be uninstalled during the installation (settings kept)."));
        if (game is { } owner && row.Installed is { } settingsOwner && AddSettings(body, owner, settingsOwner))
        {
            dialog.Width = 640;
            dialog.Height = 660;
        }
        if (row.Component.License is { } license) AddText(body, $"{L("Licence", "License")} · {license}", "Muted");
        if (row.Component.Homepage is { } homepage)
            AddButton(body, L("Site officiel du mod", "Official mod website"), () => OpenUrl(homepage));
        if (row.Component.SourcePage is { } sourcePage)
            AddButton(body, L("Paquet d’origine · Thunderstore", "Original package · Thunderstore"), () => OpenUrl(sourcePage));
        if (row.Component.Releases.Length > 0)
        {
            AddText(body, L("Historique", "Changelog"), "Gold");
            foreach (var release in row.Component.Releases.OrderByDescending(r => Versions.Parse(r.Version)))
                AddText(body, $"{release.Version}{Environment.NewLine}{release.Notes.In(Fr)}");
        }

        string? action = null;
        void Choose(string label, string value) =>
            AddButton(buttons, label, () => { action = value; dialog.Close(); });
        if (row.CanSelect)
            Choose(row.Installed is null ? L("Installer", "Install") :
                row.Update is { } update ? L($"Mettre à jour vers {update.Version}", $"Update to {update.Version}") :
                L("Vérifier / réparer", "Verify / repair"), "install");
        if (row.Installed is { } current)
        {
            Choose(current.Enabled ? L("Désactiver", "Disable") : L("Activer", "Enable"), "toggle");
            if (current.Previous is not null) Choose(L("Restaurer", "Restore"), "rollback");
            Choose(L("Désinstaller", "Uninstall"), "remove");
        }
        dialog.ShowDialog();

        if (game is not { } target) return;
        string id = row.Component.Id;
        switch (action)
        {
            case "install": if (ConfirmReplacing(row)) await InstallIds([id], upgrade: true); break;
            case "toggle": await Run((progress, token) =>
            {
                Engine(target).Toggle(id, progress, token);
                return Task.CompletedTask;
            }); break;
            case "rollback": await InstallIds([id], upgrade: false, rollback: id); break;
            case "remove": await Uninstall(target, id); break;
        }
    }

    /// <summary>
    /// The mod's BepInEx settings, editable in the details window: a check box per on/off setting, a list for
    /// settings with fixed values, a text field otherwise. Returns true when the mod has settings to show.
    /// </summary>
    private bool AddSettings(StackPanel body, Game selected, Installed installed)
    {
        var files = new List<ModSettingsFile>();
        var problems = new List<string>();
        foreach (var path in ModSettings.Files(selected, installed))
        {
            try { files.Add(ModSettingsFile.Load(path)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { problems.Add($"{Path.GetFileName(path)} · {ex.Message}"); }
        }
        files.RemoveAll(f => f.Settings.Count == 0);

        AddText(body, L("Réglages", "Settings"), "Gold");
        foreach (var problem in problems) AddWrapped(body, problem, "Error");
        if (files.Count == 0)
        {
            AddWrapped(body, L("Aucun réglage trouvé. Si ce mod en a, BepInEx crée son fichier au premier lancement du jeu avec le mod.",
                "No settings found. If this mod has any, BepInEx creates its file the first time the game runs with it."), "Muted");
            return false;
        }
        AddWrapped(body, Game.Running() ?
            L("Erenshor est lancé : les changements s’appliqueront au prochain lancement du jeu.",
                "Erenshor is running: changes apply the next time the game starts.") :
            L("Les changements s’appliquent au prochain lancement du jeu.", "Changes apply the next time the game starts."),
            Game.Running() ? "Gold" : "Muted");

        var fields = new List<(ModSettingsFile File, ModSetting Setting, Func<string> Read, Action<string> Write)>();
        foreach (var file in files)
        {
            if (files.Count > 1) AddText(body, file.Plugin ?? Path.GetFileName(file.Path), "Muted");
            string? section = null;
            foreach (var setting in file.Settings)
            {
                if (setting.Section != section)
                {
                    section = setting.Section;
                    body.Children.Add(new TextBlock { Text = section, FontWeight = FontWeights.SemiBold, Margin = new(0, 6, 0, 6) });
                }
                var label = Words(setting.Key);
                var panel = new StackPanel { Margin = new(10, 0, 0, 10) };
                if (setting.IsBoolean)
                {
                    var box = new CheckBox
                    {
                        Content = label, IsChecked = setting.Value.Equals("true", StringComparison.OrdinalIgnoreCase),
                        Foreground = (Brush)FindResource("Ink")
                    };
                    panel.Children.Add(box);
                    fields.Add((file, setting, () => box.IsChecked == true ? "true" : "false",
                        value => box.IsChecked = value.Equals("true", StringComparison.OrdinalIgnoreCase)));
                }
                else
                {
                    panel.Children.Add(new TextBlock { Text = label, Margin = new(0, 0, 0, 3) });
                    if (setting.Choices.Length > 0)
                    {
                        var list = new ComboBox { ItemsSource = setting.Choices, MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
                        list.SelectedItem = setting.Choices.FirstOrDefault(c => c.Equals(setting.Value, StringComparison.OrdinalIgnoreCase));
                        panel.Children.Add(list);
                        fields.Add((file, setting, () => list.SelectedItem as string ?? setting.Value,
                            value => list.SelectedItem = setting.Choices.FirstOrDefault(c => c.Equals(value, StringComparison.OrdinalIgnoreCase))));
                    }
                    else
                    {
                        var text = new TextBox
                        {
                            Text = setting.Value, MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left, Padding = new(4, 3, 4, 3),
                            Background = (Brush)FindResource("Panel"), Foreground = (Brush)FindResource("Ink"),
                            BorderBrush = (Brush)FindResource("Line"), CaretBrush = (Brush)FindResource("Gold")
                        };
                        panel.Children.Add(text);
                        fields.Add((file, setting, () => text.Text, value => text.Text = value));
                    }
                }
                var help = setting.Description;
                if (setting.Min is { } min && setting.Max is { } max)
                    help += $"{Environment.NewLine}{L("Valeurs", "Range")} · {min.ToString(CultureInfo.CurrentCulture)} – {max.ToString(CultureInfo.CurrentCulture)}";
                if (setting.Default is { Length: > 0 } fallback)
                    help += $"{Environment.NewLine}{L("Par défaut", "Default")} · " + (!setting.IsBoolean ? fallback :
                        fallback.Equals("true", StringComparison.OrdinalIgnoreCase) ? L("activé", "on") : L("désactivé", "off"));
                if (help.Trim().Length > 0) AddWrapped(panel, help.Trim(), "Muted", new(setting.IsBoolean ? 22 : 0, 3, 0, 0));
                body.Children.Add(panel);
            }
        }

        var result = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 9) };
        var actions = new WrapPanel();
        AddButton(actions, L("Enregistrer les réglages", "Save settings"), () =>
        {
            var errors = new List<string>();
            int changed = 0;
            foreach (var group in fields.GroupBy(f => f.File))
            {
                var values = new Dictionary<(string, string), string>();
                foreach (var (_, setting, read, _) in group)
                {
                    string value = read();
                    if (setting.Normalize(value) is null) errors.Add($"{Words(setting.Key)} : « {value} »");
                    else values[(setting.Section, setting.Key)] = value;
                }
                if (errors.Count > 0) continue;
                try { changed += group.Key.Save(values).Count; }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    errors.Add($"{Path.GetFileName(group.Key.Path)} · {ex.Message}");
                }
            }
            result.Foreground = (Brush)FindResource(errors.Count > 0 ? "Error" : "Gold");
            result.Text = errors.Count > 0 ? L("Valeur refusée · ", "Invalid value · ") + string.Join(", ", errors) :
                changed == 0 ? L("Aucun changement.", "No changes.") :
                L($"{changed} réglage(s) enregistré(s). Ils s’appliquent au prochain lancement du jeu.",
                    $"{changed} setting(s) saved. They apply the next time the game starts.");
            if (errors.Count == 0 && changed > 0) Status.Text = result.Text;
        });
        AddButton(actions, L("Valeurs par défaut", "Defaults"), () =>
        {
            foreach (var (_, setting, _, write) in fields)
                if (setting.Default is { } fallback) write(fallback);
            result.Foreground = (Brush)FindResource("Muted");
            result.Text = L("Valeurs par défaut affichées : enregistrez pour les appliquer.", "Defaults shown: save to apply them.");
        });
        AddButton(actions, L("Ouvrir le fichier", "Open file"), () => Try(() =>
        {
            foreach (var file in files)
            {
                using var open = Process.Start(new ProcessStartInfo("notepad.exe") { ArgumentList = { file.Path } });
            }
        }));
        body.Children.Add(actions);
        body.Children.Add(result);
        return true;
    }

    /// <summary>"KeepPlayerGuildOnLoad" → "Keep player guild on load"; keys with spaces are kept as they are.</summary>
    private static string Words(string key)
    {
        if (key.Contains(' ') || key.Length == 0) return key;
        var text = System.Text.RegularExpressions.Regex.Replace(key, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");
        var words = text.Split(' ');
        return string.Join(' ', words.Select((w, i) => i == 0 || w.Length > 1 && w.All(char.IsUpper) ? w : w.ToLowerInvariant()));
    }

    private void AddWrapped(Panel panel, string text, string brush, Thickness? margin = null) =>
        panel.Children.Add(new TextBlock
        {
            Text = text, Foreground = (Brush)FindResource(brush), TextWrapping = TextWrapping.Wrap,
            Margin = margin ?? new(0, 0, 0, 9)
        });

    private async void OpenSettings(object sender, RoutedEventArgs e)
    {
        if (operation is not null || initializing) return;
        var (dialog, body, buttons) = Dialog(Text["settings"]);
        AddText(body, L("Langue", "Language"), "Gold");
        var languages = new ComboBox
        {
            ItemsSource = new[] { L("Langue de Windows (français, sinon anglais)", "Windows language (French, otherwise English)"),
                "English", "Français" },
            SelectedIndex = settings.Language == "en" ? 1 : settings.Language == "fr" ? 2 : 0, Margin = new(0, 0, 0, 12)
        };
        body.Children.Add(languages);
        string? action = null;
        AddText(body, L("Mises à jour d’ENT", "ENT updates"), "Gold");
        var automatic = new CheckBox
        {
            Content = L("Installer automatiquement les nouvelles versions au démarrage",
                "Install new versions automatically at startup"),
            IsChecked = settings.AutoUpdate, Foreground = (Brush)FindResource("Ink"), Margin = new(0, 0, 0, 8)
        };
        body.Children.Add(automatic);
        AddButton(body, L("Rechercher une mise à jour", "Check for updates"), () => { action = "check"; dialog.Close(); });
        if (game is { } selected)
        {
            AddText(body, $"{selected.Unity}  ·  Steam {selected.Build ?? "?"}", "Muted");
            if (external.Length > 0)
                AddText(body, string.Join(Environment.NewLine, external.Select(p => $"{p.Name} · {p.Path}")), "Muted");
        }
        var runtime = catalog.Components.FirstOrDefault(c => c.Id == Catalog.LoaderId);
        if (runtime?.Releases.FirstOrDefault() is { } runtimeRelease)
            AddText(body, $"BepInEx {runtimeRelease.Version}{Environment.NewLine}{runtimeRelease.Notes.In(Fr)}", "Muted");
        AddButton(body, L("Créer un raccourci bureau", "Create desktop shortcut"), () => Try(Shortcut));
        AddButton(body, L("Ouvrir les journaux", "Open logs"), () =>
        {
            Try(() =>
            {
                Directory.CreateDirectory(App.Data);
                using var open = Process.Start(new ProcessStartInfo(App.Data) { UseShellExecute = true });
            });
        });
        void Choose(string label, string value) =>
            AddButton(buttons, label, () => { action = value; dialog.Close(); });
        Choose(L("Enregistrer", "Save"), "save");
        if (game is not null) Choose(L("Préparer BepInEx", "Prepare BepInEx"), "loader");
        if (game is not null) Choose(L("Retirer la suite ENT", "Remove ENT suite"), "remove");
        Choose(L("Supprimer ENT.exe", "Remove ENT.exe"), "manager");
        dialog.ShowDialog();
        if (action is null) return;

        settings = settings with
        {
            Language = languages.SelectedIndex == 1 ? "en" : languages.SelectedIndex == 2 ? "fr" : "auto",
            AutoUpdate = automatic.IsChecked == true
        };
        SaveSettings();
        Changed(nameof(Text));
        await Refresh();
        if (action == "check")
        {
            try { await CheckForUpdate(); }
            catch (Exception ex) when (ex is not OperationCanceledException) { ShowError(ex); }
        }
        else if (action == "loader")
        {
            if (loader is not null)
                Status.Text = L("BepInEx est prêt.", "BepInEx is ready.");
            else
                await InstallIds([Catalog.LoaderId], upgrade: false);
        }
        else if (action == "remove" && game is { } target) await Uninstall(target, null);
        else if (action == "manager" && Confirm(L("Supprimer cet exécutable, ses paramètres, son cache et son raccourci ?",
            "Remove this executable, its settings, cache and shortcut?")) == MessageBoxResult.Yes)
        {
            Try(() => { Updater.RemoveManager(); Close(); });
        }
    }

    private async Task Uninstall(Game target, string? id)
    {
        string label = id is null ? L("Retirer les composants gérés par ENT ?", "Remove ENT-managed components?") :
            L("Désinstaller ce mod ?", "Uninstall this mod?");
        var choice = Confirm(label + Environment.NewLine + L(
            "Oui : supprimer aussi les configurations ENT identifiées. Non : conserver les configurations. Annuler : revenir.",
            "Yes: also remove identified ENT configs. No: keep configs. Cancel: go back."), true);
        if (choice == MessageBoxResult.Cancel) return;
        string[] preserved = [];
        await Run((progress, token) =>
        {
            var engine = Engine(target);
            preserved = engine.Uninstall(id, choice == MessageBoxResult.Yes, progress, token);
            // The in-game Mods menu goes with the last mod.
            var left = engine.Inspect().Packages;
            if (id is not null && id != MenuId && left.ContainsKey(MenuId) &&
                !left.Values.Any(p => p.Component.Kind == "mod" && p.Component.Id != MenuId))
                preserved = [.. preserved, .. engine.Uninstall(MenuId, choice == MessageBoxResult.Yes, progress, token)];
            return Task.CompletedTask;
        });
        if (preserved.Length > 0)
            Status.Text = L("Éléments conservés · ", "Preserved items · ") + string.Join(", ", preserved);
    }

    private MessageBoxResult Confirm(string text, bool cancel = false) =>
        MessageBox.Show(this, text, "ENT Mod Manager", cancel ? MessageBoxButton.YesNoCancel : MessageBoxButton.YesNo,
            MessageBoxImage.Question, cancel ? MessageBoxResult.Cancel : MessageBoxResult.No);

    private void Shortcut()
    {
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        string path = Path.Combine(desktop, "ENT Mod Manager.lnk");
        string target = Environment.ProcessPath!;
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell");
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic link = shell.CreateShortcut(path);
        try
        {
            if (File.Exists(path) && !string.Equals((string)link.TargetPath, target, StringComparison.OrdinalIgnoreCase))
                throw new IOException(path);
            link.TargetPath = target;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.Description = "Erenshor – Nitari's Touch";
            link.Save();
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
        Status.Text = L("Raccourci créé.", "Shortcut created.");
    }

    private void OpenUrl(string url) => Try(() =>
    {
        using var process = Process.Start(new ProcessStartInfo(Storage.Https(url).AbsoluteUri) { UseShellExecute = true });
    });

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception ex) { ShowError(ex); }
    }

    private (Window Dialog, StackPanel Body, WrapPanel Buttons) Dialog(string title)
    {
        var dialog = new Window
        {
            Owner = this, Title = title, Width = 540, Height = 470, MinHeight = 300, MinWidth = 390,
            ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (Brush)FindResource("Background"), Foreground = (Brush)FindResource("Ink"),
            FontFamily = FontFamily, FontSize = 14
        };
        var layout = new DockPanel { Margin = new(22) };
        var buttons = new WrapPanel { Margin = new(0, 10, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(buttons);
        var heading = new TextBlock { Text = title, FontSize = 23, FontFamily = new("Georgia"), Margin = new(0, 0, 0, 13) };
        DockPanel.SetDock(heading, Dock.Top);
        layout.Children.Add(heading);
        var body = new StackPanel();
        layout.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = layout;
        return (dialog, body, buttons);
    }

    private void AddText(Panel panel, string text, string brush = "Ink") =>
        panel.Children.Add(new TextBlock { Text = text, Foreground = (Brush)FindResource(brush), Margin = new(0, 0, 0, 9) });

    private static void AddButton(Panel panel, string label, Action click)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 7, 7), HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => click();
        panel.Children.Add(button);
    }
}

internal static class Labels
{
    internal static readonly Dictionary<string, string> Fr = new()
    {
        ["settings"] = "Paramètres", ["refresh"] = "Actualiser", ["browse"] = "Parcourir", ["mods"] = "Mods",
        ["details"] = "Détails", ["cancel"] = "Annuler", ["play"] = "Lancer Erenshor",
        ["updateAll"] = "Tout mettre à jour"
    };
    internal static readonly Dictionary<string, string> En = new()
    {
        ["settings"] = "Settings", ["refresh"] = "Refresh", ["browse"] = "Browse", ["mods"] = "Mods",
        ["details"] = "Details", ["cancel"] = "Cancel", ["play"] = "Launch Erenshor",
        ["updateAll"] = "Update all"
    };
}

