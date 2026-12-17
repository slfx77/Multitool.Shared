<#
.SYNOPSIS Narrow, real-project V2 early-guard checks for focused test builds.
.DESCRIPTION Defaults to observation. -Run invokes only the V2 initial validation
target under the existing checkout/machine admission lease. It does not request
restore, source generation, CoreCompile, an application build, or tests. Evidence
is retained in a new directory under canonical TestOutput/focused-test-build,
including failure logs. This does
not qualify a focused binary or the final generated Compile membership.
#>
[CmdletBinding()]
param([switch]$Run, [string]$Dotnet = 'dotnet', [ValidateRange(1,600)][int]$AdmissionTimeoutSeconds = 60)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$taskTarget = '_MultitoolValidateFocusedEvaluationV2'
$taskSharedRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$taskExpectedRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetDirectoryName($taskSharedRoot)) 'NeversoftMultitool'))
$taskEvidenceRoot = [IO.Path]::GetFullPath((Join-Path $taskSharedRoot 'TestOutput/focused-test-build'))
$taskPlanPath = Join-Path $taskEvidenceRoot 'focused-plan.json'
$taskImportPath = Join-Path $taskEvidenceRoot 'focused-import.targets'
if (-not $Run) {
    [ordered]@{status='source-only-not-executed';target=$taskTarget;cases=@('valid','normal-OutDir-rejected','missing-initial-sources-rejected','disabled-reporters-rejected');
        sdkInvoked=$false;remaining='Actual focused compilation and its final generated-source guard remain unqualified.'} | ConvertTo-Json
    return
}
if (-not $IsWindows) { throw 'This bounded real-checkout harness is Windows only.' }
$taskPlan = Get-Content -LiteralPath $taskPlanPath -Raw | ConvertFrom-Json
$taskRoot = [IO.Path]::GetFullPath($taskPlan.root)
if (-not $taskRoot.Equals($taskExpectedRoot,[StringComparison]::OrdinalIgnoreCase) -or
    $taskPlan.project -ne 'tests/NeversoftMultitool.Tests/NeversoftMultitool.Tests.csproj') {
    throw 'Only the reviewed actual NMT test project is permitted.'
}
$taskProject = [IO.Path]::GetFullPath((Join-Path $taskRoot $taskPlan.project))
$taskTestDirectory = [IO.Path]::GetDirectoryName($taskProject)
$taskWorkspace = [IO.Path]::GetFullPath((Join-Path $taskRoot 'TestOutput/focused-test-compilation'))
Import-Module (Join-Path $PSScriptRoot '../scripts/FocusedWorkspaceBoundary.psm1') -Force
Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
if (Test-Path -LiteralPath $taskWorkspace) { throw 'The disposable focused workspace must be absent; this harness never cleans it.' }
if ($env:BeforeMicrosoftNETSdkTargets) { throw 'An inherited SDK hook must not be replaced.' }
# Refuse a changed import/target shape before entering any MSBuild process. The
# selected target must remain independent of generators and all writing tasks.
[xml]$taskImport = Get-Content -LiteralPath $taskImportPath -Raw
$taskGuard = @($taskImport.Project.Target | Where-Object { $_.Name -eq $taskTarget })
if ($taskGuard.Count -ne 1 -or $taskGuard[0].GetAttribute('DependsOnTargets') -or
    $taskImport.Project.GetAttribute('InitialTargets') -ne $taskTarget) {
    throw 'The reviewed independent V2 initial guard is unavailable.'
}
foreach ($taskChild in $taskGuard[0].ChildNodes) {
    if ($taskChild.NodeType -eq [Xml.XmlNodeType]::Element -and $taskChild.Name -notin @('PropertyGroup','ItemGroup','Error','Message')) {
        throw "The early guard contains an unreviewed task: $($taskChild.Name)"
    }
}
# Use the same configuration/membership checks as the build wrapper, including
# compatibility with older plans that also recorded authored C# hashes.
& python -B -X utf8 (Join-Path $taskSharedRoot 'tools/scripts/focused_test_build.py') verify
if ($LASTEXITCODE -ne 0) { throw 'Focused source membership/project/assets changed.' }

