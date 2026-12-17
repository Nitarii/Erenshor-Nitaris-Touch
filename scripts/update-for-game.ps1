<#
.SYNOPSIS
    After an Erenshor update, in one command: check, regenerate, test and (with -Publish) publish the whole ENT suite
    for the new Steam build.
.DESCRIPTION
    1. Reads the Steam build of the installed game. Stops if every mod's newest release already lists it.
    2. scripts/game-diff.ps1 against the last build saved in .local/game-builds: what changed in the game's code,
       and whether a mod uses something that no longer exists (then it stops: that mod needs a code fix).
    3. Quest Helper: new patch version, world data rebaked (mods/quest-helper/tools/update-for-game.ps1, which also
       runs its smoke test alone and with the suite).
    4. Better Map: zone maps regenerated (mods/better-map/tools/generate-maps.ps1); new patch version only if a
       map or its places changed.
    5. scripts/test-suite.ps1: every mod's smoke test, each time with every mod installed.
    6. Better UI: its smoke test with the whole suite on the player's PlayerPrefs (read only), 3840 × 2160.
    7. With -Publish, only when everything passed: new versions with add-mod.ps1, the build added to every other
       mod with add-build.ps1, a VALIDATION.md entry, then commit and push main. The workflow publishes the
       releases and the catalog; players get them with "Update all" in ENT. ENT itself needs no new version.

    Every game launch uses a private copy (scripts/new-test-game.ps1): own saves and PlayerPrefs, Steam app id 480.
    Not automated: the Community Patch camera test needs one click in its window (-Interactive runs it at the end).

    The run's summary is written to .local/update-<build>.txt. A failing step stops the publication but the others
    still run, so one run shows everything that needs a fix.
.EXAMPLE
    scripts/update-for-game.ps1             # everything but publishing; read the summary
.EXAMPLE
    scripts/update-for-game.ps1 -Publish    # same, then publish if all passed
