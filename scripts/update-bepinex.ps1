<#
.SYNOPSIS
    Checks for a new BepInEx 5 release and adds it to ENT's catalog once it passes ENT's checks; also adds a new
    Erenshor Steam build to the BepInEx release after a game update.
.DESCRIPTION
    -Check only reports: the newest stable BepInEx 5 win-x64 release on GitHub against the newest in the catalog
    (exit code 0; with -Json, one line of JSON for the watch workflow).

    Without -Check, the script adopts a release (the newest one, or -Version):
      1. downloads the official ZIP from github.com/BepInEx/BepInEx over HTTPS and records its SHA-256;
      2. checks what ENT needs from it: the Doorstop files (winhttp.dll, doorstop_config.ini, .doorstop_version)
         and BepInEx/core only (ENT refuses any other path), BepInEx.dll of the same version, a Doorstop config that
         starts BepInEx.Preloader.dll, the Unity Mono entrypoint settings, and [Chainloader] HideManagerGameObject,
         which ENT turns on so the mods survive the login screen;
      3. adds the release to distribution/catalog.json for the Steam builds of the current one (plus -Builds),
         older releases staying listed so installs can be rolled back;
      4. validates the catalog.
    Then test it in game (mods/*/tests/run-smoke.ps1 -BepInExZip <zip>) and push main: the catalog is published by
    the "Publish ENT and catalog" workflow, and ENT offers the update with "Update all".

    -AddBuild <build> adds a Steam build to the newest BepInEx release only (after an Erenshor update that
    BepInEx still loads, which ENT needs before it installs BepInEx on that build).
.EXAMPLE
    scripts/update-bepinex.ps1 -Check
.EXAMPLE
    scripts/update-bepinex.ps1
.EXAMPLE
    scripts/update-bepinex.ps1 -AddBuild 27200000
#>
[CmdletBinding()]
param(
    [switch]$Check,
    [switch]$Json,
    [string]$Version,
    [string[]]$Builds = @(),
    [string]$AddBuild,
    [switch]$Force
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$catalogPath = Join-Path $repo 'distribution\catalog.json'
$dotnet = Join-Path $repo '.sdk\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }

function Read-Catalog { Get-Content -Raw -LiteralPath $catalogPath | ConvertFrom-Json -AsHashtable }
function Write-Catalog($catalog) {
    $text = ($catalog | ConvertTo-Json -Depth 20) -replace "`r`n", "`n"
    [IO.File]::WriteAllText($catalogPath, $text + "`n", [Text.UTF8Encoding]::new($false))
}
function Get-Loader($catalog) { $catalog.components | Where-Object { $_.id -eq 'bepinex' } }
function Get-Newest($releases) { $releases | Sort-Object { [version]$_.version } -Descending | Select-Object -First 1 }
function Test-Catalog {
    & $dotnet run --project (Join-Path $repo 'tests\Tests\Tests.csproj') -c Release -- validate $catalogPath | Out-Host
    if ($LASTEXITCODE) { throw 'The catalog is not valid.' }
}

# --- A new game build for the current BepInEx -------------------------------------------------------------
if ($AddBuild) {
    if ($AddBuild -notmatch '^\d+$') { throw 'AddBuild: a Steam build id (digits).' }
    $catalog = Read-Catalog
    $newest = Get-Newest (Get-Loader $catalog).releases
    if ($newest.builds -contains $AddBuild) { Write-Host "BepInEx $($newest.version) already lists build $AddBuild."; return }
    $newest.builds = @($newest.builds) + $AddBuild
    Write-Catalog $catalog
    Test-Catalog
    Write-Host "BepInEx $($newest.version) now lists Steam build $AddBuild. Push main to publish the catalog."
    return
}

# --- What GitHub has ----------------------------------------------------------------------------------------
$headers = @{ 'User-Agent' = 'ENT-BepInEx-check'; Accept = 'application/vnd.github+json' }
if ($env:GITHUB_TOKEN) { $headers.Authorization = "Bearer $env:GITHUB_TOKEN" }
$releases = Invoke-RestMethod 'https://api.github.com/repos/BepInEx/BepInEx/releases?per_page=40' -Headers $headers
$stable = foreach ($r in $releases) {
    if ($r.prerelease -or $r.draft -or $r.tag_name -notmatch '^v(5\.\d+(\.\d+){0,2})$') { continue }
    $v = $Matches[1]
    $asset = $r.assets | Where-Object { $_.name -eq "BepInEx_win_x64_$v.zip" } | Select-Object -First 1
    if ($asset) { [pscustomobject]@{ Version = $v; Url = $asset.browser_download_url; Published = $r.published_at; Page = $r.html_url } }
}
$upstream = $stable | Sort-Object { [version]$_.Version } -Descending | Select-Object -First 1
$catalog = Read-Catalog
$loader = Get-Loader $catalog
$current = Get-Newest $loader.releases
$newer = $upstream -and [version]$upstream.Version -gt [version]$current.version

if ($Check) {
    if ($Json) {
        [ordered]@{ catalog = $current.version; upstream = $upstream.Version; newer = [bool]$newer; url = $upstream.Url; page = $upstream.Page; published = "$($upstream.Published)"; builds = @($current.builds) } |
            ConvertTo-Json -Compress
    }
    elseif ($newer) { Write-Host "BepInEx $($upstream.Version) is available ($($upstream.Page)); the catalog has $($current.version). Adopt it with scripts/update-bepinex.ps1." }
    else { Write-Host "BepInEx $($current.version) in the catalog is the newest stable BepInEx 5 ($($upstream.Version) on GitHub)." }
    return
}

# --- Adopt a release ----------------------------------------------------------------------------------------
$target = if ($Version) { $stable | Where-Object Version -eq $Version } else { $upstream }
if (-not $target) { throw "No stable BepInEx 5 win-x64 release $Version on GitHub." }
if (($loader.releases | Where-Object { $_.version -eq $target.Version }) -and -not $Force) {
    Write-Host "BepInEx $($target.Version) is already in the catalog."; return
}
if (-not $Force -and [version]$target.Version -le [version]$current.version) {
    throw "BepInEx $($target.Version) is not newer than $($current.version) (use -Force to add it anyway)."
}

$work = Join-Path $repo "artifacts\bepinex\$($target.Version)"
New-Item -ItemType Directory $work -Force | Out-Null
$zip = Join-Path $work "BepInEx_win_x64_$($target.Version).zip"
Invoke-WebRequest $target.Url -OutFile $zip -Headers @{ 'User-Agent' = 'ENT-BepInEx-check' }
$sha = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$files = Join-Path $work 'files'
Remove-Item $files -Recurse -Force -ErrorAction SilentlyContinue
Expand-Archive $zip $files

# What ENT installs and refuses (Downloads.AllowedLoaderPath): only the Doorstop files at the root and BepInEx/core.
$problems = [Collections.Generic.List[string]]::new()
$all = Get-ChildItem $files -Recurse -File | ForEach-Object { $_.FullName.Substring($files.Length + 1).Replace('\', '/') }
$root = @('.doorstop_version', 'winhttp.dll', 'doorstop_config.ini')
foreach ($path in $all) {
    $allowed = $root -contains $path -or ($path -match '^BepInEx/core/[^/]+\.(dll|xml)$') -or $path -match '^changelog\.txt$'
    if (-not $allowed) { $problems.Add("ENT would refuse this file: $path") }
}
foreach ($required in $root + 'BepInEx/core/BepInEx.dll', 'BepInEx/core/BepInEx.Preloader.dll', 'BepInEx/core/0Harmony.dll') {
    if ($all -notcontains $required) { $problems.Add("missing $required") }
}
$bepDll = Join-Path $files 'BepInEx\core\BepInEx.dll'
if (Test-Path $bepDll) {
    $assembly = [Reflection.AssemblyName]::GetAssemblyName($bepDll).Version
    $expected = [version]$target.Version
    $normalized = [version]::new($expected.Major, $expected.Minor, [Math]::Max($expected.Build, 0), [Math]::Max($expected.Revision, 0))
    if ($assembly -ne $normalized) { $problems.Add("BepInEx.dll is $assembly, not $($target.Version) (ENT checks this)") }
    # Settings ENT relies on, read from the assemblies' strings (UTF-16, at any byte offset).
    function Test-Literal($path, $text) {
        $bytes = [IO.File]::ReadAllBytes($path)
        $text -and (([Text.Encoding]::Unicode.GetString($bytes) + "`n" + [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)).Contains($text))
    }
    if (-not (Test-Literal $bepDll 'HideManagerGameObject')) { $problems.Add('[Chainloader] HideManagerGameObject is gone: ENT mods would be freed at the login screen') }
    $preloader = Join-Path $files 'BepInEx\core\BepInEx.Preloader.dll'
    if (-not (Test-Literal $preloader 'Preloader.Entrypoint')) { $problems.Add('[Preloader.Entrypoint] settings are gone') }
}
$doorstop = Join-Path $files 'doorstop_config.ini'
if ((Test-Path $doorstop) -and (Get-Content $doorstop -Raw) -notmatch '(?m)^\s*target_assembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx\.Preloader\.dll') {
    $problems.Add('doorstop_config.ini does not start BepInEx\core\BepInEx.Preloader.dll')
}
$doorstopVersion = if (Test-Path (Join-Path $files '.doorstop_version')) { (Get-Content (Join-Path $files '.doorstop_version') -Raw).Trim() } else { '?' }

if ($problems.Count) {
    $problems | ForEach-Object { Write-Warning $_ }
    throw "BepInEx $($target.Version) does not fit ENT as it is: ENT must be adapted first (see the warnings)."
}

$builds = @(@($current.builds) + $Builds | Select-Object -Unique)
$loader.releases = @($loader.releases) + [ordered]@{
    version = $target.Version
    url = $target.Url
    sha256 = $sha
    channel = $current.channel
    builds = $builds
    dependencies = @()
    conflicts = @()
    format = 'bepinex5-win-x64'
    assemblies = @()
    configs = @()
    notes = [ordered]@{
        fr = "Version officielle avec Doorstop $doorstopVersion. Fichiers, version, démarrage Doorstop et réglages utilisés par ENT vérifiés."
        en = "Official release with Doorstop $doorstopVersion. Files, version, Doorstop start-up and the settings ENT uses verified."
    }
}
Write-Catalog $catalog
Test-Catalog
Write-Host ""
Write-Host "BepInEx $($target.Version) added to the catalog (SHA-256 $sha, builds $($builds -join ', '))."
Write-Host "ZIP: $zip"
Write-Host "Next: test it in game, e.g. mods/mod-menu/tests/run-smoke.ps1 -BepInExZip `"$zip`", then push main."
