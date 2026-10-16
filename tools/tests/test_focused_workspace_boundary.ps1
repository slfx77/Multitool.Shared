#requires -Version 7.0
<#
Behavioral tests for the actual stable workspace guard. Execution status and
outcome belong to the source-hashed result receipt, not to this source file.
These tests create Windows directory junctions only when explicitly run.
Every checkout, link and outside sentinel is owned by one fresh synthetic root
under canonical TestOutput/focused-test-build/boundary-test-fixtures.
No build, restore, planner, test runner or real checkout is invoked.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'These boundary tests require real Windows directory junctions.' }

Import-Module -Name (Join-Path $PSScriptRoot '../scripts/FocusedWorkspaceBoundary.psm1') -Force -ErrorAction Stop

$script:BoundaryCasesPassed = 0
$script:BoundarySentinelChecksPassed = 0
$script:BoundaryCleanupComplete = $false
$script:OwnedJunctionPaths = [Collections.Generic.List[string]]::new()
$script:BoundaryCanonicalTests = [IO.Path]::GetFullPath('C:/dev/Multitool/Multitool.Shared/tools/tests')
if (-not [IO.Path]::GetFullPath($PSScriptRoot).Equals($script:BoundaryCanonicalTests,[StringComparison]::OrdinalIgnoreCase)) {
    throw 'Boundary fixtures may be created only by the exact canonical tools/tests source.'
}
$script:BoundaryCanonicalPacket = [IO.Path]::GetFullPath('C:/dev/Multitool/Multitool.Shared/TestOutput/focused-test-build')
$script:BoundaryFixtureParent = [IO.Path]::GetFullPath((Join-Path $script:BoundaryCanonicalPacket 'boundary-test-fixtures'))
$script:OwnedSyntheticRoot = [IO.Path]::GetFullPath((Join-Path $script:BoundaryFixtureParent (
    'FocusedWorkspaceBoundaryTests-' + [Guid]::NewGuid().ToString('N')
)))
$script:OwnedSyntheticRootCreated = $false

function Assert-FixtureParentBoundary {
    # Reject redirected configured ancestors before any fixture creation or cleanup.
    $components = @(
        [IO.Path]::GetFullPath('C:/dev/Multitool/Multitool.Shared'),
        [IO.Path]::GetFullPath('C:/dev/Multitool/Multitool.Shared/TestOutput'),
        $script:BoundaryCanonicalPacket,
        $script:BoundaryFixtureParent
    )
    foreach ($component in $components) {
        try { $item = Get-Item -LiteralPath $component -Force -ErrorAction Stop }
        catch {
            if ($_.CategoryInfo.Category -eq [System.Management.Automation.ErrorCategory]::ObjectNotFound -and
                ($component -eq $script:BoundaryCanonicalPacket -or $component -eq $script:BoundaryFixtureParent)) { return }
            throw
        }
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or -not $item.PSIsContainer) {
            throw "Boundary fixture ancestor must be an ordinary configured directory: $component"
        }
    }
}

function Assert-BoundaryCondition {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) { throw $Message }
}

function Get-OwnedAbsolutePath {
    param([string]$Path)
    $absolute = [IO.Path]::GetFullPath($Path)
    $prefix = $script:OwnedSyntheticRoot.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if (-not $absolute.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "The test path is outside the owned synthetic root: $absolute"
    }
    return $absolute
}

function New-OwnedDirectory {
    param([string]$Path)
    $absolute = Get-OwnedAbsolutePath -Path $Path
    [void][IO.Directory]::CreateDirectory($absolute)
    return $absolute
}

function Get-TreeSnapshotWithoutFollowingLinks {
    param([string]$Root)
    $absolute = Get-OwnedAbsolutePath -Path $Root
    $rootItem = Get-Item -LiteralPath $absolute -Force -ErrorAction Stop
    if (($rootItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "A snapshot root must be an ordinary owned directory: $absolute"
    }
    $pending = [Collections.Generic.Stack[string]]::new()
    $entries = [Collections.Generic.List[string]]::new()
    $pending.Push($absolute)
    while ($pending.Count -gt 0) {
        $directory = $pending.Pop()
        foreach ($entry in Get-ChildItem -LiteralPath $directory -Force -ErrorAction Stop) {
            if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Snapshot traversal stopped at a reparse point: $($entry.FullName)"
            }
            $relative = [IO.Path]::GetRelativePath($absolute, $entry.FullName)
            if ($entry.PSIsContainer) {
                $entries.Add("D|$relative")
                $pending.Push($entry.FullName)
            }
            else {
                $hash = (Get-FileHash -LiteralPath $entry.FullName -Algorithm SHA256 -ErrorAction Stop).Hash
                $entries.Add("F|$relative|$($entry.Length)|$hash")
            }
        }
    }
    return (@($entries | Sort-Object) -join "`n")
}

