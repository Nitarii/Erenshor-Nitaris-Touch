using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using Ent.Core;

if (args is ["validate", var input])
{
    using var stream = File.OpenRead(input);
    var result = Catalog.Read(stream);
    Console.WriteLine($"Valid catalog · {result.Components.Length} components");
    return;
}

if (args is ["verify-feed", var feed])
{
    using var stream = File.OpenRead(feed);
    var result = Catalog.Read(stream);
    string work = Path.Combine(Path.GetTempPath(), "ent-feed-" + Guid.NewGuid().ToString("N"));
    try
    {
        using var network = new Downloads(work);
        foreach (var component in result.Components)
        foreach (var release in component.Releases)
        {
            var zip = await network.Verified(release.Url, release.Sha256, component.Name, null, CancellationToken.None);
            Package.Extract(zip, Path.Combine(work, "unpack", Guid.NewGuid().ToString("N")),
                component.Id, release, true, CancellationToken.None);
            Console.WriteLine($"Verified · {component.Id} {release.Version}");
        }
        if (result.Manager is { } manager)
            await network.Verified(manager.Url, manager.Sha256, "ENT.exe", null, CancellationToken.None);
    }
    finally { Transaction.Purge(work); }
    return;
}

// Installs every mod of the public catalog from its GitHub release, on the latest supported Steam build.
if (args is ["install-public-mods"])
{
    string work = Path.Combine(Path.GetTempPath(), "ent-public-mods-" + Guid.NewGuid().ToString("N"));
    try
    {
        using var network = new Downloads(Path.Combine(work, "data"));
        var (catalog, source) = await network.CatalogAsync(CancellationToken.None);
        Check(source == "GitHub", "public catalog loaded from GitHub");
        Check(catalog.Components.Where(c => c.Kind == "mod").All(c => c.Releases.Length > 0),
            "public catalog contains only downloadable mods");
        await VerifySuite(NewGame(work, "install", LatestBuild(catalog)), catalog, network);
    }
    finally { Transaction.Purge(work); }
    return;
}

// Prepares a fixture game with older public releases installed, to exercise mod updates in the UI.
if (args is ["seed-outdated", var seedRoot])
{
    var catalog = Catalog.Embedded();
    var outdated = catalog with
    {
        Components = catalog.Components.Select(c => c.Id is "spell-queue" or "buff-debuff-tooltips"
            ? c with { Releases = c.Releases.OrderBy(r => Versions.Parse(r.Version)).Take(1).ToArray() } : c).ToArray()
    };
    var fixture = NewGame(Path.GetFullPath(seedRoot), "outdated");
    using var network = new Downloads(Path.Combine(Path.GetFullPath(seedRoot), "seed-data"));
    await new Installation(fixture, outdated, network, experimental: true)
        .Install(["spell-queue", "buff-debuff-tooltips", "enhanced-chat"], true, null, null, CancellationToken.None);
    var installed = new Installation(fixture, catalog, network, true).Inspect().Packages;
    Console.WriteLine(fixture.Root);
    Console.WriteLine(string.Join(", ", installed.Values.Select(p => $"{p.Component.Id} {p.Release.Version}")));

    var engine = new Installation(fixture, catalog, network, experimental: true);
    if (seedRoot.EndsWith("-verify", StringComparison.Ordinal))
    {
        await engine.Install(["spell-queue"], true, null, null, CancellationToken.None);
        var after = engine.Inspect().Packages;
        Check(after["spell-queue"].Release.Version == Latest(catalog, "spell-queue", fixture) && after["buff-debuff-tooltips"].Release.Version == "1.0.0",
            "one mod updates independently");
        await engine.Install(["buff-debuff-tooltips"], true, null, null, CancellationToken.None);
        Check(engine.Inspect().Packages["buff-debuff-tooltips"].Release.Version == Latest(catalog, "buff-debuff-tooltips", fixture), "remaining mod updates");
        Check(File.Exists(At(fixture, "ENT/spell-queue-1.0.0.zip")) && File.Exists(At(fixture, $"ENT/spell-queue-{Latest(catalog, "spell-queue", fixture)}.zip")),
            "previous archive kept for Restore");
    }
    return;
}

if (args is ["detect", var expected])
{
    var selected = Game.Detect() ?? throw new Exception("Steam installation not detected");
    Check(selected.Root.Equals(expected, StringComparison.OrdinalIgnoreCase), "Steam game directory");
    Console.WriteLine($"{selected.Root} · Steam {selected.Build} · Unity {selected.Unity} · BepInEx {selected.Loader() ?? "—"}");
    return;
}

