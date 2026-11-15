# SPDX-License-Identifier: 0BSD
# Regression checks use only a fresh temporary directory; no real cleanup queue.
#Requires -Version 7
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$cleanupScript = Join-Path $PSScriptRoot 'clear-pending-cleanup.ps1'
$testParent = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\', '/')
$testRoot = Join-Path $testParent ('Multitool.cleanup-tests.' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $testRoot
$queue = Join-Path $testRoot 'queue.csv'
$item = Join-Path $testRoot 'disposable'
$missing = Join-Path $testRoot 'already-removed'
$guarded = Join-Path $testRoot 'repository-fixture'

function Assert-Test([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

try {
    $null = New-Item -ItemType Directory -Path $item
    [IO.File]::WriteAllText((Join-Path $item 'sample.txt'), 'disposable test input')
    @([pscustomobject]@{ Path = $item }, [pscustomobject]@{ Path = $missing }) |
        Export-Csv -LiteralPath $queue -NoTypeInformation
    $before = [IO.File]::ReadAllText($queue)

    & $cleanupScript -CsvPath $queue | Out-Null
    Assert-Test (Test-Path -LiteralPath $item) 'Preview deleted a path.'
    Assert-Test ([IO.File]::ReadAllText($queue) -ceq $before) 'Preview changed the queue.'
    & $cleanupScript -CsvPath $queue -Apply -WhatIf | Out-Null
    Assert-Test (Test-Path -LiteralPath $item) 'WhatIf deleted a path.'
    Assert-Test ([IO.File]::ReadAllText($queue) -ceq $before) 'WhatIf changed the queue.'

    # Reproduces the reported File.Replace failure when every row was cleared.
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false | Out-Null
    Assert-Test (-not (Test-Path -LiteralPath $item)) 'Apply retained the disposable path.'
    Assert-Test (([IO.File]::ReadAllText($queue)).Trim() -ceq '"Path"') 'Empty queue was not saved.'
    Assert-Test (@(Get-ChildItem -LiteralPath $testRoot -Filter 'queue.csv.*.tmp').Count -eq 0) 'Temporary queue remained.'
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false | Out-Null

    # A rejected row must survive while an already-absent row is reconciled.
    $null = New-Item -ItemType Directory -Path (Join-Path $guarded '.git') -Force
    @([pscustomobject]@{ Path = $guarded }, [pscustomobject]@{ Path = $missing }) |
        Export-Csv -LiteralPath $queue -NoTypeInformation
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false -WarningAction SilentlyContinue | Out-Null
    $remaining = @(Import-Csv -LiteralPath $queue)
    Assert-Test ($remaining.Count -eq 1 -and $remaining[0].Path -ceq $guarded) 'Rejected row was not retained.'
    Assert-Test (Test-Path -LiteralPath (Join-Path $guarded '.git')) 'Protected test repository was deleted.'
    Assert-Test (@(Get-ChildItem -LiteralPath $testRoot -Filter 'queue.csv.*.tmp').Count -eq 0) 'Temporary queue remained.'
    Write-Output 'PASS: preview, WhatIf, empty queue replacement, repeat apply, and retained rejected row.'
} finally {
    $resolvedRoot = [IO.Path]::GetFullPath($testRoot)
    if ([IO.Path]::GetDirectoryName($resolvedRoot) -cne $testParent -or
        -not [IO.Path]::GetFileName($resolvedRoot).StartsWith('Multitool.cleanup-tests.', [StringComparison]::Ordinal)) {
        throw 'Unexpected test cleanup path; refusing removal.'
    }
    if (Test-Path -LiteralPath $resolvedRoot) {
        Remove-Item -LiteralPath $resolvedRoot -Recurse -Force -Confirm:$false
    }
}
