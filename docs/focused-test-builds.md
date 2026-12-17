# Focused NMT test builds

This Windows-only opt-in helper admits explicit profiles in the current
NeversoftMultitool test project. The qualified `ScriptDocumentAdapterTests` profile
has seven initial compiler sources and 15 test cases. The nested-mobile profile
has ten initial sources and 25 passing cases against its newly built portable application.
The third profile selects the nested PAK Deflate integration, snapshot and
wrapped-coordinate classes together: twelve initial sources and 21 passing cases.
The fourth inspected profile adds physical PAK preparation, physical snapshots
and captured-source compatibility: eighteen initial sources and an expected
minimum of 46 cases. This fourth profile is a source-only candidate until its
actual compilation and test results are recorded; admission does not qualify it.
All profiles use SDK **10.0.401**, `net10.0`, Release, and the **Full** analyzer profile. The helper uses
the actual project, assembly identity, locked assets, generated SDK/xUnit/MTP
support, and the application's own pinned build coordinator. Existing restored
assets and normal reference builds must already be available; the helper uses
`--no-restore` and `BuildProjectReferences=false`.

Run these commands from canonical `Multitool.Shared` in PowerShell. The default
application root is its sibling `NeversoftMultitool`; `prepare --root <path>` can
select another checkout of that same supported project/profile.

```powershell
python tools/scripts/focused_test_build.py prepare --source Core/Formats/Script/ScriptDocumentAdapterTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.Script.ScriptDocumentAdapterTests
pwsh -NoProfile -File tools/scripts/Invoke-FocusedTestBuild.ps1
pwsh -NoProfile -File tools/scripts/Invoke-FocusedTestBuild.ps1 -Build
```

`prepare` writes `TestOutput/focused-test-build/focused-plan.json` and
`focused-import.targets` in canonical Shared. The wrapper's default verifies those
inputs and prints the build plan without acquiring locks, invoking the SDK, or
creating build output. `-Build` acquires the normal coordinator admission and
**compiles only**.

Implementation-only changes to selected tests, helpers, global support and linked
first-party C# files or the application's own-pinned `Multitool.Build.psm1`
coordinator do not require a new plan. The coordinator must still be an existing
file at its fixed checkout path. Verification reads the current C#
source to validate membership and supported compiler features, but does not hash
those bodies or the coordinator body. Existing plans containing their old hashes
remain usable without being rewritten; hashes for unknown paths are still refused.
Project, restore, package, SDK/import and external compiler-support inputs remain
checked, as do the exact selected paths and class names.

Run the exact class separately, then dispose of its output:

```powershell
dotnet ../NeversoftMultitool/TestOutput/focused-test-compilation/bin/Release/net10.0/NeversoftMultitool.Tests.dll --filter-method 'NeversoftMultitool.Tests.Core.Formats.Script.ScriptDocumentAdapterTests.*' --max-threads 1 --minimum-expected-tests 15
pwsh -NoProfile -File tools/scripts/Invoke-FocusedTestBuild.ps1 -Clean
```

For an explicit `--root`, use that root for the assembly path. The focused
assembly carries `Multitool.TestCompilation=focused` and the selected class in
`Multitool.FocusedClasses`; it cannot qualify the full suite or replace normal
application/test builds. New classes, SDKs, generators, fixtures, or project shapes
need separate qualification. Missing dependencies fail compilation rather than
being inferred or copied into a new test project. Normal build defaults are
unchanged.

The qualified October 15 prototype compiled this scope in **13.54 seconds**, versus
the **14m22.88s** full test-compilation baseline. All **15 selected cases** passed;
actual assembly labels were checked. The six observed warning expectations remain
explicit: **two CA1812 warnings from subset-linked sources and four cached NU1900
warnings**. No warnings are suppressed. All **1,057 normal artifact entries** were
unchanged, and cleanup removed **171 temporary files / 72,303,239 bytes**. Original
executed prototypes and receipts remain under
`TestOutput/focused-test-compilation-candidate-20261015`. The relocated tool passes
its 32 helper, nine boundary, and four real-project early-guard checks. Its generated
compiler import is byte-for-byte identical to the successful prototype; a second
compiler trial was not needed for the path-only relocation.

## Boundaries and checks