if (args is ["verify-local-shim", var originalFolder, var archivePath])
{
    var original = Game.Open(originalFolder);
    var runtimeCatalog = Catalog.Embedded();
    var release = runtimeCatalog.Components.Single(c => c.Id == Catalog.LoaderId).Releases.MaxBy(r => Versions.Parse(r.Version))!;
    string fixture = Path.Combine(Path.GetTempPath(), "ent-local-game-" + Guid.NewGuid().ToString("N"));
    var files = new[] { "Erenshor.exe", "UnityPlayer.dll", "Erenshor_Data/globalgamemanagers",
        "Erenshor_Data/Managed/Assembly-CSharp.dll", "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll",
        "winhttp.dll", "doorstop_config.ini", ".doorstop_version" };
    try
    {
        string apps = Path.Combine(fixture, "steamapps");
        string gameRoot = Path.Combine(apps, "common", "Erenshor");
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in files)
        {
            var source = Storage.SafePath(original.Root, name);
            var target = Path.Combine(gameRoot, name);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
            hashes[name] = Storage.Digest(source);
        }
        File.WriteAllText(Path.Combine(apps, "appmanifest_2382520.acf"),
            $"\"AppState\" {{ \"appid\" \"2382520\" \"installdir\" \"Erenshor\" \"buildid\" \"{original.Build}\" }}");
        var copy = Game.Open(gameRoot);
        using var offline = new Downloads(Path.Combine(fixture, "data"), new TestHttp(LocalPackages(runtimeCatalog)));
        Directory.CreateDirectory(offline.Cache);
        File.Copy(archivePath, Path.Combine(offline.Cache, release.Sha256));
        var setup = new Installation(copy, runtimeCatalog, offline, experimental: true);
        await setup.Install([Catalog.LoaderId], false, null, null, CancellationToken.None);
        Check(copy.Loader() == release.Version, "real files: install with the existing Doorstop shim");
        Check(setup.Inspect().Packages[Catalog.LoaderId].Files.All(f => f.Path.StartsWith("BepInEx/core/")),
            "real files: original Doorstop files are borrowed");
        const string advisorId = "community-patch";
        string advisorDll = Path.Combine(gameRoot, "BepInEx", "plugins", "ENT", advisorId, "ENT.CommunityPatch.dll");
        await setup.Install([advisorId], false, null, null, CancellationToken.None);
        Check(File.Exists(advisorDll) && setup.Inspect().Packages[advisorId].Enabled,
            "Community Patch installs from its release archive");
        setup.Toggle(advisorId, null, CancellationToken.None);
        Check(!File.Exists(advisorDll) && !setup.Inspect().Packages[advisorId].Enabled, "Community Patch can be disabled");
        setup.Toggle(advisorId, null, CancellationToken.None);
        Check(File.Exists(advisorDll), "Community Patch can be enabled again");
        await setup.Install([advisorId], true, null, null, CancellationToken.None);
        Check(File.Exists(advisorDll) && setup.Inspect().Packages[advisorId].Release.Version == Latest(runtimeCatalog, advisorId, copy),
            "Community Patch update checks preserve the current release");
        setup.Uninstall(advisorId, false, null, CancellationToken.None);
        Check(!File.Exists(advisorDll) && copy.Loader() == release.Version, "Community Patch uninstalls independently");

        const string chatId = "enhanced-chat";
        string chatDll = Path.Combine(gameRoot, "BepInEx", "plugins", "ENT", chatId, "ENT.EnhancedChat.dll");
        await setup.Install([chatId], false, null, null, CancellationToken.None);
        Check(File.Exists(chatDll) && setup.Inspect().Packages[chatId].Release.Version == Latest(runtimeCatalog, chatId, copy),
            "Enhanced Chat installs from its release archive");
        setup.Toggle(chatId, null, CancellationToken.None);
        Check(!File.Exists(chatDll), "Enhanced Chat can be disabled");
        setup.Toggle(chatId, null, CancellationToken.None);
        Check(File.Exists(chatDll), "Enhanced Chat can be enabled again");
        setup.Uninstall(chatId, false, null, CancellationToken.None);
        Check(!File.Exists(chatDll) && copy.Loader() == release.Version, "Enhanced Chat uninstalls independently");
        const string tooltipId = "buff-debuff-tooltips";
        string tooltipDll = Path.Combine(gameRoot, "BepInEx", "plugins", "ENT", tooltipId, "ENT.BuffDebuffTooltips.dll");
        string tooltipConfig = Path.Combine(gameRoot, "BepInEx", "config", "ENT.BuffDebuffTooltips.cfg");
        await setup.Install([tooltipId], false, null, null, CancellationToken.None);
        Check(File.Exists(tooltipDll) && setup.Inspect().Packages[tooltipId].Enabled,
            "Buff & Debuff Tooltips installs from its release archive");
        Directory.CreateDirectory(Path.GetDirectoryName(tooltipConfig)!);
        File.WriteAllText(tooltipConfig, "user options");
        setup.Toggle(tooltipId, null, CancellationToken.None);
        Check(!File.Exists(tooltipDll), "Buff & Debuff Tooltips can be disabled");
        setup.Toggle(tooltipId, null, CancellationToken.None);
        Check(File.Exists(tooltipDll) && File.ReadAllText(tooltipConfig) == "user options",
            "reenabling Buff & Debuff Tooltips preserves settings");
        setup.Uninstall(tooltipId, true, null, CancellationToken.None);
        Check(!File.Exists(tooltipDll) && !File.Exists(tooltipConfig) && copy.Loader() == release.Version,
            "Buff & Debuff Tooltips uninstalls independently with opt-in settings cleanup");
        setup.Uninstall(null, false, null, CancellationToken.None);
        Check(copy.Loader() is null && hashes.All(f => Storage.Digest(Path.Combine(gameRoot, f.Key)) == f.Value),
            "real files: uninstall restores the starting layout and digests");
        Check(hashes.All(f => Storage.Digest(Storage.SafePath(original.Root, f.Key)) == f.Value),
            "real files: actual game folder unchanged");
    }
    finally { Transaction.Purge(fixture); }
    return;
}

if (args is ["download", var destination])
{
    var loader = Catalog.Embedded().Components.Single(c => c.Id == Catalog.LoaderId).Releases.MaxBy(r => Versions.Parse(r.Version))!;
    using var network = new Downloads(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination))!, "test-cache"));
    var cached = await network.Verified(loader.Url, loader.Sha256, "BepInEx", null, CancellationToken.None);
    File.Copy(cached, destination, true);
    Console.WriteLine($"HTTPS + SHA-256 verified · {destination}");
    return;
}

if (args is ["mod-settings"])
{
    VerifyModSettings();
    return;
}

