# Shared build admission and invocation. Donor attribution: build-coordination.md.
Set-StrictMode -Version Latest
# Production callers share this fixed pool. Tests replace it only inside their module instance.
$script:MultitoolBuildMutexPrefix = 'Global\Multitool.Build.v1'
# Machine-wide build slots. Three since December 7, 2026 (64 GiB of memory); a copy that still counts two shares
# slots one and two with this one, so mixed copies never exceed three builds.
$script:MultitoolBuildSlotCount = 3
$script:MultitoolBuildQueueDirectory = [IO.Path]::Combine(
    [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData), 'Multitool', 'BuildAdmission')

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

function Resolve-MultitoolBuildSessionId {
    <# .SYNOPSIS Resolves an explicit root-thread identity; absent/invalid ambient Codex identity is anonymous. #>
    param([string]$MultitoolBuildSessionId)
    $explicit = $MultitoolBuildSessionId
    if ([string]::IsNullOrWhiteSpace($explicit)) {
        $explicit = [Environment]::GetEnvironmentVariable('MULTITOOL_BUILD_SESSION_ID', 'Process')
    }
    $parsed = [Guid]::Empty
    if (-not [string]::IsNullOrWhiteSpace($explicit)) {
        if (-not [Guid]::TryParse($explicit, [ref]$parsed) -or $parsed -eq [Guid]::Empty) {
            throw 'MultitoolBuildSessionId must be a nonempty root-thread GUID.'
        }
        return $parsed.ToString('D')
    }
    $ambient = [Environment]::GetEnvironmentVariable('CODEX_THREAD_ID', 'Process')
    if ([Guid]::TryParse($ambient, [ref]$parsed) -and $parsed -ne [Guid]::Empty) {
        return $parsed.ToString('D')
    }
    return $null
}

function Get-MultitoolBuildQueuePath {
    <# .SYNOPSIS Names the same per-user host queue from every checkout, independent of product/profile. #>
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData(
        [Text.Encoding]::UTF8.GetBytes($script:MultitoolBuildMutexPrefix))).ToLowerInvariant()
    return [IO.Path]::Combine($script:MultitoolBuildQueueDirectory, "$hash.json")
}

function Read-MultitoolBuildQueue {
    <# .SYNOPSIS Reads committed state under the arbiter and removes only expired or exact dead process requests. #>
    param([string]$Path)
    if (-not [IO.File]::Exists($Path)) {
        return [pscustomobject]@{ Version = 1; NextTicket = 0L; LastSession = $null; Requests = @(); Dirty = $false }
    }
    $state = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($Path)) -ErrorAction Stop
    if ($state.Version -ne 1 -or $state.NextTicket -lt 0 -or $null -eq $state.Requests) {
        throw 'Invalid build admission queue state; refusing to discard live ordering.'
    }
    $live = [Collections.Generic.List[object]]::new()
    foreach ($request in $state.Requests) {
        if ([Environment]::TickCount64 -ge [long]$request.Deadline) { continue }
        $process = $null
        try {
            $process = [Diagnostics.Process]::GetProcessById([int]$request.Pid)
            if ($process.StartTime.ToUniversalTime().Ticks.ToString() -eq $request.Started) {
                $live.Add($request)
            }
        }
        catch [ArgumentException] { }
        catch [InvalidOperationException] { }
        finally { if ($null -ne $process) { $process.Dispose() } }
    }
    $dirty = $live.Count -ne @($state.Requests).Count
    $state.Requests = $live.ToArray()
    $state | Add-Member -NotePropertyName Dirty -NotePropertyValue $dirty
    return $state
}

function Write-MultitoolBuildQueue {
    <# .SYNOPSIS Atomically replaces one compact queue snapshot; a dead writer cannot publish a partial JSON document. #>
    param([string]$Path, $State)
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    $temporary = "$Path.next"
    $snapshot = [ordered]@{
        Version = 1; NextTicket = $State.NextTicket; LastSession = $State.LastSession; Requests = @($State.Requests)
    }
    $bytes = [Text.UTF8Encoding]::new($false).GetBytes((ConvertTo-Json -InputObject $snapshot -Depth 8 -Compress))
    try {
        $stream = [IO.FileStream]::new($temporary, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
        try { $stream.Write($bytes); $stream.Flush($true) }
        finally { $stream.Dispose() }
        for ($attempt = 0; ; $attempt++) {
            try {
                [IO.File]::Move($temporary, $Path, $true)
                break
            }
            catch {
                # Windows can reject replacement while a reader holds the previous snapshot without delete sharing.
                $errorCode = $_.Exception.GetBaseException().HResult -band 0xFFFF
                if (-not $IsWindows -or $errorCode -notin 5, 32 -or $attempt -ge 4) { throw }
                Start-Sleep -Milliseconds (25 * ($attempt + 1))
            }
        }
        $State.Dirty = $false
    }
    finally { if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) } }
}