function New-OutsideSentinel {
    param([string]$Name)
    $sentinel = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot "outside-$Name")
    $nested = New-OwnedDirectory -Path (Join-Path $sentinel 'preserve/nested')
    [IO.File]::WriteAllText((Join-Path $sentinel 'sentinel.txt'), "outside sentinel: $Name")
    [IO.File]::WriteAllBytes((Join-Path $nested 'sentinel.bin'), [byte[]](0, 13, 10, 127, 255))
    return $sentinel
}

function New-OwnedJunction {
    param([string]$Link, [string]$Target)
    $linkAbsolute = Get-OwnedAbsolutePath -Path $Link
    $targetAbsolute = Get-OwnedAbsolutePath -Path $Target
    Assert-BoundaryCondition -Condition (Test-Path -LiteralPath $targetAbsolute -PathType Container) `
        -Message "Junction target must already exist: $targetAbsolute"
    Assert-BoundaryCondition -Condition (-not (Test-Path -LiteralPath $linkAbsolute)) `
        -Message "An owned junction must start at an absent path: $linkAbsolute"
    # Track before creation so cleanup also handles a partially successful call.
    $script:OwnedJunctionPaths.Add($linkAbsolute)
    $null = New-Item -ItemType Junction -Path $linkAbsolute -Target $targetAbsolute -ErrorAction Stop
    $item = Get-Item -LiteralPath $linkAbsolute -Force -ErrorAction Stop
    Assert-BoundaryCondition -Condition (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) `
        -Message "The fixture did not create a real Windows reparse point: $linkAbsolute"
}

function Assert-GuardBlocksFollowingWrite {
    param([string]$CheckoutRoot, [string]$Workspace, [string]$OutsideSentinel)
    $before = Get-TreeSnapshotWithoutFollowingLinks -Root $OutsideSentinel
    $guardReturned = $false
    $caughtError = $null
    try {
        Assert-FocusedWorkspaceAncestors -CheckoutRoot $CheckoutRoot -Workspace $Workspace
        $guardReturned = $true
        # This operation is deliberately after the real guard. A guard regression
        # can touch only this test's owned sentinel, and is detected below.
        [void][IO.Directory]::CreateDirectory($Workspace)
        [IO.File]::WriteAllText((Join-Path $Workspace 'after-guard-probe.txt'), 'guard incorrectly returned')
    }
    catch {
        $caughtError = $_
    }
    $after = Get-TreeSnapshotWithoutFollowingLinks -Root $OutsideSentinel
    Assert-BoundaryCondition -Condition ($before -ceq $after) `
        -Message 'A following operation crossed the rejected boundary and changed the outside sentinel.'
    Assert-BoundaryCondition -Condition (-not $guardReturned) `
        -Message 'The real guard returned successfully for a forbidden workspace boundary.'
    Assert-BoundaryCondition -Condition ($null -ne $caughtError) `
        -Message 'The real guard did not throw for a forbidden workspace boundary.'
    $script:BoundarySentinelChecksPassed++
    Write-Host 'SENTINEL: unchanged; following write blocked'
}

function Invoke-BoundaryCase {
    param([string]$Name, [scriptblock]$Body)
    & $Body
    $script:BoundaryCasesPassed++
    Write-Host "PASS: $Name"
}