// An ENT-managed BepInEx brought to a newer release by "Update all": mods, their settings and BepInEx.cfg stay.
if (args is ["verify-loader-upgrade", var oldZip, var newZip])
{
    var embedded = Catalog.Embedded();
    var runtime = embedded.Components.Single(c => c.Id == Catalog.LoaderId);
    var ordered = runtime.Releases.OrderBy(r => Versions.Parse(r.Version)).ToArray();
    Check(ordered.Length >= 2, "the catalog lists two BepInEx releases");
    var (older, newer) = (ordered[^2], ordered[^1]);
    var assets = LocalPackages(embedded);
    assets[older.Url] = File.ReadAllBytes(oldZip);
    assets[newer.Url] = File.ReadAllBytes(newZip);
    Check(Hash(assets[older.Url]) == older.Sha256 && Hash(assets[newer.Url]) == newer.Sha256, "both official BepInEx SHA-256");
    string work = Path.Combine(Path.GetTempPath(), "ent-loader-upgrade-" + Guid.NewGuid().ToString("N"));
    try
    {
        var game = NewGame(work, "game", "27151748");
        using var downloads = new Downloads(Path.Combine(work, "data"), new TestHttp(assets));
        var before = embedded with { Components = [.. embedded.Components.Select(c => c.Id == Catalog.LoaderId ? c with { Releases = [older] } : c)] };
        const string modId = "community-patch";
        await new Installation(game, before, downloads, experimental: true).Install([modId], false, null, null, CancellationToken.None);
        Check(game.Loader() == older.Version, $"BepInEx {older.Version} installed by ENT with {modId}");
        string cfg = At(game, Game.LoaderConfig), modCfg = At(game, "BepInEx/config/nitari.ent.community-patch.cfg");
        Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
        File.WriteAllText(cfg, "[Chainloader]\nHideManagerGameObject = true\n\n[Logging.Console]\nEnabled = true\n");
        File.WriteAllText(modCfg, "[General]\nEnabled = false\n");
        string doorstopBefore = File.ReadAllText(At(game, ".doorstop_version"));

        var engine = new Installation(game, embedded, downloads, experimental: true);
        await engine.Install([Catalog.LoaderId], upgrade: true, null, null, CancellationToken.None);
        var receipt = engine.Inspect();
        Check(game.Loader() == newer.Version && receipt.Packages[Catalog.LoaderId].Release.Version == newer.Version,
            $"Update all brings BepInEx to {newer.Version}");
        Check(File.Exists(At(game, $"{Game.PluginRoot}/{modId}/ENT.CommunityPatch.dll")) && receipt.Packages[modId].Enabled,
            "the mod stays installed and enabled");
        Check(File.ReadAllText(cfg).Contains("HideManagerGameObject = true") && File.ReadAllText(cfg).Contains("[Logging.Console]"),
            "BepInEx.cfg kept, with the setting ENT mods need");
        Check(File.ReadAllText(modCfg) == "[General]\nEnabled = false\n", "the mod's settings kept");
        Console.WriteLine($"Doorstop {doorstopBefore.Trim()} → {File.ReadAllText(At(game, ".doorstop_version")).Trim()}");
        engine.Uninstall(null, false, null, CancellationToken.None);
        Check(game.Loader() is null && !File.Exists(At(game, "winhttp.dll")), "uninstalling everything after the upgrade leaves no loader");

        // A player who had installed Doorstop by hand before ENT: ENT installed BepInEx around the identical root
        // files without owning them. The upgrade must still bring the new Doorstop.
        var borrowedGame = NewGame(work, "borrowed", "27151748");
        using (var oldArchive = ZipFile.OpenRead(oldZip))
            foreach (var entry in oldArchive.Entries.Where(e => !e.FullName.Contains('/') && e.Name.Length > 0))
                entry.ExtractToFile(At(borrowedGame, entry.FullName));
        var borrowedSetup = new Installation(borrowedGame, before, downloads, experimental: true);
        await borrowedSetup.Install([modId], false, null, null, CancellationToken.None);
        var borrowedFiles = borrowedSetup.Inspect().Packages[Catalog.LoaderId].Files;
        Check(!borrowedFiles.Any(f => f.Path == ".doorstop_version"), "an existing identical Doorstop is left unowned");
        string shimBefore = File.ReadAllText(At(borrowedGame, ".doorstop_version"));
        var borrowedEngine = new Installation(borrowedGame, embedded, downloads, experimental: true);
        await borrowedEngine.Install([Catalog.LoaderId], upgrade: true, null, null, CancellationToken.None);
        Check(borrowedGame.Loader() == newer.Version && borrowedEngine.Inspect().Packages[modId].Enabled,
            $"BepInEx {newer.Version} over a Doorstop installed before ENT");
        string shimAfter = File.ReadAllText(At(borrowedGame, ".doorstop_version"));
        using (var newArchive = ZipFile.OpenRead(newZip))
        {
            using var reader = new StreamReader(newArchive.GetEntry(".doorstop_version")!.Open());
            Check(shimAfter == reader.ReadToEnd(), $"Doorstop updated too ({shimBefore.Trim()} → {shimAfter.Trim()})");
        }
    }
    finally { Transaction.Purge(work); }
    return;
}

if (args is not [var bepZip])
    throw new ArgumentException("Supply the official BepInEx ZIP path.");

