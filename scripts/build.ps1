[CmdletBinding()]
param(
    [string] $DotNet = 'dotnet',
    [string] $BepInExZip,
    [switch] $DownloadFixture
)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    if ($DownloadFixture) {
        New-Item -ItemType Directory -Force .local | Out-Null
        $BepInExZip = '.local/bepinex-test.zip'
        & $DotNet run --project tests/Tests/Tests.csproj -c Release -- download $BepInExZip
        if ($LASTEXITCODE) { throw 'Téléchargement de BepInEx impossible.' }
    }
    & $DotNet run --project tests/Tests/Tests.csproj -c Release -- validate distribution/catalog.json
    if ($LASTEXITCODE) { throw 'Catalogue invalide.' }
    if ($BepInExZip) {
        & $DotNet run --project tests/Tests/Tests.csproj -c Release --no-build -- $BepInExZip
        if ($LASTEXITCODE) { throw 'Échec des tests ENT.' }
    }
    $publish = @('publish', 'src/ENT/ENT.csproj', '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:EnableCompressionInSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:DebugType=none', '-o', 'artifacts')
    & $DotNet @publish
    if ($LASTEXITCODE) { throw 'Échec de compilation.' }

    $hash = (Get-FileHash -LiteralPath 'artifacts/ENT.exe' -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  ENT.exe" | Set-Content -LiteralPath 'artifacts/ENT.exe.sha256' -Encoding utf8NoBOM
    Copy-Item -LiteralPath distribution/THIRD-PARTY-NOTICES.txt -Destination artifacts/
} finally { Pop-Location }