function Get-GuardNormalSnapshot {
    # Record metadata for the normal Full test output graph; hash the principal
    # test artifacts, generated C# support and original restore inputs only.
    foreach ($taskRequiredBinary in @('bin/Release/net10.0/NeversoftMultitool.Tests.dll','obj/Release/net10.0/NeversoftMultitool.Tests.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $taskTestDirectory $taskRequiredBinary) -PathType Leaf)) {
            throw "A normal Full binary needed for preservation evidence is absent: $taskRequiredBinary"
        }
    }
    $taskNormalFiles = @(
        foreach ($taskRelativeDirectory in @('bin/Release/net10.0','obj/Release/net10.0')) {
            $taskNormalDirectory = Join-Path $taskTestDirectory $taskRelativeDirectory
            if (Test-Path -LiteralPath $taskNormalDirectory -PathType Container) {
                Get-ChildItem -LiteralPath $taskNormalDirectory -File -Recurse -Force
            }
        }
        foreach ($taskRelativeFile in @('obj/project.assets.json','obj/NeversoftMultitool.Tests.csproj.nuget.g.props','obj/NeversoftMultitool.Tests.csproj.nuget.g.targets','packages.lock.json')) {
            Get-Item -LiteralPath (Join-Path $taskTestDirectory $taskRelativeFile) -Force
        }
    ) | Sort-Object -Property FullName -Unique
    if ($taskNormalFiles.Count -gt 2048) { throw 'The normal-output metadata manifest would exceed 2048 files.' }
    $taskHashBytes = 0L
    @(
        foreach ($taskNormalFile in $taskNormalFiles) {
            $taskRelative = [IO.Path]::GetRelativePath($taskTestDirectory,$taskNormalFile.FullName).Replace('\','/')
            $taskHash = $null
            if ($taskNormalFile.Name -match '^NeversoftMultitool\.Tests\.(dll|pdb|exe|xml|deps\.json|runtimeconfig\.json)$' -or
                ($taskRelative.StartsWith('obj/Release/net10.0/') -and $taskNormalFile.Extension -eq '.cs') -or
                $taskRelative -in @('obj/project.assets.json','obj/NeversoftMultitool.Tests.csproj.nuget.g.props','obj/NeversoftMultitool.Tests.csproj.nuget.g.targets','packages.lock.json')) {
                $taskHashBytes += $taskNormalFile.Length
                if ($taskHashBytes -gt 256MB) { throw 'The selected normal-output content hashes would exceed 256 MiB of reads.' }
                $taskHash = (Get-FileHash -LiteralPath $taskNormalFile.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
            }
            [ordered]@{path=$taskRelative;length=$taskNormalFile.Length;lastWriteUtcTicks=$taskNormalFile.LastWriteTimeUtc.Ticks;sha256=$taskHash}
        }
    )
}

function ConvertTo-GuardCanonicalPath([string]$Value) {
    [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Value)).ToLowerInvariant()
}

$taskEvidence = Join-Path $taskEvidenceRoot ('guard-evaluation-' + [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
$null = New-Item -ItemType Directory -Path $taskEvidence
$taskCases = @(
    @{name='valid';extra=@();exitZero=$true;diagnostic=$null},
    @{name='normal-OutDir-rejected';extra=@('-p:OutDir=' + (Join-Path $taskTestDirectory 'bin/Release/net10.0/'));exitZero=$false;diagnostic='OutDir'},
    @{name='missing-initial-sources-rejected';extra=@('-p:EnableDefaultCompileItems=false');exitZero=$false;diagnostic='(?i)(missing|absent|membership)'},
    @{name='disabled-reporters-rejected';extra=@('-p:XunitRegisterBuiltInRunnerReporters=false');exitZero=$false;diagnostic='(?i)(reporter|XunitRegisterBuiltInRunnerReporters)'}
)
$taskResults = [Collections.Generic.List[object]]::new()
$taskLease = $null
$taskBefore = $null
$taskFailure = $null
$taskSavedEnvironment = @{}
$taskSavedLocation = Get-Location
$taskSummary = [ordered]@{status='not-complete';target=$taskTarget;project=$taskProject;workspace=$taskWorkspace;cases=$taskResults;normalOutputsUnchanged=$false;
    noFocusedWorkspaceObserved=$false;restoreRequested=$false;compilerRequested=$false;applicationBuildRequested=$false;testsRequested=$false;
    remaining='Actual focused compilation and its final generated-source guard remain unqualified.'}
try {
    Import-Module (Join-Path $taskRoot 'shared/Multitool.Shared/tools/scripts/Multitool.Build.psm1') -Force
    $taskLease = Enter-MultitoolBuildSlot -RepoRoot $taskRoot -TimeoutSeconds $AdmissionTimeoutSeconds -MinFreeGB 1 -MinCommitHeadroomGB 4
    $taskSummary.admission = [ordered]@{key=$taskLease.Key;slot=$taskLease.SlotIndex;freeGB=$taskLease.FreeGB;commitHeadroomGB=$taskLease.CommitHeadroomGB}
    foreach ($taskEntry in @{DOTNET_gcServer='0';DOTNET_GCConserveMemory='5';MSBUILDDISABLENODEREUSE='1';DOTNET_CLI_TELEMETRY_OPTOUT='1';DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1';DOTNET_NOLOGO='1'}.GetEnumerator()) {
        $taskSavedEnvironment[$taskEntry.Key] = [Environment]::GetEnvironmentVariable($taskEntry.Key,'Process')
        [Environment]::SetEnvironmentVariable($taskEntry.Key,$taskEntry.Value,'Process')
    }
    Set-Location -LiteralPath $taskRoot
    $taskBefore = @(Get-GuardNormalSnapshot)
    $taskBefore | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $taskEvidence 'normal-before.json') -Encoding utf8
    $taskBeforeJson = ConvertTo-Json -InputObject $taskBefore -Depth 5 -Compress
    foreach ($taskCase in $taskCases) {
        Assert-FocusedWorkspaceAncestors -CheckoutRoot $taskRoot -Workspace $taskWorkspace
        if (Test-Path -LiteralPath $taskWorkspace) { throw 'A focused workspace appeared before a case; preserve it for investigation.' }
        $taskLog = Join-Path $taskEvidence ($taskCase.name + '.log')
        $taskArguments = @('msbuild',$taskProject,'-nologo','-noAutoResponse','-m:1','-nodeReuse:false','-verbosity:minimal',('-target:' + $taskTarget),
            '-p:Configuration=Release','-p:AnalyzerProfile=Full','-p:TargetFramework=net10.0','-p:BuildProjectReferences=false','-p:RestoreLockedMode=true',
            '-p:MultitoolFocusedCompile=true','-p:UseSharedCompilation=false',('-p:BeforeMicrosoftNETSdkTargets=' + $taskImportPath)) + $taskCase.extra
        if ($taskCase.exitZero) {
            $taskArguments += '-getProperty:OutputPath,IntermediateOutputPath,OutDir,TargetDir,TargetPath,ProjectAssetsFile,MSBuildProjectExtensionsPath,NETCoreSdkVersion'
            $taskArguments += '-getItem:Compile'
        }
        & $Dotnet @taskArguments *> $taskLog
        $taskExit = $LASTEXITCODE
        $taskResult = [ordered]@{name=$taskCase.name;exitCode=$taskExit;expectedExitZero=$taskCase.exitZero;log=$taskLog;passed=$false;workspaceAbsent=$false;normalOutputsUnchanged=$false}
        $taskResults.Add($taskResult)
        if ((Get-Item -LiteralPath $taskLog).Length -gt 1MB) { throw "Guard diagnostic log exceeded 1 MiB; preserved at $taskLog" }
        $taskLogBody = Get-Content -LiteralPath $taskLog -Raw
        $taskResult.workspaceAbsent = -not (Test-Path -LiteralPath $taskWorkspace)
        $taskAfterCase = @(Get-GuardNormalSnapshot)
        $taskResult.normalOutputsUnchanged = (ConvertTo-Json -InputObject $taskAfterCase -Depth 5 -Compress) -ceq $taskBeforeJson
        if (-not $taskResult.workspaceAbsent -or -not $taskResult.normalOutputsUnchanged) { throw "Case $($taskCase.name) changed a monitored output; preserve all evidence." }
        if (($taskExit -eq 0) -ne $taskCase.exitZero) { throw "Unexpected exit code in $($taskCase.name); see $taskLog" }
        if ($taskCase.diagnostic -and $taskLogBody -notmatch $taskCase.diagnostic) { throw "Expected guard diagnostic absent in $($taskCase.name); see $taskLog" }
        if ($taskCase.exitZero) {
            if ($taskLogBody -notmatch '(?s)(\{\s*"Properties"\s*:.*\})\s*$') { throw 'The valid case did not return evaluated property/item JSON.' }
            $taskEvaluated = $Matches[1] | ConvertFrom-Json
            $taskEvaluated | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath (Join-Path $taskEvidence 'valid-evaluated.json') -Encoding utf8
            $taskExpectedPaths = @{
                OutputPath=(Join-Path $taskWorkspace 'bin/Release/net10.0');OutDir=(Join-Path $taskWorkspace 'bin/Release/net10.0');TargetDir=(Join-Path $taskWorkspace 'bin/Release/net10.0');
                IntermediateOutputPath=(Join-Path $taskWorkspace 'obj/Release/net10.0');TargetPath=(Join-Path $taskWorkspace 'bin/Release/net10.0/NeversoftMultitool.Tests.dll');
                ProjectAssetsFile=(Join-Path $taskTestDirectory 'obj/project.assets.json');MSBuildProjectExtensionsPath=(Join-Path $taskTestDirectory 'obj')
            }
            foreach ($taskProperty in $taskExpectedPaths.GetEnumerator()) {
                if ((ConvertTo-GuardCanonicalPath $taskEvaluated.Properties.($taskProperty.Key)) -ne (ConvertTo-GuardCanonicalPath $taskProperty.Value)) {
                    throw "Unexpected evaluated $($taskProperty.Key) in the valid case."
                }
            }
            if ($taskEvaluated.Properties.NETCoreSdkVersion -ne '10.0.401') { throw 'The valid case used a different SDK than the reviewed V2 import.' }
            $taskActualSources = @($taskEvaluated.Items.Compile | ForEach-Object { ConvertTo-GuardCanonicalPath $_.FullPath } | Sort-Object)
            $taskExpectedSources = @($taskPlan.initialAbsoluteSources | ForEach-Object { ConvertTo-GuardCanonicalPath $_ } | Sort-Object)
            if (($taskActualSources -join "`n") -cne ($taskExpectedSources -join "`n")) { throw 'Evaluated initial Compile membership differs from the explicit plan.' }
        }
        $taskResult.passed = $true
    }
    $taskSummary.status = 'passed-early-target-only-not-focused-compilation'
}
catch {
    $taskFailure = $_
    $taskSummary.status = 'failed-evidence-preserved'
    $taskSummary.failure = $_.Exception.Message
}
finally {
    try {
        if ($null -ne $taskBefore) {
            $taskAfter = @(Get-GuardNormalSnapshot)
            $taskAfter | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $taskEvidence 'normal-after.json') -Encoding utf8
            $taskSummary.normalOutputsUnchanged = (ConvertTo-Json -InputObject $taskAfter -Depth 5 -Compress) -ceq $taskBeforeJson
        }
        $taskSummary.noFocusedWorkspaceObserved = -not (Test-Path -LiteralPath $taskWorkspace)
        $taskSummary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $taskEvidence 'summary.json') -Encoding utf8
    }
    finally {
        Set-Location -LiteralPath $taskSavedLocation.Path
        foreach ($taskEnvironmentName in $taskSavedEnvironment.Keys) {
            [Environment]::SetEnvironmentVariable($taskEnvironmentName,$taskSavedEnvironment[$taskEnvironmentName],'Process')
        }
        if ($null -ne $taskLease) { Exit-MultitoolBuildSlot $taskLease }
    }
}
Write-Output "Guard evidence retained at $taskEvidence"
if ($null -ne $taskFailure) { throw $taskFailure }
if (-not $taskSummary.normalOutputsUnchanged -or -not $taskSummary.noFocusedWorkspaceObserved) { throw 'A final output-preservation assertion failed; evidence is retained.' }
