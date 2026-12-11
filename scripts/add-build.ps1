<#
.SYNOPSIS
    After an Erenshor update: declares the new Steam build for the newest release of each mod (and BepInEx) once
    it has been tested on that build. No new mod version, no ENT rebuild.
.DESCRIPTION
    ENT installs and updates only releases whose "builds" list the player's Steam build. After a game update every
    installed mod shows "Not validated for this build" and newer versions wait. This script adds the build to the
    newest release of the given components (all by default) in distribution/catalog.json and in their
    distribution/packages/<id>-<version>.json, then validates the catalog.

    Test first, on an isolated copy of the updated game (never the player's saves or Steam app id):
      mods/better-ui/tests/run-smoke.ps1 -Suite         (every catalog mod together)
      mods/mod-menu/tests/run-smoke.ps1
    A mod that needs code or data changes gets a new version with add-mod.ps1 instead (-Builds <build>), and is
    left out here with -Except.

    Then push main: the catalog is published and ENT offers the waiting updates with "Update all".
.EXAMPLE
    scripts/add-build.ps1 -Build 27265121
.EXAMPLE
    scripts/add-build.ps1 -Build 27265121 -Except quest-helper,better-map
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+$')][string]$Build,
    [string[]]$Ids,
    [string[]]$Except = @()
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$catalogPath = Join-Path $repo 'distribution\catalog.json'
$dotnet = Join-Path $repo '.sdk\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }

function Write-Json($value, $path) {
    $text = ($value | ConvertTo-Json -Depth 20) -replace "`r`n", "`n"
    [IO.File]::WriteAllText($path, $text + "`n", [Text.UTF8Encoding]::new($false))
}

$catalog = Get-Content -Raw -LiteralPath $catalogPath | ConvertFrom-Json -AsHashtable
$done = @()
foreach ($component in $catalog.components) {
    $id = $component.id
    if ($Ids -and $id -notin $Ids) { continue }
    if ($id -in $Except) { continue }
    $newest = $component.releases | Sort-Object { [version]$_.version } -Descending | Select-Object -First 1
    if (-not $newest -or $newest.builds -contains '*' -or $newest.builds -contains $Build) { continue }
    $newest.builds = @($newest.builds) + $Build
    $release = Join-Path $repo "distribution\packages\$id-$($newest.version).json"
    if (Test-Path $release) {
        $json = Get-Content -Raw -LiteralPath $release | ConvertFrom-Json -AsHashtable
        $json.builds = @($json.builds) + $Build | Select-Object -Unique
        Write-Json $json $release
    }
    $done += "$id $($newest.version)"
}
if (-not $done) { Write-Host "Nothing to change: build $Build is already listed."; return }
Write-Json $catalog $catalogPath
& $dotnet run --project (Join-Path $repo 'tests\Tests\Tests.csproj') -c Release -- validate $catalogPath | Out-Host
if ($LASTEXITCODE) { throw 'The catalog is not valid.' }
Write-Host "Build $Build added to: $($done -join ', ')."
Write-Host "Push main to publish the catalog."