function Get-MultitoolBuildCandidates {
    <# .SYNOPSIS Orders one queued turn: distinct known sessions may pass the last launch's pending turn once each. #>
    param($State)
    $requests = @($State.Requests)
    if ($requests.Count -eq 0) { return }
    $head = $requests[0]
    # Retain this turn while its checkout is busy, including after another session launches in slot two.
    if ($head.Session -and $head.Session -eq $State.LastSession -and -not $head.Yield) {
        $head.Yield = $true
        $State.Dirty = $true
    }
    if ($head.Yield -and $head.Session) {
        $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        $null = $seen.Add($head.Session)
        foreach ($request in @($requests | Select-Object -Skip 1)) {
            if (-not $request.Session) { break }
            if ($seen.Add($request.Session) -and $request.Session -notin @($head.Passed)) { $request }
        }
    }
    # Anonymous requests keep FIFO position and never gain an overtaking identity from PID or checkout changes.
    $head
}

function Remove-MultitoolBuildRequest {
    <# .SYNOPSIS Retires the exact waiting ticket under the arbiter; active slot ownership is independent. #>
    param($Lease)
    if (-not $Lease.RequestId) { return }
    $held = $false
    try {
        try { $held = $Lease.Arbiter.WaitOne() }
        catch [Threading.AbandonedMutexException] { $held = $true }
        $state = Read-MultitoolBuildQueue $Lease.QueuePath
        $state.Requests = @($state.Requests | Where-Object Id -ne $Lease.RequestId)
        Write-MultitoolBuildQueue $Lease.QueuePath $state
        $Lease.RequestId = $null
    }
    finally { if ($held) { $Lease.Arbiter.ReleaseMutex() } }
}

