# Analyzer build profiles

The shared [analyzer policy](../build/Multitool.Analyzers.props) separates ordinary
code analysis from packaging analysis. Use `-AnalyzerProfile` on the
[build wrapper](../tools/scripts/build.ps1); application wrappers expose the same
option through their pinned Shared submodule.

| Profile | Code and style analysis during builds | Trim, single-file and AOT analysis | Default base paths |
| --- | --- | --- | --- |
| `Development` | Enabled | Deferred | `obj/development/`, `bin/development/` |
| `Full` | Enabled | Enabled where the project requests it | `obj/`, `bin/` |
| `Fast` | Skipped | Deferred | `obj/fast/`, `bin/fast/` |

Ordinary wrapper builds default to `Development`. `-SkipAnalyzers` is an alias
for `-AnalyzerProfile Fast`; contradictory options are rejected. Fast retains
compiler errors and source generation. SDK analyzer registration and live IDE
analysis remain enabled; build diagnostics are skipped through
`RunAnalyzersDuringBuild=false`.

Full preserves existing output paths. Configuration, target framework and runtime
identifier append their usual subdirectories: a portable Release Development
test assembly is under `bin/development/Release/net10.0/`, while its Full
counterpart is under `bin/Release/net10.0/`. Each profile has its own NuGet assets,
generated files and compilation outputs. Switching back to an unchanged Full
build can reuse its checked outputs after Development or Fast builds. Source,
dependency or compiler-input changes still require normal recompilation.
When validating changed analyzer packages or analyzer inputs, request a Full
rebuild with `-BuildArgs '-t:Rebuild'` so an existing assembly cannot bypass the
intended analyzer run.
Single-file projects retain the SDK's ILLink tool package when analysis is
deferred, so switching profiles also preserves their locked restore graph.

Build and run the same profile. For example, from the Shared repository:

```powershell
& ./tools/scripts/build.ps1 -Project tests/Slfx77.Multitool.Core.Tests/Slfx77.Multitool.Core.Tests.csproj -AnalyzerProfile Development
dotnet tests/Slfx77.Multitool.Core.Tests/bin/development/Release/net10.0/Slfx77.Multitool.Core.Tests.dll
```

The wrapper selects Full for `-Action pack`, `-Action publish` and CI quality
gates. The MSBuild policy also rejects packing or publishing another profile,
including `--no-build`, and requires Full when `CI` or
`ContinuousIntegrationBuild` is true. Full rejects explicitly disabling the trim,
single-file or AOT analyzer when the corresponding project feature requires it.
For direct SDK commands, pass `-p:AnalyzerProfile=Full`
explicitly and build that profile before requesting `--no-build`. Deferring
analysis does not change `PublishTrimmed`, `PublishSingleFile` or application
runtime feature settings. Full runs the compatibility checks requested by each
project; it does not make every library a trimmed, single-file or AOT application.

```powershell
& ./tools/scripts/build.ps1 -Action pack -AnalyzerProfile Full
& ./tools/scripts/build.ps1 -AnalyzerProfile Full -DryRun
```

The Bethesda wrapper's separate `-Full` switch includes its GUI target in the
build graph. It does not select the analyzer profile. Use both `-Full` and
`-AnalyzerProfile Full` when both are needed.

