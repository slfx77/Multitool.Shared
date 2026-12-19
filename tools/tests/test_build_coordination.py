"""Exercise real build mutexes and invocation policy without launching the SDK."""
from __future__ import annotations

import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import time
import unittest
import uuid


ROOT = Path(__file__).resolve().parents[2]
MODULE = ROOT / "tools/scripts/Multitool.Build.psm1"
PWSH = shutil.which("pwsh")
MEMORY_FIXTURE = r"""
    & (Get-Module Multitool.Build) {
        if ($script:MultitoolBuildMutexPrefix -ne 'Global\Multitool.Build.v1') { throw 'Production pool identity changed' }
        $script:MultitoolBuildMutexPrefix = $env:TEST_BUILD_MUTEX_PREFIX
        $script:MultitoolBuildQueueDirectory = $env:TEST_BUILD_ROOT
        $script:MemoryCounters = [pscustomobject]@{
            AvailableBytes = 16GB; CommittedBytes = 8GB; CommitLimit = 64GB
        }
        $script:OriginalWindowsMemoryCounters = (Get-Command Get-MultitoolWindowsMemoryCounters).ScriptBlock
        function script:Get-MultitoolWindowsMemoryCounters { return $script:MemoryCounters }
        function script:Get-MultitoolWindowsPerformanceInformation {
            throw 'Synthetic memory fixtures must not invoke the native reader'
        }
        function script:Get-CimInstance {
            param($ClassName, $Filter, $ErrorAction)
            if ($ClassName -eq 'Win32_Process') { return }
            throw "Unexpected native query: $ClassName"
        }
    }
"""


