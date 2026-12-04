[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Current,
    [Parameter(Mandatory)][string] $Candidate,
    [Parameter(Mandatory)][string] $TestOutput
)

$ErrorActionPreference = 'Stop'
$current = (Resolve-Path -LiteralPath $Current).Path
$candidate = (Resolve-Path -LiteralPath $Candidate).Path
$base = (New-Item -ItemType Directory -Force $TestOutput).FullName
if ((Get-FileHash -LiteralPath $current).Hash -eq (Get-FileHash -LiteralPath $candidate).Hash) {
    throw 'The update candidate must differ from the current build.'
}

function Run-UpdateScenario([string] $Name, [bool] $ShouldWork) {
    $fixture = Join-Path $base "$Name-$([Guid]::NewGuid().ToString('N'))"
    $env:LOCALAPPDATA = Join-Path $fixture 'local'
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $fixture 'bundles'
    $id = [Guid]::NewGuid().ToString('N')
    $job = Join-Path $env:LOCALAPPDATA "Nitari/ENT/updates/$id"
    [IO.Directory]::CreateDirectory($job) | Out-Null
    $target = Join-Path $fixture 'ENT.exe'
    $worker = Join-Path $job 'ENT.exe'
    $payload = Join-Path $job 'payload.exe'
    Copy-Item -LiteralPath $current -Destination $target
    Copy-Item -LiteralPath $current -Destination $worker
    if ($ShouldWork) {
        Copy-Item -LiteralPath $candidate -Destination $payload
    } elseif ($Name -eq 'invalid-file-keeps-original') {
        [IO.File]::WriteAllText($payload, 'An invalid executable fixture.')
    } else {
        # This is a valid x64 program that exits without reporting ENT readiness.
        Copy-Item -LiteralPath (Join-Path ([Environment]::SystemDirectory) 'where.exe') -Destination $payload
    }
    $original = Start-Process -FilePath $target -PassThru
    try {
        $originalHash = (Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant()
        $newHash = (Get-FileHash -LiteralPath $payload).Hash.ToLowerInvariant()
        @{
            target = $target; pid = $original.Id; startTicks = $original.StartTime.ToUniversalTime().Ticks
            originalHash = $originalHash; hash = $newHash
        } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $job 'job.json') -Encoding utf8NoBOM
        $sidecar = Start-Process -FilePath $worker -ArgumentList '--update-worker',$id -WindowStyle Hidden -PassThru
        Stop-Process -Id $original.Id
        $original.WaitForExit()
        if (!$sidecar.WaitForExit(55000)) {
            Stop-Process -Id $sidecar.Id
            throw "Updater timed out: $fixture"
        }

        $actual = (Get-FileHash -LiteralPath $target).Hash.ToLowerInvariant()
        $ready = Test-Path -LiteralPath (Join-Path $job 'ready')
        if ($ShouldWork -and (!$ready -or $actual -ne $newHash)) { throw "Replacement failed: $fixture" }
        if (!$ShouldWork -and ($ready -or $actual -ne $originalHash)) { throw "Restoration failed: $fixture" }
        $replacement = Get-Process ENT -ErrorAction SilentlyContinue | Where-Object Path -EQ $target | Select-Object -First 1
        if (!$replacement) { throw "Automatic restart failed: $fixture" }
        "PASS: $Name"
    } finally {
        Get-Process ENT -ErrorAction SilentlyContinue | Where-Object Path -EQ $target | Stop-Process
    }
}

$previousLocal = $env:LOCALAPPDATA
$previousBundle = $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR
try {
    Run-UpdateScenario 'replacement-and-restart' $true
    Run-UpdateScenario 'bad-start-restores-original' $false
    Run-UpdateScenario 'invalid-file-keeps-original' $false
} finally {
    $env:LOCALAPPDATA = $previousLocal
    $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = $previousBundle
}

