<#
.SYNOPSIS Profiles one real compilation through the shared build coordinator on Windows.
.DESCRIPTION Writes detailed analyzer timings, a binlog, and sampled compiler/process memory.
The timeout applies to the owned process tree, including compilation, not just build admission.
Dependencies must already be built; BuildProjectReferences=false isolates the selected project.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RepoRoot,
    [Parameter(Mandatory)][string]$Project,
    [ValidateSet('Development', 'Full')][string]$AnalyzerProfile = 'Full',
    [ValidateSet('Default', 'Parallel', 'Serial')][string]$CompilerMode = 'Default',
    [ValidateRange(1, 64)][int]$MaxNodes = 1,
    [ValidateRange(1, 128)][double]$CompilerHeapCapGB = 6,
    [ValidateRange(0, 64)][int]$ProcessorCount = 0,
    [ValidateRange(10, 3600)][int]$TimeoutSeconds = 300,
    [ValidatePattern('^[a-zA-Z0-9_-]+$')][string]$RunName = 'analyzer-profile',
    [string]$Framework = 'net10.0'
)
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Memory sampling currently requires Windows CIM process information.' }
$root = (Resolve-Path -LiteralPath $RepoRoot).Path
$projectPath = (Resolve-Path -LiteralPath (Join-Path $root $Project)).Path
$output = Join-Path $root ('TestOutput/analyzer-profiles/{0}-{1}' -f $RunName, (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$null = New-Item -ItemType Directory -Path $output -Force
$build = @{
    Project = $projectPath
    Framework = $Framework
    AnalyzerProfile = $AnalyzerProfile
    Configuration = 'Release'
    Isolated = $true
    MaxNodes = $MaxNodes
    CompilerHeapCapGB = $CompilerHeapCapGB
    Property = @('ReportAnalyzer=true', 'BuildProjectReferences=false')
    BuildArgs = @('-t:Rebuild', '-v:detailed', "-bl:$output/build.binlog")
}
if ($CompilerMode -ne 'Default') { $build.CompilerParallel = $CompilerMode -eq 'Parallel' }
@{ root = $root; build = $build } | ConvertTo-Json -Depth 6 |
    Set-Content -LiteralPath (Join-Path $output 'invocation.json')
@'
param([string]$ConfigurationFile)
$ErrorActionPreference = 'Stop'
$invocation = Get-Content -LiteralPath $ConfigurationFile -Raw | ConvertFrom-Json -AsHashtable
Set-Location -LiteralPath $invocation.root
$arguments = $invocation.build
& (Join-Path $invocation.root 'tools/scripts/build.ps1') @arguments
exit $LASTEXITCODE
'@ | Set-Content -LiteralPath (Join-Path $output 'invoke.ps1')

$start = [Diagnostics.ProcessStartInfo]::new((Get-Command pwsh -CommandType Application).Source)
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
if ($ProcessorCount -gt 0) { $start.Environment['DOTNET_PROCESSOR_COUNT'] = [string]$ProcessorCount }
foreach ($argument in @('-NoProfile', '-File', (Join-Path $output 'invoke.ps1'),
                         '-ConfigurationFile', (Join-Path $output 'invocation.json'))) {
    $start.ArgumentList.Add($argument)
}
$process = [Diagnostics.Process]::new()
$process.StartInfo = $start
$clock = [Diagnostics.Stopwatch]::StartNew()
$samples = [Collections.Generic.List[object]]::new()
$owned = [Collections.Generic.HashSet[int]]::new()
$timedOut = $false
$started = $false
$stdout = [IO.File]::Open((Join-Path $output 'build.log'), 'CreateNew', 'Write', 'ReadWrite')
$stderr = [IO.File]::Open((Join-Path $output 'stderr.log'), 'CreateNew', 'Write', 'ReadWrite')
try {
    $null = $process.Start()
    $started = $true
    $null = $owned.Add($process.Id)
    $stdoutCopy = $process.StandardOutput.BaseStream.CopyToAsync($stdout)
    $stderrCopy = $process.StandardError.BaseStream.CopyToAsync($stderr)
    Write-Host "Profiling $AnalyzerProfile / $CompilerMode; evidence: $output"
    while (-not $process.HasExited) {
        $snapshot = @(Get-CimInstance Win32_Process -Property ProcessId,ParentProcessId,Name,WorkingSetSize,PrivatePageCount)
        do {
            $added = $false
            foreach ($item in $snapshot) {
                if ($owned.Contains([int]$item.ParentProcessId) -and $owned.Add([int]$item.ProcessId)) { $added = $true }
            }
        } while ($added)
        $active = @($snapshot | Where-Object { $owned.Contains([int]$_.ProcessId) })
        $compilers = @($active | Where-Object Name -eq 'csc.exe')
        $samples.Add([pscustomobject]@{
            seconds = [Math]::Round($clock.Elapsed.TotalSeconds, 3)
            compilerWorkingSetBytes = [long](($compilers | Measure-Object WorkingSetSize -Sum).Sum)
            compilerPrivateBytes = [long](($compilers | Measure-Object PrivatePageCount -Sum).Sum)
            totalWorkingSetBytes = [long](($active | Measure-Object WorkingSetSize -Sum).Sum)
            compilerCount = $compilers.Count
        })
        if ($clock.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
            $timedOut = $true
            $process.Kill($true)
            break
        }
        $null = $process.WaitForExit(1000)
    }
    $process.WaitForExit()
    $null = $stdoutCopy.GetAwaiter().GetResult()
    $null = $stderrCopy.GetAwaiter().GetResult()
    $clock.Stop()
    $exitCode = if ($timedOut) { 124 } else { $process.ExitCode }
}
finally {
    if ($started -and -not $process.HasExited) { $process.Kill($true); $process.WaitForExit() }
    $stdout.Dispose()
    $stderr.Dispose()
    $process.Dispose()
}
$samples | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'memory-samples.json')
$summary = [ordered]@{
    profile = $AnalyzerProfile; compilerMode = $CompilerMode; maxNodes = $MaxNodes
    processorCount = $ProcessorCount
    heapCapGiB = $CompilerHeapCapGB; elapsedSeconds = $clock.Elapsed.TotalSeconds
    exitCode = $exitCode; timedOut = $timedOut
    peakCompilerWorkingSetBytes = ($samples | Measure-Object compilerWorkingSetBytes -Maximum).Maximum
    peakCompilerPrivateBytes = ($samples | Measure-Object compilerPrivateBytes -Maximum).Maximum
    peakProcessTreeWorkingSetBytes = ($samples | Measure-Object totalWorkingSetBytes -Maximum).Maximum
    evidenceDirectory = $output
    note = 'One-second sampled process memory; not managed allocation attribution or exact peak memory.'
}
$summary | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'summary.json')
$summary | ConvertTo-Json
exit $exitCode
