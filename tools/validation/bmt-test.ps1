<#
.SYNOPSIS
    Runs BethesdaMultitool's test suite safely. Refuses to run unfiltered.

.DESCRIPTION
    BethesdaMultitool.Tests.exe parallelises by collection at one thread per CPU thread by
    default, and the retail-asset tests each build a full FalloutNV.esm pipeline. Concurrent
    collections multiply a large working set; repeated unfiltered runs have starved this
    machine of RAM badly enough to take a session down, and a single unfiltered run costs
    25-60 minutes. This wrapper is the only sanctioned entry point.

    Guards:
      * At least one filter is required. Without one the script exits 2 without running.
      * --max-threads defaults to 4 rather than one-per-CPU-thread.
      * -MinimumExpectedTests is passed through so a filter that silently matches nothing
        fails instead of reporting a hollow success.
      * Results are written to TestOutput/<label>.junit.xml (this runner has no --report-trx).

    Filter syntax trap, encoded here because the runner does not explain it well:
    --filter-class supports '*' only at the BEGINNING and/or END of a filter.
    '*SourceContract*Tests' is rejected - the runner prints help and exits 5.
    '*SourceContractTests' is correct.

.EXAMPLE
    ./bmt-test.ps1 -Repo C:/dev/Multitool/BethesdaMultitool -FilterClass '*SourceContractTests' -Label contract -MinimumExpectedTests 400

.EXAMPLE
    ./bmt-test.ps1 -BucketB -FilterTrait 'Category=BucketB' -Label bucket-b
#>
[CmdletBinding()]
param(
    [string[]] $FilterClass,
    [string[]] $FilterMethod,
    [string[]] $FilterNamespace,
    [string[]] $FilterTrait,
    [string]   $Label = 'run',
    [int]      $MinimumExpectedTests = 0,
    [string]   $MaxThreads = '4',
    [switch]   $BucketB,
    [switch]   $FailSkips,
    [string]   $Configuration = 'Release',
    [string]   $Repo,
    # A full-suite reconciliation run is occasionally legitimate - the recorded Bucket B totals are
    # whole-suite figures. Requiring an explicit switch AND a thread cap keeps that case expressible
    # without normalising the accidental unfiltered run this wrapper exists to prevent.
    [switch]   $AllowUnfiltered
)

$ErrorActionPreference = 'Stop'
if (-not $Repo) {
    # tools/validation/ inside Multitool.Shared -> the sibling application checkout
    $Repo = Join-Path (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))) 'BethesdaMultitool'
}
$repo = $Repo
if (-not (Test-Path $repo)) {
    [Console]::Error.WriteLine("BethesdaMultitool checkout not found: $repo")
    [Console]::Error.WriteLine("Pass -Repo <path> to point at it.")
    exit 2
}
$exe  = Join-Path $repo "tests/BethesdaMultitool.Tests/bin/$Configuration/net10.0/BethesdaMultitool.Tests.exe"

# pwsh -File collapses an array argument into a single comma-joined string, so a caller using
# -File would otherwise hand us "'a','b'" as one filter and trip the wildcard guard below.
# Normalise both invocation styles before validating.
function Split-Filters([string[]] $values) {
    if (-not $values) { return @() }
    $out = @()
    foreach ($v in $values) {
        foreach ($part in ($v -split ',')) {
            $t = $part.Trim().Trim("'").Trim('"')
            if ($t) { $out += $t }
        }
    }
    return $out
}
$FilterClass     = Split-Filters $FilterClass
$FilterMethod    = Split-Filters $FilterMethod
$FilterNamespace = Split-Filters $FilterNamespace
$FilterTrait     = Split-Filters $FilterTrait

if ($AllowUnfiltered) {
    $cap = 0
    if (-not [int]::TryParse($MaxThreads, [ref] $cap) -or $cap -lt 1 -or $cap -gt 4) {
        [Console]::Error.WriteLine("-AllowUnfiltered requires an explicit -MaxThreads between 1 and 4; got '$MaxThreads'.")
        [Console]::Error.WriteLine("An unfiltered run at one thread per CPU thread has previously exhausted this machine's memory.")
        exit 2
    }
    Write-Host "bmt-test: UNFILTERED run explicitly authorised at --max-threads $MaxThreads. Expect 25-60 minutes."
}
elseif (-not ($FilterClass -or $FilterMethod -or $FilterNamespace -or $FilterTrait)) {
    [Console]::Error.WriteLine(@'
Refusing to run BethesdaMultitool.Tests unfiltered.

Pass at least one of -FilterClass, -FilterMethod, -FilterNamespace or -FilterTrait.
An unfiltered run parallelises retail-asset pipelines across every CPU thread, costs
25-60 minutes, and has previously exhausted this machine's memory.
'@)
    exit 2
}

if (-not (Test-Path $exe)) {
    [Console]::Error.WriteLine("Test executable not found: $exe")
    [Console]::Error.WriteLine("Build it first: dotnet build tests/BethesdaMultitool.Tests/BethesdaMultitool.Tests.csproj -c $Configuration")
    exit 2
}

foreach ($f in @($FilterClass) + @($FilterMethod) + @($FilterNamespace)) {
    if ($f -and $f.Length -gt 2 -and $f.Substring(1, $f.Length - 2).Contains('*')) {
        [Console]::Error.WriteLine("Filter '$f' has a '*' in the middle. The runner only supports '*' at the beginning and/or end, and rejects anything else with exit 5.")
        exit 2
    }
}

$out = Join-Path $repo 'TestOutput'
New-Item -ItemType Directory -Force -Path $out | Out-Null

$runArgs = @('--max-threads', $MaxThreads)
foreach ($f in $FilterClass)     { $runArgs += @('--filter-class', $f) }
foreach ($f in $FilterMethod)    { $runArgs += @('--filter-method', $f) }
foreach ($f in $FilterNamespace) { $runArgs += @('--filter-namespace', $f) }
foreach ($f in $FilterTrait)     { $runArgs += @('--filter-trait', $f) }
if ($MinimumExpectedTests -gt 0) { $runArgs += @('--minimum-expected-tests', $MinimumExpectedTests) }
if ($FailSkips)                  { $runArgs += @('--fail-skips', 'on') }
$runArgs += @('--results-directory', $out, '--report-junit', '--report-junit-filename', "$Label.junit.xml")

Import-Module (Join-Path $PSScriptRoot '../scripts/Multitool.Build.psm1') -Force
$testLease = $null
$previousBucket = [Environment]::GetEnvironmentVariable('RUN_BUCKET_B', 'Process')
try {
    $testLease = Enter-MultitoolBuildSlot -RepoRoot $repo
    if ($BucketB) { $env:RUN_BUCKET_B = '1' }
    Write-Host "bmt-test: $exe $($runArgs -join ' ')"
    & $exe @runArgs
    $code = $LASTEXITCODE
}
finally {
    try { [Environment]::SetEnvironmentVariable('RUN_BUCKET_B', $previousBucket, 'Process') }
    finally { if ($null -ne $testLease) { Exit-MultitoolBuildSlot $testLease } }
}
Write-Host "bmt-test: exit $code"
exit $code
