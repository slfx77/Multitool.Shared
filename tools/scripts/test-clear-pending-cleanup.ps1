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
$linkedParent = Join-Path $testRoot 'linked-parent'
$junction = Join-Path $linkedParent 'shared\Multitool.Shared'
$gitJunction = Join-Path $testRoot '.git'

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

    # This is a disposable target with Git metadata, not a checkout or a real queue path.
    $sentinel = Join-Path $guarded 'keep.txt'
    [IO.File]::WriteAllText($sentinel, 'junction target must survive')
    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $junction)
    $null = New-Item -ItemType Junction -Path $junction -Target $guarded
    [pscustomobject]@{ Path = $junction } | Export-Csv -LiteralPath $queue -NoTypeInformation
    $before = [IO.File]::ReadAllText($queue)
    $preview = @(& $cleanupScript -CsvPath $queue)
    Assert-Test ($preview.Count -eq 1 -and $preview[0].Action -like 'Unlink directory junction only*') 'Exact junction was not admitted for unlinking.'
    & $cleanupScript -CsvPath $queue -Apply -WhatIf | Out-Null
    Assert-Test (Test-Path -LiteralPath $junction) 'Junction WhatIf removed the link.'
    Assert-Test ([IO.File]::ReadAllText($queue) -ceq $before) 'Junction WhatIf changed the queue.'
    Assert-Test ([IO.File]::ReadAllText($sentinel) -ceq 'junction target must survive') 'Junction preview or WhatIf changed the target.'

    # An existing and an absent descendant are both refused before traversing the link.
    $beneath = Join-Path $junction 'keep.txt'
    $absentBeneath = Join-Path $junction 'not-present'
    @([pscustomobject]@{ Path = $linkedParent }, [pscustomobject]@{ Path = $beneath },
        [pscustomobject]@{ Path = $absentBeneath }) | Export-Csv -LiteralPath $queue -NoTypeInformation
    $before = [IO.File]::ReadAllText($queue)
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false -WarningAction SilentlyContinue | Out-Null
    Assert-Test ([IO.File]::ReadAllText($queue) -ceq $before) 'A parent or beneath-junction row was accepted.'
    Assert-Test (Test-Path -LiteralPath $junction) 'Parent deletion removed a contained junction.'
    Assert-Test ([IO.File]::ReadAllText($sentinel) -ceq 'junction target must survive') 'Beneath-junction deletion reached the target.'

    # Git metadata protection still applies to the link's own name.
    $null = New-Item -ItemType Junction -Path $gitJunction -Target $guarded
    [pscustomobject]@{ Path = $gitJunction } | Export-Csv -LiteralPath $queue -NoTypeInformation
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false -WarningAction SilentlyContinue | Out-Null
    Assert-Test (@(Import-Csv -LiteralPath $queue).Count -eq 1 -and (Test-Path -LiteralPath $gitJunction)) 'A .git junction was not protected.'

    # An explicitly ordered link row permits the now ordinary parent to be cleaned next.
    @([pscustomobject]@{ Path = $junction }, [pscustomobject]@{ Path = $linkedParent }) |
        Export-Csv -LiteralPath $queue -NoTypeInformation
    & $cleanupScript -CsvPath $queue -Apply -Confirm:$false | Out-Null
    Assert-Test (-not (Test-Path -LiteralPath $junction)) 'Exact junction was not unlinked.'
    Assert-Test (-not (Test-Path -LiteralPath $linkedParent)) 'Parent remained after its junction was unlinked.'
    Assert-Test (([IO.File]::ReadAllText($queue)).Trim() -ceq '"Path"') 'Ordered junction cleanup did not reconcile the queue.'
    Assert-Test ([IO.File]::ReadAllText($sentinel) -ceq 'junction target must survive') 'Unlinking deleted target contents.'
    Assert-Test (Test-Path -LiteralPath (Join-Path $guarded '.git')) 'Unlinking deleted target Git metadata.'
    Write-Output 'PASS: ordinary cleanup, exact junction unlink, protected target survival, parent/descendant refusal, ordered cleanup, preview and WhatIf.'
} finally {
    $resolvedRoot = [IO.Path]::GetFullPath($testRoot)
    if ([IO.Path]::GetDirectoryName($resolvedRoot) -cne $testParent -or
        -not [IO.Path]::GetFileName($resolvedRoot).StartsWith('Multitool.cleanup-tests.', [StringComparison]::Ordinal)) {
        throw 'Unexpected test cleanup path; refusing removal.'
    }
    if (Test-Path -LiteralPath $resolvedRoot) {
        # Only these exact isolated links can exist; never recursively delete through one.
        foreach ($testLink in @($junction, $gitJunction)) {
            $linkItem = Get-Item -LiteralPath $testLink -Force -ErrorAction SilentlyContinue
            if ($linkItem) {
                Assert-Test (($linkItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -and
                    $linkItem.LinkType -ceq 'Junction' -and $linkItem.LinkTarget -ceq $guarded) 'Unexpected test link; refusing cleanup.'
                [IO.Directory]::Delete($testLink, $false)
            }
        }
        Remove-Item -LiteralPath $resolvedRoot -Recurse -Force -Confirm:$false
    }
}
