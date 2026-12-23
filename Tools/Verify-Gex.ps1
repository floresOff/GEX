# Run from a clean checkout with the Unity CLI and matching Editor installed.
[CmdletBinding()]
param([switch] $TestsOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$unity = (Get-Command unity -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$version = ((Get-Content -LiteralPath (Join-Path $root 'ProjectSettings/ProjectVersion.txt') -First 1) -split ' ')[1]
# A stopped batch process can leave an unlocked file behind. Unity handles stale locks.
$lock = Join-Path $root 'Temp/UnityLockfile'
if (Test-Path -LiteralPath $lock) {
    try { [IO.File]::Open($lock, 'Open', 'Read', 'None').Dispose() }
    catch [IO.IOException] { throw 'Close this project in the Editor before running batch tests.' }
}
$logs = Join-Path $root 'Logs'
[IO.Directory]::CreateDirectory($logs) | Out-Null
foreach ($mode in 'EditMode', 'PlayMode') {
    $out = Join-Path $logs "Gex-$mode.xml"
    $start = [DateTime]::UtcNow
    & $unity test $root --mode $mode --output $out --timeout 1000 --quiet
    if ($LASTEXITCODE -ne 0) { throw "$mode failed with code $LASTEXITCODE. See $out and the Editor log." }
    if ((Get-Item -LiteralPath $out).LastWriteTimeUtc -lt $start) { throw "No fresh $mode report." }
    $run = ([xml](Get-Content -LiteralPath $out -Raw -Encoding UTF8)).'test-run'
    if ($run.result -ne 'Passed' -or [int]$run.passed -lt 1 -or $run.total -ne $run.passed) {
        throw "$mode did not pass all tests. See $out."
    }
    Write-Output "$mode passed $($run.passed)/$($run.total)"
}
if ($TestsOnly) { return }
$player = Join-Path $root 'Builds/Windows/GEX.exe'
$log = Join-Path $logs 'Windows.log'
& $unity build $root --target StandaloneWindows64 --output $player --log-file $log --timeout 1500 --quiet
if ($LASTEXITCODE -ne 0) { throw "Windows player build failed with code $LASTEXITCODE. See $log." }
$built = (Get-Item -LiteralPath $player).VersionInfo.ProductVersion
if (!$built.StartsWith($version)) { throw "Expected $version, got $built." }
Write-Output "Windows x64 $built $player"