The only disposable build directory is the selected NMT checkout's
`TestOutput/focused-test-compilation`. Preparation refuses an existing workspace;
an explicit build also refuses to reuse one. Cleanup requires its exact path and
marker and rejects reparse points in the checkout, `TestOutput`, workspace, or
workspace contents. This is a point-in-time guard, not an atomic guarantee against
concurrent path changes. Never prepare a new plan while failed output still needs
investigation.

An initial target validates final effective paths and source membership before
build writes; another guard checks the actual compiler sources, generated support,
and analyzer identities before Csc. A build failure attempts the same guarded
cleanup and rethrows. The early-target harness retains failure evidence. The post-build limit is
**512 MiB / 2,048 files**; it checks final output and does not cap peak writes.
`-Build` and `-Clean` cannot be combined. An inherited SDK hook is rejected.

The maintained source checks are separate explicit operations:

```powershell
python -m unittest discover -s tools/tests -p test_focused_test_build.py
python -m unittest discover -s tools/tests -p test_focused_plan_inputs.py
pwsh -NoProfile -File tools/tests/test_focused_workspace_boundary.ps1
pwsh -NoProfile -File tools/tests/test_focused_msbuild_guards.ps1
pwsh -NoProfile -File tools/tests/test_focused_msbuild_guards.ps1 -Run
```

The Python suite includes the original 32 cases, five mobile-profile cases,
six nested PAK-profile/cardinality cases and four physical PAK-profile cases.
These checks validate the planner,
not C# compilation or any test payload.
The boundary harness has nine actual Windows
junction/path cases; it creates and removes only its marked synthetic fixtures.
The MSBuild harness defaults to observation; `-Run` exercises four real early-target
cases under admission without requesting restore, generation, compilation, an
application build, or tests. Relocated source checks passed on October 16. New
boundary and guard evidence stays under canonical Shared's
`TestOutput/focused-test-build`. These results do not establish Linux or macOS
validation, or acceptance of any additional focused profile.

The nested-mobile profile uses the same project, SDK and output guards. Its
explicit helper list prevents silently broadening the compiled test assembly:

```powershell
python tools/scripts/focused_test_build.py prepare --source Core/Formats/ArchiveFs/NestedMobileCapturedInputTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedMobileCapturedInputTests --helper Core/Formats/ArchiveFs/NestedMobileCapturedInputFixture.cs --helper Core/Formats/ArchiveFs/NestedMobileParentFileSystem.cs --helper Core/Formats/ArchiveFs/NestedPkrCapturedInputStream.cs
```

Use the selected profile's exact class in the separate test command. Admission
and compilation never constitute a successful test run.

The PAK-Deflate cohort requires all three source/class pairs in the
following order and exactly the listed helpers. Helper order may vary; test
sources, classes, or additional helpers cannot be inferred or substituted:

```powershell
python tools/scripts/focused_test_build.py prepare --source Core/Formats/ArchiveFs/NestedPakDeflateCaptureTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakDeflateCaptureTests --source Core/Formats/ArchiveFs/PakDeflateSnapshotTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PakDeflateSnapshotTests --source Core/Formats/ArchiveFs/NestedPakWrappedCoordinateTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakWrappedCoordinateTests --helper Core/Formats/Archives/PakRetainedArchiveFixture.cs --helper Core/Formats/ArchiveFs/NestedMobileParentFileSystem.cs --helper Core/Formats/ArchiveFs/NestedPkrCapturedInputStream.cs
```

Its 21 expected cases are four capture cases, thirteen snapshot cases and four
existing wrapped-coordinate cases, counted from the selected attributes. Run
each exact class separately with those minimum counts, or use a separately
verified combined filter. This is not execution evidence. The script and mobile
profiles retain their own minima of 15 and 25; the twelve-file cohort cardinality
does not change their seven- and ten-file compiler inputs.

The October 16 consumer run compiles this exact cohort with Full analysis in
6.93 seconds; all 21 cases pass with no skips against the actual portable NMT
producer. The final six warnings are the two existing subset-linked unused types
and four cached NU1900 notices; no findings remain in the selected test files.
The earlier invalid empty-stream fixture and test-formatting corrections remain
separate evidence. The application was not rebuilt for those test-only fixes.
The 171 temporary output files (72,408,377 bytes) were removed. See the
[source-bound receipt](validation/nmt-nested-deflate-capture-20261016.json)
for the application source, payloads and remaining native/corpus/platform gates.
This qualifies the selected cohort, not the full test project or another SDK.

