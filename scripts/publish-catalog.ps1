[CmdletBinding()]
param([string] $DotNet = 'dotnet')

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $repository = 'Nitarii/Erenshor-Nitaris-Touch'
    $result = gh release list --repo $repository --exclude-drafts --limit 100 --json tagName
    if ($LASTEXITCODE) { throw 'GitHub Releases indisponible.' }
    $tags = ($result | ConvertFrom-Json).tagName | Where-Object { $_ -cmatch '^ent-v\d+\.\d+\.\d+$' }
    $tag = $tags | Sort-Object -Descending { [version]($_.Substring(5)) } | Select-Object -First 1
    $catalog = Get-Content -Raw -LiteralPath distribution/catalog.json | ConvertFrom-Json -AsHashtable
    $dir = New-Item -ItemType Directory -Force artifacts/feed
    if ($tag) {
        gh release download $tag --repo $repository --pattern 'ENT.exe' --dir $dir.FullName --clobber
        if ($LASTEXITCODE) { throw "ENT.exe introuvable dans $tag." }
        $version = $tag.Substring(5)
        $notes = Get-Content -Raw -LiteralPath distribution/manager-notes.json | ConvertFrom-Json -AsHashtable
        $catalog.manager = @{
            version = $version
            url = "https://github.com/$repository/releases/download/$tag/ENT.exe"
            sha256 = (Get-FileHash -LiteralPath (Join-Path $dir.FullName 'ENT.exe')).Hash.ToLowerInvariant()
            notes = $notes[$version] ?? @{
                fr = 'Consultez la publication GitHub de cette version pour les changements.'
                en = 'See the GitHub release for changes in this version.'
            }
        }
    }
    $catalogPath = Join-Path $dir.FullName 'catalog.json'
    $catalog | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $catalogPath -Encoding utf8NoBOM
    & $DotNet run --project tests/Tests/Tests.csproj -c Release -- verify-feed $catalogPath
    if ($LASTEXITCODE) { throw 'Le catalogue ou une archive du catalogue est invalide.' }

    gh release view catalog --repo $repository --json tagName 2>$null
    if ($LASTEXITCODE -eq 0) {
        gh release upload catalog $catalogPath --repo $repository --clobber
    } else {
        gh release create catalog $catalogPath --repo $repository --title 'Catalogue ENT' --notes 'Catalogue public de distribution de ENT Mod Manager.' --latest=false
    }
    if ($LASTEXITCODE) { throw 'Publication du catalogue impossible.' }
} finally { Pop-Location }