Analyzer package versions are centralized in
[Multitool.Analyzers.Versions.props](../build/Multitool.Analyzers.Versions.props).
The canonical pin is `Roslynator.Analyzers` **5.0.0**. Applications choose their
owned-project scope through `MultitoolEnableAnalyzerPackages`; an application
may retain its own existing Roslynator version (OTV uses **4.12.10**). Third-party
projects with independent build props keep their own policy. SDK analyzers are
provided by the selected .NET SDK. Sonar is removed from this policy because the
installed SSAL license does not establish permission for the agent-driven
analysis/remediation workflow; see the [publisher's license](https://www.sonarsource.com/license/ssal/).
This is a tooling replacement, not a reduction of the required quality review.

The imported [quality baseline](../build/Multitool.Quality.globalconfig) applies
to the same owned-project scope in builds and IDE analysis. Local `.editorconfig`
dispositions take precedence. The baseline supplements SDK Recommended analysis
with `CA1849`, `CA1062`, `CA2000`, `CA2213` and `CA1508`, and explicitly retains
`CA2016` cancellation-parameter forwarding. It enables `IDE0011`/`IDE0055` for
scope/formatting, `RCS1238` for nested conditional expressions, and `IDE1006` with
an explicit PascalCase type rule. `CA1502` and `CA1506` remain review suggestions.
No blanket severity suppression or automatic rewriting follows from this change.

These rules are not an assertion of Sonar equivalence. The following obligations
remain part of the source/callable review and must receive a recorded disposition:

| Obligation | Required disposition beyond the replacement diagnostics |
|---|---|
| Exact floating-point comparisons (formerly S1244) | Distinguish exact format sentinels from approximate numerical comparisons; preserve malformed-input rejection and fidelity tolerances. |
| Loop-counter correctness (S127) | Review writes to induction variables, progress and exit bounds, including parser loops that intentionally advance by variable record sizes. |
| Loop simplification (S3267) | Review clarity and iteration cost; retain performance-sensitive loops where justified. RCS1077 optimizes existing LINQ and is not an equivalent detector. |
| Cognitive complexity (S3776) | Review nesting and readability in the existing callable review. CA1502 counts control-flow paths and does not establish cognitive-complexity coverage. |
| Coupling (S1200) | Use CA1506 and dependency review with their documented thresholds; retain justified parser/orchestrator structure. |
| Commented-out code (S125) | Remove abandoned implementation where found; preserve equations, examples and identifier references in explanatory comments. |
| Regex execution bounds | Review regex creation and execution sites for finite timeouts or justified bounded/non-backtracking input behavior. |
| Retained cancellation and resource ownership | Review tokens held in fields, source retirement and asynchronous ownership; CA2016 covers method parameters and disposal rules do not prove the full lifecycle. |
| Assertions and test intent | Review tests without direct assertions through their helpers/expected exceptions; a passing or merely discovered test does not establish an assertion. |

Preserve justified exclusions for published DTO/schema members, domain identifiers,
test-driven garbage collection and separately maintained dependencies. Equivalent
syntax checks still need positive and corrected examples; non-equivalent source
review must not be marked complete by those examples.

Integration requires a canonical Shared checkpoint, exact consumer pin updates,
and regenerated affected lock graphs. AWE and OTV also remove their direct Sonar
references. Do not run Full against a partially integrated graph or treat old
assets as proof that IDE analysis is using the new policy. After integration,
inspect restored analyzer inputs and take one meaningful Full baseline across
the affected applications and Shared, including default SDK/Roslynator findings.
Absence of the six explicitly configured NMT rules' former messages is not a
whole-repository quality result. The baseline, remaining source reviews and final
publish qualification stay open until their actual acceptance criteria pass.

`AD0001` and `AD0002` are errors so analyzer failures cannot count as a successful
checked build. Development and Full reject the supported properties that disable
code analysis. Rule severities otherwise remain in the applicable editorconfig
and analyzer defaults. The [Roslynator 5 upgrade](https://github.com/dotnet/roslynator/releases/tag/v5.0.0)
removes old RCS1063 informational
advice about `do { } while (true)`. Its RCS1252 successor requires an explicit
infinite-loop style and also governs other loop forms; this migration does not
enable that broader style rule. No configured RCS/ROS IDs or obsolete Roslynator
option names required migration in Shared or Bethesda's source/test configs.

Compiler concurrency can be chosen independently from the profile:

```powershell
& ./tools/scripts/build.ps1 -AnalyzerProfile Full -CompilerParallel $false -MaxNodes 1
& ./tools/scripts/build.ps1 -AnalyzerProfile Full -CompilerParallel $true -MaxNodes 1
```

`-CompilerParallel $false` supplies `CompilerResponseFile` pointing to
[compiler-serial.rsp](../build/compiler-serial.rsp), which contains Roslyn's
`/parallel-` flag. `$true` uses [compiler-parallel.rsp](../build/compiler-parallel.rsp)
and `/parallel+`. Omitting the option preserves the compiler default.
`-MaxNodes` controls MSBuild project concurrency separately. These options do not
change diagnostic severities. Use `-DryRun` to inspect arguments without invoking
the SDK. The [build coordinator](build-coordination.md) documents admission,
compiler ownership and child-process memory limits.

The Windows-only [profiling script](../tools/scripts/profile-analyzers.ps1)
rebuilds one project through the wrapper with `ReportAnalyzer=true`, a detailed
log and a binary log. Build its dependencies in the same profile first: profiling
sets `BuildProjectReferences=false`. For example, from Shared:

```powershell
& ./tools/scripts/build.ps1 -Project src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj -AnalyzerProfile Full
& ./tools/scripts/profile-analyzers.ps1 -RepoRoot . -Project src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj -AnalyzerProfile Full -CompilerMode Serial -MaxNodes 1 -CompilerHeapCapGB 6 -TimeoutSeconds 300 -RunName core-full-serial
```

`-CompilerMode` accepts `Default`, `Parallel` or `Serial`; `-AnalyzerProfile`
accepts `Development` or `Full`. Profiling uses Release, isolated compilation and
`net10.0` unless `-Framework` is supplied. Evidence is written under
`TestOutput/analyzer-profiles/<run-name>-<timestamp>/`: `invocation.json`,
`build.log`, `stderr.log`, `build.binlog`, `memory-samples.json` and `summary.json`.
The timeout stops the owned process tree and returns exit code 124. Sampled
working-set/private-byte peaks are approximate process measurements, not managed
allocation attribution. A timed-out or failed run is not evidence of a completed
quality gate or a performance improvement.

The profiler's optional `-ProcessorCount` sets `DOTNET_PROCESSOR_COUNT` only for
its child process tree. Its default, `0`, adds no override. Record any nonzero
value when comparing runs; it changes the processor count available to runtime
scheduling independently of the compiler's `/parallel` flag and MSBuild nodes.

The [policy regression fixture](../tools/validation/analyzer-policy.ps1) builds
only generated projects under ignored Shared `TestOutput`. It requires an
installed .NET 10 SDK, cached Roslyn 5.0 reference assemblies and the existing
Roslynator 5.0.0/4.12.10 packages. Run it after
coordinating a free build slot; the locked-restore fixture also requires that
SDK's ILLink tool package in the NuGet cache:

```powershell
& ./tools/validation/analyzer-policy.ps1
```

Its receipt records evaluated paths and flags, a Full/Development/Fast/Full cache
reuse check, real analyzer-exception and compiler-error outcomes, distribution
and direct-SDK CI guards, required packaging analysis and successful Full fixture
artifacts. A single-file-only project restores Full, Development, Fast and Full
again with the original lock file, checking the ILLink package remains present.
The cache check compares the Full intermediate and output assemblies' timestamps
and SHA-256 hashes. It checks
policy behavior without building application projects or adding cases to their
unit-test suites.

The same fixture compiles paired defective/corrected source examples once for
each existing Roslynator version. It requires actual positive diagnostics and
absence of those diagnostics in the corrected examples for the ten explicit
warning rules above. It checks the imported canonical global configuration and
absence of a Sonar package reference. This validates the prepared policy, not
the application's default-analyzer baseline or the manual obligations listed above.