function Enter-MultitoolBuildSlot {
    <#
    .SYNOPSIS Queues before checkout exclusion, then acquires one of the machine-wide slots.
    .DESCRIPTION Known root sessions alternate with one pass per distinct session over a pending turn.
    Dead/expired tickets are removed. One deadline covers queue, checkout, slots and memory admission;
    external memory/file calls retain their existing external duration. Release on the acquiring thread.
    #>
    param(
        [Parameter(Mandatory)][string]$RepoRoot,
        [ValidateRange(0.01, 86400)][double]$TimeoutSeconds = 5400,
        [ValidateRange(0, 1024)][double]$MinFreeGB = $(if ($IsWindows) { 0 } else { 4 }),
        [ValidateRange(0, 1024)][double]$MinCommitHeadroomGB = 4,
        [string]$MultitoolBuildSessionId
    )
    $session = Resolve-MultitoolBuildSessionId $MultitoolBuildSessionId
    $key = Get-MultitoolBuildKey $RepoRoot
    $lease = [pscustomobject]@{
        Key = $key; Checkout = [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.repo.$key")
        CheckoutHeld = $false; Slot = $null; SlotIndex = 0; SlotCount = $script:MultitoolBuildSlotCount
        FreeGB = 0.0; Released = $false
        CommittedGB = $null; CommitLimitGB = $null; CommitHeadroomGB = $null
        MinFreeGB = $MinFreeGB
        MinCommitHeadroomGB = $(if ($IsWindows) { $MinCommitHeadroomGB } else { $null })
        Arbiter = $null; QueuePath = Get-MultitoolBuildQueuePath; RequestId = $null; SessionId = $session
    }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $memory = $null
    $checkoutBlocked = $false
    try {
        $lease.Arbiter = [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.queue")
        while ($null -eq $lease.Slot) {
            $remaining = $TimeoutSeconds - $clock.Elapsed.TotalSeconds
            if ($remaining -le 0) {
                if ($checkoutBlocked) { throw 'Timed out waiting for the checkout build lock.' }
                $status = Get-MultitoolBuildMemoryStatus $memory $MinFreeGB $MinCommitHeadroomGB
                throw "Timed out waiting for build admission. Last slot-held sample: $status."
            }
            $queueHeld = $false
            try {
                try { $queueHeld = $lease.Arbiter.WaitOne([TimeSpan]::FromSeconds($remaining)) }
                catch [Threading.AbandonedMutexException] { $queueHeld = $true }
                if (-not $queueHeld) { throw 'Timed out waiting for build admission queue.' }
                $state = Read-MultitoolBuildQueue $lease.QueuePath
                if (-not $lease.RequestId) {
                    if ([long]$state.NextTicket -eq [long]::MaxValue) { throw 'Build admission ticket space exhausted.' }
                    $state.NextTicket = [long]$state.NextTicket + 1
                    $process = [Diagnostics.Process]::GetCurrentProcess()
                    try { $started = $process.StartTime.ToUniversalTime().Ticks.ToString() }
                    finally { $process.Dispose() }
                    $lease.RequestId = [Guid]::NewGuid().ToString('N')
                    $state.Requests = @($state.Requests) + [pscustomobject]@{
                        Id = $lease.RequestId; Ticket = $state.NextTicket; Pid = $PID; Started = $started
                        Deadline = [Environment]::TickCount64 + [long][Math]::Ceiling($remaining * 1000)
                        Key = $key; Session = $session; Yield = $false; Passed = @()
                        MinFreeGB = $MinFreeGB; MinCommitHeadroomGB = $MinCommitHeadroomGB
                    }
                    Write-MultitoolBuildQueue $lease.QueuePath $state
                }
                $candidates = @(Get-MultitoolBuildCandidates $state)
                for ($i = 0; $i -lt $script:MultitoolBuildSlotCount -and $null -eq $lease.Slot; $i++) {
                    $index = 1 + (($PID + $i) % $script:MultitoolBuildSlotCount)
                    $slot = [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.slot$index")
                    $slotHeld = $false
                    try {
                        try { $slotHeld = $slot.WaitOne(0) }
                        catch [Threading.AbandonedMutexException] { $slotHeld = $true }
                        if (-not $slotHeld) { continue }
                        $memory = Get-MultitoolBuildMemory
                        $lease.FreeGB = $memory.FreeGB
                        $lease.CommittedGB = $memory.CommittedGB
                        $lease.CommitLimitGB = $memory.CommitLimitGB
                        $lease.CommitHeadroomGB = $memory.CommitHeadroomGB
                        foreach ($request in $candidates) {
                            if ($memory.FreeGB -lt $request.MinFreeGB -or
                                ($IsWindows -and $memory.CommitHeadroomGB -lt $request.MinCommitHeadroomGB)) { continue }
                            $own = $request.Id -eq $lease.RequestId
                            $checkout = if ($own) { $lease.Checkout } else {
                                [Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.repo.$($request.Key)")
                            }
                            $held = $false
                            try {
                                try { $held = $checkout.WaitOne(0) }
                                catch [Threading.AbandonedMutexException] { $held = $true }
                                if ($own) { $checkoutBlocked = -not $held }
                                if (-not $held) { continue }
                                if ($own) {
                                    $lease.CheckoutHeld = $true
                                    $lease.Slot = $slot
                                    $lease.SlotIndex = $index
                                    $head = @($state.Requests)[0]
                                    if ($head.Id -ne $request.Id) {
                                        $head.Passed = @($head.Passed) + $session
                                    }
                                    $state.LastSession = $session
                                    $state.Requests = @($state.Requests | Where-Object Id -ne $request.Id)
                                    Write-MultitoolBuildQueue $lease.QueuePath $state
                                    $lease.RequestId = $null
                                }
                                # The first ready request owns this turn; another process cannot steal it.
                                break
                            }
                            finally {
                                if ($held -and -not ($own -and $lease.CheckoutHeld)) { $checkout.ReleaseMutex() }
                                if (-not $own) { $checkout.Dispose() }
                            }
                        }
                    }
                    finally {
                        if ($slot -ne $lease.Slot) {
                            if ($slotHeld) { $slot.ReleaseMutex() }
                            $slot.Dispose()
                        }
                    }
                }
                if ($state.Dirty) { Write-MultitoolBuildQueue $lease.QueuePath $state }
            }
            finally { if ($queueHeld) { $lease.Arbiter.ReleaseMutex() } }
            if ($null -eq $lease.Slot) { Start-Sleep -Milliseconds 200 }
        }
        return $lease
    }
    catch { Exit-MultitoolBuildSlot $lease; throw }
}

function Exit-MultitoolBuildSlot {
    <# .SYNOPSIS Releases a waiting request and build lease once, even when queue cleanup fails. #>
    param([Parameter(Mandatory)]$Lease)
    if ($Lease.Released) { return }
    try { Remove-MultitoolBuildRequest $Lease }
    finally {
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
            finally {
                try { if ($null -ne $Lease.Arbiter) { $Lease.Arbiter.Dispose() } }
                finally { $Lease.Released = $true }
            }
        }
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

function Test-MultitoolMtpRunner {
    <# .SYNOPSIS Reads the nearest global.json exactly as selected from the wrapper's working directory. #>
    param([Parameter(Mandatory)][string]$RepoRoot)
    $directory = [IO.DirectoryInfo]::new($RepoRoot)
    while ($null -ne $directory) {
        $path = [IO.Path]::Combine($directory.FullName, 'global.json')
        if ([IO.File]::Exists($path)) {
            $settings = ConvertFrom-Json -InputObject ([IO.File]::ReadAllText($path)) -ErrorAction Stop
            $test = $settings.PSObject.Properties['test']
            if ($null -eq $test -or $null -eq $test.Value) { return $false }
            $runner = $test.Value.PSObject.Properties['runner']
            return $null -ne $runner -and $runner.Value -ceq 'Microsoft.Testing.Platform'
        }
        $directory = $directory.Parent
    }
    return $false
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
    $root = (Resolve-Path -LiteralPath $RepoRoot).ProviderPath
    $mtpTest = $Action -eq 'test' -and (Test-MultitoolMtpRunner $root)
    $policyBuildArgs = $BuildArgs
    $testApplicationArgs = @()
    if ($mtpTest) {
        $separator = [Array]::IndexOf($BuildArgs, '--')
        if ($separator -ge 0) {
            $policyBuildArgs = @($BuildArgs | Select-Object -First $separator)
            $testApplicationArgs = @($BuildArgs | Select-Object -Skip $separator)
        }
    }
    $policy = Get-MultitoolBuildPolicy -Action $Action -AnalyzerProfile $AnalyzerProfile -SkipAnalyzers:$SkipAnalyzers `
        -CompilerParallel $CompilerParallel -Property $Property -BuildArgs $policyBuildArgs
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
    if ($mtpTest) {
        $selector = if ([IO.Path]::GetExtension($target) -in '.sln', '.slnx') { '--solution' } else { '--project' }
        $arguments = @($Action, $selector, $target)
        if (-not @($policyBuildArgs | Where-Object { $_ -match '^--max-parallel-test-modules(?:[=:]|$)' }).Count) {
            $arguments += @('--max-parallel-test-modules', "$MaxNodes")
        }
    }
    else {
        $arguments = @($Action, $target, "-m:$MaxNodes", '-nodeReuse:false')
    }
    if ($Action -ne 'restore') { $arguments += @('-c', $Configuration) }
    if ($Profile -eq 'Bethesda' -and -not $Full) { $arguments += '-p:BuildTestsOnly=true' }
    if ($Framework) {
        if ($mtpTest) { $arguments += @('--framework', $Framework) }
        else { $arguments += "-p:TargetFramework=$Framework" }
    }
    $arguments += @($Property | ForEach-Object { "-p:$_" })
    if ($mtpTest) { $arguments += @($policyBuildArgs) }
    else { $arguments += @($BuildArgs | Where-Object { $_ -ne '--' }) }
    $arguments += $policy.Arguments
    # Ownership properties are appended last; callers cannot redirect the owned compiler pipe.
    $arguments += "-p:UseSharedCompilation=$((-not $isolatedCompiler).ToString().ToLowerInvariant())"
    if (-not $isolatedCompiler) { $arguments += "-p:SharedCompilationId=$pipe" }
    if ($mtpTest) { $arguments += $testApplicationArgs }
    $environment = @{
        DOTNET_gcServer = '0'; DOTNET_GCConserveMemory = "$conserve"; MSBUILDDISABLENODEREUSE = '1'
        DOTNET_GCHeapHardLimit = $(if ($cap -gt 0) { '0x{0:X}' -f [int64]($cap * 1GB) } else { $null })
    }
    if ($mtpTest) {
        # MTP owns MSBuild dispatch; -m/-nodeReuse are forwarded to the test application.
        # Bound SDK/runtime worker defaults too, not merely concurrent test modules.
        $processorCount = $MaxNodes
        $inheritedCount = 0
        if ([int]::TryParse($env:DOTNET_PROCESSOR_COUNT, [ref]$inheritedCount) -and $inheritedCount -gt 0) {
            $processorCount = [Math]::Min($processorCount, $inheritedCount)
        }
        $environment.DOTNET_PROCESSOR_COUNT = "$processorCount"
    }
    return [pscustomobject]@{
        Arguments = $arguments; Root = $root; Pipe = $pipe; Isolated = $isolatedCompiler
        Configuration = $Configuration
        AnalyzerProfile = $policy.AnalyzerProfile; CompilerParallel = $policy.CompilerParallel
        Environment = $environment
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

function Get-MultitoolCompilerShutdownCommand {
    <# .SYNOPSIS Resolves an observed server's compiler DLL and the host that can load its SDK runtime. #>
    param([Parameter(Mandatory)]$Server)
    $compiler = $null
    $dotnetHost = $Server.ExecutablePath
    if ($Server.Name -eq 'VBCSCompiler.exe' -and $dotnetHost) {
        $compiler = [IO.Path]::ChangeExtension($dotnetHost, '.dll')
        $compilerDirectory = [IO.Path]::GetDirectoryName($compiler)
        $dotnetHost = [IO.Path]::GetFullPath((Join-Path $compilerDirectory '../../../../dotnet.exe'))
    }
    elseif ($Server.Name -eq 'dotnet.exe' -and
        $Server.CommandLine -match '(?:"([^"]*VBCSCompiler\.dll)"|(\S*VBCSCompiler\.dll))') {
        $compiler = if ($Matches[1]) { $Matches[1] } else { $Matches[2] }
    }
    if (-not $compiler -or -not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
        throw 'The owned compiler executable could not be identified for targeted shutdown.'
    }
    if (-not $dotnetHost -or -not (Test-Path -LiteralPath $dotnetHost -PathType Leaf)) {
        throw 'The owned compiler SDK host could not be identified for targeted shutdown.'
    }
    return [pscustomobject]@{ Host = $dotnetHost; Compiler = $compiler }
}

function Stop-MultitoolOwnedCompiler {
    <# .SYNOPSIS Requests shutdown of this checkout's idle pipe while its exclusive lease is held. #>
    param([Parameter(Mandatory)]$Lease, [Parameter(Mandatory)][string]$Pipe)
    if ($Lease.Released -or -not $Lease.CheckoutHeld -or $Pipe -ne "multitool-v1-$($Lease.Key)") {
        throw 'Compiler retirement requires the matching live checkout lease.'
    }
    foreach ($server in @(Get-MultitoolOwnedCompiler $Pipe)) {
        $shutdown = Get-MultitoolCompilerShutdownCommand $server
        # The next build can select an SDK whose runtime cannot load this server's compiler DLL.
        & $shutdown.Host exec $shutdown.Compiler "-pipename:$Pipe" '-shutdown' | Out-Host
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
        [ValidateSet(2, 3)][int]$MaxConcurrentBuilds = 3,
        [ValidateRange(0, 1024)][double]$CompilerHeapCapGB = 0,
        [ValidateRange(0, 1024)][double]$MinFreeGB = $(if ($IsWindows) { 0 } else { 4 }),
        [ValidateRange(0, 1024)][double]$MinCommitHeadroomGB = 4,
        [switch]$Full, [switch]$Isolated, [switch]$Shared,
        [ValidateRange(0, 1024)][double]$ServerBudgetGB = 2,
        [switch]$ShutdownAfter, [ValidateRange(1, 1440)][int]$TimeoutMinutes = 90,
        [string]$MultitoolBuildSessionId,
        [switch]$DryRun, [string[]]$Property = @(), [string[]]$BuildArgs = @()
    )
    $session = Resolve-MultitoolBuildSessionId $MultitoolBuildSessionId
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
            -MinFreeGB $MinFreeGB -MinCommitHeadroomGB $MinCommitHeadroomGB -MultitoolBuildSessionId $session
        $parameters.FreeGB = $lease.FreeGB
        $plan = Get-MultitoolBuildPlan @parameters
        $memoryStatus = Get-MultitoolBuildMemoryStatus $lease $MinFreeGB $MinCommitHeadroomGB
        $sessionStatus = if ($session) { $session } else { 'anonymous (FIFO, no bypass)' }
        Write-Host "Build slot $($lease.SlotIndex)/$script:MultitoolBuildSlotCount; session $sessionStatus; $memoryStatus."
        if ($session) { $plan.Environment['MULTITOOL_BUILD_SESSION_ID'] = $session }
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
        # Keep SDK text redirectable without adding it to the function's exit-code output.
        & dotnet @arguments | ForEach-Object { Write-Host $_ }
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
