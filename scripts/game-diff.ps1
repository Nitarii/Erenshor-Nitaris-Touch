<#
.SYNOPSIS
    After an Erenshor update: what changed in the game's code, and whether each ENT mod still fits it.
.DESCRIPTION
    Compares two Assembly-CSharp.dll (old and new build) method by method, then checks every mod DLL of the
    catalog's newest releases (or the DLLs in -Mods) against the new game:
      - "unresolved": a type, field or method the mod uses no longer exists. The mod would fail to load or throw:
        it must be fixed before the build can be validated.
      - "touched": the mod calls, patches or names (by string, as Harmony does) a game method whose code changed.
        Usually harmless, but that mod's smoke test matters more; read its patch on that method.
    Exit code 1 when anything is unresolved.
.EXAMPLE
    scripts/game-diff.ps1 -Old .local/game-builds/27450925 -New "F:\Stock Jeux\Steam\steamapps\common\Erenshor\Erenshor_Data\Managed"
#>
param(
    [Parameter(Mandatory)][string]$Old,
    [Parameter(Mandatory)][string]$New,
    # Folder with mod DLLs (searched recursively). Default: the newest release of each catalog mod.
    [string]$Mods,
    [string]$Report
)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent

$cecil = @(
    (Join-Path $repo '.local\tools\Mono.Cecil.dll'),
    (Join-Path (Split-Path (Split-Path $New -Parent) -Parent) 'BepInEx\core\Mono.Cecil.dll'),
    (Join-Path $repo '.local\build-27151748\steamapps\common\Erenshor\BepInEx\core\Mono.Cecil.dll')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $cecil) { throw 'Mono.Cecil.dll not found (BepInEx\core of the game, or .local\tools)' }
Add-Type -Path $cecil

$temp = $null
if (-not $Mods) {
    $temp = Join-Path ([IO.Path]::GetTempPath()) ("ent-diff-" + [guid]::NewGuid().ToString('N').Substring(0, 8))
    $catalog = Get-Content (Join-Path $repo 'distribution\catalog.json') -Raw | ConvertFrom-Json
    foreach ($c in $catalog.components | Where-Object kind -eq mod) {
        $r = @($c.releases | Sort-Object { [version]$_.version })[-1]
        $zip = Join-Path $repo "distribution\packages\$($c.id)-$($r.version).zip"
        if (Test-Path $zip) { Expand-Archive $zip -DestinationPath (Join-Path $temp $c.id) }
    }
    $Mods = $temp
}

$out = [System.Collections.Generic.List[string]]::new()
function Say([string]$line) { $out.Add($line); Write-Host $line }

function Get-Members([string]$path) {
    $a = [Mono.Cecil.AssemblyDefinition]::ReadAssembly([IO.MemoryStream]::new([IO.File]::ReadAllBytes($path)))
    $d = @{}
    foreach ($t in $a.MainModule.GetTypes()) {
        # State machines and lambdas are renumbered by every compile: their owner method's body says enough.
        if ($t.FullName -match '<') { continue }
        foreach ($f in $t.Fields) { if ($f.Name -notmatch '<') { $d["F " + $f.FullName] = '' } }
        foreach ($m in $t.Methods) {
            if ($m.Name -match '<') { continue }
            $sb = [System.Text.StringBuilder]::new()
            if ($m.HasBody) {
                foreach ($i in $m.Body.Instructions) {
                    $op = [string]$i.Operand
                    $op = $op -replace '<[^>]*>d__\d+', '<sm>' -replace 'IL_[0-9a-f]{4}', 'L'
                    [void]$sb.Append($i.OpCode.Name).Append(' ').Append($op).Append(';')
                }
            }
            $d["M " + $m.FullName] = $sb.ToString()
        }
    }
    $d
}

