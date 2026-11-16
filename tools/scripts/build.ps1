<#
.SYNOPSIS Builds, tests, packs or publishes Shared through bounded machine-wide admission.
.DESCRIPTION Uses a checkout-specific compiler pipe; never shuts down other compiler servers.
DryRun prints the resolved arguments without locks, SDK execution or environment changes.
AnalyzerProfile defaults to Development; pack/publish require Full. SkipAnalyzers selects Fast.
CompilerParallel controls compiler/analyzer concurrency; omitted preserves the compiler default.
Windows admission uses current commit headroom; an explicit physical floor remains available.
Other hosts use physical memory.
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [ValidateSet('build', 'test', 'pack', 'publish', 'restore')][string]$Action = 'build',
    [string]$Project,
    [string]$Framework,
    [string]$Configuration = 'Release',
    [ValidateSet('Development', 'Full', 'Fast')][string]$AnalyzerProfile,
    [switch]$SkipAnalyzers,
    [Nullable[bool]]$CompilerParallel = $null,
    [int]$MaxNodes = 0,
    [int]$MaxConcurrentBuilds = 2,
    [double]$CompilerHeapCapGB = 0,
    [double]$MinFreeGB = $(if ($IsWindows) { 0 } else { 4 }),
    [double]$MinCommitHeadroomGB = 4,
    [switch]$Full,
    [switch]$Isolated,
    [switch]$Shared,
    [double]$ServerBudgetGB = 2,
    [switch]$ShutdownAfter,
    [int]$TimeoutMinutes = 90,
    [string]$MultitoolBuildSessionId,
    [switch]$DryRun,
    [string[]]$Property,
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$BuildArgs
)
$ErrorActionPreference = 'Stop'
$taskRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
Import-Module (Join-Path $PSScriptRoot 'Multitool.Build.psm1') -Force
exit (Invoke-MultitoolBuild -RepoRoot $taskRoot -Profile Shared @PSBoundParameters)
