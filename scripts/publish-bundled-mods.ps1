[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $repository = 'Nitarii/Erenshor-Nitaris-Touch'
    if ($env:GITHUB_SHA -cnotmatch '^[a-f0-9]{40}$') { throw 'Commit GitHub introuvable.' }
    $catalog = Get-Content -Raw -LiteralPath 'distribution/catalog.json' | ConvertFrom-Json
    $output = New-Item -ItemType Directory -Force 'artifacts/mod-checksums'
    foreach ($component in $catalog.components) {
        if ($component.kind -ne 'mod') { continue }
        foreach ($release in $component.releases) {
            $name = "$($component.id)-$($release.version).zip"
            $tag = "mod-$($component.id)-v$($release.version)"
            $archive = Join-Path 'distribution/packages' $name
            if (!(Test-Path -LiteralPath $archive -PathType Leaf)) { continue }
            if ($release.url -cne "https://github.com/$repository/releases/download/$tag/$name") {
                throw "URL de publication inattendue : $name"
            }

            $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($hash -ne $release.sha256) { throw "SHA-256 incorrect : $name" }
            gh release view $tag --repo $repository --json tagName 2>$null
            if ($LASTEXITCODE -eq 0) { continue }

            $checksum = Join-Path $output.FullName "$name.sha256"
            "$hash  $name" | Set-Content -LiteralPath $checksum -Encoding utf8NoBOM
            $notes = Join-Path $output.FullName "$name.md"
            (@($release.notes.fr, '', $release.notes.en, '', "Erenshor Steam: $($release.builds -join ', ')", "Auteur / Author: $($component.author)")) |
                Set-Content -LiteralPath $notes -Encoding utf8NoBOM
            $arguments = @('release','create',$tag,$archive,$checksum) + @('--repo',$repository,
                '--target',$env:GITHUB_SHA,'--title',"$($component.name) $($release.version)",
                '--notes-file',$notes,'--latest=false')
            if ($release.channel -eq 'experimental') { $arguments += '--prerelease' }
            gh @arguments
            if ($LASTEXITCODE) { throw "Publication impossible : $tag" }
        }
    }
} finally { Pop-Location }
