param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Label,
    [Parameter(Mandatory)][ValidateSet('prepare', 'consumer', 'otv', 'awt', 'nmt', 'shared', 'workflow', 'awt-dialogue')][string]$Phase
)
$ErrorActionPreference = 'Stop'
$scriptPath = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'linux-acceptance.sh')).Path
$linuxScript = & wsl -d Ubuntu -- wslpath -a -u $scriptPath.Replace('\', '/')
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the validation script path in WSL.' }
$linuxScript = $linuxScript.Trim()
if ($Phase -eq 'prepare') {
    & wsl -d Ubuntu -- bash $linuxScript $Label $Phase
    exit $LASTEXITCODE
}
$validationMutex = [Threading.Mutex]::new($false, 'Global\DotnetSharedCompilerBuild')
$validationHeld = $false
try {
    Write-Host "Waiting for machine-wide build lock for Linux $Phase validation..."
    try { $validationHeld = $validationMutex.WaitOne([TimeSpan]::FromMinutes(90)) }
    catch [Threading.AbandonedMutexException] { $validationHeld = $true }
    if (-not $validationHeld) { throw 'Timed out waiting for build lock.' }
    & wsl -d Ubuntu -- bash $linuxScript $Label $Phase
    $validationResult = $LASTEXITCODE
}
finally {
    if ($validationHeld) { $validationMutex.ReleaseMutex() }
    $validationMutex.Dispose()
}
exit $validationResult
