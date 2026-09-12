<#
.SYNOPSIS
Builds, tests, or packs shared projects under the workspace's machine-wide build lock.
.DESCRIPTION
Compiler memory settings apply only to this process and its children. Unrelated
builds are never stopped. An existing compiler server is retired only when it
exceeds ServerBudgetGB, because its GC mode is whatever session spawned it and
this build cannot change that in place.
.PARAMETER Isolated
    Force -p:UseSharedCompilation=false, giving every project its own csc process. Measured at
    +3.7s on a 9.3s shared-repo rebuild and +63.4s on a 251s NeversoftMultitool rebuild, so this
    is for the case where a foreign compiler server must not be fed, not for routine use.
.PARAMETER ServerBudgetGB
    Retire an existing compiler server larger than this before building, so the one this build
    spawns inherits the workstation GC mode set below rather than whatever the IDE started it
    with. A server costs about 300 MB when this repo's own build spawns it.
#>
[CmdletBinding()]
param(
    [ValidateSet('build', 'test', 'pack', 'publish', 'restore')][string]$Action = 'build',
    [string]$Project,
    [string]$Framework,
    [switch]$Isolated,
    [double]$ServerBudgetGB = 2,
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

    # Isolated compilation was costing far more than it protected: measured at +3.7s on a 9.3s
    # rebuild here and +63.4s on a 251s NeversoftMultitool rebuild, to avoid a compiler server
    # that this repo's own build spawns at about 300 MB. The real hazard it guarded against is
    # narrower - a server started by another session carries that session's GC mode, and nothing
    # can change it in place - so guard exactly that instead of paying the cost every build.
    $taskServer = Get-Process -Name VBCSCompiler -ErrorAction SilentlyContinue
    if (-not $Isolated -and $taskServer -and $ServerBudgetGB -gt 0) {
        $taskServerGB = [math]::Round((($taskServer | Measure-Object WorkingSet64 -Sum).Sum / 1GB), 2)
        if ($taskServerGB -gt $ServerBudgetGB) {
            Write-Host "Retiring a $taskServerGB GB compiler server (budget $ServerBudgetGB GB) so ours spawns under workstation GC."
            & dotnet build-server shutdown *> $null
            Start-Sleep -Seconds 2
        }
    }

    $taskArgs = @($Action, $taskTarget, '-m:2', '-nodeReuse:false')
    if ($Isolated) { $taskArgs += '-p:UseSharedCompilation=false' }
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
