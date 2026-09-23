# Shared build coordination

`tools/scripts/Multitool.Build.psm1` owns build admission and invocation for Shared
and its consumers. The application entry point is distributed as
`tools/scripts/application-build.ps1` and installed at each consumer's
`tools/scripts/build.ps1`; it imports the module from the recorded submodule.
No sibling repository or private package feed is required.

## Admission and compiler ownership

The installed build wrappers and the Windows launchers for Linux acceptance and
Bethesda tests use the same two-slot mutex pool. Each invocation first acquires exclusive
access to its normalized checkout path, then a machine slot and at least 4 GB of
available physical memory. One deadline covers admission. Interrupted mutex owners
are recoverable; no persistent semaphore permits can be lost.

Checkout locks protect the addressed physical checkout's output tree. Do not run
a submodule's wrapper independently while a containing application is building,
or address the same physical output tree through a second path alias. Direct SDK
and IDE builds do not participate in this protocol; memory admission still accounts
for their resident memory. No unrelated process is stopped.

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

Dry runs resolve and print the command and desired child environment without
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
| Shared | Root solution, Release, two MSBuild nodes, owned shared compiler |
| AWT/NMT/OTV | Root solution, Release, four MSBuild nodes, owned shared compiler |
| Bethesda | Root solution with `BuildTestsOnly=true`; `Full` includes GUI; isolated compiler |
| CorpusTool fixture support | Root solution; adaptive memory policy and isolated compiler; no GUI-skip property |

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
capacity, same-checkout exclusion, abandoned-owner recovery, low-memory refusal,
exit/environment retention, compiler policy invalidation, cleanup failures and
observational dry runs, cross-drive targets and non-Windows isolation policy.
Seventeen cases are implemented, including selected-framework forwarding to a
fake SDK, observational framework dry runs and rejection of narrowed explicit
restores before admission. These checks do not replace
actual consumer solution/direct-project builds and published-payload validation.

The mutex-pool approach and Bethesda memory thresholds are adapted from the
application build wrappers. Their MIT notice is retained in
`tools/scripts/NOTICE.md`, `tools/scripts/LICENSE.ApplicationBuild.md` and
`tools/scripts/LICENSE.NeversoftBuild.md`.
