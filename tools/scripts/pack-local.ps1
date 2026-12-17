<#
.SYNOPSIS
Builds immutable local prerelease packages through the machine-wide build lock.
.DESCRIPTION
Refuses to replace an existing version. Consumers can restore from the resulting
feed without access to the shared source checkout. Public publication is separate.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+-[0-9A-Za-z.-]+$')][string]$Version,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$packageRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$packageOutput = [IO.Path]::GetFullPath($OutputDirectory)
$packageIds = @('Slfx77.Multitool.Core', 'Slfx77.Multitool.Media.Processing', 'Slfx77.Multitool.Media', 'Slfx77.Multitool.WinUI', 'Slfx77.Multitool.DevTools')
foreach ($packageId in $packageIds) {
    $packageFile = Join-Path $packageOutput "$packageId.$Version.nupkg"
    if (Test-Path -LiteralPath $packageFile) { throw "Package version already exists: $packageFile" }
}
$packageStaging = Join-Path $packageRoot ('TestOutput/pack-' + [Guid]::NewGuid().ToString('N'))
& (Join-Path $PSScriptRoot 'build.ps1') -Action pack -BuildArgs @("-p:Version=$Version", '-p:RestoreLockedMode=true', '-o', $packageStaging)
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
[IO.Directory]::CreateDirectory($packageOutput) | Out-Null
foreach ($packageId in $packageIds) {
    $packageName = "$packageId.$Version.nupkg"
    # File.Copy without overwrite remains authoritative if another publisher races.
    [IO.File]::Copy((Join-Path $packageStaging $packageName), (Join-Path $packageOutput $packageName), $false)
}
Write-Host "Created immutable local packages in $packageOutput"
