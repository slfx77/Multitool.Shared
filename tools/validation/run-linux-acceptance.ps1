param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Label,
    [Parameter(Mandatory)][ValidateSet('prepare', 'consumer', 'otv', 'awt', 'nmt', 'bmt', 'bmt-publish', 'shared', 'workflow', 'awt-dialogue', 'awt-archive', 'neutral-scenes', 'neutral-consumer')][string]$Phase
)
$ErrorActionPreference = 'Stop'
$sourceScript = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'linux-acceptance.sh')).Path
$scriptHash = (Get-FileHash -LiteralPath $sourceScript -Algorithm SHA256).Hash.ToLowerInvariant()
# Bash can read further script bytes after a long command finishes. Keep the exact
# script beside its source so its relative repository-root calculation is stable.
$scriptPath = Join-Path $PSScriptRoot ('linux-acceptance.' + $scriptHash + '.sh')
if (-not (Test-Path -LiteralPath $scriptPath)) { [IO.File]::Copy($sourceScript, $scriptPath, $false) }
if ((Get-FileHash -LiteralPath $scriptPath -Algorithm SHA256).Hash.ToLowerInvariant() -ne $scriptHash -or
    (Get-FileHash -LiteralPath $sourceScript -Algorithm SHA256).Hash.ToLowerInvariant() -ne $scriptHash) {
    throw 'Validation script changed while its immutable copy was prepared.'
}
Write-Host "Validation script SHA-256: $scriptHash"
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