string scratch = Path.Combine(Path.GetTempPath(), "ent-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(scratch);
try
{
    VerifyModSettings();
    var embedded = Catalog.Embedded();
    var runtime = embedded.Components.Single(c => c.Id == Catalog.LoaderId);
    var bep = runtime.Releases.MaxBy(r => Versions.Parse(r.Version))!;
    var assets = new Dictionary<string, byte[]> { [bep.Url] = File.ReadAllBytes(bepZip) };
    Check(Hash(assets[bep.Url]) == bep.Sha256, "official BepInEx SHA-256");
    // Every mod of the catalog that has its archive in distribution/packages, served like its GitHub release.
    var local = LocalPackages(embedded);
    local[bep.Url] = assets[bep.Url];
    using (var offline = new Downloads(Path.Combine(scratch, "catalog-data"), new TestHttp(local)))
    {
        var available = local.Keys.ToHashSet();
        var legacyGame = NewGame(scratch, "catalog-install");
        await VerifySuite(legacyGame, embedded, offline, available: available);
        var latestBuild = LatestBuild(embedded);
        if (latestBuild != legacyGame.Build)
            await VerifySuite(NewGame(scratch, "catalog-install-latest", latestBuild), embedded, offline, available: available);
    }

    string modName = typeof(TestHttp).Assembly.GetName().Name!;
    byte[] modDll = File.ReadAllBytes(typeof(TestHttp).Assembly.Location);
    byte[] coreDll = File.ReadAllBytes(typeof(Game).Assembly.Location);
    var one = Publish("mod", "1.0.0", modName, modDll, [new("bepinex", "5.4.23", "6.0.0")], "obsolete.txt");
    var two = Publish("mod", "1.1.0", modName, modDll, [new("bepinex", "5.4.23", "6.0.0")], "current.txt");
    var libraryVersion = Publish("library", "1.0.0", "Core", coreDll, []);
    var needsLibrary = Publish("mod", "1.2.0", modName, modDll, [new("library", "1.0.0", "2.0.0")]);
    var wrongLibrary = Publish("mod", "1.2.1", modName, modDll, [new("library", "2.0.0", "3.0.0")]);
    var mod = new Component("mod", "Fixture mod", "Tests", "quest", "mod", null, "test",
        new("Test", "Test"), [one]);
    var library = mod with { Id = "library", Kind = "library", Releases = [libraryVersion] };
    var catalog = new Catalog(1, null, [runtime, mod, library]);
    catalog.Validate();

    var game = NewGame(scratch, "clean");
    var data = Path.Combine(scratch, "data");
    var http = new TestHttp(assets);
    using var downloads = new Downloads(data, http);
    CancellationToken token = CancellationToken.None;
    var engine = new Installation(game, catalog, downloads, true);

    await Expect<InvalidOperationException>(() => new Installation(game, catalog, downloads, false)
        .Install(["mod"], true, null, null, token), "experimental release opt-in");
    await engine.Install(["mod"], true, null, null, token);
    Check(game.Loader() == bep.Version && engine.Inspect().Packages.Count == 2, "clean install + Harmony, ownership");
    Check(File.Exists(At(game, "BepInEx/core/0Harmony.dll")), "HarmonyX supplied by BepInEx");
    Check(http.Requests == 2, "only required packages downloaded");
    string loaderConfig = At(game, Game.LoaderConfig);
    Check(File.Exists(loaderConfig) && LoaderSettings.Protected(File.ReadAllText(loaderConfig)) is null,
        "install keeps the mods alive after the first scene (HideManagerGameObject)");
    await engine.Install(["mod"], true, null, null, token);
    Check(http.Requests == 2, "idempotent install");

    // The setting is the only line ENT touches in BepInEx.cfg.
    const string bepCfg = "[Caching]\r\n\r\nEnableAssemblyCache = true\r\n\r\n[Chainloader]\r\n\r\n## Hide\r\n# Setting type: Boolean\r\n" +
        "HideManagerGameObject = false\r\n\r\n[Logging]\r\n\r\nHideManagerGameObject = false\r\n";
    Check(LoaderSettings.Protected(bepCfg) == bepCfg.Replace("HideManagerGameObject = false\r\n\r\n[Logging]",
        "HideManagerGameObject = true\r\n\r\n[Logging]"), "BepInEx.cfg: only the Chainloader line changes");
    Check(LoaderSettings.Protected(LoaderSettings.Protected(bepCfg)) is null, "BepInEx.cfg: already on is left alone");
    var noKey = LoaderSettings.Protected("[Chainloader]\n\nLogConsoleToUnityLog = false\n[Logging]\nX = 1\n")!;
    Check(noKey.Contains("[Chainloader]\n\n## Set by ENT") && noKey.Contains("HideManagerGameObject = true\n\nLogConsoleToUnityLog = false") &&
        !noKey.Contains('\r'), "BepInEx.cfg: missing setting added under its section, line endings kept");
    var noSection = LoaderSettings.Protected("[Logging]\r\nX = 1")!;
    Check(noSection.StartsWith("[Logging]\r\nX = 1\r\n\r\n[Chainloader]\r\n") && noSection.EndsWith("HideManagerGameObject = true\r\n"),
        "BepInEx.cfg: missing section appended");
    byte[] withBom = [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes("[Chainloader]\r\nHideManagerGameObject = False\r\n")];
    var bomResult = LoaderSettings.Protected(withBom);
    Check(bomResult is [0xEF, 0xBB, 0xBF, ..] && System.Text.Encoding.UTF8.GetString(bomResult[3..]) ==
        "[Chainloader]\r\nHideManagerGameObject = true\r\n", "BepInEx.cfg: encoding kept");

    // Existing installs are repaired when ENT starts.
    File.WriteAllText(loaderConfig, bepCfg);
    engine.Maintain();
    Check(File.ReadAllText(loaderConfig) == LoaderSettings.Protected(bepCfg) && !Directory.Exists(At(game, ".ent/pending")),
        "ENT start turns the setting on in an existing install");
    string config = At(game, "BepInEx/config/nitari.ent.test.cfg");
    Directory.CreateDirectory(Path.GetDirectoryName(config)!);
    File.WriteAllText(config, "player setting");

    Check(!File.Exists(At(game, ".ent/operation.lock")) && !Directory.Exists(At(game, ".ent/pending")),
        "operation lock removed after each operation");
    Check(Directory.EnumerateFiles(downloads.Cache).Select(Path.GetFileName).SequenceEqual([bep.Sha256]),
        "cache keeps only the loader archive; mod ZIPs live in the game's ENT folder");
    Check(!Directory.Exists(Path.Combine(data, "staging")), "no staging folder left behind");

    engine.Toggle("mod", null, token);
    Check(!File.Exists(At(game, $"BepInEx/plugins/ENT/mod/{modName}.dll")) &&
          File.Exists(At(game, $".ent/disabled/mod/{modName}.dll")) &&
          !Directory.Exists(At(game, "BepInEx/plugins/ENT")), "disable leaves no empty plugin folder");
    engine.Toggle("mod", null, token);
    Check(engine.Inspect().Packages["mod"].Enabled && !Directory.Exists(At(game, ".ent/disabled")), "enable");

    var upgraded = new Installation(game, catalog with { Components = [runtime, mod with { Releases = [two, one] }, library] },
        downloads, true);
    await upgraded.Install(["mod"], true, null, null, token);
    Check(upgraded.Inspect().Packages["mod"].Release.Version == two.Version &&
        !File.Exists(At(game, "BepInEx/plugins/ENT/mod/obsolete.txt")) &&
        File.ReadAllText(config) == "player setting" && http.Requests == 3, "individual upgrade + cleanup + config");
    Check(File.Exists(At(game, "ENT/mod-1.0.0.zip")) && File.Exists(At(game, "ENT/mod-1.1.0.zip")),
        "upgrade keeps the installed and the previous archive");
    http.Offline = true;
    await upgraded.Install(["mod"], false, "mod", null, token);
    Check(upgraded.Inspect().Packages["mod"].Release.Version == one.Version &&
        !File.Exists(At(game, "BepInEx/plugins/ENT/mod/current.txt")), "offline rollback + obsolete DLL cleanup");
    var fallback = await downloads.CatalogAsync(token);
    Check(fallback.Source == "ENT", "offline embedded catalog");
    http.Offline = false;

    var bulk = new Installation(game, catalog with
        { Components = [runtime, mod with { Releases = [wrongLibrary, needsLibrary, two, one] }, library] }, downloads, true);
    await bulk.Install(bulk.Inspect().Packages.Keys.ToArray(), true, null, null, token);
    Check(bulk.Inspect().Packages["mod"].Release.Version == needsLibrary.Version &&
        bulk.Inspect().Packages.ContainsKey("library"), "bulk upgrade backtracks and resolves missing dependency");
    Check(File.Exists(At(game, "ENT/mod-1.2.0.zip")) && File.Exists(At(game, "ENT/mod-1.0.0.zip")) &&
        !File.Exists(At(game, "ENT/mod-1.1.0.zip")), "older archives are replaced instead of accumulating");
    string foreignArchive = At(game, "ENT/mod-9.9.9.zip");
    File.WriteAllText(foreignArchive, "not from ENT");
    await Expect<InvalidOperationException>(() => Task.Run(() => bulk.Uninstall("library", false, null, token)),
        "dependent library removal blocked");
    bulk.Uninstall("mod", true, null, token);
    Check(!File.Exists(config) && bulk.Inspect().Packages.Count == 2, "individual uninstall and opt-in config cleanup");
    Check(!File.Exists(At(game, "ENT/mod-1.2.0.zip")) && !File.Exists(At(game, "ENT/mod-1.0.0.zip")) &&
        File.Exists(foreignArchive), "uninstall deletes the mod's archives and keeps unknown files");
    File.Delete(foreignArchive);

    var partial = NewGame(scratch, "partial");
    using (var zip = ZipFile.OpenRead(bepZip))
        foreach (var name in new[] { "winhttp.dll", ".doorstop_version", "doorstop_config.ini" })
            zip.GetEntry(name)!.ExtractToFile(At(partial, name));
    var repaired = new Installation(partial, catalog, downloads, true);
    await repaired.Install(["mod"], false, null, null, token);
    Check(repaired.Inspect().Packages[Catalog.LoaderId].Files.All(f => f.Path.StartsWith("BepInEx/")),
        "partial external Doorstop reused without ownership");
    repaired.Uninstall(null, false, null, token);
    Check(partial.Loader() is null && File.Exists(At(partial, "winhttp.dll")), "uninstall preserves borrowed Doorstop");

    var preexisting = NewGame(scratch, "preexisting");
    using (var zip = ZipFile.OpenRead(bepZip)) zip.ExtractToDirectory(preexisting.Root);
    var borrowed = new Installation(preexisting, catalog, downloads, false);
    await borrowed.Install(["mod"], false, null, null, token);
    Check(!borrowed.Inspect().Packages.ContainsKey(Catalog.LoaderId), "complete external loader reused");
    Check(LoaderSettings.Protected(File.ReadAllText(At(preexisting, Game.LoaderConfig))) is null,
        "the setting is also turned on with an external BepInEx");
    borrowed.Uninstall(null, false, null, token);
    Check(preexisting.Loader() == bep.Version, "full uninstall preserves external loader");

    string foreign = At(game, "BepInEx/plugins/foreign.dll");
    Directory.CreateDirectory(Path.GetDirectoryName(foreign)!);
    File.WriteAllBytes(foreign, modDll);
    await Expect<InvalidOperationException>(() => engine.Install(["mod"], false, null, null, token), "external duplicate blocked");
    Check(bulk.External(bulk.Inspect()).Length == 1, "external mod detected");
    var kept = bulk.Uninstall(null, false, null, token);
    Check(kept.Length == 2 && game.Loader() == bep.Version && File.Exists(foreign), "external mods and shared runtime retained");
    File.Delete(foreign);
    bulk.Uninstall(null, false, null, token);
    Check(game.Loader() is null && File.Exists(At(game, "Erenshor.exe")), "complete uninstall only touches ENT files");

    var corruptedDownload = one with { Url = one.Url.Replace("1.0.0", "1.0.9") };
    assets[corruptedDownload.Url] = [1, 2, 3];
    using var fresh = new Downloads(Path.Combine(scratch, "fresh"), http);
    await Expect<InvalidDataException>(() => fresh.Verified(corruptedDownload.Url, one.Sha256, "corrupt", null, token), "corrupt download rejected");
    http.Truncate = true;
    await Expect<IOException>(() => fresh.Verified(one.Url, one.Sha256, "cut", null, token), "interrupted download rejected");
    http.Truncate = false;
    Check(!Directory.EnumerateFiles(fresh.Cache).Any(), "temporary partial files removed");

    var badZip = Publish("bad", "1.0.0", modName, modDll, [], "../escape.dll");
    var bad = mod with { Id = "bad", Releases = [badZip] };
    var unsafeEngine = new Installation(game, catalog with { Components = [runtime, bad] }, downloads, true);
    await Expect<InvalidDataException>(() => unsafeEngine.Install(["bad"], false, null, null, token), "unsafe ZIP rejected before writes");
    Check(game.Loader() is null && !File.Exists(At(game, "escape.dll")), "failed staging leaves game untouched");

    var secured = new Transaction(game);
    string testPath = "BepInEx/plugins/ENT/mod/data.bin";
    string target = At(game, testPath);
    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.WriteAllText(target, "before");
    string oldHash = Storage.Digest(target);
    string newFile = Path.Combine(scratch, "changed.bin");
    File.WriteAllText(newFile, "after");
    string newHash = Storage.Digest(newFile);
    await Expect<IOException>(() => Task.Run(() => secured.Commit(
        [new(testPath, newFile, oldHash, newHash)], () => throw new IOException("Fault injection"), null, token)),
        "transaction fault");
    Check(File.ReadAllText(target) == "before", "automatic rollback after mutation");
    string pending = At(game, ".ent/pending");
    Directory.CreateDirectory(pending);
    File.Copy(target, Path.Combine(pending, "backup-0"));
    File.Copy(newFile, target, true);
    Storage.Write(Path.Combine(pending, "journal.json"), new Journal([new(testPath, oldHash, newHash)]));
    secured.Recover();
    Check(File.ReadAllText(target) == "before" && !Directory.Exists(pending), "recovery of interrupted transaction");

    using (var active = Process.Start(new ProcessStartInfo(At(game, "Erenshor.exe"), "-n 15 127.0.0.1")
        { CreateNoWindow = true, UseShellExecute = false })!)
    {
        try { await Expect<IOException>(() => engine.Install(["mod"], false, null, null, token), "running game prevents changes"); }
        finally { if (!active.HasExited) { active.Kill(); active.WaitForExit(); } }
    }

    var incompatible = new Installation(game, catalog with
        { Components = [runtime, mod with { Releases = [wrongLibrary] }, library] }, downloads, true);
    await Expect<InvalidOperationException>(() => incompatible.Install(["mod"], true, null, null, token),
        "unsatisfiable dependency blocks write");
    Check(game.Loader() is null, "unsatisfied dependency leaves game untouched");

    Check(Storage.IsEntConfig(Storage.LegacyAdventureGuideConfig) && !Storage.IsEntConfig("other.cfg"),
        "settings of a former Adventure Guide install stay removable");

    // A mod that left the catalog is replaced by the catalog mod that lists it in its conflicts, in one transaction.
    var loaderRange = new Requirement[] { new("bepinex", "5.4.23", "6.0.0") };
    var oldGuide = mod with { Id = "old-guide", Releases = [Publish("old-guide", "1.0.0", "Core", coreDll, loaderRange)] };
    var newRelease = Publish("new-guide", "1.0.0", "Core", coreDll, loaderRange) with { Conflicts = ["old-guide"] };
    var newGuide = mod with { Id = "new-guide", Releases = [newRelease] };
    var replaceGame = NewGame(scratch, "replace");
    await new Installation(replaceGame, catalog with { Components = [runtime, oldGuide] }, downloads, true)
        .Install(["old-guide"], false, null, null, token);
    string oldDll = At(replaceGame, $"{Game.PluginRoot}/old-guide/Core.dll");
    var successor = new Installation(replaceGame, catalog with { Components = [runtime, newGuide] }, downloads, true);
    var installedNow = successor.Inspect();
    Check(File.Exists(oldDll) && successor.Retired("old-guide") && successor.Replacement("old-guide")?.Id == "new-guide" &&
        successor.Replaced(["new-guide"], installedNow).SequenceEqual(["old-guide"]) &&
        successor.Incompatibility(newGuide, newRelease, installedNow, []) is null,
        "a retired mod is replaced by the catalog mod that conflicts with it");
    var corrupt = newRelease with { Version = "1.0.1", Sha256 = new string('0', 64) };
    await Expect<Exception>(() => new Installation(replaceGame, catalog with
        { Components = [runtime, newGuide with { Releases = [corrupt] }] }, downloads, true).Install(["new-guide"], false, null, null, token),
        "failed replacement download");
    Check(File.Exists(oldDll) && successor.Inspect().Packages.ContainsKey("old-guide"), "a failed replacement keeps the retired mod");
    await successor.Install(["new-guide"], false, null, null, token);
    var replacedNow = successor.Inspect().Packages;
    Check(!replacedNow.ContainsKey("old-guide") && !File.Exists(oldDll) && replacedNow.ContainsKey("new-guide") &&
        File.Exists(At(replaceGame, $"{Game.PluginRoot}/new-guide/Core.dll")), "installing the replacement removes the retired mod");

    // After an Erenshor update no release lists the new Steam build yet: ENT (Unvalidated) still installs and
    // updates to the newest releases; a strict engine refuses; once a release lists the build, only those count.
    var updatedGame = NewGame(scratch, "game-update", "27999999");
    var guideNext = Publish("new-guide", "1.0.1", "Core", coreDll, loaderRange);
    var afterUpdate = catalog with { Components = [runtime, newGuide with { Releases = [newRelease, guideNext] }] };
    await Expect<InvalidOperationException>(() => new Installation(updatedGame, afterUpdate, downloads, true)
        .Install(["new-guide"], false, null, null, token), "a strict engine refuses a build no release lists");
    var lenient = new Installation(updatedGame, afterUpdate, downloads, true) { Unvalidated = true };
    await lenient.Install(["new-guide"], false, null, null, token);
    Check(lenient.Inspect().Packages["new-guide"].Release.Version == "1.0.1", "after a game update the newest release still installs");
    var validatedOld = afterUpdate with { Components = [runtime, newGuide with { Releases =
        [newRelease with { Builds = ["27999999"] }, guideNext] }] };
    Check(validatedOld.Components[1].Eligible(updatedGame, true, unvalidated: true).Select(r => r.Version).SequenceEqual(["1.0.0"]),
        "once a release lists the build, unvalidated releases are not offered");
    lenient.Toggle("new-guide", null, token);
    lenient.Toggle("new-guide", null, token);
    Check(lenient.Inspect().Packages["new-guide"].Enabled, "an unvalidated mod can be disabled and enabled again");
    // The catalog later validates the new build for the release already installed: the receipt follows.
    var validatedNow = afterUpdate with { Components = [runtime, newGuide with { Releases =
        [newRelease, guideNext with { Builds = [.. guideNext.Builds, "27999999"] }] }] };
    string receiptBefore = File.ReadAllText(At(updatedGame, Transaction.ReceiptPath));
    new Installation(updatedGame, validatedNow, downloads, true).SyncReleases();
    var synced = new Installation(updatedGame, validatedNow, downloads, true).Inspect().Packages["new-guide"];
    Check(synced.Release.Builds.Contains("27999999") && synced.Release.Supports(updatedGame, true) && synced.Enabled,
        "the receipt takes the builds the catalog validated later");
    new Installation(updatedGame, validatedNow, downloads, true).SyncReleases();
    Check(File.ReadAllText(At(updatedGame, Transaction.ReceiptPath)) != receiptBefore, "the receipt was rewritten once");
    var tampered = validatedNow with { Components = [runtime, newGuide with { Releases =
        [newRelease, guideNext with { Builds = ["1"], Sha256 = new string('1', 64) }] }] };
    new Installation(updatedGame, tampered, downloads, true).SyncReleases();
    Check(new Installation(updatedGame, tampered, downloads, true).Inspect().Packages["new-guide"].Release.Builds.Contains("27999999"),
        "a catalog release with another SHA-256 does not replace the installed one");
    // A mod file replaced outside ENT (a test build copied by hand) stops an update until the player agrees.
    string guideDll = At(updatedGame, $"{Game.PluginRoot}/new-guide/Core.dll");
    File.WriteAllBytes(guideDll, [1, 2, 3]);
    var guideFix = Publish("new-guide", "1.0.2", "Core", coreDll, loaderRange);
    var withFix = validatedNow with { Components = [runtime, newGuide with { Releases =
        [newRelease, guideNext with { Builds = [.. guideNext.Builds, "27999999"] }, guideFix with { Builds = ["27999999"] }] }] };
    await Expect<ModifiedFileException>(() => new Installation(updatedGame, withFix, downloads, true)
        .Install(["new-guide"], true, null, null, token), "a file modified outside ENT stops the update");
    Check(File.ReadAllBytes(guideDll).SequenceEqual(new byte[] { 1, 2, 3 }), "the modified file is left as it was");
    await new Installation(updatedGame, withFix, downloads, true) { ReplaceModified = true }
        .Install(["new-guide"], true, null, null, token);
    var fixedGuide = new Installation(updatedGame, withFix, downloads, true).Inspect().Packages["new-guide"];
    Check(fixedGuide.Release.Version == "1.0.2" && File.ReadAllBytes(guideDll).SequenceEqual(coreDll),
        "after the player agrees, the official file replaces the modified one");

    Console.WriteLine("All ENT integration checks passed.");

    Release Publish(string id, string version, string assembly, byte[] binary, Requirement[] dependencies,
        string? note = null)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            using (var entry = zip.CreateEntry(assembly + ".dll").Open()) entry.Write(binary);
            if (note is not null)
            {
                using var entry = new StreamWriter(zip.CreateEntry(note).Open());
                entry.Write(note);
            }
        }
        byte[] zipBytes = buffer.ToArray();
        string url = $"https://github.com/{Catalog.Repository}/releases/download/{id}-{version}/{id}.zip";
        assets.Add(url, zipBytes);
        return new(version, url, Hash(zipBytes), "stable", ["27121488"], dependencies, [],
            "plugin-zip", [assembly], id == "mod" ? ["nitari.ent.test.cfg"] : [], new("Test", "Test"));
    }
}
finally { Transaction.Purge(scratch); }

