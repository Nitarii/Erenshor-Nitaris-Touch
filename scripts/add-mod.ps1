<#
.SYNOPSIS
Adds a mod, or a new version of a mod, to the ENT catalog. No ENT rebuild is needed.

.DESCRIPTION
Packs the compiled payload (or takes a ready ZIP), copies it to distribution/packages, writes its release
JSON, adds the release to distribution/catalog.json (creating the mod entry the first time) and validates
the catalog. Optionally copies a 256 × 256 PNG logo to site/assets/logos/<id>.png.

Then commit and push main: the "Publish ENT and catalog" workflow creates the mod's GitHub release and
publishes the catalog. Installed ENT versions show the mod at their next start or after "Refresh".

.EXAMPLE
# New mod
./scripts/add-mod.ps1 -Id loot-filter -Version 1.0.0 -Payload mods/loot-filter/payload `
    -Name 'ENT – Loot Filter' -DescriptionFr 'Filtre le butin.' -DescriptionEn 'Filters loot.' `
    -NotesFr 'Première version.' -NotesEn 'First release.' -Builds 27151748 -Logo .\loot-filter.png

.EXAMPLE
# New version of an existing mod (name, description, builds and channel are reused)
./scripts/add-mod.ps1 -Id spell-queue -Version 1.0.3 -Payload mods/spell-queue/payload `
    -NotesFr 'Correctifs.' -NotesEn 'Fixes.'
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9-]{0,59}$')][string] $Id,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(\.\d+)?$')][string] $Version,
    # Folder with the files to install in BepInEx/plugins/ENT/<id> (packed into a ZIP), or a ready ZIP.
    [string] $Payload,
    [string] $Zip,
    [Parameter(Mandatory)][string] $NotesFr,
    [Parameter(Mandatory)][string] $NotesEn,
    # Required for a new mod; reused from the catalog otherwise.
    [string] $Name,
    [string] $DescriptionFr,
    [string] $DescriptionEn,
    [string] $Author,
    [string] $Icon,
    [string] $License,
    [string] $Homepage,
    [string[]] $Builds,
    [ValidateSet('stable', 'experimental')][string] $Channel,
    # Detected from the ZIP's .NET assemblies when omitted.
    [string[]] $Assemblies,
    # Settings files the mod owns (names must look like nitari.ent.*.cfg).
    [string[]] $Configs = @(),
    [string] $Logo,
    [string] $DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$repository = 'Nitarii/Erenshor-Nitaris-Touch'
$root = Split-Path $PSScriptRoot
if ($Id -eq 'bepinex') { throw 'Réservé au chargeur / Reserved for the loader.' }
if ([bool]$Payload -eq [bool]$Zip) { throw 'Indiquez -Payload ou -Zip / Give -Payload or -Zip.' }

$packages = Join-Path $root 'distribution/packages'
$catalogPath = Join-Path $root 'distribution/catalog.json'
$archive = Join-Path $packages "$Id-$Version.zip"
if (Test-Path -LiteralPath $archive) { throw "Existe déjà / Already exists: $archive" }

$catalog = Get-Content -Raw -LiteralPath $catalogPath | ConvertFrom-Json -AsHashtable
$component = $catalog.components | Where-Object { $_.id -eq $Id } | Select-Object -First 1
$previous = $component ? ($component.releases | Sort-Object { [version]$_.version } | Select-Object -Last 1) : $null
if ($component -and ($component.releases | Where-Object { [version]$_.version -eq [version]$Version })) {
    throw "Version déjà au catalogue / Version already in the catalog: $Id $Version"
}
if (!$component -and (!$Name -or !$DescriptionFr -or !$DescriptionEn -or !$Builds)) {
    throw 'Nouveau mod : -Name, -DescriptionFr, -DescriptionEn et -Builds sont requis / New mod: -Name, -DescriptionFr, -DescriptionEn and -Builds are required.'
}

# 1. The archive.
if ($Payload) {
    $made = & (Join-Path $PSScriptRoot 'package-mod.ps1') -Id $Id -Version $Version -Payload $Payload -Output $packages
    Remove-Item -LiteralPath "$archive.sha256" -ErrorAction SilentlyContinue
    if (!(Test-Path -LiteralPath $archive)) { throw "ZIP non créé / ZIP not created: $made" }
} else {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $Zip).Path -Destination $archive
}
$sha = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()

# 2. The .NET assemblies ENT checks at install time.
if (!$Assemblies) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $work = Join-Path ([IO.Path]::GetTempPath()) ('ent-add-mod-' + [guid]::NewGuid().ToString('N'))
    try {
        [IO.Compression.ZipFile]::ExtractToDirectory($archive, $work)
        $Assemblies = @(Get-ChildItem -LiteralPath $work -Recurse -File -Filter '*.dll' | ForEach-Object {
            try { [Reflection.AssemblyName]::GetAssemblyName($_.FullName).Name } catch [BadImageFormatException] { }
        } | Sort-Object -Unique)
    } finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
    if (!$Assemblies) { throw 'Aucun assembly .NET dans le ZIP / No .NET assembly in the ZIP.' }
}

# 3. The release, in the same shape as the catalog entries.
$release = [ordered]@{
    version = $Version
    url = "https://github.com/$repository/releases/download/mod-$Id-v$Version/$Id-$Version.zip"
    sha256 = $sha
    channel = $Channel ? $Channel : ($previous ? $previous.channel : 'stable')
    builds = @($Builds ? $Builds : $previous.builds)
    dependencies = @($previous ? $previous.dependencies : @([ordered]@{ id = 'bepinex'; min = '5.4.23.5'; before = '6.0.0' }))
    conflicts = @($previous ? $previous.conflicts : @())
    format = 'plugin-zip'
    assemblies = @($Assemblies)
    configs = @($Configs)
    notes = [ordered]@{ fr = $NotesFr; en = $NotesEn }
}
$release | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $packages "$Id-$Version.json") -Encoding utf8NoBOM

if ($component) {
    foreach ($field in 'name', 'author', 'icon', 'license', 'homepage') {
        $value = Get-Variable -Name $field -ValueOnly
        if ($value) { $component[$field] = $value }
    }
    if ($DescriptionFr) { $component.description.fr = $DescriptionFr }
    if ($DescriptionEn) { $component.description.en = $DescriptionEn }
    $component.releases = @($component.releases) + $release
} else {
    $catalog.components = @($catalog.components) + [ordered]@{
        id = $Id
        name = $Name
        author = $Author ? $Author : 'Nitari'
        icon = $Icon ? $Icon : 'puzzle'
        kind = 'mod'
        homepage = $Homepage ? $Homepage : $null
        license = $License ? $License : 'LicenseRef-Nitari'
        description = [ordered]@{ fr = $DescriptionFr; en = $DescriptionEn }
        releases = @($release)
    }
}
$catalog | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $catalogPath -Encoding utf8NoBOM

# 4. Optional logo: one PNG serves ENT (downloaded from the website) and the website.
if ($Logo) {
    $bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Logo).Path)
    if ($bytes.Length -lt 24 -or [Convert]::ToHexString($bytes[0..7]) -ne '89504E470D0A1A0A') { throw 'Le logo doit être un PNG / The logo must be a PNG.' }
    $target = Join-Path $root "site/assets/logos/$Id.png"
    # The logo may already be in place (built by scripts/build-logos.ps1).
    if ((Resolve-Path -LiteralPath $Logo).Path -ne [IO.Path]::GetFullPath($target)) { Copy-Item -LiteralPath $Logo -Destination $target -Force }
}

# 5. Same validation as ENT, then a package check.
Push-Location $root
try {
    & $DotNet run --project tests/Tests/Tests.csproj -c Release -- validate distribution/catalog.json
    if ($LASTEXITCODE) { throw 'Catalogue invalide / Invalid catalog.' }
} finally { Pop-Location }

Write-Host ''
Write-Host "Ajouté / Added: $Id $Version · SHA-256 $sha · assemblies: $($Assemblies -join ', ')"
Write-Host 'Ensuite / Next:'
Write-Host "  git add distribution site/assets/logos; git commit -m 'Publish $Id $Version'; git push"
Write-Host '  The workflow publishes the mod release and the catalog. ENT shows it after Refresh — no new ENT version.'
