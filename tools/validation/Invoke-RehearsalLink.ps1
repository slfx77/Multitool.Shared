<#
.SYNOPSIS Runs one link of the chain rehearsal behind the gate, or (with -Child) the link's own command.
.DESCRIPTION rehearsal_chain.py starts this script for every link that builds, runs a program or starts WSL, with
its output in the attempt's console.log. The gate (docs/chain-rehearsal.md, section 1.2), in this order:

 1. Look. If a process named by spec.gate.busy runs (dotnet, testhost, MSBuild, VBCSCompiler or one of the
    applications), nothing starts: "REHEARSAL-GATE: HELD", exit 3.
 2. Take one build slot for the chain with the build module's own Enter-MultitoolBuildSlot, keyed by the run
    folder (so no repository's checkout lock is held), admitted within spec.gate.timeout_seconds only with the
    link's floor of free physical memory and commit headroom. Otherwise "REHEARSAL-GATE: NOT ADMITTED", exit 4.
 3. See that the other slot is free: a child process (-Probe) takes and releases it. It runs in a child because a
    mutex this thread already holds would be granted to it again. Not free: exit 4.
 4. Look again, then start the link's own command in a child process (-Child) and wait for it.

The chain's slot is released when the child ends, whatever its result. While a link runs the chain holds both
slots: the runner (build.ps1) takes the second one, or the child holds it (spec.hold_slot), or for a guest phase
run-linux-acceptance.ps1 takes it.

-Child decides nothing: with spec.hold_slot it holds the second slot; it splats spec.runner.parameters onto
spec.runner.wrapper; then it runs each command of spec.commands in order and stops at the first non-zero exit code.

Run under pwsh 7 with -NoProfile. It changes no setting, ends no process, deletes nothing and opens no window. The
exact SDK (DOTNET_ROOT, DOTNET_MULTILEVEL_LOOKUP=0, PATH) is set by rehearsal_chain.py for this process only.
#>
[CmdletBinding(PositionalBinding = $false)]
param(
    [string]$SpecPath,
    [switch]$Child,
    [switch]$Probe,
    [string]$LeaseRoot,
    [string]$ModulePath,
    [double]$TimeoutSeconds = 5,
    [string]$SessionId
)
$ErrorActionPreference = 'Stop'
$pwsh = [Environment]::ProcessPath

function Get-RehearsalBusyProcess {
    param([Parameter(Mandatory)][string]$Pattern)
    @(Get-Process | Where-Object { $_.ProcessName -match $Pattern } | ForEach-Object { $_.ProcessName } | Sort-Object -Unique)
}

function Read-RehearsalSpec {
    param([Parameter(Mandatory)][string]$Path)
    Get-Content -LiteralPath $Path -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
}

if ($Probe) {
    Import-Module $ModulePath -Force
    $probeLease = $null
    try {
        try {
            $probeLease = Enter-MultitoolBuildSlot -RepoRoot $LeaseRoot -TimeoutSeconds $TimeoutSeconds -MinFreeGB 0 `
                -MinCommitHeadroomGB 0 -MultitoolBuildSessionId $SessionId
        }
        catch {
            Write-Host "REHEARSAL-GATE: probe: $($_.Exception.Message)"
            exit 4
        }
        Write-Host "REHEARSAL-GATE: probe took slot $($probeLease.SlotIndex)/2 and releases it."
        exit 0
    }
    finally {
        if ($null -ne $probeLease) { Exit-MultitoolBuildSlot $probeLease }
    }
}

if (-not $SpecPath) { throw 'Invoke-RehearsalLink.ps1 needs -SpecPath (or -Probe).' }
$spec = Read-RehearsalSpec -Path $SpecPath
# The driver's pwsh path: a Store install is started through its alias, not through the packaged folder.
if ($spec.pwsh) { $pwsh = $spec.pwsh }

if ($Child) {
    if ($spec.cwd) { Set-Location -LiteralPath $spec.cwd }
    $hold = $null
    try {
        if ($spec.hold_slot) {
            Import-Module $spec.hold_slot.module -Force
            try {
                $hold = Enter-MultitoolBuildSlot -RepoRoot $spec.hold_slot.lease_root -TimeoutSeconds $spec.hold_slot.timeout_seconds `
                    -MinFreeGB 0 -MinCommitHeadroomGB 0 -MultitoolBuildSessionId $spec.hold_slot.session_id
            }
            catch {
                Write-Host "REHEARSAL-LINK: not admitted to the second slot: $($_.Exception.Message)"
                exit 4
            }
            Write-Host "REHEARSAL-LINK: admitted, slot $($hold.SlotIndex)/2"
        }
        if ($spec.runner) {
            $parameters = @{}
            foreach ($entry in $spec.runner.parameters.GetEnumerator()) {
                $value = $entry.Value
                if ($value -is [System.Collections.IList]) { $value = [string[]]@($value) }
                $parameters[$entry.Key] = $value
            }
            try {
                & $spec.runner.wrapper @parameters
            }
            catch {
                Write-Host "REHEARSAL-LINK: the runner stopped: $($_.Exception.Message)"
                exit 1
            }
            $code = $LASTEXITCODE
            if ($code -ne 0) {
                Write-Host "REHEARSAL-LINK: the runner ended with exit code $code"
                exit $code
            }
        }
        if ($spec.commands) {
            foreach ($command in $spec.commands) {
                $argv = [string[]]@($command.argv)
                $rest = [string[]]@($argv | Select-Object -Skip 1)
                Write-Host "REHEARSAL-LINK: run $($argv -join ' ')"
                if ($command.cwd) { Set-Location -LiteralPath $command.cwd }
                if ($command.stdout) {
                    & $argv[0] @rest > $command.stdout
                }
                else {
                    & $argv[0] @rest
                }
                $code = $LASTEXITCODE
                if ($code -ne 0) {
                    Write-Host "REHEARSAL-LINK: exit code $code"
                    exit $code
                }
            }
        }
        exit 0
    }
    finally {
        if ($null -ne $hold) { Exit-MultitoolBuildSlot $hold }
    }
}

