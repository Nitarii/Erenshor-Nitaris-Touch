<#
.SYNOPSIS
    Deletes a copy made by new-test-game.ps1 without following its links into the real game.
#>
param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path $Path)) { return }
if ((Split-Path (Split-Path $Path -Parent) -Leaf) -ne "ENT-test-games") { throw "Not a test game: $Path" }
function Remove-Tree([string]$folder) {
    foreach ($entry in Get-ChildItem -LiteralPath $folder -Force) {
        # Junctions are removed, never entered; hard links only drop this name, the game keeps its files.
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { $entry.Delete() }
        elseif ($entry.PSIsContainer) { Remove-Tree $entry.FullName }
        else { $entry.Delete() }
    }
    [IO.Directory]::Delete($folder)
}
Remove-Tree $Path