@unittest.skipUnless(PWSH and os.name == "nt", "Windows PowerShell mutex integration")
class BuildCoordinationTests(unittest.TestCase):
    """Check policy, real cross-process exclusion, recovery and observational dry runs."""

    def setUp(self):
        """Create isolated checkout identities and track only this test's child processes."""
        self.temp = tempfile.TemporaryDirectory(prefix="multitool-build-")
        # Hosted runners give TEMP as an 8.3 short path (C:\Users\RUNNER~1\...), while the module reports
        # the long form, so expected paths start from the long form.
        self.root = Path(os.path.realpath(self.temp.name))
        self.children = []
        self.env = {**os.environ, "CI": "", "ContinuousIntegrationBuild": "",
                    "CODEX_THREAD_ID": "", "MULTITOOL_BUILD_SESSION_ID": "",
                    "TEST_BUILD_MODULE": str(MODULE), "TEST_BUILD_ROOT": str(self.root),
                    "TEST_BUILD_MUTEX_PREFIX": "Local\\Multitool.Build.Tests." + uuid.uuid4().hex}

    def tearDown(self):
        """Terminate only the test's own synthetic workers and remove its scratch directory."""
        for child in self.children:
            if child.poll() is None:
                child.kill()
            child.communicate(timeout=10)
        self.temp.cleanup()

    def invoke(self, body, *, timeout=15):
        """Run a terminating PowerShell assertion script with inherited test paths."""
        return subprocess.run(
            [PWSH, "-NoProfile", "-NonInteractive", "-Command",
             "$ErrorActionPreference='Stop'; Import-Module $env:TEST_BUILD_MODULE -Force; " + MEMORY_FIXTURE + body],
            env=self.env, capture_output=True, text=True, timeout=timeout,
            creationflags=subprocess.CREATE_NO_WINDOW)

    def worker(self, name, *, session=None, checkout_name=None, wait=True):
        """Hold a real lease until released, publishing readiness only after admission."""
        checkout = self.root / (checkout_name or name)
        checkout.mkdir(exist_ok=True)
        env = {**self.env, "TEST_SESSION_ID": session or "", "TEST_CHECKOUT": str(checkout), "TEST_READY": str(self.root / (name + ".ready")),
               "TEST_RELEASE": str(self.root / (name + ".release"))}
        script = """
            $ErrorActionPreference='Stop'; Import-Module $env:TEST_BUILD_MODULE -Force
        """ + MEMORY_FIXTURE + """
            $lease = Enter-MultitoolBuildSlot -RepoRoot $env:TEST_CHECKOUT -TimeoutSeconds 20 -MinFreeGB 0 -MultitoolBuildSessionId $env:TEST_SESSION_ID
            try {
                if ($lease.SlotCount -ne 3) { throw 'Incorrect pool size on the lease' }
                [IO.File]::WriteAllText($env:TEST_READY, "$($lease.SlotIndex)")
                while (-not (Test-Path -LiteralPath $env:TEST_RELEASE)) { Start-Sleep -Milliseconds 50 }
            } finally { Exit-MultitoolBuildSlot $lease }
        """
        child = subprocess.Popen([PWSH, "-NoProfile", "-NonInteractive", "-Command", script], env=env,
                                 stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
                                 creationflags=subprocess.CREATE_NO_WINDOW)
        self.children.append(child)
        return child, self.wait_ready(name, child) if wait else None

    def wait_ready(self, name, child):
        """Wait for actual admission of an already launched synthetic process."""
        deadline = time.monotonic() + 8
        ready = self.root / (name + ".ready")
        while not ready.exists() and child.poll() is None and time.monotonic() < deadline:
            time.sleep(0.03)
        self.assertTrue(ready.exists(), "Synthetic lease holder failed to enter")
        return int(ready.read_text())


    def wait_queued(self, child):
        """Observe an actual registered request without using a fixed worker-start delay."""
        path = self.root / (hashlib.sha256(self.env["TEST_BUILD_MUTEX_PREFIX"].encode()).hexdigest() + ".json")
        deadline = time.monotonic() + 8
        while time.monotonic() < deadline and child.poll() is None:
            try:
                state = json.loads(path.read_text())
                if any(item["Pid"] == child.pid for item in state["Requests"]):
                    return
            except (FileNotFoundError, PermissionError):
                pass
            time.sleep(0.03)
        self.fail("Synthetic waiter never registered")

    def release_worker(self, name, child):
        """Retire one admitted synthetic worker while preserving its reported failures."""
        (self.root / (name + ".release")).touch()
        stdout, stderr = child.communicate(timeout=8)
        self.assertEqual(child.returncode, 0, stdout + stderr)

    def test_session_identity_is_explicit_then_environment_then_valid_codex(self):
        """Root GUIDs survive child invocation; neither checkout names nor invalid ambient text create identities."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $f='11111111-1111-1111-1111-111111111111'
                $s='22222222-2222-2222-2222-222222222222'
                $env:CODEX_THREAD_ID='not-a-thread'
                if ($null -ne (Resolve-MultitoolBuildSessionId)) { throw 'Invalid ambient identity accepted' }
                $env:CODEX_THREAD_ID=$f
                if ((Resolve-MultitoolBuildSessionId) -ne $f) { throw 'Valid Codex fallback lost' }
                $env:MULTITOOL_BUILD_SESSION_ID=$s
                if ((Resolve-MultitoolBuildSessionId) -ne $s -or (Resolve-MultitoolBuildSessionId $f) -ne $f) {
                    throw 'Explicit identity precedence lost'
                }
                try { Resolve-MultitoolBuildSessionId 'bad'; throw 'Bad explicit identity accepted' }
                catch { if ($_.Exception.Message -notlike '*root-thread GUID*') { throw } }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_session_argument_reaches_child_and_restores_caller(self):
        """Public invocation carries the explicit root identity without changing the caller environment."""
        result = self.invoke("""
            $env:MULTITOOL_BUILD_SESSION_ID='22222222-2222-2222-2222-222222222222'
            function global:dotnet {
                if ($env:MULTITOOL_BUILD_SESSION_ID -ne '11111111-1111-1111-1111-111111111111') {
                    throw 'Child did not receive the selected identity'
                }
                $global:LASTEXITCODE=0
            }
            $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Isolated -MinFreeGB 0 -MultitoolBuildSessionId '11111111-1111-1111-1111-111111111111'
            if ($code -ne 0 -or $env:MULTITOOL_BUILD_SESSION_ID -ne '22222222-2222-2222-2222-222222222222') {
                throw 'Caller identity was changed'
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_sdk_output_is_redirectable_without_changing_exit_code(self):
        """Build supervisors can retain SDK output while the wrapper returns a scalar status."""
        result = self.invoke("""
            function global:dotnet {
                Write-Output 'Synthetic build output'
                Write-Output 'Tests passed: 7'
                $global:LASTEXITCODE=13
            }
            $log=Join-Path $env:TEST_BUILD_ROOT 'build.log'
            $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Isolated -MinFreeGB 0 6> $log
            if ($code -isnot [int] -or $code -ne 13) { throw 'The SDK exit code was changed' }
            $lines=Get-Content -LiteralPath $log
            if ($lines -cnotcontains 'Synthetic build output' -or $lines -cnotcontains 'Tests passed: 7') {
                throw 'The redirected build log omitted SDK output'
            }
        """)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertNotIn("Synthetic build output", result.stdout)

    def test_atomic_queue_replacement_retries_while_a_reader_holds_the_snapshot(self):
        """Keep the old snapshot during a sharing conflict and publish once the reader closes."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $path=Get-MultitoolBuildQueuePath
                $state=Read-MultitoolBuildQueue $path
                Write-MultitoolBuildQueue $path $state
                $state.NextTicket=1
                $script:reader=[IO.File]::Open($path,'Open','Read','ReadWrite')
                $script:releaseReader=$false
                $script:retryWaits=0
                function script:Start-Sleep {
                    param([int]$Milliseconds)
                    $script:retryWaits++
                    if ($script:releaseReader) { $script:reader.Dispose() }
                }
                try {
                    $failed=$false
                    try { Write-MultitoolBuildQueue $path $state }
                    catch { $failed=$true }
                    if (!$failed -or $script:retryWaits -ne 4 -or (Test-Path -LiteralPath "$path.next") -or
                        (Read-MultitoolBuildQueue $path).NextTicket -ne 0) {
                        throw 'The busy snapshot was not preserved after the bounded retries'
                    }
                    $script:releaseReader=$true
                    Write-MultitoolBuildQueue $path $state
                    if ($script:retryWaits -ne 5 -or (Read-MultitoolBuildQueue $path).NextTicket -ne 1) {
                        throw 'The new snapshot was not published after the reader closed'
                    }
                } finally { $script:reader.Dispose() }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_busy_checkout_keeps_one_pass_per_other_session(self):
        """F's queued same-checkout build is visible: S and C pass once, while a second S must wait."""
        f, s, c = (str(uuid.UUID(int=value)) for value in (1, 2, 3))
        first, _ = self.worker("first", session=f, checkout_name="f")
        pending, _ = self.worker("pending", session=f, checkout_name="f", wait=False)
        self.wait_queued(pending)
        overtaker, _ = self.worker("s1", session=s)
        self.release_worker("s1", overtaker)
        second, _ = self.worker("s2", session=s, wait=False)
        self.wait_queued(second)
        third, _ = self.worker("c1", session=c)
        self.assertFalse((self.root / "s2.ready").exists(), "S passed the same waiting F twice")
        self.release_worker("c1", third)
        time.sleep(0.3)
        self.assertFalse((self.root / "s2.ready").exists(), "Releasing C reset F's still-busy turn")
        self.release_worker("first", first)
        self.wait_ready("pending", pending)
        self.wait_ready("s2", second)
        self.release_worker("s2", second)
        self.release_worker("pending", pending)

    def test_uncontended_same_session_and_next_turn_reset(self):
        """F can proceed alone; its next pending turn grants S a fresh single pass."""
        f, s = (str(uuid.UUID(int=value)) for value in (1, 2))
        first, _ = self.worker("f1", session=f, checkout_name="f")
        self.release_worker("f1", first)
        next_build, _ = self.worker("f2", session=f, checkout_name="f")
        queued, _ = self.worker("f3", session=f, checkout_name="f", wait=False)
        self.wait_queued(queued)
        passing, _ = self.worker("s1", session=s)
        self.release_worker("s1", passing)
        self.release_worker("f2", next_build)
        self.wait_ready("f3", queued)
        fourth, _ = self.worker("f4", session=f, checkout_name="f", wait=False)
        self.wait_queued(fourth)
        passing_again, _ = self.worker("s2", session=s)
        self.release_worker("s2", passing_again)
        self.release_worker("f3", queued)
        self.wait_ready("f4", fourth)
        self.release_worker("f4", fourth)

    def test_anonymous_waiter_keeps_fifo_without_bypass(self):
        """Unknown callers do not manufacture a new passing identity from every PID."""
        f = str(uuid.UUID(int=1))
        occupied, _ = self.worker("occupied", session=f)
        blocker, _ = self.worker("blocker", session=f)
        reserve, _ = self.worker("reserve", session=f)
        anonymous, _ = self.worker("anonymous", wait=False)
        self.wait_queued(anonymous)
        later, _ = self.worker("later", session=str(uuid.UUID(int=2)), wait=False)
        self.wait_queued(later)
        self.release_worker("blocker", blocker)
        self.wait_ready("anonymous", anonymous)
        self.assertFalse((self.root / "later.ready").exists())
        self.release_worker("anonymous", anonymous)
        self.wait_ready("later", later)
        self.release_worker("later", later)
        self.release_worker("reserve", reserve)
        self.release_worker("occupied", occupied)

    def test_dead_waiter_does_not_block_next_request(self):
        """An abandoned waiting process is pruned by PID and creation time, without releasing active builds."""
        first, _ = self.worker("a")
        second, _ = self.worker("b")
        dead, _ = self.worker("dead", wait=False)
        self.wait_queued(dead)
        dead.kill()
        dead.communicate(timeout=5)
        next_worker, _ = self.worker("next", wait=False)
        self.wait_queued(next_worker)
        self.release_worker("a", first)
        self.wait_ready("next", next_worker)
        self.release_worker("next", next_worker)
        self.release_worker("b", second)

    def test_atomic_state_survives_dead_arbiter_and_uncommitted_write(self):
        """A crashed arbiter's partial next file never replaces the valid committed queue."""
        result = self.invoke("""
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
            & (Get-Module Multitool.Build) {
                $mutex=[Threading.Mutex]::new($false, "${script:MultitoolBuildMutexPrefix}.queue")
                $null=$mutex.WaitOne()
                [IO.File]::WriteAllText((Get-MultitoolBuildQueuePath)+'.next', '{partial')
                [Environment]::Exit(42)
            }
        """)
        self.assertEqual(result.returncode, 42, result.stderr)
        result = self.invoke("""
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 2 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
            & (Get-Module Multitool.Build) {
                $path=Get-MultitoolBuildQueuePath
                $state=Read-MultitoolBuildQueue $path
                if (@($state.Requests).Count -ne 0 -or (Test-Path -LiteralPath ($path+'.next'))) {
                    throw 'Interrupted writer or completed request survived'
                }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_failed_memory_admission_removes_live_waiting_ticket(self):
        """A timeout removes its request even though the requesting host process remains alive."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) { $script:MemoryCounters.AvailableBytes=0 }
            try {
                Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 0.2 -MinFreeGB 1
                throw 'Unexpected admission'
            }
            catch { if ($_.Exception.Message -notlike '*Timed out*') { throw } }
            & (Get-Module Multitool.Build) {
                $state=Read-MultitoolBuildQueue (Get-MultitoolBuildQueuePath)
                if (@($state.Requests).Count -ne 0) { throw 'Timed-out request remained alive' }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_pid_reuse_and_expired_requests_are_removed(self):
        """A live PID with another creation time, and an expired request, cannot retain queue priority."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $state=[pscustomobject]@{Version=1;NextTicket=2L;LastSession=$null;Dirty=$true;Requests=@(
                    [pscustomobject]@{Pid=$PID;Started='0';Deadline=([Environment]::TickCount64+10000)},
                    [pscustomobject]@{Pid=$PID;Started='0';Deadline=0}
                )}
                $path=Get-MultitoolBuildQueuePath
                Write-MultitoolBuildQueue $path $state
                $read=Read-MultitoolBuildQueue $path
                if (@($read.Requests).Count -ne 0 -or -not $read.Dirty) { throw 'Dead request retained' }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_corrupt_committed_state_fails_closed(self):
        """Unreadable ordering does not authorize bypass or leak checkout/slot mutexes."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                [IO.File]::WriteAllText((Get-MultitoolBuildQueuePath), '{broken')
            }
            try {
                Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
                throw 'Corrupt ordering accepted'
            } catch { if ($_.Exception.Message -eq 'Corrupt ordering accepted') { throw } }
            & (Get-Module Multitool.Build) { [IO.File]::Delete((Get-MultitoolBuildQueuePath)) }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
        """)
        self.assertEqual(result.returncode, 0, result.stderr)


    def test_legacy_v1_holder_shares_the_current_pool(self):
        """An old wrapper holding slot one shares the three-slot pool with current wrappers."""
        env = {**self.env, "TEST_READY": str(self.root / "legacy.ready"),
               "TEST_RELEASE": str(self.root / "legacy.release")}
        script = """
            $ErrorActionPreference='Stop'
            $mutex=[Threading.Mutex]::new($false, ($env:TEST_BUILD_MUTEX_PREFIX+'.slot1'))
            $null=$mutex.WaitOne()
            try {
                [IO.File]::WriteAllText($env:TEST_READY, '1')
                while (-not (Test-Path -LiteralPath $env:TEST_RELEASE)) { Start-Sleep -Milliseconds 50 }
            } finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
        """
        legacy = subprocess.Popen([PWSH, "-NoProfile", "-NonInteractive", "-Command", script], env=env,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True,
                                  creationflags=subprocess.CREATE_NO_WINDOW)
        self.children.append(legacy)
        self.assertEqual(self.wait_ready("legacy", legacy), 1)
        current, first = self.worker("current")
        next_current, second = self.worker("next-current")
        self.assertEqual({first, second}, {2, 3})
        result = self.invoke("""
            try {
                Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 0.4 -MinFreeGB 0
                throw 'Fourth build exceeded the shared pool capacity'
            } catch { if ($_.Exception.Message -like '*Timed out*') { exit 0 }; throw }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.release_worker("next-current", next_current)
        self.release_worker("current", current)
        self.release_worker("legacy", legacy)


    def test_anonymous_between_yielding_head_and_known_session_is_fifo_barrier(self):
        """S cannot jump an anonymous request behind F, even while F's checkout remains busy."""
        f, s = (str(uuid.UUID(int=value)) for value in (1, 2))
        active, _ = self.worker("active", session=f, checkout_name="f")
        reserve, _ = self.worker("reserve", session=f)
        queued, _ = self.worker("queued", session=f, checkout_name="f", wait=False)
        self.wait_queued(queued)
        anonymous, _ = self.worker("anonymous", wait=False)
        self.wait_queued(anonymous)
        later, _ = self.worker("later", session=s, wait=False)
        self.wait_queued(later)
        time.sleep(0.3)
        self.assertFalse((self.root / "later.ready").exists(), "Known S jumped an anonymous FIFO request")
        self.release_worker("active", active)
        self.wait_ready("queued", queued)
        self.wait_ready("anonymous", anonymous)
        self.assertFalse((self.root / "later.ready").exists())
        self.release_worker("anonymous", anonymous)
        self.wait_ready("later", later)
        self.release_worker("later", later)
        self.release_worker("queued", queued)
        self.release_worker("reserve", reserve)

    def test_checkout_policies_and_argument_ownership(self):
        """Preserve profile defaults while preventing a caller from redirecting the compiler pipe."""
        result = self.invoke("""
            $a = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Shared -Property SharedCompilationId=foreign
            $b = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Bethesda -FreeGB 7
            $c = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Bethesda -FreeGB 12 -Full -Shared
            $d = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Application -Action restore
            @($a,$b,$c,$d) | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        a, b, c, d = json.loads(result.stdout)
        self.assertIn("-m:2", a["Arguments"])
        self.assertEqual(a["Arguments"][-1], "-p:SharedCompilationId=" + a["Pipe"])
        self.assertTrue(b["Isolated"])
        self.assertIn("-p:BuildTestsOnly=true", b["Arguments"])
        self.assertEqual(b["Environment"]["DOTNET_GCConserveMemory"], "9")
        self.assertIsNone(b["Environment"]["DOTNET_GCHeapHardLimit"])
        self.assertNotIn("-p:BuildTestsOnly=true", c["Arguments"])
        self.assertIn("-m:4", c["Arguments"])
        self.assertFalse(c["Isolated"])
        self.assertEqual(c["Environment"]["DOTNET_GCHeapHardLimit"], "0x180000000")
        self.assertNotIn("-c", d["Arguments"])
        self.assertIn("-m:4", d["Arguments"])

    def test_dry_run_has_no_sdk_locks_or_environment_changes(self):
        """A selected-framework dry run cannot run tools, acquire admission or alter inherited GC settings."""
        result = self.invoke("""
            function global:dotnet { throw 'SDK must not run' }
            & (Get-Module Multitool.Build) {
                function script:Enter-MultitoolBuildSlot { throw 'No lock acquisition in a dry run' }
                function script:Stop-MultitoolOwnedCompiler { throw 'No server retirement in a dry run' }
                function script:Sync-MultitoolCompilerPolicy { throw 'No policy writes in a dry run' }
                function script:Get-MultitoolSdkIdentity { throw 'No SDK identity query in a dry run' }
            }
            $env:DOTNET_gcServer='sentinel'
            $code = Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Framework net10.0-windows10.0.19041.0 -DryRun -ShutdownAfter -ServerBudgetGB 0.001 -MinFreeGB 2 -MinCommitHeadroomGB 7
            if ($code -ne 0 -or $env:DOTNET_gcServer -ne 'sentinel') { throw 'Dry run mutated process state' }
            if (Test-Path -LiteralPath (Join-Path $env:TEST_BUILD_ROOT obj)) { throw 'Dry run wrote compiler policy' }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("-p:TargetFramework=net10.0-windows10.0.19041.0", result.stdout)
        self.assertNotIn("-p:TargetFrameworks=", result.stdout)
        plan = json.loads(result.stdout[result.stdout.index("{"):])
        self.assertEqual(plan["MemoryAdmission"], {
            "FreeGB": 16, "CommittedGB": 8, "CommitLimitGB": 64,
            "CommitHeadroomGB": 56, "MinFreeGB": 2, "MinCommitHeadroomGB": 7})

    def test_analyzer_profiles_preserve_scope_and_resolve_legacy_properties(self):
        """All entry routes select one profile without changing the separate Bethesda GUI scope."""
        result = self.invoke("""
            $env:CI=''
            $plans = @(
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Bethesda),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Bethesda -Full),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -AnalyzerProfile Full),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action pack),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action publish),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -SkipAnalyzers),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Property 'SkipAnalyzers=true'),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -BuildArgs '/p:AnalyzerProfile=Fast;EnableNETAnalyzers=true'),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -BuildArgs '--property','AnalyzerProfile=full'),
                (Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Property 'ContinuousIntegrationBuild=true')
            )
            $env:ContinuousIntegrationBuild='true'
            $plans += Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT
            try {
                Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -SkipAnalyzers
                throw 'CI environment accepted an unchecked profile'
            } catch { if ($_.Exception.Message -notlike '*require AnalyzerProfile=Full*') { throw } }
            $plans | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        plans = json.loads(result.stdout)
        expected = ("Development", "Development", "Full", "Full", "Full", "Fast", "Fast", "Fast", "Full", "Full", "Full")
        self.assertEqual([plan["AnalyzerProfile"] for plan in plans], list(expected))
        for plan, profile in zip(plans, expected):
            self.assertIn(f"-p:AnalyzerProfile={profile}", plan["Arguments"])
            self.assertIn(f"-p:SkipAnalyzers={str(profile == 'Fast').lower()}", plan["Arguments"])
        self.assertIn("-p:BuildTestsOnly=true", plans[0]["Arguments"])
        self.assertNotIn("-p:BuildTestsOnly=true", plans[1]["Arguments"])

    def test_conflicting_analyzer_profiles_fail_before_admission(self):
        """A profile cannot disguise disabled analyzers or weaken a package/CI quality gate."""
        result = self.invoke("""
            $env:CI=''
            function global:dotnet { throw 'SDK must not run' }
            & (Get-Module Multitool.Build) {
                function script:Enter-MultitoolBuildSlot { throw 'Admission must not run' }
            }
            $cases = @(
                @{AnalyzerProfile='Full';SkipAnalyzers=$true},
                @{AnalyzerProfile='Development';Property=@('SkipAnalyzers=true')},
                @{AnalyzerProfile='Fast';Property=@('SkipAnalyzers=false')},
                @{AnalyzerProfile='Full';BuildArgs=@('-p:AnalyzerProfile=Fast')},
                @{Property=@('AnalyzerProfile=Full','AnalyzerProfile=Fast')},
                @{Property=@('AnalyzerProfile=Unknown')},
                @{Property=@('SkipAnalyzers=invalid')},
                @{Action='pack';AnalyzerProfile='Development'},
                @{Action='publish';SkipAnalyzers=$true},
                @{AnalyzerProfile='Fast';Property=@('ContinuousIntegrationBuild=true')},
                @{AnalyzerProfile='Full';Property=@('RunAnalyzers=false')},
                @{AnalyzerProfile='Development';BuildArgs=@('--property:RunAnalyzersDuringBuild=false')},
                @{AnalyzerProfile='Development';Property=@('EnableNETAnalyzers=false')},
                @{AnalyzerProfile='Fast';Property=@('RunAnalyzersDuringBuild=true')}
            )
            foreach ($case in $cases) {
                try { Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT @case; throw 'Conflicting policy was accepted' }
                catch { if ($_.Exception.Message -notmatch 'contradict|require AnalyzerProfile=Full|must be') { throw } }
            }
            if (Test-Path -LiteralPath (Join-Path $env:TEST_BUILD_ROOT obj)) { throw 'Rejected policy wrote output' }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_compiler_parallel_uses_real_response_switches_without_changing_defaults(self):
        """Explicit concurrency changes reach Csc through response files, not an unmapped MSBuild property."""
        result = self.invoke("""
            $a = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT
            $b = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -CompilerParallel:$false -MaxNodes 1
            $c = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -CompilerParallel:$true
            foreach ($plan in @($b,$c)) {
                $arg = @($plan.Arguments | Where-Object { $_ -like '-p:CompilerResponseFile=*' })
                if ($arg.Count -ne 1) { throw 'Missing compiler response file' }
                $text = (Get-Content -LiteralPath $arg[0].Substring('-p:CompilerResponseFile='.Length) -Raw).Trim()
                $expected = if ($plan.CompilerParallel) { '/parallel+' } else { '/parallel-' }
                if ($text -ne $expected) { throw 'Wrong compiler concurrency switch' }
            }
            try {
                Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -CompilerParallel:$false -Property 'CompilerResponseFile=foreign.rsp'
                throw 'Caller response file was silently overwritten'
            } catch { if ($_.Exception.Message -notlike '*cannot be combined with a CompilerResponseFile override*') { throw } }
            @($a,$b,$c) | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        a, b, c = json.loads(result.stdout)
        self.assertIsNone(a["CompilerParallel"])
        self.assertFalse(any(arg.startswith("-p:CompilerResponseFile=") for arg in a["Arguments"]))
        self.assertFalse(b["CompilerParallel"])
        self.assertIn("-m:1", b["Arguments"])
        self.assertTrue(c["CompilerParallel"])


    def write_mtp_global(self):
        """Select MTP in the synthetic checkout without invoking an SDK resolver."""
        (self.root / "global.json").write_text(
            '{"sdk":{"version":"10.0.401"},"test":{"runner":"Microsoft.Testing.Platform"}}')

    def test_mtp_project_uses_sdk_selectors_and_retains_build_policy(self):
        """MTP receives project/framework selectors rather than app-visible MSBuild switches."""
        self.write_mtp_global()
        result = self.invoke("""
            Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Bethesda -Action test -Project tests/Selected.csproj -Framework net10.0 -MaxNodes 4 -AnalyzerProfile Full -CompilerParallel:$false -Property RestoreLockedMode=true | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        plan = json.loads(result.stdout)
        args = plan["Arguments"]
        self.assertEqual(args[:3], ["test", "--project", str(self.root / "tests/Selected.csproj")])
        for option, value in (("--framework", "net10.0"), ("--max-parallel-test-modules", "4"), ("-c", "Release")):
            self.assertEqual(args[args.index(option) + 1], value)
        self.assertFalse(any(arg.startswith(("-m:", "-nodeReuse:")) for arg in args))
        self.assertIn("-p:BuildTestsOnly=true", args)
        self.assertIn("-p:RestoreLockedMode=true", args)
        self.assertIn("-p:AnalyzerProfile=Full", args)
        self.assertTrue(any(arg.startswith("-p:CompilerResponseFile=") and arg.endswith("compiler-serial.rsp") for arg in args))
        self.assertEqual(args[-1], "-p:UseSharedCompilation=false")
        self.assertEqual(plan["Environment"]["MSBUILDDISABLENODEREUSE"], "1")

    def test_mtp_solution_and_directory_targets_are_explicit(self):
        """Root inference and explicit slnx paths remain valid named MTP selectors."""
        self.write_mtp_global()
        result = self.invoke("""
            $plans=@(Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test)
            [IO.File]::WriteAllText((Join-Path $env:TEST_BUILD_ROOT One.sln), '')
            $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test
            $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test -Project Other.slnx
            $plans | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        a, b, c = json.loads(result.stdout)
        self.assertEqual(a["Arguments"][:3], ["test", "--project", str(self.root)])
        self.assertEqual(b["Arguments"][:3], ["test", "--solution", str(self.root / "One.sln")])
        self.assertEqual(c["Arguments"][:3], ["test", "--solution", str(self.root / "Other.slnx")])

    def test_mtp_nearest_global_wins_and_malformed_config_fails(self):
        """A nearer SDK-only global stops ancestor MTP selection; malformed JSON fails closed."""
        self.write_mtp_global()
        result = self.invoke("""
            $child=[IO.Directory]::CreateDirectory((Join-Path $env:TEST_BUILD_ROOT child)).FullName
            $plans=@(Get-MultitoolBuildPlan -RepoRoot $child -Action test -MaxNodes 2)
            [IO.File]::WriteAllText((Join-Path $child global.json), '{"sdk":{"version":"10.0.401"}}')
            $plans+=Get-MultitoolBuildPlan -RepoRoot $child -Action test -MaxNodes 2
            [IO.File]::WriteAllText((Join-Path $child global.json), '{broken')
            function global:dotnet { throw 'SDK must not run' }
            & (Get-Module Multitool.Build) { function script:Enter-MultitoolBuildSlot { throw 'Admission must not run' } }
            try { Invoke-MultitoolBuild -RepoRoot $child -Action test; throw 'Malformed global accepted' }
            catch { if ($_.Exception.Message -notlike '*Conversion from JSON failed*') { throw } }
            $plans | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        a, b = json.loads(result.stdout)
        self.assertIn("--project", a["Arguments"])
        self.assertNotIn("--project", b["Arguments"])
        self.assertIn("-m:2", b["Arguments"])

    def test_mtp_preserves_extension_scope_and_owned_sdk_properties(self):
        """Unknown extension arguments and every post-delimiter token remain opaque to policy."""
        self.write_mtp_global()
        result = self.invoke("""
            Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test -MaxNodes 3 -AnalyzerProfile Full -Shared -BuildArgs @('--no-build','--unknown-extension','two words','-p:SharedCompilationId=foreign','--','-p:AnalyzerProfile=Fast','--max-parallel-test-modules','22','--unknown-app','--') | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        plan = json.loads(result.stdout)
        args = plan["Arguments"]
        split = args.index("--")
        self.assertEqual(args[split:], ["--", "-p:AnalyzerProfile=Fast", "--max-parallel-test-modules", "22", "--unknown-app", "--"])
        self.assertIn("--no-build", args[:split])
        i = args.index("--unknown-extension")
        self.assertEqual(args[i + 1], "two words")
        self.assertEqual(args[args.index("--max-parallel-test-modules") + 1], "3")
        self.assertEqual(args[split - 1], "-p:SharedCompilationId=" + plan["Pipe"])
        self.assertIn("-p:AnalyzerProfile=Full", args[:split])
        self.assertEqual(plan["AnalyzerProfile"], "Full")

    def test_mtp_explicit_module_limit_and_processor_cap(self):
        """Caller module limits survive; SDK workers use MaxNodes or a lower inherited cap."""
        self.write_mtp_global()
        result = self.invoke("""
            $plans=@()
            foreach ($existing in @('', '1', '12', 'invalid', '0', '-2')) {
                $env:DOTNET_PROCESSOR_COUNT=$existing
                $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test -MaxNodes 4 -BuildArgs @('--max-parallel-test-modules','2')
            }
            $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test -MaxNodes 4 -BuildArgs '--max-parallel-test-modules=2'
            $plans | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        plans = json.loads(result.stdout)
        for plan, expected in zip(plans[:6], ("4", "1", "4", "4", "4", "4")):
            args = plan["Arguments"]
            self.assertEqual(args.count("--max-parallel-test-modules"), 1)
            self.assertEqual(args[args.index("--max-parallel-test-modules") + 1], "2")
            self.assertEqual(plan["Environment"]["DOTNET_PROCESSOR_COUNT"], expected)
        self.assertIn("--max-parallel-test-modules=2", plans[-1]["Arguments"])
        self.assertNotIn("--max-parallel-test-modules", plans[-1]["Arguments"])

    def test_mtp_does_not_change_msbuild_or_vstest_actions(self):
        """Build/restore/pack/publish and explicit VSTest retain their existing argument contract."""
        self.write_mtp_global()
        result = self.invoke("""
            $plans=@()
            foreach ($action in @('build','restore','pack','publish')) {
                $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action $action -MaxNodes 4
            }
            [IO.File]::WriteAllText((Join-Path $env:TEST_BUILD_ROOT global.json), '{"test":{"runner":"VSTest"}}')
            $plans+=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Action test -MaxNodes 4
            $plans | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        for plan in json.loads(result.stdout):
            self.assertIn("-m:4", plan["Arguments"])
            self.assertIn("-nodeReuse:false", plan["Arguments"])
            self.assertNotIn("--max-parallel-test-modules", plan["Arguments"])
            self.assertNotIn("DOTNET_PROCESSOR_COUNT", plan["Environment"])

    def test_mtp_invocation_preserves_failures_extensions_and_environment(self):
        """The fake SDK observes bounded no-build routing; option/no-test errors are never success."""
        self.write_mtp_global()
        result = self.invoke("""
            $before=(Get-Location).Path
            $env:DOTNET_PROCESSOR_COUNT='2'
            function global:dotnet {
                if ($args[0] -ne 'test' -or $args[1] -ne '--project' -or
                    $args -notcontains '--no-build' -or $args -notcontains '--filter-method' -or
                    $args -notcontains '*ModernSpecializationCarriesNoFallout4Light' -or
                    $args -notcontains '--future-extension' -or
                    $args -contains '-m:1' -or $args -contains '-nodeReuse:false' -or
                    $env:DOTNET_PROCESSOR_COUNT -ne '1' -or $env:MSBUILDDISABLENODEREUSE -ne '1') {
                    throw 'MTP routing or bounded worker policy changed'
                }
                if ($global:ThrowSdk) { throw 'Synthetic SDK failure' }
                $global:LASTEXITCODE=$global:ExpectedCode
            }
            $parameters=@{
                RepoRoot=$env:TEST_BUILD_ROOT; Action='test'; Project='tests/Selected.csproj'
                AnalyzerProfile='Full'; MaxNodes=1; Isolated=$true; MinFreeGB=0
                BuildArgs=@('--no-build','--minimum-expected-tests','1','--filter-method','*ModernSpecializationCarriesNoFallout4Light','--future-extension')
            }
            $global:ThrowSdk=$false
            foreach ($code in @(0,5,8,17)) {
                $global:ExpectedCode=$code
                $actual=Invoke-MultitoolBuild @parameters
                if ($actual -ne $code -or $env:DOTNET_PROCESSOR_COUNT -ne '2' -or (Get-Location).Path -ne $before) {
                    throw 'SDK status or caller environment was not preserved'
                }
            }
            $global:ThrowSdk=$true
            try { Invoke-MultitoolBuild @parameters; throw 'SDK exception swallowed' }
            catch { if ($_.Exception.Message -ne 'Synthetic SDK failure') { throw } }
            if ($env:DOTNET_PROCESSOR_COUNT -ne '2' -or (Get-Location).Path -ne $before) { throw 'Exception changed caller state' }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_selected_framework_reaches_fake_sdk_without_replacing_restore_graph(self):
        """Build actions retain one compile TFM and locked restore without overriding declared framework lists."""
        result = self.invoke("""
            $global:Invocations=0; $global:Admissions=0; $global:Releases=0
            function global:dotnet {
                # Inspect the invocation received by the fake SDK; no native process runs.
                if ($args[0] -ne $global:ExpectedAction -or
                    $args -notcontains ('-p:TargetFramework=' + $global:ExpectedFramework) -or
                    @($args | Where-Object { $_ -like '-p:TargetFrameworks=*' }).Count -ne 0 -or
                    $args -notcontains '-p:RestoreLockedMode=true' -or
                    $args -notcontains ('-p:AnalyzerProfile=' + $global:ExpectedAnalyzerProfile) -or
                    @($args | Where-Object { $_ -like '-p:CompilerResponseFile=*compiler-serial.rsp' }).Count -ne 1 -or
                    $args -notcontains '--verbosity:quiet' -or
                    $args[-1] -ne '-p:UseSharedCompilation=false') { throw 'Framework selection changed invocation ownership' }
                if ($global:Admissions -ne $global:Releases + 1 -or $env:DOTNET_gcServer -ne '0') {
                    throw 'Invocation lost its admission or environment'
                }
                $global:Invocations++
                $global:LASTEXITCODE=0
            }
            & (Get-Module Multitool.Build) {
                function script:Enter-MultitoolBuildSlot {
                    # Supply a synthetic lease without occupying the live machine build pool.
                    $global:Admissions++
                    return [pscustomobject]@{FreeGB=16;CommitHeadroomGB=56;SlotIndex=1}
                }
                function script:Exit-MultitoolBuildSlot {
                    # Record release of the synthetic lease without touching a mutex.
                    param($Lease)
                    if ($null -eq $Lease) { throw 'Missing synthetic lease' }
                    $global:Releases++
                }
            }
            $env:DOTNET_gcServer='sentinel'; $before=(Get-Location).Path
            foreach ($action in @('build','test','publish','pack')) {
                foreach ($framework in @('net10.0','net10.0-windows10.0.19041.0')) {
                    $global:ExpectedAction=$action; $global:ExpectedFramework=$framework
                    $global:ExpectedAnalyzerProfile=if ($action -in 'pack','publish') { 'Full' } else { 'Development' }
                    $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Action $action -Framework $framework -Isolated -CompilerParallel:$false -Property RestoreLockedMode=true -BuildArgs '--verbosity:quiet'
                    if ($code -ne 0 -or $env:DOTNET_gcServer -ne 'sentinel' -or (Get-Location).Path -ne $before) {
                        throw 'Framework invocation changed caller state'
                    }
                }
            }
            if ($global:Invocations -ne 8 -or $global:Admissions -ne 8 -or $global:Releases -ne 8) {
                throw 'Build action coverage or cleanup is incomplete'
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_framework_restore_is_rejected_before_admission(self):
        """Explicit restore rejects framework narrowing before locks, SDK calls or caller-state changes."""
        result = self.invoke("""
            function global:dotnet { throw 'SDK must not run' }
            & (Get-Module Multitool.Build) {
                function script:Enter-MultitoolBuildSlot { throw 'Admission must not run' }
            }
            $env:DOTNET_gcServer='sentinel'; $before=(Get-Location).Path
            foreach ($dry in @($false,$true)) {
                try {
                    Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Action restore -Framework net10.0 -DryRun:$dry
                    throw 'Narrowed restore was accepted'
                }
                catch {
                    if ($_.Exception.Message -notlike '*Omit -Framework to restore the full declared framework graph*') { throw }
                }
            }
            if ($env:DOTNET_gcServer -ne 'sentinel' -or (Get-Location).Path -ne $before -or
                (Test-Path -LiteralPath (Join-Path $env:TEST_BUILD_ROOT obj))) { throw 'Rejected restore changed caller state' }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_corpus_keeps_adaptive_isolation_without_bethesda_test_property(self):
        """Corpus retains its measured memory defaults without acquiring Bethesda-only project behavior."""
        result = self.invoke("""
            @(7,12,24) | ForEach-Object {
                Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Corpus -FreeGB $_
            } | ConvertTo-Json -Depth 5 -Compress
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        plans = json.loads(result.stdout)
        for plan, nodes, conserve, cap in zip(plans, (2, 4, 6), ("9", "7", "5"),
                                              (None, "0x180000000", "0x300000000")):
            self.assertTrue(plan["Isolated"])
            self.assertIn(f"-m:{nodes}", plan["Arguments"])
            self.assertEqual(plan["Environment"]["DOTNET_GCConserveMemory"], conserve)
            self.assertEqual(plan["Environment"]["DOTNET_GCHeapHardLimit"], cap)
            self.assertNotIn("-p:BuildTestsOnly=true", plan["Arguments"])

    def test_invocation_preserves_failure_and_restores_environment(self):
        """A failing SDK child retains its exit status while releasing locks and caller state."""
        result = self.invoke("""
            function global:dotnet {
                if ($env:DOTNET_gcServer -ne '0') { throw 'Missing child GC policy' }
                if (-not ($args -contains '-p:UseSharedCompilation=false')) { throw 'Missing isolated argument' }
                $global:LASTEXITCODE = 7
            }
            $env:DOTNET_gcServer='sentinel'
            $before=(Get-Location).Path
            $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Isolated -MinFreeGB 0
            if ($code -ne 7 -or $env:DOTNET_gcServer -ne 'sentinel' -or (Get-Location).Path -ne $before) { throw 'Caller state changed' }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
            Exit-MultitoolBuildSlot $lease
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_three_checkouts_run_and_fourth_waits(self):
        """Three distinct checkouts share the pool; a fourth waits for one to release its slot."""
        _, first = self.worker("a")
        _, second = self.worker("b")
        _, third = self.worker("c")
        self.assertEqual({first, second, third}, {1, 2, 3})
        (self.root / "d").mkdir()
        result = self.invoke("""
            try { $lease=Enter-MultitoolBuildSlot -RepoRoot (Join-Path $env:TEST_BUILD_ROOT d) -TimeoutSeconds 0.4 -MinFreeGB 0 }
            catch { if ($_.Exception.Message -like '*Timed out*') { exit 0 }; throw }
            Exit-MultitoolBuildSlot $lease
            throw 'Fourth checkout exceeded pool capacity'
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_same_checkout_excluded_and_abandoned_owner_recovers(self):
        """Checkout exclusion holds even with a free slot, then recovers after owner death."""
        child, _ = self.worker("a")
        result = self.invoke("""
            try { $lease=Enter-MultitoolBuildSlot -RepoRoot (Join-Path $env:TEST_BUILD_ROOT a) -TimeoutSeconds 0.3 -MinFreeGB 0 }
            catch { if ($_.Exception.Message -like '*checkout build lock*') { exit 0 }; throw }
            Exit-MultitoolBuildSlot $lease
            throw 'Same checkout admitted twice'
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        child.kill()
        child.communicate(timeout=5)
        result = self.invoke("""
            $lease=Enter-MultitoolBuildSlot -RepoRoot (Join-Path $env:TEST_BUILD_ROOT a) -TimeoutSeconds 1 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_memory_timeout_releases_checkout_and_slots(self):
        """Low-memory refusal cannot leak admission capacity or retain checkout exclusion."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) { $script:MemoryCounters.AvailableBytes = 0 }
            try {
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 0.2 -MinFreeGB 1
                throw 'Physical memory floor was ignored'
            }
            catch { if ($_.Exception.Message -notlike '*Timed out*') { throw } }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            Exit-MultitoolBuildSlot $lease
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_low_physical_memory_admits_with_current_commit_headroom(self):
        """Commit capacity admits low-RAM work without using it to enlarge node counts or heap limits."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $script:MemoryCounters = [pscustomobject]@{AvailableBytes=256MB;CommittedBytes=28GB;CommitLimit=32GB}
            }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
            try {
                if ($lease.FreeGB -ne 0.25 -or $lease.CommittedGB -ne 28 -or $lease.CommitLimitGB -ne 32 -or
                    $lease.CommitHeadroomGB -ne 4 -or $lease.MinFreeGB -ne 0 -or $lease.MinCommitHeadroomGB -ne 4) {
                    throw 'Admission combined physical and commit capacity or changed the defaults'
                }
                foreach ($profile in @('Shared','Application','Bethesda','Corpus')) {
                    $plan=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile $profile -FreeGB $lease.FreeGB
                    if ($plan.Arguments -notcontains '-m:1' -or $null -ne $plan.Environment.DOTNET_GCHeapHardLimit) {
                        throw 'Commit capacity increased physical-memory concurrency or heap policy'
                    }
                    $explicit=Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile $profile -FreeGB $lease.FreeGB -MaxNodes 2
                    if ($explicit.Arguments -notcontains '-m:2') { throw 'Explicit node policy changed' }
                }
            } finally { Exit-MultitoolBuildSlot $lease }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_commit_exhaustion_refuses_despite_plentiful_physical_memory(self):
        """Actual current commit limit controls admission, independently of RAM and configured pagefile growth."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $script:MemoryCounters = [pscustomobject]@{
                    AvailableBytes=16GB;CommittedBytes=30GB;CommitLimit=32GB;ConfiguredPagefileMaximumBytes=128GB
                }
            }
            try {
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
                throw 'Exhausted commit capacity was admitted'
            } catch {
                if ($_.Exception.Message -notlike '*Timed out*physical available 16 GiB (minimum 0 GiB)*commit headroom 2 GiB (minimum 4 GiB)*') { throw }
            }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinCommitHeadroomGB 2
            try {
                if ($lease.CommitHeadroomGB -ne 2 -or $lease.MinCommitHeadroomGB -ne 2) {
                    throw 'Explicit commit minimum did not reach the lease'
                }
            } finally { Exit-MultitoolBuildSlot $lease }
            try {
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 17 -MinCommitHeadroomGB 0
                throw 'Explicit physical floor was reinterpreted'
            } catch { if ($_.Exception.Message -notlike '*Timed out*') { throw } }
            exit 0
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_invocation_remeasures_physical_memory_and_forwards_thresholds(self):
        """The invocation uses its slot-held sample for node selection and passes both explicit floors."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $script:MemoryReads=0
                function script:Get-MultitoolWindowsMemoryCounters {
                    $script:MemoryReads++
                    $available=if ($script:MemoryReads -eq 1) { 16GB } else { 1GB }
                    return [pscustomobject]@{AvailableBytes=$available;CommittedBytes=29GB;CommitLimit=32GB}
                }
            }
            function global:dotnet {
                if ($args -notcontains '-m:1') { throw 'Stale physical memory drove node count' }
                $global:LASTEXITCODE=0
            }
            $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Isolated -MinFreeGB 1 -MinCommitHeadroomGB 3
            if ($code -ne 0) { throw 'Build invocation failed' }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("physical available 1 GiB (minimum 1 GiB)", result.stdout)
        self.assertIn("commit headroom 3 GiB (minimum 3 GiB)", result.stdout)

    def test_native_page_counters_scale_current_capacity_without_cim(self):
        """Production conversion uses the returned page size and current capacity, including zero exhaustion."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                function script:Get-MultitoolWindowsMemoryCounters { & $script:OriginalWindowsMemoryCounters }
                function script:Get-MultitoolWindowsPerformanceInformation { return $script:NativePages }
                function script:Get-CimInstance { throw 'Memory observation must not use CIM' }
                $pageSize=[uint64]65536
                $script:NativePages=[pscustomobject]@{
                    PageSize=[UIntPtr]::new($pageSize)
                    PhysicalTotal=[UIntPtr]::new([uint64](32GB/$pageSize))
                    PhysicalAvailable=[UIntPtr]::new([uint64](1GB/$pageSize))
                    CommitTotal=[UIntPtr]::new([uint64](28GB/$pageSize))
                    CommitLimit=[UIntPtr]::new([uint64](32GB/$pageSize))
                    ConfiguredPagefileMaximumBytes=128GB
                }
                $memory=Get-MultitoolBuildMemory
                if ($memory.FreeGB -ne 1 -or $memory.CommittedGB -ne 28 -or $memory.CommitLimitGB -ne 32 -or
                    $memory.CommitHeadroomGB -ne 4) { throw 'Native page scaling or current commit accounting changed' }
                $script:NativePages.PhysicalAvailable=[UIntPtr]::Zero
                $script:NativePages.CommitTotal=$script:NativePages.CommitLimit
                $memory=Get-MultitoolBuildMemory
                if ($memory.FreeGB -ne 0 -or $memory.CommitHeadroomGB -ne 0 -or $memory.CommitLimitGB -ne 32) {
                    throw 'Exhaustion was rejected or configured growth was substituted for current capacity'
                }
                $script:NativePages.CommitTotal=[UIntPtr]::Zero
                if ((Get-MultitoolBuildMemory).CommittedGB -ne 0) { throw 'Zero commitment is valid' }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_native_page_counter_validation_is_exact_and_fail_closed(self):
        """Reject inconsistent, fractional, nonfinite and overflowing pages before byte conversion."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $good=@{PageSize=4096;PhysicalTotal=4;PhysicalAvailable=1;CommitTotal=2;CommitLimit=8}
                $changes=@(
                    @{PageSize=0}, @{PageSize=-1}, @{PageSize=[double]::NaN}, @{PageSize=[double]::PositiveInfinity},
                    @{PageSize=[decimal][long]::MaxValue+1}, @{PhysicalTotal=0}, @{PhysicalAvailable=5},
                    @{PhysicalAvailable=-1}, @{PhysicalAvailable=1.5}, @{CommitTotal=9}, @{CommitLimit=0},
                    @{CommitTotal=$null}, @{CommitTotal='not a number'}, @{CommitLimit=[uint64]::MaxValue},
                    @{PhysicalTotal=[uint64]::MaxValue}, @{PageSize=1;CommitLimit=[decimal][long]::MaxValue+1}
                )
                foreach ($change in $changes) {
                    $pages=$good.Clone()
                    foreach ($entry in $change.GetEnumerator()) { $pages[$entry.Key]=$entry.Value }
                    try { ConvertFrom-MultitoolWindowsPerformanceInformation ([pscustomobject]$pages); throw 'Invalid native pages accepted' }
                    catch { if ($_.Exception.Message -notlike 'Invalid memory snapshot:*') { throw } }
                }
                $missing=$good.Clone();$missing.Remove('CommitTotal')
                foreach ($pages in @($null,[pscustomobject]$missing,@([pscustomobject]$good,[pscustomobject]$good))) {
                    try { ConvertFrom-MultitoolWindowsPerformanceInformation $pages; throw 'Incomplete native observation accepted' }
                    catch { if ($_.Exception.Message -notlike 'Invalid memory snapshot:*') { throw } }
                }
                $limit=[decimal][long]::MaxValue
                $bytes=ConvertFrom-MultitoolWindowsPerformanceInformation ([pscustomobject]@{
                    PageSize=1;PhysicalTotal=$limit;PhysicalAvailable=$limit;CommitTotal=$limit;CommitLimit=$limit
                })
                if ($bytes.AvailableBytes -cne [long]::MaxValue -or $bytes.CommittedBytes -cne [long]::MaxValue -or
                    $bytes.CommitLimit -cne [long]::MaxValue) { throw 'Valid exact byte boundary was rounded' }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_native_memory_failure_releases_lease_without_provider_fallback(self):
        """A failed OS observation releases partial ownership and cannot silently use another capacity source."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                function script:Get-MultitoolWindowsMemoryCounters { & $script:OriginalWindowsMemoryCounters }
                function script:Get-MultitoolWindowsPerformanceInformation {
                    throw [ComponentModel.Win32Exception]::new(5,'Synthetic native memory failure')
                }
                function script:Get-CimInstance { throw 'Memory failure must not fall back to CIM' }
                $script:OriginalExit=(Get-Command Exit-MultitoolBuildSlot).ScriptBlock
                $script:ReleasedLeases=[Collections.Generic.List[object]]::new()
                function script:Exit-MultitoolBuildSlot {
                    param($Lease)
                    & $script:OriginalExit $Lease
                    $script:ReleasedLeases.Add($Lease)
                }
                try {
                    Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
                    throw 'Failed native memory was accepted'
                } catch { if ($_.Exception.Message -notlike '*Synthetic native memory failure*') { throw } }
                if ($script:ReleasedLeases.Count -ne 1 -or -not $script:ReleasedLeases[0].Released -or
                    -not $script:ReleasedLeases[0].Checkout.SafeWaitHandle.IsClosed) { throw 'Native failure leaked checkout ownership' }
                $script:MemoryCounters=[pscustomobject]@{AvailableBytes=2GB;CommittedBytes=8GB;CommitLimit=32GB}
                function script:Get-MultitoolWindowsMemoryCounters { return $script:MemoryCounters }
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
                Exit-MultitoolBuildSlot $lease
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_invalid_windows_memory_snapshot_releases_checkout(self):
        """Invalid or unavailable counters fail closed and dispose the partially acquired lease."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                $script:OriginalExit=(Get-Command Exit-MultitoolBuildSlot).ScriptBlock
                $script:ReleasedLeases=[Collections.Generic.List[object]]::new()
                function script:Exit-MultitoolBuildSlot {
                    param($Lease)
                    & $script:OriginalExit $Lease
                    $script:ReleasedLeases.Add($Lease)
                }
                $cases = @(
                    [pscustomobject]@{AvailableBytes=-1;CommittedBytes=8GB;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=[double]::NaN;CommittedBytes=8GB;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=[double]::PositiveInfinity;CommittedBytes=8GB;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=-1;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=[double]::NaN;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=33GB;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=0;CommitLimit=0},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=8GB;CommitLimit=[double]::PositiveInfinity},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=$null;CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommittedBytes='not a number';CommitLimit=32GB},
                    [pscustomobject]@{AvailableBytes=2GB;CommitLimit=32GB},
                    $null,
                    @([pscustomobject]@{AvailableBytes=2GB;CommittedBytes=8GB;CommitLimit=32GB},
                      [pscustomobject]@{AvailableBytes=2GB;CommittedBytes=8GB;CommitLimit=32GB})
                )
                foreach ($case in $cases) {
                    $script:MemoryCounters=$case
                    $before=$script:ReleasedLeases.Count
                    try {
                        Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
                        throw 'Invalid counters were accepted'
                    } catch { if ($_.Exception.Message -notlike 'Invalid memory snapshot:*') { throw } }
                    if ($script:ReleasedLeases.Count -ne $before+1 -or -not $script:ReleasedLeases[$before].Released -or
                        -not $script:ReleasedLeases[$before].Checkout.SafeWaitHandle.IsClosed) { throw 'Failed admission leaked checkout ownership' }
                }
                $script:MemoryCounters=[pscustomobject]@{AvailableBytes=2GB;CommittedBytes=8GB;CommitLimit=32GB}
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1
                Exit-MultitoolBuildSlot $lease
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_non_windows_admission_retains_four_gib_physical_default(self):
        """Non-Windows admission remains physical-only without invoking Windows, WSL or pagefile probes."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                Set-Variable IsWindows -Value $false -Scope Script
                function script:Get-CimInstance { throw 'Non-Windows admission queried Windows' }
                function script:Get-MultitoolWindowsMemoryCounters { throw 'Non-Windows admission invoked native Windows memory' }
                function script:Get-MultitoolFreeMemoryGB { return 3.0 }
                try {
                    Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 0.2
                    throw 'Non-Windows physical default was weakened'
                } catch { if ($_.Exception.Message -notlike '*Timed out*') { throw } }
                $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 3 -MinCommitHeadroomGB 1024
                try {
                    if ($lease.FreeGB -ne 3 -or $lease.MinFreeGB -ne 3 -or $null -ne $lease.CommitHeadroomGB -or
                        $null -ne $lease.MinCommitHeadroomGB) { throw 'Non-Windows invented commit headroom' }
                } finally { Exit-MultitoolBuildSlot $lease }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_outside_checkout_target_is_rejected(self):
        """A wrapper cannot build another checkout under the wrong output lock."""
        result = self.invoke("""
            $otherDrive = if ([IO.Path]::GetPathRoot($env:TEST_BUILD_ROOT) -eq 'Z:\\') { 'Y:\\foreign.csproj' } else { 'Z:\\foreign.csproj' }
            foreach ($target in @('../foreign.csproj', $otherDrive)) {
                try { Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Project $target }
                catch { if ($_.Exception.Message -like '*inside its checkout*') { continue }; throw }
                throw 'Foreign target accepted'
            }
            exit 0
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_non_windows_policy_requires_isolated_compilation(self):
        """Unsupported server enumeration cannot silently authorize compiler reuse."""
        result = self.invoke("""
            & (Get-Module Multitool.Build) {
                Set-Variable IsWindows -Value $false -Scope Script
                $plan = Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Profile Shared
                if (-not $plan.Isolated -or $plan.Arguments -notcontains '-p:UseSharedCompilation=false') {
                    throw 'Non-Windows default reused a server'
                }
                try { Get-MultitoolBuildPlan -RepoRoot $env:TEST_BUILD_ROOT -Shared }
                catch { if ($_.Exception.Message -like '*supported on Windows*') { return }; throw }
                throw 'Unsupported explicit shared compiler accepted'
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_missing_changed_and_corrupt_compiler_policy_retire_only_owned_pipe(self):
        """Reuse requires the exact stored SDK/configuration/environment; retirement precedes atomic replacement."""
        result = self.invoke("""
            function global:dotnet { throw 'No actual or fake SDK invocation needed for policy comparison' }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            try {
                & (Get-Module Multitool.Build) {
                    param($lease,$root)
                    $script:Retirements=0
                    function script:Stop-MultitoolOwnedCompiler {
                        param($Lease,$Pipe)
                        if ($Lease.Released -or -not $Lease.CheckoutHeld -or $Pipe -ne "multitool-v1-$($Lease.Key)") {
                            throw 'Foreign or unleased retirement'
                        }
                        $script:Retirements++
                    }
                    $plan=Get-MultitoolBuildPlan -RepoRoot $root -Profile Shared
                    $sdk=[ordered]@{Host='fake-dotnet';Version='10.0.400'}
                    $path=Join-Path $root 'obj/.multitool-build/compiler-policy.json'
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Missing policy authorized reuse' }
                    $before=[IO.File]::ReadAllBytes($path)
                    if (Sync-MultitoolCompilerPolicy $lease $plan $sdk) { throw 'Unchanged policy retired server' }
                    if ($script:Retirements -ne 1) { throw 'Unchanged policy touched server' }
                    if ([Convert]::ToBase64String($before) -ne [Convert]::ToBase64String([IO.File]::ReadAllBytes($path))) {
                        throw 'Unchanged policy rewrote metadata'
                    }
                    $plan=Get-MultitoolBuildPlan -RepoRoot $root -Profile Shared -CompilerHeapCapGB 1
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Changed heap cap authorized reuse' }
                    $sdk.Version='10.0.401'
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Changed SDK authorized reuse' }
                    $plan=Get-MultitoolBuildPlan -RepoRoot $root -Profile Shared -CompilerHeapCapGB 1 -Configuration Debug
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Changed configuration authorized reuse' }
                    [IO.File]::WriteAllText($path,'{invalid-json')
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Corrupt policy authorized reuse' }
                    [IO.File]::WriteAllText($path,'{"SchemaVersion":1}')
                    if (-not (Sync-MultitoolCompilerPolicy $lease $plan $sdk)) { throw 'Incomplete policy authorized reuse' }
                    if ($script:Retirements -ne 6) { throw 'Unexpected targeted retirement count' }
                    $actual=Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
                    if ($actual.Environment.DOTNET_GCHeapHardLimit -ne '0x40000000' -or
                        $actual.Sdk.Version -ne '10.0.401' -or $actual.Configuration -ne 'Debug') { throw 'Policy lost desired settings' }
                    if (@(Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($path))).Count -ne 1) {
                        throw 'Atomic policy write left a temporary file'
                    }
                } $lease $env:TEST_BUILD_ROOT
            } finally { Exit-MultitoolBuildSlot $lease }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_targeted_retirement_selects_the_compiler_servers_sdk_host(self):
        """Rotating to a different SDK must still launch the old SDK's shutdown client with its own host."""
        result = self.invoke(r"""
            & (Get-Module Multitool.Build) {
                $previous = Join-Path $env:TEST_BUILD_ROOT 'previous dotnet'
                $compilerDirectory = Join-Path $previous 'sdk/10.0.404/Roslyn/bincore'
                [void][IO.Directory]::CreateDirectory($compilerDirectory)
                $expectedHost = Join-Path $previous 'dotnet.exe'
                $expectedCompiler = Join-Path $compilerDirectory 'VBCSCompiler.dll'
                $appHost = Join-Path $compilerDirectory 'VBCSCompiler.exe'
                [IO.File]::WriteAllBytes($expectedHost, [byte[]]@())
                [IO.File]::WriteAllBytes($expectedCompiler, [byte[]]@())
                foreach ($server in @(
                    [pscustomobject]@{ Name='dotnet.exe'; ExecutablePath=$expectedHost;
                        CommandLine="`"$expectedHost`" `"$expectedCompiler`" -pipename:fake" },
                    [pscustomobject]@{ Name='VBCSCompiler.exe'; ExecutablePath=$appHost }
                )) {
                    $command = Get-MultitoolCompilerShutdownCommand $server
                    if ($command.Host -ne $expectedHost -or $command.Compiler -ne $expectedCompiler) {
                        throw "Did not resolve the server's previous SDK from $($server.Name)."
                    }
                }
                $unknown = [pscustomobject]@{ Name='dotnet.exe'; ExecutablePath='';
                    CommandLine="dotnet `"$expectedCompiler`" -pipename:fake" }
                try { Get-MultitoolCompilerShutdownCommand $unknown; throw 'Accepted an unidentified SDK host' }
                catch { if ($_.Exception.Message -notlike '*SDK host could not be identified*') { throw } }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_failed_targeted_retirement_does_not_publish_new_policy(self):
        """An old server cannot become trusted by writing metadata after its retirement failed."""
        result = self.invoke("""
            function global:dotnet { throw 'SDK must not run' }
            $lease=Enter-MultitoolBuildSlot -RepoRoot $env:TEST_BUILD_ROOT -TimeoutSeconds 1 -MinFreeGB 0
            try {
                & (Get-Module Multitool.Build) {
                    param($lease,$root)
                    function script:Stop-MultitoolOwnedCompiler { param($Lease,$Pipe); throw 'Synthetic retirement failure' }
                    $plan=Get-MultitoolBuildPlan -RepoRoot $root -Profile Shared
                    $path=Join-Path $root 'obj/.multitool-build/compiler-policy.json'
                    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
                    [IO.File]::WriteAllText($path,'old policy bytes')
                    try { Sync-MultitoolCompilerPolicy $lease $plan ([ordered]@{Host='fake';Version='10.0.400'}); throw 'Retirement did not fail' }
                    catch { if ($_.Exception.Message -ne 'Synthetic retirement failure') { throw } }
                    if ([IO.File]::ReadAllText($path) -ne 'old policy bytes') { throw 'Failed retirement replaced the old policy' }
                    if (@(Get-ChildItem -LiteralPath ([IO.Path]::GetDirectoryName($path))).Count -ne 1) { throw 'Temporary file leaked' }
                } $lease $env:TEST_BUILD_ROOT
            } finally { Exit-MultitoolBuildSlot $lease }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_sdk_invocation_exception_still_shuts_down_and_releases_lease(self):
        """SDK invocation and shutdown failures remain distinct, with the original exception preserved."""
        result = self.invoke("""
            function global:dotnet { throw 'Synthetic SDK invocation failure' }
            $global:Stopped=0; $global:Exited=0
            & (Get-Module Multitool.Build) {
                $script:OriginalExit=(Get-Command Exit-MultitoolBuildSlot).ScriptBlock
                function script:Exit-MultitoolBuildSlot { param($Lease); $global:Exited++; & $script:OriginalExit $Lease }
                function script:Get-MultitoolSdkIdentity { return [ordered]@{Host='fake';Version='10.0.400'} }
                function script:Sync-MultitoolCompilerPolicy { return $false }
                function script:Stop-MultitoolOwnedCompiler {
                    param($Lease,$Pipe)
                    if ($Lease.Released -or -not $Lease.CheckoutHeld -or $Pipe -ne "multitool-v1-$($Lease.Key)") { throw 'Shutdown lost ownership' }
                    $global:Stopped++
                    throw 'Synthetic shutdown failure'
                }
            }
            $before=(Get-Location).Path; $env:DOTNET_gcServer='sentinel'
            try {
                Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -ShutdownAfter -MinFreeGB 0 -ServerBudgetGB 0
                throw 'SDK invocation unexpectedly succeeded'
            }
            catch { if ($_.Exception.Message -ne 'Synthetic SDK invocation failure') { throw } }
            if ($global:Stopped -ne 1 -or $global:Exited -ne 1 -or $env:DOTNET_gcServer -ne 'sentinel' -or
                (Get-Location).Path -ne $before) { throw 'Failure cleanup did not finish' }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertIn("Build cleanup failure: Synthetic shutdown failure", result.stdout)

    def test_restore_location_failure_still_restores_environment_and_releases(self):
        """Cleanup failure returns nonzero after success but preserves an existing SDK failure code."""
        for exit_code in (0, 7):
            with self.subTest(exit_code=exit_code):
                result = self.invoke("""
                    $global:SdkExit=EXIT_VALUE
                    function global:dotnet { $global:LASTEXITCODE=$global:SdkExit }
                    $global:Exited=0
                    & (Get-Module Multitool.Build) {
                        $script:OriginalExit=(Get-Command Exit-MultitoolBuildSlot).ScriptBlock
                        function script:Exit-MultitoolBuildSlot { param($Lease); $global:Exited++; & $script:OriginalExit $Lease }
                        $script:LocationCalls=0
                        function script:Set-Location {
                            [CmdletBinding()]param([string]$LiteralPath)
                            $script:LocationCalls++
                            if ($script:LocationCalls -eq 2) { throw 'Synthetic location restoration failure' }
                            Microsoft.PowerShell.Management\\Set-Location -LiteralPath $LiteralPath
                        }
                    }
                    $env:DOTNET_gcServer='sentinel'
                    $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -Isolated -MinFreeGB 0
                    $expected=if ($global:SdkExit -eq 0) { 1 } else { $global:SdkExit }
                    if ($code -ne $expected -or $global:Exited -ne 1 -or $env:DOTNET_gcServer -ne 'sentinel') {
                        throw 'Restoration failure skipped cleanup or lost SDK exit code'
                    }
                """.replace("EXIT_VALUE", str(exit_code)))
                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertIn("Build cleanup failure: Synthetic location restoration failure", result.stdout)

    def test_shutdown_failure_preserves_sdk_code_and_fails_otherwise_success(self):
        """Targeted shutdown is attempted under the live lease and cannot mask the SDK result."""
        for exit_code in (0, 17):
            with self.subTest(exit_code=exit_code):
                result = self.invoke("""
                    $global:SdkExit=EXIT_VALUE
                    function global:dotnet { $global:LASTEXITCODE=$global:SdkExit }
                    $global:Exited=0
                    & (Get-Module Multitool.Build) {
                        $script:OriginalExit=(Get-Command Exit-MultitoolBuildSlot).ScriptBlock
                        function script:Exit-MultitoolBuildSlot { param($Lease); $global:Exited++; & $script:OriginalExit $Lease }
                        function script:Get-MultitoolSdkIdentity { return [ordered]@{Host='fake';Version='10.0.400'} }
                        function script:Sync-MultitoolCompilerPolicy { return $false }
                        function script:Stop-MultitoolOwnedCompiler {
                            param($Lease,$Pipe)
                            if ($Lease.Released -or -not $Lease.CheckoutHeld -or $Pipe -ne "multitool-v1-$($Lease.Key)") { throw 'Shutdown lost ownership' }
                            throw 'Synthetic shutdown failure'
                        }
                    }
                    $env:DOTNET_gcServer='sentinel'
                    $code=Invoke-MultitoolBuild -RepoRoot $env:TEST_BUILD_ROOT -ShutdownAfter -MinFreeGB 0 -ServerBudgetGB 0
                    $expected=if ($global:SdkExit -eq 0) { 1 } else { $global:SdkExit }
                    if ($code -ne $expected -or $global:Exited -ne 1 -or $env:DOTNET_gcServer -ne 'sentinel') {
                        throw 'Shutdown failure lost SDK exit code or caller state'
                    }
                """.replace("EXIT_VALUE", str(exit_code)))
                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertIn("Build cleanup failure: Synthetic shutdown failure", result.stdout)

    def test_selected_sdk_identity_uses_fake_sdk_and_rejects_query_failure(self):
        """The exact host/version policy reads its SDK result rather than inferring it from a plan."""
        result = self.invoke("""
            $global:SdkExit=0
            function global:dotnet {
                if ($args.Count -ne 1 -or $args[0] -ne '--version') { throw 'Unexpected SDK operation' }
                $global:LASTEXITCODE=$global:SdkExit
                '10.0.400'
            }
            & (Get-Module Multitool.Build) {
                $identity=Get-MultitoolSdkIdentity
                if ($identity.Version -ne '10.0.400' -or $identity.Host -ne 'Function:dotnet') { throw 'Wrong selected SDK identity' }
                $global:SdkExit=3
                try { Get-MultitoolSdkIdentity; throw 'Failed SDK identity accepted' }
                catch { if ($_.Exception.Message -ne 'SDK identity query failed with exit 3.') { throw } }
            }
        """)
        self.assertEqual(result.returncode, 0, result.stderr)


if __name__ == "__main__":
    unittest.main()
