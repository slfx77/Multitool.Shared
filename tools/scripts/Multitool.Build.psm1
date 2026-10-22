# Shared build admission and invocation. Donor attribution: build-coordination.md.
Set-StrictMode -Version Latest
# Production callers share this fixed pool. Tests replace it only inside their module instance.
$script:MultitoolBuildMutexPrefix = 'Global\Multitool.Build.v1'

function Get-MultitoolBuildKey {
    <# .SYNOPSIS Returns the stable mutex/compiler identity for an existing checkout. #>
    param([Parameter(Mandatory)][string]$RepoRoot)
    $path = (Resolve-Path -LiteralPath $RepoRoot -ErrorAction Stop).ProviderPath.TrimEnd('\', '/')
    if ($IsWindows) { $path = $path.ToLowerInvariant() }
    return [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($path))).Substring(0, 32).ToLowerInvariant()
}

function Get-MultitoolFreeMemoryGB {
    <# .SYNOPSIS Measures available physical memory; fails rather than inventing capacity. #>
    if ($IsWindows) {
        return (Get-MultitoolBuildMemory).FreeGB
    }
    if (Test-Path -LiteralPath '/proc/meminfo') {
        $line = Get-Content -LiteralPath '/proc/meminfo' | Where-Object { $_ -match '^MemAvailable:' }
        if ($line -match '^MemAvailable:\s+(\d+)\s+kB') { return [double]$Matches[1] / 1MB }
    }
    throw 'Available physical memory cannot be measured on this host.'
}

