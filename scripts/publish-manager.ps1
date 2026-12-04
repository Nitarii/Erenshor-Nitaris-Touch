[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Tag,
    [switch] $CreateTag
)

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    if ($Tag -cnotmatch '^ent-v(\d+\.\d+\.\d+)$') { throw "Tag invalide : $Tag" }
    $version = $Matches[1]
    $exe = Get-Item -LiteralPath artifacts/ENT.exe
    $binaryVersion = $exe.VersionInfo.FileVersion -replace '\.0$', ''
    if ($binaryVersion -ne $version) { throw "ENT.exe $binaryVersion ne correspond pas au tag $Tag" }
    gh release view $Tag --json tagName --repo 'Nitarii/Erenshor-Nitaris-Touch' 2>$null
    if ($LASTEXITCODE -eq 0) { throw "La release $Tag existe déjà. Créez une nouvelle version." }
    $release = @('release', 'create', $Tag, 'artifacts/ENT.exe', 'artifacts/ENT.exe.sha256',
        'artifacts/THIRD-PARTY-NOTICES.txt', '--repo', 'Nitarii/Erenshor-Nitaris-Touch',
        '--title', "ENT Mod Manager $version", '--generate-notes', '--latest')
    if ($CreateTag) {
        if ($env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}$') { throw 'Commit GitHub introuvable.' }
        $release += @('--target', $env:GITHUB_SHA)
    } else {
        $release += '--verify-tag'
    }
    gh @release
    if ($LASTEXITCODE) { throw 'Publication de ENT.exe impossible.' }
} finally { Pop-Location }