function Remove-OwnedBoundaryFixtures {
    Assert-FixtureParentBoundary
    if (-not $script:OwnedSyntheticRootCreated) { return }
    $absolute = [IO.Path]::GetFullPath($script:OwnedSyntheticRoot)
    $expectedParent = $script:BoundaryFixtureParent.TrimEnd([IO.Path]::DirectorySeparatorChar)
    if (-not [IO.Path]::GetDirectoryName($absolute).Equals($expectedParent, [StringComparison]::OrdinalIgnoreCase) -or
        [IO.Path]::GetFileName($absolute) -notmatch '^FocusedWorkspaceBoundaryTests-[0-9a-f]{32}$') {
        throw 'Cleanup target is not the exact owned focused-test-build fixture root; it was preserved.'
    }
    $rootItem = Get-Item -LiteralPath $absolute -Force -ErrorAction Stop
    if (($rootItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw 'Cleanup found a reparse point at the owned fixture root; it was preserved.'
    }
    # Remove each known junction itself, with a nonrecursive literal .NET call.
    # Never recursively remove a link or a target reached through a link.
    for ($index = $script:OwnedJunctionPaths.Count - 1; $index -ge 0; $index--) {
        $junction = Get-OwnedAbsolutePath -Path $script:OwnedJunctionPaths[$index]
        $item = Get-Item -LiteralPath $junction -Force -ErrorAction SilentlyContinue
        if ($null -eq $item) { continue }
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -eq 0) {
            throw "Cleanup preserved an unexpected ordinary directory at an owned link path: $junction"
        }
        [IO.Directory]::Delete($junction, $false)
    }
    $rootItem = Get-Item -LiteralPath $absolute -Force -ErrorAction Stop
    if (($rootItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw 'Cleanup found a reparse point at the owned temporary root; it was preserved.'
    }
    # An explicit non-following walk verifies that no remaining reparse point can
    # redirect the subsequent recursive deletion outside the checked root.
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push($absolute)
    while ($pending.Count -gt 0) {
        foreach ($entry in Get-ChildItem -LiteralPath $pending.Pop() -Force -ErrorAction Stop) {
            if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Cleanup preserved the tree because an unremoved reparse point remains: $($entry.FullName)"
            }
            if ($entry.PSIsContainer) { $pending.Push($entry.FullName) }
        }
    }
    Assert-FixtureParentBoundary
    Remove-Item -LiteralPath $absolute -Recurse -Force -ErrorAction Stop
    Assert-BoundaryCondition -Condition (-not (Test-Path -LiteralPath $absolute)) `
        -Message 'The owned synthetic root remained after cleanup.'
    $script:BoundaryCleanupComplete = $true
    Write-Host 'CLEANUP: owned synthetic root and junctions removed'
}

try {
    Assert-FixtureParentBoundary
    [void][IO.Directory]::CreateDirectory($script:BoundaryFixtureParent)
    Assert-FixtureParentBoundary
    if (Test-Path -LiteralPath $script:OwnedSyntheticRoot) {
        throw 'The fresh synthetic root unexpectedly exists; no existing path will be reused.'
    }
    [void][IO.Directory]::CreateDirectory($script:OwnedSyntheticRoot)
    $script:OwnedSyntheticRootCreated = $true

    Invoke-BoundaryCase 'ordinary existing workspace is accepted without mutation' {
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'ordinary-checkout')
        $workspace = New-OwnedDirectory -Path (Join-Path $checkout 'TestOutput/focused-test-compilation')
        [IO.File]::WriteAllText((Join-Path $workspace 'existing.txt'), 'preserve existing workspace')
        $before = Get-TreeSnapshotWithoutFollowingLinks -Root $checkout
        Assert-FocusedWorkspaceAncestors -CheckoutRoot $checkout -Workspace $workspace
        $after = Get-TreeSnapshotWithoutFollowingLinks -Root $checkout
        Assert-BoundaryCondition -Condition ($before -ceq $after) -Message 'The ordinary-tree guard mutated its input.'
    }

    Invoke-BoundaryCase 'missing workspace under existing TestOutput is accepted without creation' {
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'missing-workspace-checkout')
        $null = New-OwnedDirectory -Path (Join-Path $checkout 'TestOutput')
        $workspace = Join-Path $checkout 'TestOutput/focused-test-compilation'
        Assert-FocusedWorkspaceAncestors -CheckoutRoot $checkout -Workspace $workspace
        Assert-BoundaryCondition -Condition (-not (Test-Path -LiteralPath $workspace)) `
            -Message 'The read-only guard created a missing workspace.'
    }

    Invoke-BoundaryCase 'missing TestOutput and workspace are accepted without creation' {
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'missing-output-checkout')
        $workspace = Join-Path $checkout 'TestOutput/focused-test-compilation'
        Assert-FocusedWorkspaceAncestors -CheckoutRoot $checkout -Workspace $workspace
        Assert-BoundaryCondition -Condition (-not (Test-Path -LiteralPath (Join-Path $checkout 'TestOutput'))) `
            -Message 'The read-only guard created missing output ancestors.'
    }

    Invoke-BoundaryCase 'junction at checkout root blocks the following write' {
        $outside = New-OutsideSentinel -Name 'checkout'
        $null = New-OwnedDirectory -Path (Join-Path $outside 'TestOutput/focused-test-compilation')
        $checkout = Join-Path $script:OwnedSyntheticRoot 'checkout-junction'
        New-OwnedJunction -Link $checkout -Target $outside
        Assert-GuardBlocksFollowingWrite -CheckoutRoot $checkout `
            -Workspace (Join-Path $checkout 'TestOutput/focused-test-compilation') -OutsideSentinel $outside
    }

    Invoke-BoundaryCase 'junction at TestOutput blocks the following write' {
        $outside = New-OutsideSentinel -Name 'testoutput'
        $null = New-OwnedDirectory -Path (Join-Path $outside 'focused-test-compilation')
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'output-junction-checkout')
        New-OwnedJunction -Link (Join-Path $checkout 'TestOutput') -Target $outside
        Assert-GuardBlocksFollowingWrite -CheckoutRoot $checkout `
            -Workspace (Join-Path $checkout 'TestOutput/focused-test-compilation') -OutsideSentinel $outside
    }

    Invoke-BoundaryCase 'junction at workspace blocks the following write' {
        $outside = New-OutsideSentinel -Name 'workspace'
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'workspace-junction-checkout')
        $null = New-OwnedDirectory -Path (Join-Path $checkout 'TestOutput')
        $workspace = Join-Path $checkout 'TestOutput/focused-test-compilation'
        New-OwnedJunction -Link $workspace -Target $outside
        Assert-GuardBlocksFollowingWrite -CheckoutRoot $checkout -Workspace $workspace -OutsideSentinel $outside
    }

    Invoke-BoundaryCase 'lexical parent escape blocks the following write' {
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'lexical-checkout')
        $outside = New-OutsideSentinel -Name 'lexical'
        $escapedWorkspace = Join-Path $checkout '../outside-lexical/focused-test-compilation'
        Assert-GuardBlocksFollowingWrite -CheckoutRoot $checkout -Workspace $escapedWorkspace -OutsideSentinel $outside
    }

    Invoke-BoundaryCase 'similarly prefixed neighboring checkout is rejected' {
        $checkout = New-OwnedDirectory -Path (Join-Path $script:OwnedSyntheticRoot 'prefix-checkout')
        $neighbor = New-OwnedDirectory -Path ($checkout + '-neighbor')
        [IO.File]::WriteAllText((Join-Path $neighbor 'sentinel.txt'), 'neighbor must remain unchanged')
        Assert-GuardBlocksFollowingWrite -CheckoutRoot $checkout `
            -Workspace (Join-Path $neighbor 'TestOutput/focused-test-compilation') -OutsideSentinel $neighbor
    }

    Invoke-BoundaryCase 'missing checkout is rejected without creating it' {
        $checkout = Join-Path $script:OwnedSyntheticRoot 'absent-checkout'
        $caughtError = $null
        try {
            Assert-FocusedWorkspaceAncestors -CheckoutRoot $checkout `
                -Workspace (Join-Path $checkout 'TestOutput/focused-test-compilation')
        }
        catch { $caughtError = $_ }
        Assert-BoundaryCondition -Condition ($null -ne $caughtError) -Message 'A missing checkout was accepted.'
        Assert-BoundaryCondition -Condition (-not (Test-Path -LiteralPath $checkout)) `
            -Message 'The read-only guard created a missing checkout.'
    }

    Assert-BoundaryCondition -Condition ($script:BoundaryCasesPassed -eq 9) `
        -Message 'The boundary qualification requires exactly nine behavioral cases.'
    Assert-BoundaryCondition -Condition ($script:BoundarySentinelChecksPassed -eq 5) `
        -Message 'The boundary qualification requires five unchanged outside-sentinel checks.'
    Write-Host "Passed $script:BoundaryCasesPassed behavioral workspace boundary cases."
}
finally {
    Remove-OwnedBoundaryFixtures
}

Write-Output ('BOUNDARY_RESULT_JSON: ' + ([ordered]@{
    casesPassed=$script:BoundaryCasesPassed; expectedCases=9;
    sentinelChecksPassed=$script:BoundarySentinelChecksPassed; expectedSentinelChecks=5;
    cleanupComplete=$script:BoundaryCleanupComplete;
    ownedSyntheticRoot=$script:OwnedSyntheticRoot; fixtureParent=$script:BoundaryFixtureParent;
    syntheticRootExists=(Test-Path -LiteralPath $script:OwnedSyntheticRoot)
} | ConvertTo-Json -Compress))