function Get-MultitoolWindowsPerformanceInformation {
    <# .SYNOPSIS Reads the native page counters in-process, without a provider or built project dependency. #>
    if (-not ('Slfx77.Multitool.BuildTools.WindowsMemoryV1' -as [type])) {
        # Keep import and non-Windows/mock paths free of compilation and native calls.
        # Layout and scaling follow Media.Processing/Processes/SystemAvailableMemory.cs.
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.BuildTools
{
    public static class WindowsMemoryV1
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct PerformanceInformation
        {
            public uint Size;
            public UIntPtr CommitTotal;
            public UIntPtr CommitLimit;
            public UIntPtr CommitPeak;
            public UIntPtr PhysicalTotal;
            public UIntPtr PhysicalAvailable;
            public UIntPtr SystemCache;
            public UIntPtr KernelTotal;
            public UIntPtr KernelPaged;
            public UIntPtr KernelNonpaged;
            public UIntPtr PageSize;
            public uint HandleCount;
            public uint ProcessCount;
            public uint ThreadCount;
        }

        [DllImport("kernel32.dll", EntryPoint = "K32GetPerformanceInfo", ExactSpelling = true, SetLastError = true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetPerformanceInfo(out PerformanceInformation information, uint size);

        public static PerformanceInformation Capture()
        {
            uint size = (uint)Marshal.SizeOf<PerformanceInformation>();
            PerformanceInformation information;
            if (!GetPerformanceInfo(out information, size))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read current Windows memory capacity.");
            if (information.Size != size)
                throw new IOException("Invalid memory snapshot: Windows returned an incomplete performance observation.");
            return information;
        }
    }
}
'@ -ErrorAction Stop
    }
    return [Slfx77.Multitool.BuildTools.WindowsMemoryV1]::Capture()
}

function ConvertFrom-MultitoolWindowsPerformanceInformation {
    <# .SYNOPSIS Validates native page counters before exact, checked byte scaling. #>
    param($Information)
    $snapshots = @($Information)
    if ($snapshots.Count -ne 1 -or $null -eq $snapshots[0]) {
        throw 'Invalid memory snapshot: expected one Windows performance observation.'
    }
    $pages = @{}
    foreach ($name in 'PageSize', 'PhysicalTotal', 'PhysicalAvailable', 'CommitTotal', 'CommitLimit') {
        $property = $snapshots[0].PSObject.Properties[$name]
        if ($null -eq $property -or $null -eq $property.Value) {
            throw "Invalid memory snapshot: $name is missing."
        }
        try {
            $raw = $property.Value
            if ($raw -is [UIntPtr]) { $raw = $raw.ToUInt64() }
            $finite = [double]$raw
            $value = [decimal]$raw
        }
        catch { throw "Invalid memory snapshot: $name is not a numeric page counter." }
        if (-not [double]::IsFinite($finite) -or $value -lt 0 -or $value -ne [decimal]::Truncate($value)) {
            throw "Invalid memory snapshot: $name must be a finite nonnegative integer."
        }
        $pages[$name] = $value
    }
    # Decimal comparisons preserve Int64.MaxValue exactly, unlike its rounded double representation.
    $maximumBytes = [decimal][long]::MaxValue
    if ($pages.PageSize -le 0 -or $pages.PageSize -gt $maximumBytes -or
        $pages.PhysicalTotal -le 0 -or $pages.CommitLimit -le 0 -or
        $pages.PhysicalAvailable -gt $pages.PhysicalTotal -or $pages.CommitTotal -gt $pages.CommitLimit -or
        $pages.PhysicalTotal -gt $maximumBytes / $pages.PageSize -or
        $pages.CommitLimit -gt $maximumBytes / $pages.PageSize) {
        throw 'Invalid memory snapshot: Windows page counters are inconsistent or overflow supported byte counts.'
    }
    return [pscustomobject]@{
        AvailableBytes = [long]($pages.PhysicalAvailable * $pages.PageSize)
        CommittedBytes = [long]($pages.CommitTotal * $pages.PageSize)
        CommitLimit = [long]($pages.CommitLimit * $pages.PageSize)
    }
}

function Get-MultitoolWindowsMemoryCounters {
    <# .SYNOPSIS Supplies validated byte counters; tests replace this private seam without invoking native code. #>
    return ConvertFrom-MultitoolWindowsPerformanceInformation (Get-MultitoolWindowsPerformanceInformation)
}

function Get-MultitoolBuildMemory {
    <#
    .SYNOPSIS Reads physical availability and current Windows commit capacity without starting another host.
    .DESCRIPTION CommitLimit already includes physical memory and currently allocated pagefile capacity.
    Configured future pagefile growth is not available capacity. Non-Windows retains physical admission.
    Missing, nonfinite, negative or inconsistent counters fail rather than inventing headroom.
    #>
    if (-not $IsWindows) {
        $free = Get-MultitoolFreeMemoryGB
        if (-not [double]::IsFinite($free) -or $free -lt 0) {
            throw 'Invalid memory snapshot: available physical memory must be finite and nonnegative.'
        }
        return [pscustomobject]@{ FreeGB = $free; CommittedGB = $null; CommitLimitGB = $null; CommitHeadroomGB = $null }
    }
    $snapshots = @(Get-MultitoolWindowsMemoryCounters)
    if ($snapshots.Count -ne 1 -or $null -eq $snapshots[0]) {
        throw 'Invalid memory snapshot: expected one Windows memory-counter instance.'
    }
    $counters = @{}
    foreach ($name in 'AvailableBytes', 'CommittedBytes', 'CommitLimit') {
        $property = $snapshots[0].PSObject.Properties[$name]
        if ($null -eq $property -or $null -eq $property.Value) {
            throw "Invalid memory snapshot: $name is missing."
        }
        try { $value = [double]$property.Value }
        catch { throw "Invalid memory snapshot: $name is not a numeric byte count." }
        if (-not [double]::IsFinite($value) -or $value -lt 0) {
            throw "Invalid memory snapshot: $name must be finite and nonnegative."
        }
        $counters[$name] = $value
    }
    if ($counters.CommitLimit -le 0 -or $counters.CommittedBytes -gt $counters.CommitLimit) {
        throw 'Invalid memory snapshot: committed bytes must not exceed a positive current commit limit.'
    }
    return [pscustomobject]@{
        FreeGB = $counters.AvailableBytes / 1GB
        CommittedGB = $counters.CommittedBytes / 1GB
        CommitLimitGB = $counters.CommitLimit / 1GB
        CommitHeadroomGB = ($counters.CommitLimit - $counters.CommittedBytes) / 1GB
    }
}

function Get-MultitoolBuildMemoryStatus {
    <# .SYNOPSIS Describes measured admission capacity and thresholds, including an unavailable slot sample. #>
    param($Memory, [double]$MinFreeGB, [double]$MinCommitHeadroomGB)
    $physical = if ($null -eq $Memory) { 'not sampled' } else { "$([Math]::Round($Memory.FreeGB, 2)) GiB" }
    $status = "physical available $physical (minimum $MinFreeGB GiB)"
    if ($IsWindows) {
        $commit = if ($null -eq $Memory) { 'not sampled' } else { "$([Math]::Round($Memory.CommitHeadroomGB, 2)) GiB" }
        $status += "; commit headroom $commit (minimum $MinCommitHeadroomGB GiB)"
    }
    return $status
}

function Enter-MultitoolBuildSlot {
    <#
    .SYNOPSIS Acquires checkout exclusion and one of two machine-wide build slots.
    .DESCRIPTION Mutexes recover abandoned owners. A single deadline covers checkout,
    slot and memory admission. Release the returned lease on the acquiring thread.
    #>
    param(
        [Parameter(Mandatory)][string]$RepoRoot,
        [ValidateRange(0.01, 86400)][double]$TimeoutSeconds = 5400,
        [ValidateRange(0, 1024)][double]$MinFreeGB = $(if ($IsWindows) { 1 } else { 4 }),
        [ValidateRange(0, 1024)][double]$MinCommitHeadroomGB = 4
    )
    $key = Get-MultitoolBuildKey $RepoRoot
    $lease = [pscustomobject]@{
        Key = $key; Checkout = [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.repo.$key")
        CheckoutHeld = $false; Slot = $null; SlotIndex = 0; FreeGB = 0.0; Released = $false
        CommittedGB = $null; CommitLimitGB = $null; CommitHeadroomGB = $null
        MinFreeGB = $MinFreeGB
        MinCommitHeadroomGB = $(if ($IsWindows) { $MinCommitHeadroomGB } else { $null })
    }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $memory = $null
    try {
        try { $lease.CheckoutHeld = $lease.Checkout.WaitOne([TimeSpan]::FromSeconds($TimeoutSeconds)) }
        catch [Threading.AbandonedMutexException] { $lease.CheckoutHeld = $true }
        if (-not $lease.CheckoutHeld) { throw 'Timed out waiting for the checkout build lock.' }
        while ($null -eq $lease.Slot) {
            if ($clock.Elapsed.TotalSeconds -ge $TimeoutSeconds) {
                $status = Get-MultitoolBuildMemoryStatus $memory $MinFreeGB $MinCommitHeadroomGB
                throw "Timed out waiting for build admission. Last slot-held sample: $status."
            }
            for ($i = 0; $i -lt 2; $i++) {
                $index = 1 + (($PID + $i) % 2)
                $candidate = [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.slot$index")
                $held = $false
                try {
                    try { $held = $candidate.WaitOne(0) }
                    catch [Threading.AbandonedMutexException] { $held = $true }
                    if ($held) {
                        # Measure under the slot; no compiler/process cleanup is part of admission.
                        $memory = Get-MultitoolBuildMemory
                        $lease.FreeGB = $memory.FreeGB
                        $lease.CommittedGB = $memory.CommittedGB
                        $lease.CommitLimitGB = $memory.CommitLimitGB
                        $lease.CommitHeadroomGB = $memory.CommitHeadroomGB
                        if ($lease.FreeGB -ge $MinFreeGB -and
                            (-not $IsWindows -or $lease.CommitHeadroomGB -ge $MinCommitHeadroomGB)) {
                            $lease.Slot = $candidate
                            $lease.SlotIndex = $index
                            break
                        }
                    }
                }
                finally {
                    if ($candidate -ne $lease.Slot) {
                        if ($held) { $candidate.ReleaseMutex() }
                        $candidate.Dispose()
                    }
                }
            }
            if ($null -eq $lease.Slot) { Start-Sleep -Milliseconds 200 }
        }
        return $lease
    }
    catch { Exit-MultitoolBuildSlot $lease; throw }
}

function Exit-MultitoolBuildSlot {
    <# .SYNOPSIS Releases a build lease once, including admission-failure cleanup. #>
    param([Parameter(Mandatory)]$Lease)
    if ($Lease.Released) { return }
    try {
        if ($null -ne $Lease.Slot) {
            try { $Lease.Slot.ReleaseMutex() }
            finally { $Lease.Slot.Dispose() }
        }
    }
    finally {
        try {
            try { if ($Lease.CheckoutHeld) { $Lease.Checkout.ReleaseMutex() } }
            finally { $Lease.Checkout.Dispose() }
        }
        finally { $Lease.Released = $true }
    }
}

function Get-MultitoolBuildPolicy {
    <# .SYNOPSIS Resolves analyzer policy before admission, rejecting contradictory caller properties. #>
    param([string]$Action, [string]$AnalyzerProfile, [switch]$SkipAnalyzers,
        [Nullable[bool]]$CompilerParallel, [string[]]$Property, [string[]]$BuildArgs)
    $requested = @{}
    $propertyGroups = @($Property | Where-Object { $_ })
    for ($index = 0; $index -lt @($BuildArgs).Count; $index++) {
        $argument = $BuildArgs[$index]
        if ($argument -match '^(?:--?|-?/)(?:p|property):(.+)$') { $propertyGroups += $Matches[1] }
        elseif ($argument -match '^(?:--?|-?/)(?:p|property)$' -and $index + 1 -lt $BuildArgs.Count) {
            $propertyGroups += $BuildArgs[++$index]
        }
    }
    foreach ($group in $propertyGroups) {
        foreach ($assignment in [Regex]::Split($group, '[;,](?=[A-Za-z_][A-Za-z0-9_.-]*=)')) {
            if ($assignment -match '^([^=]+)=(.*)$') {
                $name = $Matches[1].Trim()
                $value = $Matches[2].Trim().Trim('"', "'")
                if ($requested.ContainsKey($name) -and $requested[$name] -ne $value) {
                    throw "Contradictory values for MSBuild property $name. Supply one value."
                }
                $requested[$name] = $value
            }
        }
    }
    if ($AnalyzerProfile -and $requested.ContainsKey('AnalyzerProfile') -and
        $AnalyzerProfile -ne $requested.AnalyzerProfile) {
        throw '-AnalyzerProfile contradicts the AnalyzerProfile MSBuild property.'
    }
    if (-not $AnalyzerProfile -and $requested.ContainsKey('AnalyzerProfile')) { $AnalyzerProfile = $requested.AnalyzerProfile }
    if ($SkipAnalyzers -and $requested.ContainsKey('SkipAnalyzers') -and $requested.SkipAnalyzers -ne 'true') {
        throw '-SkipAnalyzers contradicts the SkipAnalyzers MSBuild property.'
    }
    if ($requested.ContainsKey('SkipAnalyzers') -and $requested.SkipAnalyzers -notin 'true', 'false') {
        throw 'SkipAnalyzers must be true or false.'
    }
    $skip = $SkipAnalyzers -or $requested['SkipAnalyzers'] -eq 'true'
    $requiresFull = $Action -in 'pack', 'publish' -or $requested['CI'] -eq 'true' -or
        $requested['ContinuousIntegrationBuild'] -eq 'true' -or $env:CI -eq 'true' -or
        $env:ContinuousIntegrationBuild -eq 'true'
    if (-not $AnalyzerProfile) {
        $AnalyzerProfile = if ($skip) { 'Fast' } elseif ($requiresFull) { 'Full' } else { 'Development' }
    }
    if ($AnalyzerProfile -notin 'Development', 'Full', 'Fast') {
        throw 'AnalyzerProfile must be Development, Full or Fast.'
    }
    # Canonical spelling also makes dry-run output easy to compare.
    $AnalyzerProfile = @('Development', 'Full', 'Fast') | Where-Object { $_ -eq $AnalyzerProfile }
    if ($requiresFull -and $AnalyzerProfile -ne 'Full') {
        throw 'Pack, publish and CI quality gates require AnalyzerProfile=Full.'
    }
    if (($skip -and $AnalyzerProfile -ne 'Fast') -or
        ($AnalyzerProfile -eq 'Fast' -and $requested.ContainsKey('SkipAnalyzers') -and $requested.SkipAnalyzers -eq 'false')) {
        throw 'SkipAnalyzers contradicts AnalyzerProfile. SkipAnalyzers=true selects Fast.'
    }
    $analyzersEnabled = if ($AnalyzerProfile -eq 'Fast') { 'false' } else { 'true' }
    foreach ($name in 'RunAnalyzers', 'RunAnalyzersDuringBuild', 'EnableNETAnalyzers') {
        # Fast skips diagnostic execution; registered analyzers/source generators can remain enabled.
        if ($name -eq 'EnableNETAnalyzers' -and $AnalyzerProfile -eq 'Fast') { continue }
        if ($requested.ContainsKey($name) -and $requested[$name] -ne $analyzersEnabled) {
            throw "$name=$($requested[$name]) contradicts AnalyzerProfile=$AnalyzerProfile."
        }
    }
    $arguments = @("-p:AnalyzerProfile=$AnalyzerProfile", "-p:SkipAnalyzers=$(($analyzersEnabled -eq 'false').ToString().ToLowerInvariant())")
    if ($null -ne $CompilerParallel) {
        if ($requested.ContainsKey('CompilerResponseFile')) {
            throw '-CompilerParallel cannot be combined with a CompilerResponseFile override.'
        }
        $responseName = if ($CompilerParallel) { 'compiler-parallel.rsp' } else { 'compiler-serial.rsp' }
        $responsePath = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "../../build/$responseName"))
        if (-not (Test-Path -LiteralPath $responsePath -PathType Leaf)) { throw "Compiler response file is missing: $responsePath" }
        $arguments += "-p:CompilerResponseFile=$responsePath"
    }
    return [pscustomobject]@{ AnalyzerProfile = $AnalyzerProfile; CompilerParallel = $CompilerParallel; Arguments = $arguments }
}

function Get-MultitoolBuildPlan {
    <#
    .SYNOPSIS Produces arguments and process-scoped environment without running tools or acquiring locks.
    .DESCRIPTION Framework selects a build target without replacing the declared restore framework graph.
    Explicit restore with Framework is rejected before admission; restore the complete declared graph instead.
    #>
    param(
        [Parameter(Mandatory)][string]$RepoRoot,
        [ValidateSet('Shared', 'Application', 'Bethesda', 'Corpus')][string]$Profile = 'Application',
        [ValidateSet('build', 'test', 'pack', 'publish', 'restore')][string]$Action = 'build',
        [string]$Project, [string]$Framework, [string]$Configuration = 'Release',
        [ValidateSet('Development', 'Full', 'Fast')][string]$AnalyzerProfile,
        [switch]$SkipAnalyzers, [Nullable[bool]]$CompilerParallel = $null,
        [ValidateRange(0, 64)][int]$MaxNodes = 0,
        [double]$FreeGB = 16, [double]$CompilerHeapCapGB = 0,
        [switch]$Full, [switch]$Isolated, [switch]$Shared,
        [string[]]$Property = @(), [string[]]$BuildArgs = @()
    )
    if ($Isolated -and $Shared) { throw '-Isolated and -Shared are mutually exclusive.' }
    if ($Action -eq 'restore' -and $Framework) {
        throw '-Framework cannot be combined with -Action restore. Omit -Framework to restore the full declared framework graph using the committed lock files.'
    }
    $policy = Get-MultitoolBuildPolicy -Action $Action -AnalyzerProfile $AnalyzerProfile -SkipAnalyzers:$SkipAnalyzers `
        -CompilerParallel $CompilerParallel -Property $Property -BuildArgs $BuildArgs
    $root = (Resolve-Path -LiteralPath $RepoRoot).ProviderPath
    $key = Get-MultitoolBuildKey $root
    if ($Project) {
        $target = [IO.Path]::GetFullPath($Project, $root)
        $relative = [IO.Path]::GetRelativePath($root, $target)
        if ([IO.Path]::IsPathRooted($relative) -or $relative -eq '..' -or
            $relative.StartsWith('..' + [IO.Path]::DirectorySeparatorChar)) {
            throw 'The target must be inside its checkout; invoke that checkout''s wrapper for another repository.'
        }
    }
    else {
        $solutions = @(Get-ChildItem -LiteralPath $root -File | Where-Object { $_.Extension -in '.sln', '.slnx' })
        $target = if ($solutions.Count -eq 1) { $solutions[0].FullName } else { $root }
    }
    $adaptive = $Profile -in 'Bethesda', 'Corpus'
    if ($MaxNodes -eq 0) {
        $MaxNodes = if ($FreeGB -lt 4) { 1 }
            elseif ($Profile -eq 'Shared') { 2 }
            elseif ($adaptive) { if ($FreeGB -lt 8) { 2 } elseif ($FreeGB -lt 16) { 4 } else { 6 } }
            else { 4 }
    }
    if ($Shared -and -not $IsWindows) {
        throw 'Shared compiler retirement is currently supported on Windows; omit -Shared to use isolated compilation.'
    }
    $isolatedCompiler = $Isolated -or -not $IsWindows -or ($adaptive -and -not $Shared)
    $conserve = if ($adaptive -and $FreeGB -lt 8) { 9 }
        elseif ($adaptive -and $FreeGB -lt 16) { 7 } else { 5 }
    $cap = $CompilerHeapCapGB
    if ($adaptive -and $cap -eq 0 -and $FreeGB -ge 8) {
        $cap = [Math]::Round([Math]::Max(6, [Math]::Min(12, $FreeGB * 0.5)), 2)
    }
    $pipe = "multitool-v1-$key"
    $arguments = @($Action, $target, "-m:$MaxNodes", '-nodeReuse:false')
    if ($Action -ne 'restore') { $arguments += @('-c', $Configuration) }
    if ($Profile -eq 'Bethesda' -and -not $Full) { $arguments += '-p:BuildTestsOnly=true' }
    if ($Framework) { $arguments += "-p:TargetFramework=$Framework" }
    $arguments += @($Property | ForEach-Object { "-p:$_" })
    $arguments += @($BuildArgs | Where-Object { $_ -ne '--' })
    $arguments += $policy.Arguments
    # Ownership properties are appended last; callers cannot redirect the owned compiler pipe.
    $arguments += "-p:UseSharedCompilation=$((-not $isolatedCompiler).ToString().ToLowerInvariant())"
    if (-not $isolatedCompiler) { $arguments += "-p:SharedCompilationId=$pipe" }
    return [pscustomobject]@{
        Arguments = $arguments; Root = $root; Pipe = $pipe; Isolated = $isolatedCompiler
        Configuration = $Configuration
        AnalyzerProfile = $policy.AnalyzerProfile; CompilerParallel = $policy.CompilerParallel
        Environment = @{
            DOTNET_gcServer = '0'; DOTNET_GCConserveMemory = "$conserve"; MSBUILDDISABLENODEREUSE = '1'
            DOTNET_GCHeapHardLimit = $(if ($cap -gt 0) { '0x{0:X}' -f [int64]($cap * 1GB) } else { $null })
        }
    }
}

function Get-MultitoolOwnedCompiler {
    <# .SYNOPSIS Finds only compiler servers with this checkout's exact dedicated pipe identity. #>
    param([Parameter(Mandatory)][string]$Pipe)
    if (-not $IsWindows) { return }
    $pipePattern = '(?:^|[\s"])\-pipename:' + [Regex]::Escape($Pipe) + '(?:[\s"]|$)'
    Get-CimInstance Win32_Process -Filter "Name='dotnet.exe' OR Name='VBCSCompiler.exe'" -ErrorAction Stop |
        Where-Object { $_.CommandLine -match 'VBCSCompiler\.(dll|exe)' -and $_.CommandLine -match $pipePattern }
}

function Stop-MultitoolOwnedCompiler {
    <# .SYNOPSIS Requests shutdown of this checkout's idle pipe while its exclusive lease is held. #>
    param([Parameter(Mandatory)]$Lease, [Parameter(Mandatory)][string]$Pipe)
    if ($Lease.Released -or -not $Lease.CheckoutHeld -or $Pipe -ne "multitool-v1-$($Lease.Key)") {
        throw 'Compiler retirement requires the matching live checkout lease.'
    }
    foreach ($server in @(Get-MultitoolOwnedCompiler $Pipe)) {
        $compiler = $null
        if ($server.Name -eq 'VBCSCompiler.exe') { $compiler = [IO.Path]::ChangeExtension($server.ExecutablePath, '.dll') }
        elseif ($server.CommandLine -match '(?:"([^"]*VBCSCompiler\.dll)"|(\S*VBCSCompiler\.dll))') {
            $compiler = if ($Matches[1]) { $Matches[1] } else { $Matches[2] }
        }
        if (-not $compiler -or -not (Test-Path -LiteralPath $compiler)) {
            throw 'The owned compiler executable could not be identified for targeted shutdown.'
        }
        & dotnet exec $compiler "-pipename:$Pipe" '-shutdown' | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Owned compiler shutdown failed with exit $LASTEXITCODE." }
    }
}

function Get-MultitoolSdkIdentity {
    <# .SYNOPSIS Reads the selected SDK under the build lease, working directory and environment. #>
    $command = Get-Command dotnet -ErrorAction Stop
    $hostIdentity = if ($command.CommandType -eq [Management.Automation.CommandTypes]::Application) {
        $command.Path
    } else { "$($command.CommandType):$($command.Name)" }
    $output = @(& dotnet --version)
    if ($LASTEXITCODE -ne 0) { throw "SDK identity query failed with exit $LASTEXITCODE." }
    $version = if ($output.Count -gt 0) { ([string]$output[-1]).Trim() } else { '' }
    if ($version -notmatch '^\d+\.\d+\.\d+(?:[-+][0-9A-Za-z.-]+)?$') {
        throw 'The selected SDK did not report a recognizable version.'
    }
    return [ordered]@{ Host = $hostIdentity; Version = $version }
}

function Sync-MultitoolCompilerPolicy {
    <#
    .SYNOPSIS Retires only this checkout's compiler when its recorded creation policy is absent or different.
    .DESCRIPTION Call with the live checkout lease and desired environment already applied. A corrupt
    or missing policy cannot authorize reuse. Replacement is atomic within the checkout's obj directory;
    no policy is published if targeted retirement fails. The stable pipe prevents orphaned policy variants.
    #>
    param([Parameter(Mandatory)]$Lease, [Parameter(Mandatory)]$Plan,
        [Parameter(Mandatory)]$SdkIdentity)
    if ($Lease.Released -or -not $Lease.CheckoutHeld -or
        $Plan.Pipe -ne "multitool-v1-$($Lease.Key)" -or
        (Get-MultitoolBuildKey $Plan.Root) -ne $Lease.Key) {
        throw 'Compiler policy requires the matching live checkout lease.'
    }
    $environment = [ordered]@{}
    foreach ($name in @($Plan.Environment.Keys | Sort-Object)) { $environment[$name] = $Plan.Environment[$name] }
    $policy = [ordered]@{
        SchemaVersion = 1; Pipe = $Plan.Pipe; Configuration = $Plan.Configuration
        Sdk = $SdkIdentity; Environment = $environment
    }
    $serialized = ConvertTo-Json -InputObject $policy -Depth 6 -Compress
    $path = Join-Path $Plan.Root 'obj/.multitool-build/compiler-policy.json'
    $existing = $null
    if (Test-Path -LiteralPath $path -PathType Leaf) {
        try {
            $stored = Get-Content -LiteralPath $path -Raw -ErrorAction Stop | ConvertFrom-Json -AsHashtable -ErrorAction Stop
            $existing = ConvertTo-Json -InputObject $stored -Depth 6 -Compress
        }
        catch { $existing = $null }
    }
    if ($existing -ceq $serialized) { return $false }
    Stop-MultitoolOwnedCompiler -Lease $Lease -Pipe $Plan.Pipe
    $directory = [IO.Path]::GetDirectoryName($path)
    [void][IO.Directory]::CreateDirectory($directory)
    $temporary = Join-Path $directory ("compiler-policy-$([Guid]::NewGuid().ToString('N')).tmp")
    try {
        [IO.File]::WriteAllText($temporary, $serialized + [Environment]::NewLine,
            [Text.UTF8Encoding]::new($false))
        [IO.File]::Move($temporary, $path, $true)
    }
    finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
    return $true
}

function Invoke-MultitoolBuild {
    <# .SYNOPSIS Runs a bounded build, preserving exit codes and restoring the caller's process environment. #>
    param(
        [Parameter(Mandatory)][string]$RepoRoot,
        [ValidateSet('Shared', 'Application', 'Bethesda', 'Corpus')][string]$Profile = 'Application',
        [ValidateSet('build', 'test', 'pack', 'publish', 'restore')][string]$Action = 'build',
        [string]$Project, [string]$Framework, [string]$Configuration = 'Release',
        [ValidateSet('Development', 'Full', 'Fast')][string]$AnalyzerProfile,
        [switch]$SkipAnalyzers, [Nullable[bool]]$CompilerParallel = $null,
        [ValidateRange(0, 64)][int]$MaxNodes = 0,
        [ValidateSet(2)][int]$MaxConcurrentBuilds = 2,
        [ValidateRange(0, 1024)][double]$CompilerHeapCapGB = 0,
        [ValidateRange(0, 1024)][double]$MinFreeGB = $(if ($IsWindows) { 1 } else { 4 }),
        [ValidateRange(0, 1024)][double]$MinCommitHeadroomGB = 4,
        [switch]$Full, [switch]$Isolated, [switch]$Shared,
        [ValidateRange(0, 1024)][double]$ServerBudgetGB = 2,
        [switch]$ShutdownAfter, [ValidateRange(1, 1440)][int]$TimeoutMinutes = 90,
        [switch]$DryRun, [string[]]$Property = @(), [string[]]$BuildArgs = @()
    )
    $parameters = @{}
    foreach ($name in 'RepoRoot','Profile','Action','Project','Framework','Configuration','MaxNodes',
        'CompilerHeapCapGB','Full','Isolated','Shared','SkipAnalyzers','CompilerParallel','Property','BuildArgs') { $parameters[$name] = Get-Variable -Name $name -ValueOnly }
    if ($AnalyzerProfile) { $parameters.AnalyzerProfile = $AnalyzerProfile }
    $memory = Get-MultitoolBuildMemory
    $parameters.FreeGB = $memory.FreeGB
    $plan = Get-MultitoolBuildPlan @parameters
    if ($DryRun) {
        $plan | Add-Member -NotePropertyName MemoryAdmission -NotePropertyValue ([pscustomobject]@{
            FreeGB = $memory.FreeGB; CommittedGB = $memory.CommittedGB
            CommitLimitGB = $memory.CommitLimitGB; CommitHeadroomGB = $memory.CommitHeadroomGB
            MinFreeGB = $MinFreeGB
            MinCommitHeadroomGB = $(if ($IsWindows) { $MinCommitHeadroomGB } else { $null })
        })
        Write-Host 'Dry run: no admission locks, environment changes, server retirement or SDK execution.'
        Write-Host (ConvertTo-Json -InputObject $plan -Depth 4)
        return 0
    }
    $lease = $null
    $saved = @{}
    $location = Get-Location
    $code = 1
    $primaryFailure = $null
    $cleanupFailures = [Collections.Generic.List[Exception]]::new()
    try {
        $lease = Enter-MultitoolBuildSlot -RepoRoot $RepoRoot -TimeoutSeconds ($TimeoutMinutes * 60) `
            -MinFreeGB $MinFreeGB -MinCommitHeadroomGB $MinCommitHeadroomGB
        $parameters.FreeGB = $lease.FreeGB
        $plan = Get-MultitoolBuildPlan @parameters
        $memoryStatus = Get-MultitoolBuildMemoryStatus $lease $MinFreeGB $MinCommitHeadroomGB
        Write-Host "Build slot $($lease.SlotIndex)/2; $memoryStatus."
        foreach ($entry in $plan.Environment.GetEnumerator()) {
            $saved[$entry.Key] = [Environment]::GetEnvironmentVariable($entry.Key, 'Process')
            [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, 'Process')
        }
        Set-Location -LiteralPath $plan.Root -ErrorAction Stop
        if (-not $plan.Isolated) {
            $identity = Get-MultitoolSdkIdentity
            $null = Sync-MultitoolCompilerPolicy -Lease $lease -Plan $plan -SdkIdentity $identity
            if ($ServerBudgetGB -gt 0) {
                $servers = @(Get-MultitoolOwnedCompiler $plan.Pipe)
                if (@($servers | Where-Object { [double]$_.WorkingSetSize / 1GB -gt $ServerBudgetGB }).Count -gt 0) {
                    Stop-MultitoolOwnedCompiler -Lease $lease -Pipe $plan.Pipe
                }
            }
        }
        Write-Host ('dotnet ' + ($plan.Arguments -join ' '))
        $arguments = $plan.Arguments
        & dotnet @arguments | Out-Host
        $code = $LASTEXITCODE
    }
    catch { $primaryFailure = $_ }
    finally {
        try {
            if ($ShutdownAfter -and -not $plan.Isolated -and $null -ne $lease) {
                try { Stop-MultitoolOwnedCompiler -Lease $lease -Pipe $plan.Pipe }
                catch { $cleanupFailures.Add($_.Exception) }
            }
        }
        finally {
            try {
                try { Set-Location -LiteralPath $location.Path -ErrorAction Stop }
                catch { $cleanupFailures.Add($_.Exception) }
            }
            finally {
                try {
                    foreach ($entry in $saved.GetEnumerator()) {
                        try { [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, 'Process') }
                        catch { $cleanupFailures.Add($_.Exception) }
                    }
                }
                finally {
                    if ($null -ne $lease) {
                        try { Exit-MultitoolBuildSlot $lease }
                        catch { $cleanupFailures.Add($_.Exception) }
                    }
                }
            }
        }
    }
    foreach ($failure in $cleanupFailures) {
        Write-Warning "Build cleanup failure: $($failure.Message)" -WarningAction Continue
    }
    if ($null -ne $primaryFailure) { throw $primaryFailure }
    if ($code -eq 0 -and $cleanupFailures.Count -gt 0) { return 1 }
    return $code
}

Export-ModuleMember -Function Get-MultitoolBuildKey, Get-MultitoolBuildPlan, Enter-MultitoolBuildSlot, Exit-MultitoolBuildSlot, Invoke-MultitoolBuild
