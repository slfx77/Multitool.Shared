# SPDX-License-Identifier: 0BSD
<#
.SYNOPSIS
Previews pending-cleanup.csv; use -Apply to delete queued paths.
.DESCRIPTION
An exact queued directory junction is unlinked without following its target.
Parents containing links and paths beneath links remain protected.
.EXAMPLE
pwsh -NoProfile -File tools/scripts/clear-pending-cleanup.ps1 -Apply -WhatIf
.EXAMPLE
pwsh -NoProfile -File tools/scripts/clear-pending-cleanup.ps1 -Apply
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$CsvPath = (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'pending-cleanup.csv'),
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
$queuePath = (Resolve-Path -LiteralPath $CsvPath).ProviderPath
$originalQueue = [IO.File]::ReadAllText($queuePath)
$queueLines = $originalQueue -split '\r\n|\n|\r'
if ($queueLines[0] -notmatch '^(Path|"Path")$') {
    throw 'The cleanup CSV must have exactly one column named Path.'
}
foreach ($line in ($queueLines | Select-Object -Skip 1)) {
    # A Windows path occupies one line. Reject extra CSV fields before parsing.
    if ($line -notmatch '^(?:[^",]*|"(?:[^"]|"")*")$') {
        throw 'Each cleanup CSV row must contain exactly one Path field; quote paths containing commas.'
    }
}
$rows = @($originalQueue | ConvertFrom-Csv)
$remaining = [Collections.Generic.List[object]]::new()
$changed = $false

