# Shared build coordination

`tools/scripts/Multitool.Build.psm1` owns build admission and invocation for Shared
and its consumers. The application entry point is distributed as
`tools/scripts/application-build.ps1` and installed at each consumer's
`tools/scripts/build.ps1`; it imports the module from the recorded submodule.
No sibling repository or private package feed is required.

## Admission and compiler ownership

The installed build wrappers and the Windows launchers for Linux acceptance and
Bethesda tests use the same two-slot mutex pool. Each invocation first acquires exclusive
access to its normalized checkout path, then a machine slot and sufficient current
memory capacity. Windows defaults require **4 GiB of current commit headroom**.
Available physical RAM remains measured and controls automatic compiler concurrency;
it is not a separate admission veto for pageable SDK work. Other hosts retain the
4 GiB physical-memory default.
One deadline covers admission. Interrupted mutex owners are recoverable; no
persistent semaphore permits can be lost.

Windows reads `PhysicalAvailable`, `PhysicalTotal`, `CommitTotal`, `CommitLimit`
and `PageSize` together through System32 `kernel32!K32GetPerformanceInfo`, using
the same native layout as `SystemAvailableMemory.CaptureCapacity`. A small,
lazy process-local `Add-Type` helper supplies this observation without loading a
built project binary or invoking a CIM provider. Pointer-sized page counts are
validated and scaled by the returned page size with exact overflow checks before
conversion to GiB. Commit headroom is `CommitLimit - CommitTotal`, scaled to bytes.
The current commit limit already incorporates
physical memory and allocated pagefiles; physical RAM is not added again. Windows
distinguishes this current capacity from potential pagefile expansion. Configured
pagefile maximums and unused virtual address space are not admission capacity.
See Microsoft's [current commit-limit definition](https://learn.microsoft.com/en-us/windows/win32/api/psapi/ns-psapi-performance_information)
and [pagefile configuration definition](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-pagefilesetting).

`-MinFreeGB` remains an explicit physical-memory floor (Windows default 0); `-MinCommitHeadroomGB`
sets the Windows commit-headroom floor (default 4). Both use GiB despite the
existing `GB` parameter suffix. The commit option has no effect on non-Windows
hosts, where no commit capacity is inferred. Missing, nonfinite, negative or
inconsistent counters fail admission and release acquired ownership. Each candidate
slot is measured again while held. The returned lease records the observed physical
memory, commit use, limit, headroom and effective thresholds. Status and admission
timeouts report physical/headroom values separately from their thresholds; a timeout
without an available slot explicitly says the counters were not sampled.

These are admission snapshots, not reservations against later allocations by
other applications. Memory measurement does not launch WSL or change pagefiles,
system settings or another process.