// Installs every catalog mod that supports the game's build (and, offline, whose archive is available), so a
// new mod or release is covered without editing the tests.
static async Task VerifySuite(Game game, Catalog catalog, Downloads downloads, bool uninstall = true,
    ISet<string>? available = null)
{
    string[] ids = catalog.Components
        .Where(c => c.Kind == "mod")
        .Select(c => (c.Id, Best: c.Releases.Where(r => r.Supports(game, experimental: true)).MaxBy(r => Versions.Parse(r.Version))))
        .Where(m => m.Best is not null && (available is null || available.Contains(m.Best.Url)))
        .Select(m => m.Id).ToArray();
    Check(ids.Contains("spell-queue"), $"catalog mods for build {game.Build}: {string.Join(", ", ids)}");
    var suite = new Installation(game, catalog, downloads, experimental: true);
    await suite.Install(ids, upgrade: true, rollback: null, progress: null, CancellationToken.None);
    var packages = suite.Inspect().Packages;
    foreach (string id in ids)
    {
        var entry = packages[id];
        var selected = catalog.Components.Single(c => c.Id == id).Releases
            .Where(r => r.Supports(game, experimental: true)).MaxBy(r => Versions.Parse(r.Version))!;
        string archive = At(game, $"{Game.DownloadRoot}/{id}-{selected.Version}.zip");
        Check(File.Exists(archive) && Storage.Digest(archive) == selected.Sha256, $"{id} ZIP saved in ENT");
        Check(entry.Enabled && entry.Release.Sha256 == selected.Sha256 &&
            entry.Files.Any(f => f.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && File.Exists(At(game, f.Path))),
            $"{id} {entry.Release.Version} installed");
    }
    Check(game.Loader() is not null, "suite installs BepInEx automatically");
    // Settings: each mod's BepInEx file is found from the [BepInPlugin] GUIDs of its own assemblies.
    foreach (string id in ids)
    {
        var guids = packages[id].Files.Where(f => f.Path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .SelectMany(f => { try { return ModSettings.PluginIds(At(game, f.Path)); } catch (BadImageFormatException) { return []; } })
            .ToArray();
        Check(guids.Length > 0, $"{id} plug-in GUID read from its DLL: {string.Join(", ", guids)}");
        string cfg = At(game, $"BepInEx/config/{guids[0]}.cfg");
        bool existed = File.Exists(cfg);
        if (!existed)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cfg)!);
            File.WriteAllText(cfg, "[Test]\n\n# Setting type: Boolean\n# Default value: true\nEnabled = true\n");
        }
        var found = ModSettings.Files(game, packages[id]).Select(Path.GetFullPath).ToArray();
        Check(found.Contains(Path.GetFullPath(cfg), StringComparer.OrdinalIgnoreCase), $"{id} settings file found");
        // A settings file the release declares under another name (Enhanced Chat: nitari.ent.enhancedchat.cfg) is found too.
        foreach (var declared in packages[id].Release.Configs)
        {
            string other = Path.GetFullPath(At(game, "BepInEx/config/" + declared));
            bool had = File.Exists(other);
            if (!had) File.WriteAllText(other, "[Test]\nEnabled = true\n");
            Check(ModSettings.Files(game, packages[id]).Select(Path.GetFullPath).Contains(other, StringComparer.OrdinalIgnoreCase),
                $"{id} declared settings file {declared} found");
            if (!had) File.Delete(other);
        }
        if (!existed) File.Delete(cfg);
    }
    if (ids.Contains("better-map"))
    {
        string maps = At(game, $"{Game.PluginRoot}/better-map/maps");
        Check(Directory.Exists(maps) && Directory.GetFiles(maps, "*.jpg").Length >= 40 &&
            Directory.GetFiles(maps, "*.jpg").Length == Directory.GetFiles(maps, "*.json").Length, "Better Map zone maps installed");
    }
    if (uninstall)
    {
        const string id = "spell-queue";
        suite.Toggle(id, null, CancellationToken.None);
        Check(!suite.Inspect().Packages[id].Enabled &&
            File.Exists(At(game, ".ent/disabled/spell-queue/SpellQueue.dll")), "Spell Queue disabled");
        suite.Toggle(id, null, CancellationToken.None);
        Check(suite.Inspect().Packages[id].Enabled &&
            File.Exists(At(game, "BepInEx/plugins/ENT/spell-queue/SpellQueue.dll")), "Spell Queue re-enabled");
        suite.Uninstall(null, false, null, CancellationToken.None);
        Check(suite.Inspect().Packages.Count == 0 && game.Loader() is null, "suite uninstalls cleanly");
        Check(!Directory.Exists(At(game, Game.DownloadRoot)) && !Directory.Exists(At(game, ".ent")) &&
            !Directory.Exists(At(game, Game.PluginRoot)), "uninstall leaves no ENT archive or folder behind");
    }
}

