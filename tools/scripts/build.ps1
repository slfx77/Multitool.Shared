<#
.SYNOPSIS
Builds, tests, or packs shared projects under the workspace's machine-wide build lock.
.DESCRIPTION
Compiler memory settings apply only to this process and its children. Existing
compiler servers and unrelated builds are never stopped or reconfigured.
#>
[CmdletBinding()]
param(
    [ValidateSet('build', 'test', 'pack', 'publish', 'restore')][string]$Action = 'build',
    [string]$Project,
    [string]$Framework,
    [string[]]$BuildArgs = @(),
    [int]$TimeoutMinutes = 90
)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$taskTarget = if ($Project) { $Project } else { Join-Path $taskRoot 'Multitool.Shared.slnx' }
$taskMutex = [Threading.Mutex]::new($false, 'Global\DotnetSharedCompilerBuild')
$taskHeld = $false
$taskExitCode = 1
try {
    Write-Host 'Waiting for machine-wide build lock...'
    try { $taskHeld = $taskMutex.WaitOne([TimeSpan]::FromMinutes($TimeoutMinutes)) }
    catch [Threading.AbandonedMutexException] { $taskHeld = $true }
    if (-not $taskHeld) { throw 'Timed out waiting for the build lock.' }
    $env:DOTNET_gcServer = '0'
    $env:DOTNET_GCConserveMemory = '5'
    $env:MSBUILDDISABLENODEREUSE = '1'
    $taskArgs = @($Action, $taskTarget, '-m:2', '-nodeReuse:false', '-p:UseSharedCompilation=false')
    if ($Action -ne 'restore') { $taskArgs += @('-c', 'Release') }
    if ($Framework) { $taskArgs += @("-p:TargetFrameworks=$Framework", "-p:TargetFramework=$Framework") }
    $taskArgs += $BuildArgs
    & dotnet @taskArgs
    $taskExitCode = $LASTEXITCODE
}
finally {
    if ($taskHeld) { $taskMutex.ReleaseMutex() }
    $taskMutex.Dispose()
}
exit $taskExitCode
