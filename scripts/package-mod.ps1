[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[a-z][a-z0-9-]{0,59}$')][string] $Id,
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+(\.\d+)?$')][string] $Version,
    [Parameter(Mandatory)][string] $Payload,
    [string] $ThunderstoreMetadata,
    [string] $Output = 'artifacts/mods'
)

$ErrorActionPreference = 'Stop'
if ($Id -eq 'bepinex') { throw 'Réservé au chargeur.' }
$payloadPath = (Resolve-Path -LiteralPath $Payload).Path
$out = (New-Item -ItemType Directory -Force $Output).FullName
if ($out.StartsWith($payloadPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase) -or
    $out -eq $payloadPath) { throw 'Le dossier de sortie doit être extérieur au paquet.' }

function Assert-Payload([string] $Root) {
    $items = @(Get-Item -LiteralPath $Root -Force) + @(Get-ChildItem -LiteralPath $Root -Recurse -Force)
    if ($items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) {
        throw 'Les liens et jonctions ne sont pas acceptés.'
    }
}
Assert-Payload $payloadPath
if (!(Get-ChildItem -LiteralPath $payloadPath -Recurse -File -Filter '*.dll' | Select-Object -First 1)) {
    throw 'Au moins un assembly de plug-in est requis.'
}

function Write-Zip([string] $Source, [string] $Name) {
    $zip = Join-Path $out $Name
    [IO.Compression.ZipFile]::CreateFromDirectory($Source, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
    $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $Name" | Set-Content -LiteralPath "$zip.sha256" -Encoding utf8NoBOM
    Write-Output $zip
}

Write-Zip $payloadPath "$Id-$Version.zip"

if ($ThunderstoreMetadata) {
    $meta = (Resolve-Path -LiteralPath $ThunderstoreMetadata).Path
    Assert-Payload $meta
    $manifestPath = Join-Path $meta 'manifest.json'
    $manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json
    if ($manifest.name -cnotmatch '^[a-zA-Z0-9_]+$' -or
        $Version -cnotmatch '^\d+\.\d+\.\d+$' -or $manifest.version_number -ne $Version -or
        $manifest.description.Length -gt 250 -or $null -eq $manifest.dependencies -or
        ![IO.File]::Exists((Join-Path $meta 'README.md'))) {
        throw 'Métadonnées Thunderstore invalides.'
    }
    $icon = [IO.File]::ReadAllBytes((Join-Path $meta 'icon.png'))
    if ($icon.Length -lt 24 -or [Convert]::ToHexString($icon[0..7]) -ne '89504E470D0A1A0A' -or
        [Convert]::ToHexString($icon[16..23]) -ne '0000010000000100') {
        throw 'Le fichier icon.png doit être un PNG de 256 × 256 pixels.'
    }

    $work = Join-Path $out ('.thunderstore-' + [Guid]::NewGuid().ToString('N'))
    try {
        $plugins = Join-Path $work "BepInEx/plugins/$Id"
        [IO.Directory]::CreateDirectory($plugins) | Out-Null
        foreach ($file in (Get-ChildItem -LiteralPath $payloadPath -Force)) {
            Copy-Item -LiteralPath $file.FullName -Destination $plugins -Recurse
        }
        foreach ($name in @('manifest.json', 'README.md', 'icon.png', 'CHANGELOG.md')) {
            $entry = Join-Path $meta $name
            if (Test-Path -LiteralPath $entry -PathType Leaf) {
                Copy-Item -LiteralPath $entry -Destination $work
            }
        }
        Write-Zip $work "$Id-$Version-thunderstore.zip"
    } finally {
        if (Test-Path -LiteralPath $work) {
            $resolved = (Resolve-Path -LiteralPath $work).Path
            if ((Split-Path $resolved) -eq $out -and (Split-Path -Leaf $resolved) -like '.thunderstore-*') {
                Remove-Item -LiteralPath $resolved -Recurse -Force
            }
        }
    }
}
