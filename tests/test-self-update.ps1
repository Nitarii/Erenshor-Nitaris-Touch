[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Current,
    [Parameter(Mandatory)][string] $Candidate,
    [Parameter(Mandatory)][string] $TestOutput
)

# Exercises the in-place updater of ENT 0.1.6+ through "ENT.exe --apply-update <file> <sha256>",
# the same swap the "Update now" button performs after its download.
$ErrorActionPreference = 'Stop'
$current = (Resolve-Path -LiteralPath $Current).Path
$candidate = (Resolve-Path -LiteralPath $Candidate).Path
$base = (New-Item -ItemType Directory -Force $TestOutput).FullName
if ((Get-FileHash -LiteralPath $current).Hash -eq (Get-FileHash -LiteralPath $candidate).Hash) {
    throw 'The update candidate must differ from the current build.'
}

function Get-EntProcess([string] $Path) {
    Get-CimInstance Win32_Process -Filter "Name='ENT.exe'" | Where-Object ExecutablePath -EQ $Path
}

function Wait-Until([scriptblock] $Condition, [int] $Seconds) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt $Seconds) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 250
    }
    return (& $Condition)
}

function Run-UpdateScenario([string] $Name, [string] $Payload, [string] $Hash, [bool] $ShouldWork) {
    $fixture = Join-Path $base "$Name-$([Guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Force $fixture | Out-Null
    $env:LOCALAPPDATA = Join-Path $fixture 'local'
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $fixture 'bundles'
    $target = Join-Path $fixture 'ENT.exe'
    Copy-Item -LiteralPath $current -Destination $target
    $originalHash = (Get-FileHash -LiteralPath $target).Hash
    try {
        $updater = Start-Process -FilePath $target -ArgumentList '--apply-update', "`"$Payload`"", $Hash -PassThru
        if (!$updater.WaitForExit(90000)) { throw "Updater timed out: $fixture" }
        $actual = (Get-FileHash -LiteralPath $target).Hash
        if ($ShouldWork) {
            if ($updater.ExitCode -ne 0 -or $actual -ne $Hash) { throw "Replacement failed: $fixture" }
            $running = Wait-Until { Get-EntProcess $target } 20
            if (!$running) { throw "Updated version not running: $fixture" }
            # The new process removes the previous executable once the old one has exited.
            if (!(Wait-Until { !(Test-Path -LiteralPath "$target.old") } 30)) { throw "ENT.exe.old left behind: $fixture" }
        } else {
            if ($updater.ExitCode -eq 0 -or $actual -ne $originalHash) { throw "Restoration failed: $fixture" }
            if (Test-Path -LiteralPath "$target.old") { throw "ENT.exe.old left behind after rollback: $fixture" }
        }
        if (Test-Path -LiteralPath "$target.download") { throw "Download left behind: $fixture" }
        $extra = Get-ChildItem -LiteralPath $fixture -File -Force | Where-Object Name -NE 'ENT.exe'
        if ($extra) { throw "Unexpected files beside ENT.exe: $($extra.Name -join ', ')" }
        "PASS: $Name"
    } finally {
        Get-EntProcess $target | ForEach-Object { Stop-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }
    }
}

$previousLocal = $env:LOCALAPPDATA
$previousBundle = $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR
try {
    $good = (Get-FileHash -LiteralPath $candidate).Hash
    Run-UpdateScenario 'replacement-and-restart' $candidate $good $true
    # A valid x64 program that exits without reporting ENT readiness.
    $where = Join-Path ([Environment]::SystemDirectory) 'where.exe'
    Run-UpdateScenario 'bad-start-restores-original' $where (Get-FileHash -LiteralPath $where).Hash $false
    Run-UpdateScenario 'wrong-sha256-keeps-original' $candidate ('0' * 64) $false
} finally {
    $env:LOCALAPPDATA = $previousLocal
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = $previousBundle
}