$oldDll = if (Test-Path $Old -PathType Leaf) { $Old } else { Join-Path $Old 'Assembly-CSharp.dll' }
$newDll = if (Test-Path $New -PathType Leaf) { $New } else { Join-Path $New 'Assembly-CSharp.dll' }
$o = Get-Members $oldDll
$n = Get-Members $newDll
$removed = @($o.Keys | Where-Object { -not $n.ContainsKey($_) } | Sort-Object)
$added = @($n.Keys | Where-Object { -not $o.ContainsKey($_) } | Sort-Object)
$changed = @($o.Keys | Where-Object { $n.ContainsKey($_) -and $o[$_] -ne $n[$_] } | Sort-Object)
Say "## Game code: $($removed.Count) removed, $($added.Count) added, $($changed.Count) changed"
foreach ($k in $removed) { Say "  - $k" }
foreach ($k in $added) { Say "  + $k" }
foreach ($k in $changed) { Say "  ~ $k" }

$touched = @{}
foreach ($k in $removed + $changed) {
    if ($k -match '^[MF] \S+ ([^:\s]+)::([^(]+)') { $touched["$($matches[1])::$($matches[2])"] = 1 }
}
$touchedNames = @{}
foreach ($k in $touched.Keys) { $touchedNames[($k -split '::')[-1]] = $k }

$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory((Split-Path $newDll -Parent))
$rp = New-Object Mono.Cecil.ReaderParameters
$rp.AssemblyResolver = $resolver
$broken = 0
Say ""
Say "## Mods against the new game"
foreach ($dll in Get-ChildItem $Mods -Recurse -Filter *.dll) {
    $mod = [Mono.Cecil.AssemblyDefinition]::ReadAssembly([IO.MemoryStream]::new([IO.File]::ReadAllBytes($dll.FullName)), $rp).MainModule
    if (-not ($mod.AssemblyReferences | Where-Object Name -eq 'Assembly-CSharp')) { continue }
    $bad = [System.Collections.Generic.List[string]]::new()
    $hits = [System.Collections.Generic.SortedSet[string]]::new()
    foreach ($r in $mod.GetMemberReferences()) {
        if ($r.DeclaringType.Scope.Name -notmatch '^(Assembly-CSharp|UnityEngine|Unity\.)') { continue }
        try { if ($null -eq $r.Resolve()) { $bad.Add("$r") } } catch { $bad.Add("$r") }
        $key = "$($r.DeclaringType.FullName)::$($r.Name)"
        if ($touched.ContainsKey($key)) { [void]$hits.Add("calls $key") }
    }
    foreach ($t in $mod.GetTypeReferences()) {
        if ($t.Scope.Name -notmatch '^(Assembly-CSharp|UnityEngine|Unity\.)') { continue }
        try { if ($null -eq $t.Resolve()) { $bad.Add("type $t") } } catch { $bad.Add("type $t") }
    }
    # Names in strings (AccessTools.Method(typeof(X), "Name"), nameof): only game methods whose code changed.
    foreach ($t in $mod.GetTypes()) {
        foreach ($m in $t.Methods) {
            if (-not $m.HasBody) { continue }
            foreach ($i in $m.Body.Instructions) {
                if ($i.OpCode.Name -ne 'ldstr') { continue }
                $s = [string]$i.Operand
                if ($s.Length -gt 3 -and $s -ne 'Update' -and $s -ne 'Start' -and $s -ne 'Awake' -and $touchedNames.ContainsKey($s)) {
                    [void]$hits.Add("names '$s' (changed: $(($touched.Keys | Where-Object { $_ -like "*::$s" }) -join ', '))")
                }
            }
        }
    }
    $broken += $bad.Count
    Say ("{0}: {1}" -f $dll.Name, $(if ($bad.Count) { "$($bad.Count) UNRESOLVED" } else { 'ok' }))
    foreach ($b in $bad) { Say "   !! $b" }
    foreach ($h in $hits) { Say "   touched: $h" }
}
if ($Report) { $out | Set-Content $Report -Encoding utf8 }
if ($temp) { Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue }
if ($broken) { Say ""; Say "UNRESOLVED references: fix these mods before validating the build."; exit 1 }