// Reading and editing a BepInEx 5 configuration file as ENT's details window does.
static void VerifyModSettings()
{
    string folder = Path.Combine(Path.GetTempPath(), "ent-settings-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        string path = Path.Combine(folder, "ENT.Test.cfg");
        string original = string.Join("\r\n",
            "## Settings file was created by plugin ENT – Test v1.0.0",
            "## Plugin GUID: ENT.Test",
            "",
            "[Guilds]",
            "",
            "## Keeps your character in the guild.",
            "## Second line.",
            "# Setting type: Boolean",
            "# Default value: true",
            "KeepPlayerGuildOnLoad = true",
            "",
            "[Display]",
            "",
            "## Tooltip scale.",
            "# Setting type: Single",
            "# Default value: 1",
            "# Acceptable value range: From 0.5 to 2",
            "Scale = 1",
            "",
            "## Language.",
            "# Setting type: String",
            "# Default value: Auto",
            "# Acceptable values: Auto, English, French",
            "Language = Auto",
            "",
            "## Free text with = sign.",
            "# Setting type: String",
            "# Default value: ",
            "Note Text = a = b",
            "",
            "## Log channels.",
            "# Setting type: LogChannel",
            "# Default value: Warn, Error",
            "# Acceptable values: None, Info, Warn, Error, All",
            "# Multiple values can be set at the same time by separating them with , (e.g. Debug, Warning)",
            "LogChannels = Warn, Error",
            "");
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(original)]);

        var file = ModSettingsFile.Load(path);
        Check(file.Plugin == "ENT – Test v1.0.0" && file.Settings.Count == 5, "settings: plug-in and five settings read");
        Check(file.Settings[4] is { Key: "LogChannels", Value: "Warn, Error", Choices.Length: 0 }, "settings: several-value setting edited as text");
        var keep = file.Settings[0];
        Check(keep is { Section: "Guilds", Key: "KeepPlayerGuildOnLoad", Value: "true", IsBoolean: true, Default: "true" } &&
            keep.Description == "Keeps your character in the guild." + Environment.NewLine + "Second line.", "settings: boolean with description");
        var scale = file.Settings[1];
        Check(scale is { Type: "Single", Min: 0.5, Max: 2 } && scale.Normalize("1,5") == "1.5" &&
            scale.Normalize("3") is null && scale.Normalize("x") is null, "settings: number range and French comma");
        var language = file.Settings[2];
        Check(language.Choices.SequenceEqual(["Auto", "English", "French"]) && language.Normalize("french") == "French" &&
            language.Normalize("German") is null, "settings: fixed values");
        Check(file.Settings[3] is { Key: "Note Text", Value: "a = b" }, "settings: key with a space and value with =");
        Check(keep.Normalize("yes") is null && keep.Normalize("False") == "false", "settings: boolean values");

        // The game may rewrite the file between reading and saving: its other values are kept.
        File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(original.Replace("Language = Auto", "Language = English"))]);
        var written = file.Save(new Dictionary<(string, string), string>
        {
            [("Guilds", "KeepPlayerGuildOnLoad")] = "false",
            [("Display", "Scale")] = "1",
            [("Display", "Language")] = "English"
        });
        var bytes = File.ReadAllBytes(path);
        string saved = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Check(written.Count == 1 && bytes is [0xEF, 0xBB, 0xBF, ..] &&
            saved == original.Replace("KeepPlayerGuildOnLoad = true", "KeepPlayerGuildOnLoad = false").Replace("Language = Auto", "Language = English"),
            "settings: only the changed line is rewritten, BOM, CRLF and the game's own change kept");
        Check(file.Settings[0].Value == "false", "settings: file re-read after saving");

        bool refused = false;
        try { file.Save(new Dictionary<(string, string), string> { [("Display", "Scale")] = "9" }); }
        catch (InvalidDataException) { refused = true; }
        Check(refused && File.ReadAllText(path).Contains("Scale = 1"), "settings: an out-of-range value is refused and nothing is written");
    }
    finally { Directory.Delete(folder, true); }
}