The former fixed 1 GiB Windows physical floor could admit a build and then block
its next phase merely because loading the host consumed resident pages, despite
ample commit capacity. This distinction follows Windows' [pageable allocation
semantics](https://learn.microsoft.com/en-us/windows/win32/api/memoryapi/nf-memoryapi-virtualalloc):
committed storage and resident pages are separate quantities. Lower physical
availability can still increase paging and elapsed time. Keep workloads serial
when RAM is scarce; commit headroom never increases automatic node counts. This
policy does not establish capacity for GPU memory or explicitly nonpageable work.

The first Windows observation compiles the small interop helper in-process;
later observations reuse it. Helper initialization and the native OS call still
have external duration. The coordinator checks its admission deadline between
operations; a caller needing a hard whole-startup bound must own a separate
parent watchdog. One launcher was observed stalled for 309 seconds before its
worker or outputs existed, despite a 120-second admission timeout. Its blocked
frame was not observed. The former synchronous CIM memory query had no per-call
bound, but that fact does not prove it caused the observed stall.

Checkout locks protect the addressed physical checkout's output tree. Do not run
a submodule's wrapper independently while a containing application is building,
or address the same physical output tree through a second path alias. Direct SDK
and IDE builds do not participate in this protocol; memory admission still accounts
for their physical and committed memory. No unrelated process is stopped.

Shared compilation uses an explicit, checkout-specific `SharedCompilationId`.
The installed SDK forwards this property to Roslyn, whose
[compiler task uses it as the server pipe](https://github.com/dotnet/roslyn/blob/main/src/Compilers/Core/MSBuildTask/ManagedCompiler.cs).
Oversized or configuration-stale servers can be retired only through that exact
owned pipe while checkout exclusion is held. `ShutdownAfter` uses Roslyn's
[targeted shutdown request](https://github.com/dotnet/roslyn/blob/main/src/Compilers/Server/VBCSCompiler/BuildServerController.cs).
The implementation never calls machine-wide `dotnet build-server shutdown`.
Owned compiler discovery currently supports Windows. Other hosts use isolated
compilation and reject explicit `Shared` requests until targeted discovery and
retirement are available there. The existing Linux acceptance scripts also retain
isolated compilation.

Dry runs resolve and print the command, desired child environment and observed
memory counters/effective thresholds without
acquiring locks, executing SDK commands, changing environment variables, retiring
servers or writing compiler policy. Normal invocation restores the caller's
working directory and process environment and preserves the SDK exit code.

## Framework selection and locked restore

`-Framework` selects one compilation target for build, test, publish and pack.
It forwards only `TargetFramework`; the project's declared `TargetFrameworks`
remains intact. The .NET 10.0.400 CLI
[removes the selected framework from its separate restore invocation](https://github.com/dotnet/sdk/blob/v10.0.400/src/Cli/dotnet/Commands/Restore/RestoringCommand.cs#L90),
so restore can validate the complete declared graph against committed lock files.
The wrapper does not regenerate or relax those locks.

This deliberately repairs the wrapper's previous argument handling, which also
overrode `TargetFrameworks` and narrowed the restore graph. Explicit
`-Action restore -Framework ...` is rejected before admission; omit `-Framework`
to restore the full graph. Single-target test projects already declare their
framework and ordinarily need no `-Framework` option. Advanced raw properties
remain the caller's responsibility and can still alter the restore graph.

## Preserved defaults

| Entry point | Default target/policy |
| --- | --- |
| Shared | Root solution, Release, normally two MSBuild nodes, owned shared compiler |
| AWT/NMT/OTV | Root solution, Release, normally four MSBuild nodes, owned shared compiler |
| Bethesda | Root solution with `BuildTestsOnly=true`; `Full` includes GUI; isolated compiler |
| CorpusTool fixture support | Root solution; adaptive memory policy and isolated compiler; no GUI-skip property |

All profiles default to **one MSBuild node below 4 GiB available physical RAM**.
Commit headroom never increases node counts or heap limits. Above that floor,
Bethesda retains memory-dependent default node counts of 2/4/6 and conservation
levels of 9/7/5 at the existing 8/16 GB thresholds. Its automatic heap backstop
remains disabled below 8 GB available and otherwise bounded between 6 and 12 GB.
Explicit node/heap settings remain available. Shared compilation requires the
explicit `Shared` switch on Bethesda and CorpusTool. CorpusTool participates
because its existing fixture-build wrapper used the legacy three-slot pool.
Its shared submodule is a build-tool dependency; its project references remain
independent of Shared's application libraries.

The global pool size is fixed at two for this rollout. A caller cannot enlarge it
independently; any future increase requires one coordinated policy change and
measured memory/concurrency evidence.

## Migration and verification

Replace active legacy wrapper callers together after their in-flight builds drain.
The old exclusive mutex and BMT's old three-slot pool are different protocols;
historical scripts retained with receipts are not supported build entry points.
Their bytes remain historical evidence and are not rewritten. Consumer wrapper
adoption is incomplete until its exact shared pin supplies this module.

Bethesda's opt-in `tools/scripts/coverage.ps1` now routes its build through the
same coordinator and holds checkout/slot exclusion throughout static instrumentation
and coverlet execution, including `SkipBuild`. Build and instrumentation acquire
separate leases, so this protects output mutation without claiming a source freeze
between the phases. Five synthetic invocation/mutex checks pass; actual coverage
execution remains separate. Its wrapper is tracked in Bethesda's complete
`refs/validation/foundation-20260912-build-v2` checkpoint rather than being lost to
the previous script ignore rule. Historical coverage numbers remain historical.

`python -m unittest tools.tests.test_build_coordination -v` exercises real Windows
mutexes with synthetic PowerShell workers and a fake SDK command. It checks policy,
capacity, same-checkout exclusion, abandoned-owner recovery, physical-floor and
commit-headroom refusal,
exit/environment retention, compiler policy invalidation, cleanup failures and
observational dry runs, cross-drive targets and non-Windows isolation policy.
Memory counters are mocked so these tests do not depend on the host's current
load. Each test also uses its own native mutex namespace shared by its child
processes, so tests do not occupy or wait on real build slots. Production callers
retain the existing fixed global pool. Coverage includes low physical RAM with sufficient commit capacity, abundant
RAM with insufficient commit capacity, invalid counter snapshots, explicit floors,
slot-held remeasurement, non-Windows physical-only defaults and one-node selection.
The native conversion checks use synthetic page observations, including a different
page size, zero exhaustion, pointer-sized counters, inconsistent/overflowing values,
and exact signed-byte boundaries. Reader failure must release the partially acquired
lease without a provider or physical-only fallback. These mocks do not validate an
actual Windows API call or its duration.
Selected-framework forwarding to a fake SDK, observational dry runs and rejection
of narrowed explicit restores before admission remain covered. These checks do not replace
actual consumer solution/direct-project builds and published-payload validation.

The mutex-pool approach and Bethesda memory thresholds are adapted from the
application build wrappers. The three maintained coordinator/wrapper scripts use
the owner's authorized root 0BSD terms. Donor provenance remains in
[the build-tool notice](../tools/scripts/NOTICE.md), with source history and exact
hashes in [the owned-source ledger](owned-source-licensing.md#completed-scope-maintained-build-coordination---october-19-2026).
Genuine Blender, exporter and dependency obligations remain separate and unchanged.