function Test-WithinPath([string]$Path, [string]$Root) {
    $rootPrefix = $Root.TrimEnd('\', '/')
    return $Path.Equals($rootPrefix, [StringComparison]::OrdinalIgnoreCase) -or
        $Path.StartsWith($rootPrefix + '\', [StringComparison]::OrdinalIgnoreCase)
}

function Get-CleanupItem([string]$Path) {
    $pathErrors = @()
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue -ErrorVariable pathErrors
    if ($pathErrors -and $pathErrors[0].CategoryInfo.Category -ne 'ObjectNotFound') {
        throw $pathErrors[0]
    }
    return $item
}

function Get-DirectoryJunctionTarget($Item) {
    # LinkType checks the actual reparse tag. LinkTarget reads its immediate
    # substitute name, without opening or resolving the target directory.
    # Refuse older hosts without LinkTarget rather than guessing from a display name.
    if (-not $Item.PSIsContainer -or $Item.LinkType -cne 'Junction' -or
        -not $Item.PSObject.Properties['LinkTarget']) {
        throw "Only an exact ordinary directory junction may be unlinked: $($Item.FullName)"
    }
    $linkTarget = $Item.LinkTarget
    if (-not $linkTarget -or $linkTarget -notmatch '^[A-Za-z]:[\\/]' -or
        $linkTarget.Substring(2) -match '[:*?"<>|\x00\r\n]') {
        # In particular, never accept a mounted volume (\\?\Volume{...}\),
        # a device/UNC path, or an unknown reparse target.
        throw "Junction target is not an ordinary local directory path: $($Item.FullName)"
    }
    return $linkTarget
}

function Assert-CleanupPath([string]$Path) {
    # Restrict this Windows cleanup queue to ordinary absolute local paths.
    if ($Path -notmatch '^[A-Za-z]:[\\/]' -or $Path.Substring(2) -match '[:*?"<>|\r\n]' -or
        $Path -match '~[0-9]+([\\/]|$)' -or
        ($Path -split '[\\/]' | Where-Object { $_ -match '[ .]$' })) {
        throw "Not an ordinary absolute local path: $Path"
    }
    $target = [IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
    $volumeRoot = [IO.Path]::GetPathRoot($target).TrimEnd('\', '/')
    if ($target -eq $volumeRoot) { throw "Volume root is protected: $target" }

    $protectedRoots = @($repositoryRoot, (Split-Path -Parent $repositoryRoot),
        [Environment]::GetFolderPath('UserProfile'), $queuePath, $PSCommandPath)
    foreach ($root in $protectedRoots) {
        if ($root -and (Test-WithinPath $root $target)) {
            throw "Path contains a protected home, workspace, script, or queue: $target"
        }
    }
    foreach ($root in @($env:SystemRoot, $env:ProgramFiles, ${env:ProgramFiles(x86)}, $env:ProgramData)) {
        if ($root -and ((Test-WithinPath $target $root) -or (Test-WithinPath $root $target))) {
            throw "System location is protected: $target"
        }
    }

    # Check from the volume towards the leaf: do not even inspect a descendant
    # through a junction or symlink. Only the explicitly queued leaf can be a junction.
    $ancestors = [Collections.Generic.Stack[string]]::new()
    $ancestor = $target
    while ($ancestor) {
        $ancestors.Push($ancestor)
        $ancestor = Split-Path -Parent $ancestor
    }
    $junctionTarget = $null
    $item = $null
    while ($ancestors.Count) {
        $ancestor = $ancestors.Pop()
        $item = Get-CleanupItem $ancestor
        if ($item -and $item.Name -eq '.git') { throw "Git metadata is protected: $ancestor" }
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            if (-not $ancestor.Equals($target, [StringComparison]::OrdinalIgnoreCase)) {
                throw "Path is beneath a reparse point: $ancestor"
            }
            $junctionTarget = Get-DirectoryJunctionTarget $item
        }
    }
    if (-not $item -or $junctionTarget) {
        # Do not resolve, enumerate or inspect .git through an admitted junction.
        return [pscustomobject]@{ Path = $target; Exists = [bool]$item; JunctionTarget = $junctionTarget }
    }
    $resolved = (Resolve-Path -LiteralPath $target).ProviderPath.TrimEnd('\', '/')
    if (-not $resolved.Equals($target, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Resolved path differs from the queued path: $target -> $resolved"
    }

    # Walk one directory at a time so no junction or symlink is traversed.
    $pending = [Collections.Generic.Stack[string]]::new()
    $pending.Push($target)
    while ($pending.Count) {
        $current = Get-Item -LiteralPath $pending.Pop() -Force
        if ($current.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Reparse point is not permitted: $($current.FullName)"
        }
        if ($current.Name -eq '.git') { throw "Git metadata is protected: $($current.FullName)" }
        if ($current.PSIsContainer) {
            if (Test-Path -LiteralPath (Join-Path $current.FullName '.git')) {
                throw "Repository root or Git metadata is protected: $($current.FullName)"
            }
            foreach ($child in Get-ChildItem -LiteralPath $current.FullName -Force) {
                if ($child.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                    throw "Reparse point is not permitted: $($child.FullName)"
                }
                if ($child.PSIsContainer) { $pending.Push($child.FullName) }
            }
        }
    }
    return [pscustomobject]@{ Path = $resolved; Exists = $true; JunctionTarget = $null }
}

foreach ($row in $rows) {
    $keep = $true
    try {
        $checked = Assert-CleanupPath $row.Path
        $target = $checked.Path
        $action = if ($checked.JunctionTarget) { 'Unlink directory junction only and remove CSV entry' }
            elseif ($checked.Exists) { 'Delete path recursively and remove CSV entry' }
            else { 'Remove absent path from CSV' }
        if (-not $Apply) {
            [pscustomobject]@{ Path = $target; Action = $action }
        } elseif ($PSCmdlet.ShouldProcess($target, $action)) {
            # Recheck immediately before removal; failures always remain queued.
            $current = Assert-CleanupPath $row.Path
            if ($current.Exists) {
                if (-not $checked.Exists -or $current.JunctionTarget -cne $checked.JunctionTarget) {
                    throw "Path or junction target changed since preview: $target"
                }
                if ($current.JunctionTarget) {
                    # Nonrecursive Directory.Delete removes the directory entry only,
                    # even when the junction target is a nonempty protected repository.
                    [IO.Directory]::Delete($current.Path, $false)
                } else {
                    Remove-Item -LiteralPath $current.Path -Recurse -Force -Confirm:$false
                }
            }
            if (Get-CleanupItem $target) { throw "Path still exists: $target" }
            $keep = $false
            $changed = $true
            Write-Host "Cleared: $target"
        }
    } catch {
        Write-Warning "Kept queued: $($row.Path) -- $($_.Exception.Message)"
    }
    if ($keep) { $remaining.Add([pscustomobject]@{ Path = $row.Path }) }
}

if ($Apply -and -not $WhatIfPreference -and $changed) {
    if ([IO.File]::ReadAllText($queuePath) -cne $originalQueue) {
        throw 'The cleanup CSV changed during this run; it was left unchanged. Rerun to reconcile cleared paths.'
    }
    $lines = if ($remaining.Count) { @($remaining | ConvertTo-Csv -NoTypeInformation) } else { @('"Path"') }
    $temporaryQueue = $queuePath + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
    try {
        [IO.File]::WriteAllLines($temporaryQueue, [string[]]$lines, [Text.UTF8Encoding]::new($false))
        # PowerShell converts $null to an empty string for this string parameter.
        # A typed null requests replacement without a backup path.
        [IO.File]::Replace($temporaryQueue, $queuePath, [NullString]::Value)
    } finally {
        if (Test-Path -LiteralPath $temporaryQueue) {
            Remove-Item -LiteralPath $temporaryQueue -Force -Confirm:$false -WhatIf:$false
        }
    }
}
if (-not $Apply) { Write-Host 'Preview only. Use -Apply -WhatIf to rehearse, or -Apply to delete and update the CSV.' }
