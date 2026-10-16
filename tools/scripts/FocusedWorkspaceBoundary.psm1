function Assert-FocusedWorkspaceAncestors {
    <#
    .SYNOPSIS Rejects redirected ancestors of the one disposable focused workspace.
    .DESCRIPTION Checks the exact configured checkout first, then TestOutput, then
    focused-test-compilation, without resolving through a junction. Every existing
    component must be an ordinary directory. A missing descendant may be created
    later; the configured checkout itself must already exist. This is a point-in-time
    path check, not an atomic filesystem handle guarantee against concurrent changes.
    The function performs no creation, deletion, cleanup or other mutation.
    .PARAMETER CheckoutRoot The exact configured existing checkout directory.
    .PARAMETER Workspace Exactly CheckoutRoot/TestOutput/focused-test-compilation.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$CheckoutRoot,
        [Parameter(Mandatory)][string]$Workspace
    )
    $taskBoundaryRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($CheckoutRoot))
    $taskBoundaryOutput = [IO.Path]::GetFullPath((Join-Path $taskBoundaryRoot 'TestOutput'))
    $taskBoundaryExpected = [IO.Path]::GetFullPath((Join-Path $taskBoundaryOutput 'focused-test-compilation'))
    $taskBoundaryWorkspace = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath($Workspace))
    if (-not $taskBoundaryWorkspace.Equals($taskBoundaryExpected,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Focused workspace is not the exact configured checkout/TestOutput/focused-test-compilation path.'
    }
    # Check ancestors before looking up descendants, so a redirected checkout or
    # TestOutput is rejected before any lookup traverses its children.
    foreach ($taskBoundaryComponent in @($taskBoundaryRoot,$taskBoundaryOutput,$taskBoundaryExpected)) {
        try {
            $taskBoundaryItem = Get-Item -LiteralPath $taskBoundaryComponent -Force -ErrorAction Stop
        }
        catch {
            if ($_.CategoryInfo.Category -eq [System.Management.Automation.ErrorCategory]::ObjectNotFound -and
                $taskBoundaryComponent -ne $taskBoundaryRoot) {
                return
            }
            throw
        }
        if ($taskBoundaryItem.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Focused workspace ancestor is a reparse point: $taskBoundaryComponent"
        }
        if (-not $taskBoundaryItem.PSIsContainer) {
            throw "Focused workspace ancestor is not a directory: $taskBoundaryComponent"
        }
    }
}

Export-ModuleMember -Function Assert-FocusedWorkspaceAncestors
