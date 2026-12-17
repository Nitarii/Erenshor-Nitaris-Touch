<#
.SYNOPSIS
    Runs each mod's in-game smoke test with EVERY catalog mod installed, on a private copy of the game.
.DESCRIPTION
    One game launch per scenario, in a copy made by scripts/new-test-game.ps1 (its own saves and PlayerPrefs,
    Steam app id 480: never the player's character or achievements), with BepInEx 5 from the catalog and its
    default entrypoint, as players have it. Each launch holds the newest release of every catalog mod (its ZIP
    from distribution/packages, SHA-256 checked) or a local build given with -Local, plus one smoke probe.

    Better UI is not in here: run mods/better-ui/tests/run-smoke.ps1 -Suite -PlayerPrefs (a fresh profile makes
    it fail checks on every build). The Community Patch camera test needs a click in its window:
    mods/community-patch/tests/run-smoke.ps1.

    Prints one line per scenario and writes the logs to .local/suite-<build>/<scenario>. Exit code = failures.
.EXAMPLE
    scripts/test-suite.ps1
.EXAMPLE
    scripts/test-suite.ps1 -Local @{ 'quest-helper' = 'mods/quest-helper/payload' } -Scenarios quest-helper,mod-menu
#>
param(
    # mod-menu is not in the default list: it needs the catalog to list the build (see below).
    [string[]]$Scenarios = @('quest-helper', 'better-map', 'enhanced-chat', 'spell-queue', 'floating-text', 'community-patch',
        'better-inventory', 'buff-debuff-tooltips'),
    # Mod id = folder whose files go into BepInEx/plugins/ENT/<id> instead of the catalog ZIP.
    [hashtable]$Local = @{},
    [string]$GameDir = "F:\Stock Jeux\Steam\steamapps\common\Erenshor",
    [int]$TimeoutSeconds = 300
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$build = ((Get-Content (Join-Path $GameDir '..\..\appmanifest_2382520.acf') -ErrorAction SilentlyContinue) -match '"buildid"' -replace '\D', '') | Select-Object -First 1
if (-not $build) { $build = 'unknown' }
$catalog = Get-Content (Join-Path $repo 'distribution\catalog.json') -Raw | ConvertFrom-Json
$latest = @{}
foreach ($c in $catalog.components) { $latest[$c.id] = @($c.releases | Sort-Object { [version]$_.version })[-1] }
$reports = Join-Path $repo ".local\suite-$build"
New-Item -ItemType Directory $reports -Force | Out-Null

# Loader from the catalog (downloaded once into .local).
$loaderZip = Join-Path $repo ".local\BepInEx-$($latest.bepinex.version).zip"
if (-not (Test-Path $loaderZip) -or (Get-FileHash $loaderZip).Hash -ne $latest.bepinex.sha256) {
    Invoke-WebRequest $latest.bepinex.url -OutFile $loaderZip -Headers @{ 'User-Agent' = 'ENT-tests' }
    if ((Get-FileHash $loaderZip).Hash -ne $latest.bepinex.sha256) { throw 'BepInEx: SHA-256 mismatch' }
}

# Where each scenario's probe is built, and which file. The probes are built against the installed game.
$dotnet = Join-Path $repo '.sdk\dotnet.exe'
$probes = [ordered]@{
    'quest-helper'         = @('mods\quest-helper\tests', 'ENT.QuestHelperSmoke.dll')
    'better-map'           = @('mods\better-map\tests', 'ENT.MapSmoke.dll')
    'enhanced-chat'        = @('mods\enhanced-chat\tests', 'ENT.ChatSmoke.dll')
    'spell-queue'          = @('mods\SpellQueue\tests', 'ENT.SpellQueueSmoke.dll')
    'floating-text'        = @('mods\floating-text\tests', 'ENT.FloatingTextSmoke.dll')
    'community-patch'      = @('mods\community-patch\tests', 'ENT.CommunityPatchSmoke.dll')
    'better-inventory'     = @('mods\better-inventory\tests', 'ENT.InventorySmoke.dll')
    'buff-debuff-tooltips' = @('.local\buff-runtime', 'ENT.TooltipProbe.dll')
}

$failures = 0
$summary = [System.Collections.Generic.List[string]]::new()
foreach ($id in $Scenarios) {
    if ($id -eq 'mod-menu') {
        # Its own runner fakes ENT's receipt and data folder. It expects the catalog to list the build already:
        # update-for-game.ps1 runs it after add-build.ps1, before pushing.
        try {
            & (Join-Path $repo 'mods\mod-menu\tests\run-smoke.ps1') -GameDir $GameDir -Build $build | Out-Null
            $summary.Add(("{0,-22} PASS" -f $id))
        } catch { $failures++; $summary.Add(("{0,-22} FAIL  {1}" -f $id, $_.Exception.Message)) }
        continue
    }
    $dir, $file = $probes[$id]
    $project = Get-ChildItem (Join-Path $repo $dir) -Filter *.csproj -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($project) {
        # An apostrophe in ErenshorDir breaks these projects: the game folder has none.
        & $dotnet build $project.FullName -c Release -nologo -v q "-p:ErenshorDir=$GameDir" | Out-Null
    }
    $probe = Get-ChildItem (Join-Path $repo $dir) -Recurse -Filter $file -ErrorAction SilentlyContinue | Where-Object FullName -match '\\bin\\Release\\' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $probe) { $summary.Add("{0,-22} SKIPPED (no probe {1})" -f $id, $file); continue }

    Write-Host ">>> $id"
    $work = & (Join-Path $PSScriptRoot 'new-test-game.ps1') -Name "suite-$id" -GameDir $GameDir
    try {
        Expand-Archive -LiteralPath $loaderZip -DestinationPath $work -Force
        $plugins = Join-Path $work 'BepInEx\plugins'
        New-Item -ItemType Directory (Join-Path $plugins 'Smoke') -Force | Out-Null
        Copy-Item $probe.FullName (Join-Path $plugins 'Smoke')
        foreach ($c in $catalog.components | Where-Object kind -eq mod) {
            $dest = Join-Path $plugins "ENT\$($c.id)"
            New-Item -ItemType Directory $dest -Force | Out-Null
            if ($Local.ContainsKey($c.id)) {
                $src = $Local[$c.id]; if (-not [IO.Path]::IsPathRooted($src)) { $src = Join-Path $repo $src }
                Copy-Item (Join-Path $src '*') $dest -Recurse
                continue
            }
            $r = $latest[$c.id]
            $zip = Join-Path $repo "distribution\packages\$($c.id)-$($r.version).zip"
            if ((Get-FileHash $zip).Hash -ne $r.sha256) { throw "SHA-256 mismatch: $zip" }
            Expand-Archive -LiteralPath $zip -DestinationPath $dest -Force
        }
        $config = New-Item -ItemType Directory (Join-Path $work 'BepInEx\config') -Force
        "[Preloader.Entrypoint]`nAssembly = UnityEngine.CoreModule.dll`nType = Application`nMethod = .cctor`n`n[Chainloader]`nHideManagerGameObject = true" |
            Set-Content (Join-Path $config 'BepInEx.cfg') -Encoding utf8
        "[Compatibility]`nCheckOnline = false" | Set-Content (Join-Path $config 'nitari.ent.mod-menu.cfg') -Encoding utf8
        $env:ENT_MENU_BUILD = $build
        $env:ENT_MAP_ZONES = 'Stowaway,Glowmere,Azure'
        $env:ENT_CP_TAB = '1'
        $gameArgs = @('-batchmode', '-screen-width', '1920', '-screen-height', '1080', '-logFile', ('"' + (Join-Path $work 'player.log') + '"'))
        if ($id -eq 'spell-queue') { $gameArgs += '-nographics' }
        $game = Start-Process -FilePath (Join-Path $work 'Erenshor.exe') -ArgumentList $gameArgs -WorkingDirectory $work -WindowStyle Hidden -PassThru
        # Some probes (chat, tooltips) report and leave the game running: close it once a final result is written.
        $final = 'RESULT: |SMOKE PASSED|SMOKE FAILED|Tooltip validation\] (PASS|FAIL):'
        $timedOut = $true
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while ($clock.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
            if ($game.WaitForExit(2000)) { $timedOut = $false; break }
            $written = @(Get-ChildItem (Join-Path $work 'BepInEx') -Filter '*.txt' -ErrorAction SilentlyContinue) + @(Get-Item (Join-Path $work 'BepInEx\LogOutput.log') -ErrorAction SilentlyContinue)
            if ($written -and (Select-String -Path $written.FullName -Pattern $final -Quiet -ErrorAction SilentlyContinue)) {
                if (-not $game.WaitForExit(5000)) { $game.Kill(); $game.WaitForExit() }
                $timedOut = $false
                break
            }
        }
        if ($timedOut) { $game.Kill(); $game.WaitForExit() }

        $dest = Join-Path $reports $id
        Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
        New-Item -ItemType Directory $dest | Out-Null
        Copy-Item (Join-Path $work 'BepInEx\*.txt'), (Join-Path $work 'BepInEx\LogOutput.log') $dest -ErrorAction SilentlyContinue
        $log = Join-Path $dest 'LogOutput.log'
        $text = (Get-ChildItem $dest -Filter '*smoke*.txt' | Get-Content) + @(if (Test-Path $log) { Get-Content $log })
        $pass = ($text -match 'RESULT: PASS|SMOKE PASSED|\] PASS:').Count -gt 0
        $fail = ($text -match 'RESULT: FAIL|SMOKE FAILED|\] FAIL:').Count -gt 0
        $errors = @($text -match 'MissingMethodException|MissingFieldException|TypeLoadException|\[Fatal')
        $ok = $pass -and -not $fail -and -not $timedOut -and $errors.Count -eq 0
        if (-not $ok) { $failures++ }
        $why = @(@($text -match '^\s*FAIL|\] FAIL') | Select-Object -First 3) + @($errors | Select-Object -First 2)
        $summary.Add(("{0,-22} {1}{2}" -f $id, $(if ($ok) { 'PASS' } elseif ($timedOut) { 'TIMEOUT' } else { 'FAIL' }), $(if (-not $ok -and $why) { '  ' + ($why -join ' | ') } else { '' })))
    } finally {
        & (Join-Path $PSScriptRoot 'remove-test-game.ps1') -Path $work
    }
}
Write-Host ""
Write-Host "Suite on build $build (logs in $reports):"
$summary | ForEach-Object { Write-Host "  $_" }
exit $failures
