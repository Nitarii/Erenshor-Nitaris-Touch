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
            $upstream = $component.id -eq 'adventure-guide'
            if (!$upstream -and !(Test-Path -LiteralPath $archive -PathType Leaf)) { continue }
            if ($release.url -cne "https://github.com/$repository/releases/download/$tag/$name") {
                throw "URL de publication inattendue : $name"
            }

            if ($upstream) {
                gh release view $tag --repo $repository --json tagName 2>$null
                if ($LASTEXITCODE -eq 0) { continue }
            }

            $additionalAssets = @()
            $attribution = @()
            if ($upstream) {
                if ($release.version -cnotmatch '^\d+\.\d+\.\d+$') { throw 'Version Adventure Guide invalide.' }
                $archive = Join-Path $output.FullName $name
                $original = "https://thunderstore.io/package/download/WoW_Much/AdventureGuide/$($release.version)/"
                $ProgressPreference = 'SilentlyContinue'
                Invoke-WebRequest -Uri $original -OutFile $archive
                $additionalAssets += 'distribution/ADVENTURE-GUIDE-LICENSE.txt'
                $attribution = @('', "[Site officiel / Official website]($($component.homepage))",
                    "[Thunderstore]($($component.sourcePage)) · [ZIP original / Original ZIP]($original)",
                    '[Code source / Source code](https://github.com/glockyco/erenshor-data-mining) · MIT')
            }
            $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($hash -ne $release.sha256) { throw "SHA-256 incorrect : $name" }
            if (!$upstream) {
                gh release view $tag --repo $repository --json tagName 2>$null
                if ($LASTEXITCODE -eq 0) { continue }
            }

            $checksum = Join-Path $output.FullName "$name.sha256"
            "$hash  $name" | Set-Content -LiteralPath $checksum -Encoding utf8NoBOM
            $notes = Join-Path $output.FullName "$name.md"
            (@($release.notes.fr, '', $release.notes.en, '', "Erenshor Steam: $($release.builds -join ', ')", "Auteur / Author: $($component.author)") + $attribution) |
                Set-Content -LiteralPath $notes -Encoding utf8NoBOM
            $arguments = @('release','create',$tag,$archive,$checksum) + $additionalAssets + @('--repo',$repository,
                '--target',$env:GITHUB_SHA,'--title',"$($component.name) $($release.version)",
                '--notes-file',$notes,'--latest=false')
            if ($release.channel -eq 'experimental') { $arguments += '--prerelease' }
            gh @arguments
            if ($LASTEXITCODE) { throw "Publication impossible : $tag" }
        }
    }
} finally { Pop-Location }
