<#
.SYNOPSIS
    Builds a private copy of Erenshor for automated tests that can never touch the player's saves.
.DESCRIPTION
    Unity keeps saves and settings under the game's company name: %USERPROFILE%\AppData\LocalLow\Burgee Media\Erenshor
    (character slots, Sims, guilds, backups) and HKCU\Software\Burgee Media\Erenshor (PlayerPrefs). A copy that only
    links Erenshor_Data shares them, and a test that loads a character rewrites the real player's save.

    This copy gets its own globalgamemanagers with the company name changed to "ENTSmokeTest" (same length, so
    nothing else moves): its saves go to LocalLow\ENTSmokeTest\Erenshor and its PlayerPrefs to
    HKCU\Software\ENTSmokeTest. Every other data file is a hard link (no space used), so the copy must be on the
    game's drive; nothing in the copy may write into Erenshor_Data. steam_appid.txt is 480, never Erenshor's id.

    The test plugin should still refuse to run if Application.persistentDataPath contains "Burgee Media".
.OUTPUTS
    The copy's folder. BepInEx is not installed: copy BepInEx\core and plugins yourself.
.EXAMPLE
    $work = & scripts/new-test-game.ps1 -Name quest-smoke
#>
param(
    [Parameter(Mandatory)][string]$Name,
    [string]$GameDir = "F:\Stock Jeux\Steam\steamapps\common\Erenshor",
    [switch]$CopyPlayerPrefs
)
$ErrorActionPreference = 'Stop'
$Company = "Burgee Media"
$TestCompany = "ENTSmokeTest"

$data = Join-Path $GameDir "Erenshor_Data"
$root = Join-Path ([IO.Path]::GetPathRoot($GameDir)) "ENT-test-games"
$work = Join-Path $root $Name
if ($Name -notmatch '^[A-Za-z0-9._-]+$') { throw "Name: letters, digits, . _ - only" }

& (Join-Path $PSScriptRoot "remove-test-game.ps1") -Path $work
New-Item -ItemType Directory (Join-Path $work "Erenshor_Data") -Force | Out-Null

foreach ($entry in Get-ChildItem $data) {
    $target = Join-Path $work "Erenshor_Data\$($entry.Name)"
    if ($entry.Name -eq "globalgamemanagers") { continue }
    if ($entry.PSIsContainer) { New-Item -ItemType Junction -Path $target -Target $entry.FullName | Out-Null }
    else { New-Item -ItemType HardLink -Path $target -Target $entry.FullName | Out-Null }
}

# The company name is a length-prefixed string in PlayerSettings; it must be found exactly once.
$bytes = [IO.File]::ReadAllBytes((Join-Path $data "globalgamemanagers"))
$latin = [Text.Encoding]::Latin1
$text = $latin.GetString($bytes)
$needle = $latin.GetString([BitConverter]::GetBytes([int]$Company.Length)) + $Company
$found = @()
for ($i = $text.IndexOf($needle, [StringComparison]::Ordinal); $i -ge 0; $i = $text.IndexOf($needle, $i + 1, [StringComparison]::Ordinal)) { $found += $i }
if ($found.Count -ne 1) { throw "Company name found $($found.Count) times in globalgamemanagers: the game changed, update this script" }
[Text.Encoding]::UTF8.GetBytes($TestCompany).CopyTo($bytes, $found[0] + 4)
[IO.File]::WriteAllBytes((Join-Path $work "Erenshor_Data\globalgamemanagers"), $bytes)

New-Item -ItemType Junction -Path (Join-Path $work "MonoBleedingEdge") -Target (Join-Path $GameDir "MonoBleedingEdge") | Out-Null
foreach ($file in "Erenshor.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe", "winhttp.dll", "doorstop_config.ini", ".doorstop_version") {
    $source = Join-Path $GameDir $file
    if (Test-Path $source) { Copy-Item $source $work }
}
# Never Erenshor's Steam app id: it would unlock the player's achievements.
Set-Content (Join-Path $work "steam_appid.txt") "480" -NoNewline

# The copy's own PlayerPrefs start empty, or as a copy of the player's (read only) to reproduce their interface.
$testKey = "HKCU\Software\$TestCompany\Erenshor"
& reg.exe delete $testKey /f 2>$null | Out-Null
if ($CopyPlayerPrefs) {
    $export = Join-Path ([IO.Path]::GetTempPath()) "ent-test-prefs-$Name.reg"
    & reg.exe export "HKCU\Software\$Company\Erenshor" $export /y | Out-Null
    if ($LASTEXITCODE) { throw "Could not read the player's PlayerPrefs" }
    $text = [IO.File]::ReadAllText($export)
    $text = $text.Replace("[HKEY_CURRENT_USER\Software\$Company\Erenshor]", "[HKEY_CURRENT_USER\Software\$TestCompany\Erenshor]")
    if ($text.Contains("\$Company\")) { throw "Unexpected PlayerPrefs export" }
    [IO.File]::WriteAllText($export, $text, [Text.Encoding]::Unicode)
    & reg.exe import $export 2>$null | Out-Null
    Remove-Item $export
    if ($LASTEXITCODE) { throw "Could not copy the PlayerPrefs" }
}
$work