/// <summary>Release URL → bytes for each catalog release whose archive is in distribution/packages.</summary>
static Dictionary<string, byte[]> LocalPackages(Catalog catalog)
{
    var folder = new DirectoryInfo(AppContext.BaseDirectory);
    while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "distribution", "catalog.json")))
        folder = folder.Parent;
    if (folder is null) throw new DirectoryNotFoundException("distribution/catalog.json");
    var packages = Path.Combine(folder.FullName, "distribution", "packages");
    var assets = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    foreach (var component in catalog.Components)
    foreach (var release in component.Releases)
    {
        string archive = Path.Combine(packages, $"{component.Id}-{release.Version}.zip");
        if (File.Exists(archive) && Storage.Digest(archive) == release.Sha256)
            assets[release.Url] = File.ReadAllBytes(archive);
    }
    return assets;
}

static string Latest(Catalog catalog, string id, Game game) => catalog.Components.Single(c => c.Id == id).Releases
    .Where(r => r.Supports(game, experimental: true)).MaxBy(r => Versions.Parse(r.Version))!.Version;

static string LatestBuild(Catalog catalog) => catalog.Components.Where(c => c.Kind == "mod")
    .SelectMany(c => c.Releases).SelectMany(r => r.Builds).Where(b => b != "*").MaxBy(long.Parse) ?? "27121488";