$gate = $spec.gate
if (-not $gate) { throw "Link $($spec.link) has no gate; rehearsal_chain.py runs such a link itself." }
$running = Get-RehearsalBusyProcess -Pattern $gate.busy
if ($running.Count -gt 0) {
    Write-Host "REHEARSAL-GATE: HELD: an SDK, test or application process runs: $($running -join ', '). Nothing was started."
    exit 3
}
Import-Module $gate.module -Force
$lease = $null
try {
    try {
        $lease = Enter-MultitoolBuildSlot -RepoRoot $gate.lease_root -TimeoutSeconds $gate.timeout_seconds `
            -MinFreeGB $gate.min_free_gb -MinCommitHeadroomGB $gate.min_commit_gb -MultitoolBuildSessionId $gate.session_id
    }
    catch {
        Write-Host "REHEARSAL-GATE: NOT ADMITTED: $($_.Exception.Message)"
        exit 4
    }
    Write-Host ('REHEARSAL-GATE: admitted, chain slot {0}/2; physical available {1:N2} GiB (minimum {2}); commit headroom {3:N2} GiB (minimum {4}).' -f `
            $lease.SlotIndex, $lease.FreeGB, $gate.min_free_gb, $lease.CommitHeadroomGB, $gate.min_commit_gb)
    $probeArguments = @('-NoProfile', '-NonInteractive', '-File', $PSCommandPath, '-Probe', '-LeaseRoot', $gate.probe_root,
        '-ModulePath', $gate.module, '-TimeoutSeconds', "$($gate.probe_timeout_seconds)")
    if ($gate.session_id) { $probeArguments += @('-SessionId', $gate.session_id) }
    & $pwsh @probeArguments
    if ($LASTEXITCODE -ne 0) {
        Write-Host 'REHEARSAL-GATE: NOT ADMITTED: the other build slot is in use (another session builds or waits).'
        exit 4
    }
    $running = Get-RehearsalBusyProcess -Pattern $gate.busy
    if ($running.Count -gt 0) {
        Write-Host "REHEARSAL-GATE: HELD: a process started meanwhile: $($running -join ', '). Nothing was started."
        exit 3
    }
    Write-Host "REHEARSAL-GATE: started the link $($spec.link) at $(Get-Date -Format o)."
    & $pwsh -NoProfile -NonInteractive -File $PSCommandPath -SpecPath $SpecPath -Child
    $code = $LASTEXITCODE
    Write-Host "REHEARSAL-GATE: the link ended with exit code $code; the chain slot is released."
    exit $code
}
finally {
    if ($null -ne $lease) { Exit-MultitoolBuildSlot $lease }
}