#>
param(
    [switch]$Publish,
    # Run the Community Patch camera test (a game window opens: click it once).
    [switch]$Interactive,
    # Run again after a fix without rebaking Quest Helper and Better Map (keeps the versions already bumped).
    [switch]$SkipBake,
    # Run even when the build is already validated.
    [switch]$Force,
    [string]$GameDir = "F:\Stock Jeux\Steam\steamapps\common\Erenshor"
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $repo
$dotnet = Join-Path $repo '.sdk\dotnet.exe'
$manifest = Join-Path $GameDir '..\..\appmanifest_2382520.acf'
$build = ((Get-Content $manifest) -match '"buildid"' -replace '\D', '') | Select-Object -First 1
if (-not $build) { throw "Steam build not found in $manifest" }
$managed = Join-Path $GameDir 'Erenshor_Data\Managed'
$results = [ordered]@{}
$bumped = @{}
$log = Join-Path $repo ".local\update-$build.txt"
function Step([string]$name, [bool]$ok, [string]$detail = '') {
    $results[$name] = ($(if ($ok) { 'PASS' } else { 'FAIL' }) + $(if ($detail) { "  $detail" } else { '' }))
    Write-Host ""
    Write-Host ("==== {0}: {1}" -f $name, $results[$name]) -ForegroundColor $(if ($ok) { 'Green' } else { 'Red' })
}

# Erenshor must not run from the real folder meanwhile (ENT's own checks refuse it too).
if (Get-Process Erenshor -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$GameDir*" }) { throw 'Close Erenshor first.' }

# ---- 1. Already validated?
$catalog = Get-Content distribution\catalog.json -Raw | ConvertFrom-Json
$waiting = @(foreach ($c in $catalog.components) {
    $r = @($c.releases | Sort-Object { [version]$_.version })[-1]
    if ($build -notin $r.builds) { $c.id }
})
Write-Host "Erenshor build $build. Not validated yet: $(if ($waiting) { $waiting -join ', ' } else { 'none' })"
if (-not $waiting -and -not $Force) { Write-Host 'Everything is already validated for this build.'; return }

# ---- 2. Game code diff against the last saved build.
$archive = Join-Path $repo '.local\game-builds'
New-Item -ItemType Directory $archive -Force | Out-Null
$previous = Get-ChildItem $archive -Directory | Where-Object Name -ne $build | Sort-Object { [long]$_.Name } | Select-Object -Last 1
$oldManaged = if ($previous) { $previous.FullName } else { Join-Path $repo '.local\build-27151748\steamapps\common\Erenshor\Erenshor_Data\Managed' }
if (Test-Path (Join-Path $oldManaged 'Assembly-CSharp.dll')) {
    & (Join-Path $PSScriptRoot 'game-diff.ps1') -Old $oldManaged -New $managed -Report (Join-Path $repo ".local\game-diff-$build.txt") | Out-Null
    Step 'Game code diff' ($LASTEXITCODE -eq 0) "vs $(Split-Path $oldManaged -Leaf), details in .local\game-diff-$build.txt"
} else {
    Step 'Game code diff' $true 'no earlier build saved: skipped'
}
# This build becomes the reference for the next update.
$save = New-Item -ItemType Directory (Join-Path $archive $build) -Force
Copy-Item (Join-Path $managed 'Assembly-CSharp*.dll') $save -Force

function Set-PatchVersion([string]$mod) {
    $files = @(Get-ChildItem "mods\$mod" -Filter *.csproj | Select-Object -First 1) + @(Get-Item "mods\$mod\Plugin.cs")
    $text = [IO.File]::ReadAllText($files[0].FullName)
    if ($text -notmatch '<Version>(\d+)\.(\d+)\.(\d+)</Version>') { throw "No <Version> in $($files[0])" }
    $old = "$($matches[1]).$($matches[2]).$($matches[3])"
    $new = "$($matches[1]).$($matches[2]).$([int]$matches[3] + 1)"
    # Already bumped for this build by an earlier run (-SkipBake): keep it.
    $published = (($catalog.components | Where-Object id -eq $mod).releases | ForEach-Object version)
    if ($old -notin $published) { return $old }
    foreach ($f in $files) {
        $t = [IO.File]::ReadAllText($f.FullName)
        $t = $t.Replace("<Version>$old</Version>", "<Version>$new</Version>") -replace "(Version\s*=\s*`")$([regex]::Escape($old))(`")", "`${1}$new`${2}"
        [IO.File]::WriteAllText($f.FullName, $t, [Text.UTF8Encoding]::new($false))
    }
    return $new
}

# ---- 3. Quest Helper: world data rebaked for this build (always: it records the game's hash).
try {
    $v = Set-PatchVersion 'quest-helper'
    if ($SkipBake) { & mods\quest-helper\tools\update-for-game.ps1 -GameDir $GameDir -SkipBake | Out-Host }
    else { & mods\quest-helper\tools\update-for-game.ps1 -GameDir $GameDir | Out-Host }
    $bumped['quest-helper'] = $v
    Step "Quest Helper $v (world data + smoke alone and in the suite)" $true
} catch { Step 'Quest Helper' $false $_.Exception.Message }

# ---- 4. Better Map: maps regenerated; a new version only when they changed.
try {
    $maps = 'mods\better-map\payload\maps'
    $before = @{}
    Get-ChildItem $maps -File | ForEach-Object { $before[$_.Name] = (Get-FileHash $_.FullName).Hash }
    if (-not $SkipBake) { & mods\better-map\tools\generate-maps.ps1 -GameDir $GameDir | Out-Host }
    $after = @{}
    Get-ChildItem $maps -File | ForEach-Object { $after[$_.Name] = (Get-FileHash $_.FullName).Hash }
    $diff = @($after.Keys | Where-Object { $before[$_] -ne $after[$_] }) + @($before.Keys | Where-Object { -not $after.ContainsKey($_) })
    $current = ([xml](Get-Content mods\better-map\ENT.BetterMap.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $unpublished = $current -notin (($catalog.components | Where-Object id -eq 'better-map').releases | ForEach-Object version)
    if ($diff.Count -gt 0 -or $unpublished) {
        $v = Set-PatchVersion 'better-map'
        & $dotnet build mods\better-map -c Release -nologo -v q | Out-Host
        if ($LASTEXITCODE) { throw 'Better Map build failed' }
        Copy-Item mods\better-map\bin\Release\netstandard2.1\ENT.BetterMap.dll mods\better-map\payload -Force
        $bumped['better-map'] = $v
        Step "Better Map $v (maps)" $true "$($diff.Count) map files changed"
    } else {
        Step 'Better Map (maps)' $true 'unchanged: same version'
    }
} catch { Step 'Better Map' $false $_.Exception.Message }

# ---- 5. Every mod's smoke test with the whole suite (new versions from their payload).
$local = @{}
foreach ($id in $bumped.Keys) { $local[$id] = "mods\$id\payload" }
& (Join-Path $PSScriptRoot 'test-suite.ps1') -Local $local -GameDir $GameDir | Out-Host
Step 'Suite (each mod with all the others)' ($LASTEXITCODE -eq 0) "logs in .local\suite-$build"

# ---- 6. Better UI on the player's own layout.
# Its nameplate checks follow live monsters that wander: one more try before calling it a failure.
$uiError = $null
foreach ($try in 1, 2) {
    try {
        & mods\better-ui\tests\run-smoke.ps1 -Suite -PlayerPrefs -Width 3840 -Height 2160 -GameDir $GameDir -LocalMods @($bumped.Keys) | Out-Null
        $uiError = $null
        break
    } catch {
        $uiError = $_.Exception.Message
        & (Join-Path $PSScriptRoot 'remove-test-game.ps1') -Path (Join-Path ([IO.Path]::GetPathRoot($GameDir)) 'ENT-test-games\ui-smoke-3840')
    }
}
Step 'Better UI (suite, player prefs, 4K)' (-not $uiError) $(if ($uiError) { "$uiError (see mods\better-ui\tests\out-3840-suite\ui-smoke.txt)" } else { '' })

if ($Interactive) {
    try { & mods\community-patch\tests\run-smoke.ps1 -GameDir $GameDir | Out-Host; Step 'Community Patch camera (real input)' $true }
    catch { Step 'Community Patch camera (real input)' $false $_.Exception.Message }
}

$allOk = -not ($results.Values | Where-Object { $_ -like 'FAIL*' })
$text = @("ENT suite on Erenshor build $build · $(Get-Date -Format 'yyyy-MM-dd HH:mm')") + @($results.GetEnumerator() | ForEach-Object { "  $($_.Key): $($_.Value)" })
$text | Set-Content $log -Encoding utf8
Write-Host ""
$text | ForEach-Object { Write-Host $_ }
if (-not $allOk) { Write-Host "`nNot published: fix the failures above (then run again with -SkipBake)." -ForegroundColor Red; exit 1 }
if (-not $Publish) { Write-Host "`nAll passed. Publish with: scripts/update-for-game.ps1 -Publish -SkipBake" -ForegroundColor Green; return }

# ---- 7. Publish.
function Invoke-Git { & git @args; if ($LASTEXITCODE) { throw "git $($args -join ' ') failed" } }
Invoke-Git fetch -q
if ((& git rev-list --count 'HEAD..origin/main') -ne '0') { throw 'origin/main has new commits: pull first.' }
$notes = @{
    'quest-helper' = @("Données du monde régénérées pour le build Steam $build : personnages, accès, butin et marchands.", "World data rebuilt for Steam build ${build}: characters, entrances, loot and vendors.")
    'better-map'   = @("Cartes et repères des zones régénérés pour le build Steam $build.", "Zone maps and markers rebuilt for Steam build $build.")
}
foreach ($id in $bumped.Keys) {
    $extra = if ($id -eq 'quest-helper') { @('-Configs', 'nitari.ent.quest-helper.cfg') } else { @() }
    & (Join-Path $PSScriptRoot 'add-mod.ps1') -Id $id -Version $bumped[$id] -Payload "mods\$id\payload" -Builds $build -NotesFr $notes[$id][0] -NotesEn $notes[$id][1] -DotNet $dotnet @extra
}
& (Join-Path $PSScriptRoot 'add-build.ps1') -Build $build -Except @($bumped.Keys)

# Mod Menu checks the in-game warnings against the catalog, which now lists the build.
& (Join-Path $PSScriptRoot 'test-suite.ps1') -Scenarios mod-menu -GameDir $GameDir | Out-Host
if ($LASTEXITCODE) {
    Invoke-Git checkout -- distribution
    Get-ChildItem distribution\packages -File | Where-Object { -not (& git ls-files $_.FullName) } | Remove-Item
    Step 'Mod Menu (warnings with the updated catalog)' $false 'catalog changes undone, nothing pushed'
    exit 1
}
Step 'Mod Menu (warnings with the updated catalog)' $true

$entry = @("", "## Steam $build · $((Get-Date).ToString('d MMMM yyyy', [Globalization.CultureInfo]'fr-FR'))", "", "Validé par ``scripts/update-for-game.ps1`` sur une copie isolée du jeu (sauvegardes et PlayerPrefs à part, identifiant Steam 480) :", "") +
    @($results.GetEnumerator() | ForEach-Object { "- $($_.Key) : $($_.Value)" })
$validation = [IO.File]::ReadAllText((Join-Path $repo 'VALIDATION.md'))
$cut = $validation.IndexOf("`n## ")
$validation = $validation.Substring(0, $cut) + "`n" + ($entry -join "`n").TrimStart("`n") + "`n" + $validation.Substring($cut)
[IO.File]::WriteAllText((Join-Path $repo 'VALIDATION.md'), $validation, [Text.UTF8Encoding]::new($false))

Invoke-Git add distribution VALIDATION.md
$versions = ($bumped.GetEnumerator() | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ', '
Invoke-Git commit -q -m "Validate the ENT suite on Erenshor build $build$(if ($versions) { ": $versions" })"
Invoke-Git push -q
Write-Host "`nPushed. The 'Publish ENT and catalog' workflow publishes the releases and the catalog; ENT offers them after Refresh." -ForegroundColor Green