static Game NewGame(string scratch, string name, string build = "27121488")
{
    string apps = Path.Combine(scratch, name, "steamapps");
    string root = Path.Combine(apps, "common", "Erenshor");
    Directory.CreateDirectory(root);
    File.WriteAllText(Path.Combine(apps, "appmanifest_2382520.acf"),
        $"\"AppState\" {{ \"appid\" \"2382520\" \"installdir\" \"Erenshor\" \"buildid\" \"{build}\" }}");
    string ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
    File.Copy(ping, Path.Combine(root, "Erenshor.exe"));
    File.Copy(ping, Path.Combine(root, "UnityPlayer.dll"));
    foreach (string path in new[] { "Erenshor_Data/globalgamemanagers", "Erenshor_Data/Managed/Assembly-CSharp.dll",
        "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll" })
    {
        string full = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, "fixture");
    }
    return Game.Open(root);
}

static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
static string At(Game game, string path) => Path.Combine(game.Root, path);
static void Check(bool success, string label)
{
    if (!success) throw new Exception($"FAIL · {label}");
    Console.WriteLine($"PASS · {label}");
}
static async Task Expect<T>(Func<Task> run, string label) where T : Exception
{
    try { await run(); }
    catch (T) { Check(true, label); return; }
    Check(false, label);
}

internal sealed class TestHttp(Dictionary<string, byte[]> assets) : HttpMessageHandler
{
    public int Requests;
    public bool Offline;
    public bool Truncate;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        if (Offline) throw new HttpRequestException("Offline fixture");
        if (!assets.TryGetValue(request.RequestUri!.AbsoluteUri, out var bytes))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        var body = new ByteArrayContent(Truncate ? bytes[..6] : bytes);
        body.Headers.ContentLength = bytes.Length;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body });
    }
}

