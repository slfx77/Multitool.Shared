param(
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9_-]+$')][string]$Label,
    [Parameter(Mandatory)][ValidateSet('prepare', 'consumer', 'otv', 'awt', 'nmt', 'bmt', 'bmt-publish', 'shared', 'workflow', 'awt-dialogue', 'awt-archive', 'neutral-scenes', 'neutral-consumer')][string]$Phase,
    [ValidateNotNullOrEmpty()][string]$Distribution,
    [ValidateNotNullOrEmpty()][string]$User
)
$ErrorActionPreference = 'Stop'
# An omitted distribution uses the owner's configured WSL default.
$distributionArguments = @()
if ($Distribution) { $distributionArguments = @('-d', $Distribution) }
if ($User) { $distributionArguments += @('-u', $User) }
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
$linuxScript = & wsl @distributionArguments -- wslpath -a -u $scriptPath.Replace('\', '/')
if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the validation script path in WSL.' }
$linuxScript = $linuxScript.Trim()
if ($Phase -eq 'prepare') {
    & wsl @distributionArguments -- bash $linuxScript $Label $Phase
    exit $LASTEXITCODE
}
Import-Module (Join-Path $PSScriptRoot '../scripts/Multitool.Build.psm1') -Force
$validationRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).ProviderPath
$validationLease = $null
try {
    $validationLease = Enter-MultitoolBuildSlot -RepoRoot $validationRoot
    & wsl @distributionArguments -- bash $linuxScript $Label $Phase
    $validationResult = $LASTEXITCODE
}
finally {
    if ($null -ne $validationLease) { Exit-MultitoolBuildSlot $validationLease }
}
exit $validationResult
