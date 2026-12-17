<#
.SYNOPSIS Plan or explicitly compile the qualified focused NMT test profile.
.DESCRIPTION Default is observational planning only: no SDK, locks, writes or environment changes.
Build is an explicit opt-in; it preserves Release/Full, assembly identity and locked
assets, and uses the normal own-pinned coordinator. Generated binaries identify themselves
as focused. One fixed disposable NMT workspace is permitted; normal full-suite artifacts
remain authoritative. The caller must clean the focused workspace after its exact-class run.
.PARAMETER Build Explicitly compile the prepared focused scope; never executes tests.
.PARAMETER Clean Remove only the fixed, marked disposable focused workspace.
#>
[CmdletBinding()]
param([switch]$Build, [switch]$Clean, [string]$Python = 'python')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if ($Build -and $Clean) { throw '-Build and -Clean are mutually exclusive.' }
$taskEvidence = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../TestOutput/focused-test-build'))
$taskPlanPath = Join-Path $taskEvidence 'focused-plan.json'
$taskImportPath = Join-Path $taskEvidence 'focused-import.targets'
$taskPlan = Get-Content -LiteralPath $taskPlanPath -Raw | ConvertFrom-Json
$taskRoot = [IO.Path]::GetFullPath($taskPlan.root)
$taskWorkspace = [IO.Path]::GetFullPath((Join-Path $taskRoot 'TestOutput/focused-test-compilation'))
$taskMarker = Join-Path $taskWorkspace '.focused-workspace'
if ($taskWorkspace -ne [IO.Path]::GetFullPath($taskPlan.workspace) -or
    -not $taskWorkspace.StartsWith(([IO.Path]::GetFullPath((Join-Path $taskRoot 'TestOutput')) + [IO.Path]::DirectorySeparatorChar),[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Focused workspace escaped the one permitted NMT TestOutput location.'
}
Import-Module (Join-Path $PSScriptRoot 'FocusedWorkspaceBoundary.psm1') -Force
Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
if ($env:BeforeMicrosoftNETSdkTargets) { throw 'An existing SDK hook must not be overridden.' }

function Remove-FocusedWorkspace {
    # Verify every configured ancestor before looking inside or deleting output.
    Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
    if (-not (Test-Path -LiteralPath $taskWorkspace)) { return }
    $taskResolved = (Resolve-Path -LiteralPath $taskWorkspace).ProviderPath
    if (-not $taskResolved.Equals($taskWorkspace,[StringComparison]::OrdinalIgnoreCase) -or
        -not (Test-Path -LiteralPath $taskMarker -PathType Leaf) -or
        (Get-Content -LiteralPath $taskMarker -Raw).Trim() -ne 'Multitool focused disposable output v1') {
        throw 'Only the exact marked focused workspace may be cleaned.'
    }
    if ((Get-Item -LiteralPath $taskWorkspace -Force).Attributes -band [IO.FileAttributes]::ReparsePoint -or
        @(Get-ChildItem -LiteralPath $taskWorkspace -Recurse -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }).Count) {
        throw 'Refuse recursive cleanup through a reparse point.'
    }
    Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
    Remove-Item -LiteralPath $taskWorkspace -Recurse -Force
}

if ($Clean) { Remove-FocusedWorkspace; return }
& $Python -X utf8 (Join-Path $PSScriptRoot 'focused_test_build.py') verify
if ($LASTEXITCODE -ne 0) { throw 'Focused source membership/project/assets changed.' }
$taskModule = Join-Path $taskRoot 'shared/Multitool.Shared/tools/scripts/Multitool.Build.psm1'
Import-Module $taskModule -Force
$taskParameters = @{
    RepoRoot=$taskRoot; Profile='Application'; Action='build'; Project=$taskPlan.project;
    Framework='net10.0'; Configuration='Release'; AnalyzerProfile='Full'; Isolated=$true; MaxNodes=1;
    Property=@('RestoreLockedMode=true','BuildProjectReferences=false','MultitoolFocusedCompile=true',"BeforeMicrosoftNETSdkTargets=$taskImportPath");
    BuildArgs=@('--no-restore')
}
if (-not $Build) {
    $taskResolvedPlan = Get-MultitoolBuildPlan @taskParameters
    @{scope='focused';fullSuite=$false;classes=$taskPlan.classes;testSources=$taskPlan.testSources;
      supportSources=$taskPlan.supportSources;linkedSources=$taskPlan.linkedSources;
      workspace=$taskWorkspace;buildPlan=$taskResolvedPlan;locksAcquired=$false;sdkInvoked=$false} |
        ConvertTo-Json -Depth 10
    return
}
Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
if (Test-Path -LiteralPath $taskWorkspace) { throw 'Clean the previous focused workspace before explicitly building again.' }
$null = New-Item -ItemType Directory -Path $taskWorkspace
Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
Set-Content -LiteralPath $taskMarker -Value 'Multitool focused disposable output v1' -Encoding utf8
try {
    $taskCode = Invoke-MultitoolBuild @taskParameters
    if ($taskCode -ne 0) { throw 'Focused compilation failed; this is not a full-suite result.' }
    $taskFiles = @(Get-ChildItem -LiteralPath $taskWorkspace -Recurse -File -Force)
    $taskBytes = ($taskFiles | Measure-Object -Property Length -Sum).Sum
    # This end-only acceptance check does not enforce a peak disk-write bound.
    if ($taskFiles.Count -gt 2048 -or $taskBytes -gt 512MB) {
        throw 'Focused output exceeded the post-build 512 MiB / 2048-file acceptance limit; peak writes were not capped.'
    }
    # Compact scope metadata is the only deliberate extra copy. SDK dependency
    # output is transient, limited to this one workspace, and removed by -Clean.
    Copy-Item -LiteralPath $taskPlanPath -Destination (Join-Path $taskWorkspace 'focused-scope.json')
    Write-Output "FOCUSED compilation only: $($taskPlan.classes -join ', '). No tests ran. Dispose with this helper's -Clean after the exact-class run."
}
catch { Remove-FocusedWorkspace; throw }