The physical PAK-Deflate cohort retains all three nested classes and adds three
physical preparation/compatibility classes. It requires the six source/class
pairs in this exact order and the six explicit helpers below:

```powershell
python tools/scripts/focused_test_build.py prepare --source Core/Formats/Archives/PakSnapshotPreparationTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.Archives.PakSnapshotPreparationTests --source Core/Formats/ArchiveFs/PhysicalPakDeflateSnapshotTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PhysicalPakDeflateSnapshotTests --source Core/Formats/ArchiveFs/PakWrappedCapturedSourceTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PakWrappedCapturedSourceTests --source Core/Formats/ArchiveFs/NestedPakDeflateCaptureTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakDeflateCaptureTests --source Core/Formats/ArchiveFs/PakDeflateSnapshotTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.PakDeflateSnapshotTests --source Core/Formats/ArchiveFs/NestedPakWrappedCoordinateTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.ArchiveFs.NestedPakWrappedCoordinateTests --helper Core/Formats/Archives/PakRetainedArchiveFixture.cs --helper Core/Formats/ArchiveFs/NestedMobileParentFileSystem.cs --helper Core/Formats/ArchiveFs/NestedPkrCapturedInputStream.cs --helper Core/Formats/Archives/SingleInputArchiveReadProbe.cs --helper Core/Formats/Archives/RetainedZipRetirementStream.cs --helper Core/Formats/Audio/AudioConversionTestDirectory.cs
```

Its 46 expected cases comprise preparation 15, physical snapshots six,
captured-source compatibility four, nested capture four, decoded snapshots
thirteen and nested wrapped coordinates four. Run each exact class separately
with its own minimum. This admission keeps the previous profiles and all output,
membership and analyzer guards unchanged; it is not compiler or runtime evidence.

## ADX conversion and source profile

The ADX profile selects `AdxDecoderTests`, `AdxSourceConversionTests` and
`AdxSourceProbeTests` together, with the four existing directory/source/stream
helpers below. Its expected minimum is 63 ordinary cases and its initial compiler
membership contains thirteen files. The October 16 consumer qualification
compiled this exact profile in 6.22 seconds after the normal portable producer
build; all 63 cases passed with no skips. Six existing subset/dependency warnings
remain, with no selected-test findings. This does not qualify the full test
project. Build the changed portable application normally before this test build.

```powershell
python tools/scripts/focused_test_build.py prepare --source Core/Formats/Audio/AdxDecoderTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.Audio.AdxDecoderTests --source Core/Formats/Audio/AdxSourceConversionTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.Audio.AdxSourceConversionTests --source Core/Formats/Audio/AdxSourceProbeTests.cs --class-name NeversoftMultitool.Tests.Core.Formats.Audio.AdxSourceProbeTests --helper Core/Formats/Audio/AudioConversionTestDirectory.cs --helper Core/Formats/Audio/AudioRetirementTestStream.cs --helper Core/Formats/Audio/BinkProbeTestStream.cs --helper Core/Formats/Audio/WavePassThroughTestSource.cs
pwsh -NoProfile -File tools/scripts/Invoke-FocusedTestBuild.ps1 -Build
```

Use exact filters for the three classes and their expected minima of 26, 23 and
14 cases. All other membership, SDK, Full-analyzer, locked-reference and output
isolation guards remain. The helper compiles the real project against the newly
built application; it does not copy source implementations or qualify a fake
codec. Dispose of the one marked workspace with the maintained `-Clean` command
after its test run and source-correspondence check.

The normal portable and Windows application builds passed with Full analysis.
The initial missing-helper compile, corrected test-only diagnostic and stale-plan
refusal are retained as prior attempts rather than acceptance evidence. Thirteen
source/PDB bindings and two deployments matched; the 171-file, 72,752,082-byte
focused workspace was then removed using the maintained cleanup command. See
the [ADX adoption receipt](validation/nmt-adx-streaming-20261016.json).
