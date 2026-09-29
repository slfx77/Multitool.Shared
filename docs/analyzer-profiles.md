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
The current pins are `SonarAnalyzer.CSharp` **10.35.0.4138** and
`Roslynator.Analyzers` **5.0.0**. Owned Shared projects import both; applications
choose their package scope through `MultitoolEnableAnalyzerPackages`. Third-party
projects with independent build props keep their own policy. SDK analyzers are
provided by the selected .NET SDK.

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
installed .NET 10 SDK and cached Roslyn 5.0 reference assemblies. Run it after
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
