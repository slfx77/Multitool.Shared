# Modernization verification

The historical checks below were executed on September 9, 2026 from isolated source snapshots.
Private inputs remain external; logs, corpus exports and packages are ignored.
A build, a focused test suite, an interactive preview and full milestone acceptance
are distinct claims. See [the coverage ledger](program.md) and
[brainstorming traceability](brainstorming-coverage.md) for remaining work.

The [current source foundation](shared-foundation.md) replaces mandatory package
adoption with Git submodules and direct project references. Its extracted controls
and current source changes require their own acceptance; the results below do not
validate them. In particular, historical all-method reviews and analyzer reports
do not establish review or analyzer coverage for later changes.

## Current source-change workflow

Review the affected code, finish the feature, then run the relevant build and
behavioral checks. Routine first-party C# edits do not require source-file hashes,
refreshed callable-hash ledgers, a source/PDB receipt, or a new acceptance bundle.
Use the actual build and test outcome and ordinary Git history to describe the
change. Historical source-hash receipts below remain records of their original
runs; they are not instructions to recreate those receipts for each edit.

DevTools' optional exact-body ledger mode still detects when a retained review no
longer describes its captured declaration. Use that check when maintaining or
claiming that particular inventory, not as an extra build gate. Ordinary M6 review
uses current symbols and Git changes to examine behavior and dependency costs;
a matching fingerprint alone never establishes that review. The optional CPD
helper records the paths and sizes of its copied inputs without hashing authored
C# bodies. Its PMD release integrity check remains in place.

Hashes still serve concrete contracts: third-party releases and imported source
pins, package and source-archive transport, conflict-checked integration, and
tests whose requirement is exact asset or output bytes. Keep those checks. The
optional source/PDB verifier is available to diagnose a suspected stale binary;
it is not a routine prerequisite for running a freshly completed build.

For an incremental WSL build, reuse the Linux checkout and its restored packages.
Sync the working files used by the target project, its project references, imports
and declared assets. Include new source files and deletions in each repo and
submodule. A root-level sync of BMT also picks up ignored Ghidra databases and
game samples. On the November 19 portable build, the changes to the actual inputs
totaled 6.97 MiB. Build that project with one MSBuild node when host RAM is limited.

## Repository relocation and substrate repair (2026-09-12)

The five repositories were relocated from `C:\Users\mmc99\source\repos` to
`C:\dev\Multitool` in two stages, and two were renamed: `Xbox360MemoryCarver` to
`BethesdaMultitool` and `JimmyPCTool` to `AweMultitool`. A `git worktree repair` was run at
the intermediate stage and not at the final one, so every linked worktree registration, the
four submodule URL overrides and two `objects/info/alternates` files pointed at paths that no
longer existed. No commit, no working-tree change and no acceptance receipt was lost.

Receipts: `TestOutput/pending-relocation-repair/band1-durability-v1.json` and
`TestOutput/pending-relocation-repair/relocation-repair-v1.json` (21 of 21 checks passed).

| Item | Before | After |
| --- | --- | --- |
| Shared `main` published | 56 commits unpushed; `origin/main` at `6ecd5c8` | Pushed to the existing private remote; 37 refs, 36 branches |
| Worktree registrations | 11 prunable across four repositories | 9 repaired, 2 pruned as provably dead, 0 prunable |
| `SharedWebViewHost` / `SharedSceneFidelity` | Unreachable; 24 untracked files at risk | Readable; 3 modified + 24 untracked and 3 lockfiles recovered |
| OTV validation commits | 479 objects readable nowhere; ten cited by acceptance receipts and absent from the owning repository | Anchored as `refs/checkpoints/otv-validation/*` and repatriated into `OTWINRe` |
| Submodule URLs | All four named the deleted old path; `eb7f496` unreachable in every module store | All four name the private remote; `eb7f496` resolves in all four |
| Application pins | `1f420da` / `cd27421` / `3c6615d` / `31b6bf8` | Unchanged, by design |
| Uncommitted work | ~1,150 paths with no commit boundary | Snapshotted to `refs/wip/relocation-20260911` in each application; `HEAD`, index and porcelain counts unchanged |
| Off-volume copy | None; old copies deleted outright | 40.94 GB on a second volume plus four verified bundles |

Three worktrees cannot be recovered and are recorded as a named gap: `AwtBrowserSelection`,
`AwtWebViewHost` and `BmtNativeViewport`. Their parent clones lived under
`TestOutput/pending-stock-controls/recursive/{awtg2,bmd7}`, which was deleted with the old
tree; `pending-stock-controls/` survives but `recursive/` does not, so no object store exists
anywhere. Their working files are retained verbatim as provenance and no repository was
initialised inside them.

The corpora under each application's `Sample/` directory total roughly 433 GB and were
excluded from the off-volume copy by decision; they are unversioned and machine-local.

### Handoff durability refresh (2026-09-12)

The later AWT `24f5348` and OTV `c0a10ee` pin commits are now included in fresh
`--all` bundles at `D:\MultitoolBackup\20260912\codex-handoff-145102`. Independent
bare restores passed `git fsck --full` and reproduced both exact commits and
their shared pins. Original HEADs, branches, index bytes, porcelain status and
refs were unchanged. All five build wrappers were separately copied and hashed.
This refresh does not replace the earlier dirty-source snapshots or copy corpora.
See [the reconciliation](handoff-reconciliation-2026-09-12.md) and receipt
`TestOutput/handoff-reconciliation-20260912/durability-v1.json`.

### R1-a is now demonstrated for one consumer (updated 2026-09-12)

> **Superseded in part.** The structural blocker described below was real and is now cleared for
> BethesdaMultitool. Its gitlink is committed at the foundation pin (`05ff290f` on branch
> `migration/foundation-pin`, pin `276b1643`), and a fresh recursive clone with no sibling checkout,
> no local URL override and no `insteadOf` rule anywhere resolves `Multitool.Shared` **from the
> private remote** at exactly that pin, with `src/DDXConv` resolving too.
>
> **The negative control is what makes this evidence rather than an assertion.** The same clone with
> credentials removed fails, and fails specifically on authentication —
> *"Invalid username or token … Authentication failed for
> https://github.com/slfx77/Multitool.Shared.git"*. The build therefore depends on the private
> remote and is not being quietly satisfied by a local path, a cache or a sibling checkout. That is
> exactly the R1-a / R1-b boundary, and it quantifies what R3 must change: make that same clone
> succeed anonymously.
>
> Receipt: `TestOutput/pending-r1/r1a-owner-reproducible-v1.json`. AWT and OTV subsequently
> committed pin checkpoints (`24f5348`, `c0a10ee`); NMT's gitlink remains in the index only.
> AWT/OTV now have the submodule in committed source, but their tested dirty working trees
> are not fully represented by those pin commits. Current clean-checkout builds, a locked
> restore from an empty NuGet cache and source-bound publish checks remain required.

### The original finding, retained: why R1-a was structurally impossible

A fresh recursive clone was attempted for OregonTrailViewer from a scratch directory holding no
sibling shared checkout and with no `insteadOf` rule configured anywhere (global and system
`--get-regexp insteadof` are both empty). The clone succeeds and checks out `94cd669`, but it
contains **no `.gitmodules` and no `shared/` directory at all**, so there is no submodule for a
recursive update to initialise.

The cause is the deliberate integration posture rather than any defect: every application carries
its shared gitlink **in the index only**, never committed.

| Application | `shared/` in HEAD tree | `shared/Multitool.Shared` in index | `.gitmodules` in HEAD |
| --- | ---: | ---: | --- |
| BethesdaMultitool | 0 | 1 | yes |
| NeversoftMultitool | 0 | 1 | no |
| AweMultitool | 0 | 1 | no |
| OregonTrailViewer | 0 | 1 | no |

R1-a therefore cannot close in Phase 0 under any amount of repair, and no earlier receipt claimed
otherwise. It becomes demonstrable only once a consumer commits its gitlink, which the M2.1 pin work
does first for BethesdaMultitool and the M3 adoption wave does for the rest. Recorded here so the
attempt is not repeated against the same structural blocker.

A second prerequisite was found and fixed while running this: the repositories' `.git` directories
were not covered by `safe.directory`, so git refused to read them as clone sources. Entries for all
six repositories and their `.git` directories are now configured.

## Shared packages and tests

All four package families now also exist as immutable local version
`0.1.0-preview.20260909.10`. Its package/source hashes are recorded in
`TestOutput/pending-neutral/package-source-v10.json`. The accepted package-based
application checkpoints pinned `.10`; current implementation checkouts use shared
source project references and are undergoing separate native and recursive-build gates.
Earlier accepted pins were BMT `.4`, AWT `.4`, NMT `.5`, OTV `.2`. The following
suite table records the earlier `.7` shared checkpoint. Existing package versions
are never overwritten. WinUI retains Windows SDK 19041 with minimum 17763;
executable targets remain separate.

| Suite | Windows | Linux | Scope |
| --- | --- | --- | --- |
| Core, including workflow settings and path fixes | 74 passed, 1 explicit symlink-privilege skip | 75 passed, no skips | Source identity/lifetime, selection, worker/cache bounds, folder streams, WAVE, preferences and atomic settings migration |
| Media | 8 passed, no skips | 8 passed, no skips | GLB hierarchy, skin, morph/transform animation, materials/extras, stream ownership, cancellation and output preservation |
| DevTools | 5 passed, no skips | 5 passed, no skips | Inventories, graphs, exclusions, review invalidation and dependency policies |
| Workspace integration | 9 Python tests passed | Not separately run | Conflict refusal, backups, incremental integration, explicit deferred paths and baseline restoration |

These results follow ReSharper cleanup and the subsequent [path correctness/performance increment](selection-performance.md). All three Linux
test builds and the Windows solution build have zero warnings and errors.
Removing the runner's inappropriate single-project target override resolved the
duplicate test-entrypoint warnings. GLB tests establish the
writer's behavior; neutral mesh models and all game-specific adapters remain open.

A Linux consumer restored exact Core/Media `.7` packages in locked mode into an
empty cache without project references or a sibling source checkout, then passed
fourteen checks. Its committed package lock remained byte-identical.
The consumer entry point was subsequently converted to an explicitly documented
`Main` without changing behavior or `.7` pins. A fresh empty-cache Linux locked
restore/build again passed all fourteen checks with zero warnings/errors and an
unchanged lock. Evidence: `TestOutput/pending-navigation/consumer-main-linux.log`
and immutable label `acceptance-20260909-consumer-main-v7`.
No public NuGet publication is implied.

## Native gates on the current checkpoint

Run on an NVIDIA GeForce RTX 4080 at `cf2156f`. Real OS pointer input through `SendInput`
supplies gestures; UI Automation invokes commands. Drivers and receipts are under
`TestOutput/pending-native-viewer/`.

| Gate | Result |
| --- | --- |
| Inspection gallery profile, first execution | 4 runs, 29/29 required outcomes each, 0 failure records, 20 slot-A and 1 slot-B packets exactly, normal mounted close, all 10 geometric hits match `expectedSelectedNodes` |
| Resize crash A/B | Fixed build 9 runs, 9 clean exits. Control forcing the cleanup decision to Release: 4 runs, 0 clean, 2 dying with `0xC000027B STATUS_STOWED_EXCEPTION` and 2 hanging |
| Camera navigation invariant cases | 3 runs over both slots in camera and playing cases, 1,138/1,125/1,128 invariant checks, 0 failures, 2 retained leases, exit 0 |

The pinned camera harness is not included: it verifies commit `8a0f36d` and a 693-file
source manifest and refuses this checkpoint by design until re-frozen.

## Portable suites on the current checkpoint

| Suite | Cases | Result |
| --- | ---: | --- |
| `Slfx77.Multitool.Core.Tests` | 357 | 356 passed, 1 known skip |
| `Slfx77.Multitool.Media.Tests` | 131 | all passed |
| `Slfx77.Multitool.WinUI.Tests` | 85 | all passed |
| `Slfx77.Multitool.DevTools.Tests` | 77 | all passed |

650 cases, up from 620. All 30 added here are the authored tangent basis: 16 over its domain in
`Core` and 14 over the written glTF accessors and interleaved stride in `Media`. The Windows
Release solution build is clean, retaining the 17 known imported SharpGLTF warnings.

The 619 figure recorded earlier predates the WinUI suite's growth to 85 and should read 620.

## Explore crossing runs (M1.1)

Each application is launched against a real source with a startup-source argument, avoiding a
modal picker, and its automation tree is read per destination. Drivers and receipts are under
`TestOutput/pending-navigation/explore-crossing-v1/`; the full matrix is in
[explore-matrix.md](explore-matrix.md).

| Application | Sources measured | Result |
| --- | --- | --- |
| OTV | Folder, managed PE, disc folder | 3 runs exit 0, 88/88/2 catalog entries, Data and Assets populated with Maps suppressed |
| NMT | Folder, PRE archive, WAD archive, plus two folder-depth bisect runs | 7 runs exit 0; `SKATE4.WAD` populates Data, Maps and Assets from one source |
| AWT | Installed Jimmy Neutron folder, retail `data1.cab`, read through all six panes | 2 runs exit 0; one folder feeds Data, Maps (Levels) and Assets (Models, Textures, Audio) |
| BMT | Retail `FalloutNV.esm` via `--file`, read through every destination sub-tab | 1 run exit 0; one source feeds Data (Overview, Records, Dialogue, Actors), Maps and Assets |

**All four applications satisfy M1.1's core claim**: a single Explore source populates the
destinations that application implements. OTV correctly suppresses Maps, and AWT correctly
suppresses Maps and all six panes when an archive is open, routing content to its `ArchiveTab`.
BMT's 2D `MapCanvas` and its WorldView3D pipeline both come up against the same source, which is
the map-preservation requirement observed rather than assumed.

Three limits apply and must not be read past. Browsers are virtualized, so a count is realized
rows plus the scroll pattern's vertical view size, never a catalog total — the exception is
BMT's Maps, which publishes exact totals in accessible names (Worldspaces 14, All Cells 30,497,
Interiors 388). A generic `ListItem` sweep returns the application's own navigation menu in both
NMT and BMT — it reported an identical 57 entries for a 258 MB WAD, a single archive and a
folder — so the catalog must be read from the destination's own control, and each application
puts it somewhere different. And each application was measured against one or two source kinds,
not every archive family it supports; the four probes are reusable for the rest.

NMT's runs found and fixed one defect: its Data destination enumerated the selected folder
without recursing, while Maps and Assets both walked `SearchOption.AllDirectories`, so a build
folder showed meshes and images but no scripts. Confirmed by a folder-depth bisect and in
source, fixed, and re-measured with Maps and Assets returning byte-identical counts. NMT's
suite is unchanged at 8,923 cases with its one known `Ps2SceneCommandTests` failure. The defect
was unreachable from that suite: `NeversoftMultitool.Tests` targets `net10.0` and `App/**`
compiles only into the Windows target.

### Phase 4.0 prerequisites, 2026-09-12 - and a clean tree could not build

**Adding the shared projects to each application solution is required, not an IDE convenience.**
From a fully purged tree, an application solution that does not list them fails its Windows GUI
target with `PRI252: Slfx77.Multitool.WinUI.pri not found`. AweMultitool: 2 errors without, 0 with.
NeversoftMultitool: 2 errors without, 0 with. A cross-target-framework mismatch was the obvious
suspect - AweMultitool is the only application whose GUI framework (`26100.0`) differs from shared
WinUI's (`19041.0`) - and it was **refuted**: NeversoftMultitool matches exactly and fails
identically. All three WinUI consumers already pin the reference. Solution membership is what
changes the outcome. One `Shared` folder was added per application, listing only the projects that
application already references; no reference, framework or output changed.

**Two Phase 4.1 premises did not survive.** AweMultitool is scheduled first partly for a
"zero-warning build so any delta is unambiguous": its solution build is **19 warnings**, before and
after, seventeen of them the deliberately preserved SharpGLTF upstream set. And NeversoftMultitool's
clean solution build is **685 warnings**, where the ledgers record 328 as baseline and 164 as
unchanged; neither reproduces, so 4.2's comparison has to be re-derived from a clean build rather
than quoted.

**Direct3D12 gained a test project.** Classifying its 48 files by whether they name a Vortice,
Windows or Microsoft.UI namespace gave 21 device-bound and 27 portable - but that is a heuristic, and
compiling each candidate into a real `net10.0` project instead gives **22 portable and 26
device-bound**. Five the heuristic called portable are not, reaching `Direct3D12Graphics`,
`NativeViewport`, `SceneTexturePixels`, `NativeSceneView` or the `INativeViewport*` interfaces
transitively. Six files were already covered by source inclusion into the WinUI test project, so
"zero tests against the entire D3D12 surface" was not quite right, though 42 of 48 had nothing.
`tests/Slfx77.Multitool.WinUI.Direct3D12.Tests` targets plain `net10.0` and source-includes only
device-free files, listed individually so adding a GPU dependency breaks the build rather than
quietly pulling a device into a portable suite. First suite is `SceneDrawOrder`, 12 cases over the
transparency ordering, posed by the real `ScenePoseEvaluator`.

Three mutations confirm it: removing the blended/opaque split fails 1 case, reversing the depth
comparison fails 6, and narrowing the `double` depth intermediates to `float` fails 1. **The first
version of that last test did not catch its mutation** - it used `±float.MaxValue`, where both paths
give the same order, so it was proving nothing. The replacement puts two blended draws at `2e38` and
`3e38`, whose centre intermediates overflow float to infinity and compare equal, collapsing to the
index tie-break; the nearer draw is first in source order on purpose, because otherwise the
tie-break would coincide with the right answer and hide the defect.

Three further suites took the Direct3D12 project to **41 cases** over four portable files, each
mutation-checked: replacing `SceneRenderParameters.Unit`'s scaled-double normalisation with
`Vector3.Normalize` fails 5 cases including every extreme magnitude, changing `SceneGpuVertex`'s
declared 48-byte stride fails 2, and transposing two of `NativeSceneLimits`' three positional
`ulong` allowances fails 2. A fifth suite covers `NativeSceneAppearance` in 9 cases - and **a second
test of mine proved nothing until a mutation said so**: `WithCamera` documents that it avoids
renormalising, a case asserted no drift over fifty camera changes, and a mutation that renormalised
every call survived it, because renormalising a unit vector is a fixed point in Float32. The claim is
unobservable; the case was rewritten to assert only what can fail. A sixth suite covers
`NativeSceneCameraInputOptions` in 32 cases, every one on a boundary: relaxing any of its four
exclusive bounds to inclusive fails cases, and replacing its private copy of the scaled
normalisation with `Vector3.Normalize` fails 6. Two more suites cover `SceneShaderConstants` (the
32-DWORD, 128-byte root-constant payload, stated three independent times) and
`NativeScenePreparationOptions` (three budgets of which two admit zero and one does not); four
further mutations, all caught. A seventh suite covers `NativeSceneInput` ownership in 16 cases -
who releases the source lease, exactly once, and what happens when it throws - with five more
mutations caught, including clearing a *failed* owner so it would be retried. An eighth covers
`Direct3D12Trace`, whose whole purpose is that a diagnostic sink exception cannot unwind through a
native ownership transfer: removing its containment fails 3 cases. Portable floor is now **848
passed, 1 skipped, 0 failed** (85 / 130 / 356+1 / 152 / 125) - 813 when this project first
landed, then Direct3D12 124 -> 130 on the last four portable files and DevTools 117 -> 125 on
the layering work that followed.

**Gating the 26 device-bound files: the question could not be answered, and that is the finding.**
Asking which of them the existing gallery gate reaches - reachability over the same call graph the
M2.3 layering rule uses, from all 589 gallery callables - returned **0 of 26**, and zero even
through unresolved edges. A flat zero is an artifact, and the cause is more useful than the original
question: the gallery's references to WinUI and Direct3D12 are both `unresolved`, reported as
`Unsupported reference metadata: AdditionalProperties=TargetFrameworks=`. `SourceAnalyzer`
deliberately refuses to bind a `ProjectReference` carrying `AdditionalProperties`, which is the
cross-target-framework pinning pattern used for **every** WinUI reference here, so **2,003 of the
gallery's 3,639 call edges are unresolved - 55%**. The 26 files stay gated by the native gallery
profiles and their receipts, unchanged; what is recorded is that the gate cannot currently be
audited from the graph, and what would have to change first. This is equally **a coverage limit of
the layering rule built in M2.3**, now recorded there: it is blind across those pinned references.
Neither M2.3 measurement is affected - BMT's scope is one project and already reported its 2.6%
unresolved share, and shared's `Media` references `Core` plainly - but that was checked, not
assumed.

**The fix, and what it corrected.** Accepting only the properties that provably cannot change the
compiled source set - a cleared `TargetFrameworks`, cleared runtime identifiers, the two publish
switches, and a `GlobalPropertiesToRemove` naming only those - binds the pinned references while
still refusing anything that could alter compilation. `DefineConstants` is the case that matters and
is pinned by a negative test: it changes conditional compilation, so binding a reference that set it
would analyse source the real build never sees. Six new DevTools cases; reverting the acceptance
turns the positive one red.

Measured effect: the gallery's unresolved call edges fall **2,003 to 1,262**, calls resolving into
Direct3D12 go **0 to 151**, and the original question is answerable - the native gate reaches **24 of
26** device-bound files, missing only `Direct3D12GraphicsLease.cs` and `NativeSceneCameraGesture.cs`.

**And it corrected M2.3's own published result.** I had reasoned BMT's layering was safe because its
scope is one project; that was wrong, because BethesdaMultitool's references to its sibling projects
use the same pinned form, and an unbound reference degrades type inference across the whole
compilation rather than only at the boundary. Re-measured: **2,209 files (was 1,952), 46,009
dependencies judged (was 21,203), 15 distinct crossings (was 7)**. Four crossings and four files were
invisible, not absent - including `IArchiveBackend.cs` aliasing `ArchiveReader.ArchiveEntry` on its
first line, which makes the contract tier uncompilable without a type nested in the format tier. The
shared `Core`/`Media` measurement is genuinely unaffected and re-runs identical at 497 judged, 0
violations.

**The GPU readback decision resolved, by measuring both sides.** Readback really is harness-only:
twelve files, all under `tools/ControlGallery/Rendering/`, **zero** in `src/`. But AweMultitool's
capture does not use it or any Direct3D12 path - `HeadlessCapture` opens `Microsoft.Web.WebView2.Core`,
creates an off-screen popup on a dedicated STA thread, and renders the GLB in **WebView2**. So
promoting D3D12 readback would not preserve that feature; it would reimplement it. And the feature
is separable: `mesh-viewer.html` has two independent consumers, and `HeadlessCapture` reaches it
directly with **zero** references to `ModelViewerControl`. **Decision: retain the capture path
unchanged across the cutover** - there is no regression to declare and no readback promotion needed
to avoid one. The hazard is that after the control is retired the asset looks like dead WebView
code; deleting it would leave `CaptureCommand` compiling, shipping and failing at runtime, which its
CLI contract tests would not catch. Four guard cases in `AweMultitool.Tests` now fail at build time
instead - verified by deleting the asset (1 failed, 3 passed) and restoring it (4 passed). Detail in
[phase4-prerequisites.md](phase4-prerequisites.md).

### Explore breadth closed, 2026-09-12 - and three instruments corrected on the way

M1.1 carried its own limit: each application was measured against one or two source kinds, not
every archive family it supports. Closing it needed a denominator first, taken from source rather
than memory: NMT reaches **19** archive families, BMT **13** classic games besides the plugin, AWT
**two** cabinet generations behind one source, OTV **one** source class with two input shapes.

| Application | Kinds | Measured before | Measured now |
| --- | ---: | ---: | ---: |
| NMT | 19 families | 2 | **16** |
| BMT | 13 games + plugin | 1 | **14** |
| AWT | folder + IS5 + IS7 | 2 | **3** |
| OTV | folder + managed PE | 2 | **2** |

Two corrections the census produced before any run. **AWT was not complete**: the matrix reads
"InstallShield 5/7 cabinets" as one kind, but 15 corpus cabinets carry the IS5 header `0x00015201`
and 10 carry IS7 `0x00017000`, and only IS5 had been measured. **OTV genuinely was** complete, and
that is now verified in source - `ExploreWorkspace` constructs exactly one `OregonAssetSource` for
any input.

**Three instruments had to be corrected, each caught by measurement rather than by reasoning.** The
generic `measure-explore-crossing.ps1` sweep counts each application's own navigation menu: fourteen
NMT families run through it returned `data/maps/assets = true` with 10 or 57 "entries" for every
source, **including a 1-byte file**. Those runs are retained as corroboration of that defect, not as
data; the per-application probes are the instrument, and under them the same 1-byte file correctly
reports nothing. Then the first per-destination pass picked the *smallest* non-empty file per family
for speed, which systematically selects the least likely member - a 1-byte `url.dat` for Zodiac, a
Java test library for `.jar`. Re-running every empty family with real game content flipped four of
them. Finally the consolidation itself took the largest List under each destination, which counted a
command bar (`PART_ItemsView`, items "Details" and "Export") as a catalog; a container now has to
expose a scroll pattern to count at all.

**Results.** NMT: 9 of the 14 swept families populate at least one destination; five produced
nothing under two representatives each, recorded as an open question about those files rather than a
finding about the families. BMT: **all 13 classic games populate**, all exit 0, every one through
Assets and four also through Data - and **Maps is empty for all thirteen**, which is the result, not
a gap in it: the worldspace map is plugin-specific and publishes 14 worldspaces and 30,497 cells for
the retail plugin. M1.1's "one source feeds Data, Maps and Assets" therefore holds for the plugin
kind and does not generalise to the classic ones, which measuring one source kind could not reveal.
AWT: IS7 opens and populates 80 rows with Maps correctly suppressed; an MSCF cabinet is declined,
leaving an empty shell with Maps *not* suppressed because no archive workspace was created.

Named gaps: `Gob`, `Pak` and `Sdat` have no corpus file of any size. Exit clause respected - crossing
and catalog population only, no pixel, rendering or parity claim. Full detail in
[explore-breadth.md](explore-breadth.md); receipts under
`TestOutput/pending-navigation/explore-breadth-v1/`.

### Suite determinism, measured 2026-09-12

M0.3 recorded that both applications' counts were unstable between runs — NeversoftMultitool
13 then 16 failures, BethesdaMultitool 8 then 7 — and concluded that a flaky gate is not a gate.
Three consecutive full NeversoftMultitool runs now report identical counts:

| Run | Total | Passed | Skipped | Failed |
| --- | ---: | ---: | ---: | ---: |
| 1 | 8,923 | 7,246 | 1,676 | 1 |
| 2 | 8,923 | 7,246 | 1,676 | 1 |
| 3 | 8,923 | 7,246 | 1,676 | 1 |

The single failure is the same one every time. **The gate is therefore usable now**, and the
Phase 1 exit condition is met for this application without changing production code.

That is not the same as the flakiness being fixed. The wall-clock dependency is real and located:
`AudioProcessRunnerTests.RunAsync_QuietLiveTreeHasNoEncodeDeadlineAndCancellationKillsBothProcesses`
sleeps `Task.Delay(1250)` against a one-second completion grace and then asserts the operation has
not completed, so the whole assertion rests on 250 ms of real time. `AudioProcessRunner` has no
clock abstraction; the correct fix is to thread `TimeProvider` through `RunAsync` and its
`WaitAsync` calls and advance a fake clock in the tests. Two sibling files carry the same idiom
(`SfdConverterProbeTests`, `SfdConverterRunnerTests`). Recorded as a **latent risk with a known
remedy** rather than a live blocker: a quiet machine passes, and a loaded one may not.

BethesdaMultitool's full-suite determinism is not measured, because the standing rule forbids the
unfiltered runs that would measure it. Its contract subset is stable across the runs taken here.

### M0.3 CLI baseline, captured 2026-09-12

M0.3's acceptance names CLI and export baselines that `baseline-2026-09-11.md` does not contain —
it records builds and tests only. This closes the CLI half for the two applications whose binaries
are built.

| Application | Commands | Options | Non-zero `--help` exits |
| --- | ---: | ---: | ---: |
| BethesdaMultitool | 32 | 96 | 0 |
| NeversoftMultitool | 97 | 536 | 0 |
| AweMultitool | 17 | 96 | 0 |
| OregonTrailViewer | 7 | 70 | 0 |
| **Total** | **153** | **798** | **0** |

OregonTrailViewer lists its commands directly beneath the usage line rather than under a
`Commands:` heading, so the capture handles both shapes.

Each command's `--help` output is recorded by SHA-256 alongside its exit code and parsed option
list, so a later capture diffs byte-for-byte rather than by eye. This is the before-side of M3.5's
capability parity claim: every command here must still resolve with an identical exit code and
option set after the GUI/CLI unification, or the difference must be a written decision.

Receipt: `TestOutput/pending-m0-3-baseline/cli-baseline-v1.json` (41,049 bytes,
sha256 `35e3f90cc373f809…`). Captured with `<app>.exe --help` and `<app>.exe <command> --help`
against the Release binaries.

**Limitations, stated rather than implied.** AweMultitool sets
`GenerateTestingPlatformEntryPoint=false`, so any capture of it must execute the binary directly
rather than trust `dotnet test`. Both AweMultitool and OregonTrailViewer were built for this
capture against their portable `net10.0` target only; their Windows GUI targets are not covered.

### SpeedTree fixtures recovered, 2026-09-12

The plan records SpeedTree as having no runnable fixture on this machine and treats it as a
standing M2.1 blocker. That is **partially false**, and the residual is narrower and different from
what was recorded.

All nine tree names the tests reference are present in
`Sample/Builds/Fallout - New Vegas (2010-8-22, X360 - Final)/Data/Fallout - Meshes.bsa`
(725,815,116 bytes, ten `.spt` entries). BethesdaMultitool's own BSA extractor recovered all ten
into `TestOutput/fnv_spt/trees/`, hashes recorded in
`TestOutput/pending-m2-1/speedtree-fixture-recovery-v1.json`. The destination was asserted to be
under `TestOutput` before running; `Sample/` is baseline and was not written to.

| Gate | Total | Passed | Skipped | Failed |
| --- | ---: | ---: | ---: | ---: |
| before, default bucket | 77 | 71 | 6 | 0 |
| after, `RUN_BUCKET_B=1` | 77 | **72** | **5** | 0 |

**One case moved from skipped to passing** — `SpeedTreeRuntimeLodTests.Builder_InstalledFnvFixtures_EmitEveryAuthoredBranchLevel`,
which reads `TestOutput/fnv_spt/trees/`.

The remaining five do not read `TestOutput`. They resolve fixtures at
`Sample/Meshes/meshes_360_final/trees/<name>.spt` and skip with `Missing sample: …`. So the
honest residual is **five cases blocked by a path convention, not by absent data** — the bytes are
recoverable from an archive already present, but `Sample/` is declared baseline and populating it
is a corpus decision for its owner. Repointing those cases at a derived-extract path under
`TestOutput`, the way `SpeedTreeRuntimeLodTests` already does, is the smaller change and keeps the
baseline immutable.

This narrows the plan's claim: for SpeedTree the gap is not the 14,854-NIF-pair `Sample/Meshes`
corpus, it is ten already-recoverable files and a path convention.

### M2.2 — AweMultitool scan-time buffering, 2026-09-12

The census is **24** `File.ReadAllBytes` sites under `src/AweMultitool/Core/`, not the 8 the plan
names. Not all 24 are defects: several read a file the caller has already chosen, where reading it
whole is correct. This increment converts the two where **peak memory scaled with corpus size
rather than with the file actually wanted**.

| Site | Was | Now |
| --- | --- | --- |
| `CanvasCatalog.cs:37` | Read every `*.omt` in the whole install in full, merely to test an eight-byte signature | Calls `OmtFile.IsOmt(string path)` — which **already existed** and reads only the header — and reads the payload only on a match |
| `AudioCatalog.cs:24` | Read every audio candidate in full to test two signatures | Reads a twelve-byte header once (twelve covers RIFF/WAVE, eight covers the OMT tag) and reads the payload only when one matches |

**No new primitive was added**, as M2.2 requires. `OmtFile.IsOmt(string)` already existed, and the
`stream.ReadAtLeast(header, n, false)` idiom is already established in three other places in this
application's own `Core`.

**Behaviour preservation.** The full suite is 573 total / 384 passed / 189 skipped / 0 failed,
matching the M0.3 baseline exactly. With corpus gates enabled (`--explicit on`) it is 573 / 568
passed / 4 skipped / **1 failed** — and that one is
`BinkTextureCorpusTests.EveryUniqueGrannyBinkTextureMatchesTheShippedDecoder`, which fails in 2 ms
on a precondition, *"Build tools/oracle/BinkOracle before running the explicit Bink corpus gate"*.
That is a missing external oracle, environmental rather than a regression, and it decodes Bink
textures — nothing to do with audio or canvas cataloguing. Run in isolation, the four gates this
change actually touches are **15 of 15 passing with zero skips**.

**Mutation-tested**, because corpus gates that pass prove nothing unless they fail on a broken
sniff: identifying WAVE from 8 bytes instead of 12 — too few for the RIFF/WAVE check, silently
missing every wave file — fails **2 of 14**; restored, 14 of 14 pass.

### FNV game-detection census, 2026-09-12 — it overturns the recorded root cause

The prepared Fallout New Vegas detection fix was held back pending a census proving that
un-inerting `Game` would change only the intended outputs. The census now exists, and its result is
the opposite of the premise.

**Method.** Parse retail `FalloutNV.esm` twice through the same pipeline — once as the scan resolves
it, once with `EsmRecordScanResult.Game` forced to `FalloutNewVegas` — and compare the whole record
collection rather than the fields the fix targets. **No production seam was added:** that property
is already settable and already takes priority over detection, so forcing it reproduces exactly the
state the fix would produce. (The plan suggested a test-only override on `RecordParserContext.Game`;
that property is get-only and no such seam was needed.)

| | Natural | Forced |
| --- | ---: | ---: |
| Resolved game | `Unknown` | `FalloutNewVegas` |
| Cells | 30,497 | 30,497 |
| Water records | 78 | 78 |
| Cells citing water | 451 | 451 |
| Water selections changed | — | **0** |
| Collections compared / moved | — | **22 / 0** |

**Forcing the game changes nothing in the parsed collection.** That is good news for the fix's
safety — its blast radius is zero, so the reason it was being withheld is gone — but it also means
**the fix cannot repair the two failing water cases**, because nothing downstream of the parse
changes. The 499-cell terrain census the plan names as the blocker is not the blocker, and the cell
count is 30,497 rather than 499.

**The actual gate, found while measuring.**
`WaterAppearanceSelectionResolver.Resolve` takes `BethesdaGame game = BethesdaGame.Unknown`, and its
engine-default branch is gated on `game is FalloutNewVegas or Fallout3`. **Both failing tests call
`Resolve` without a game argument**, so the branch is skipped and the method returns `Water = null`
with `Source = Unavailable`; `WaterAppearance.FromWaterRecord` then returns null for its only null
reason, which is precisely the observed assertion failure.

That fully explains `FfEncounterWorld_DefaultWaterDebugFillPhaseRemainsTimeDependent`.
It does **not** yet explain `WastelandNvCameraCell_ResolvesAuthoredXcwtInsteadOfWorldspaceDefault`,
which resolves through the cell's own XCWT: its water id `001009CA` is confirmed present in the
parsed table and `TryResolve` is a plain dictionary lookup, so it should succeed. **Recorded as
unexplained rather than guessed at.**

Every water id cited by a cell is parsed — 0 missing — including `NVCleanWater`, `Potomac`,
`DefaultWater` and `Dlc03TbCleanWater`.

**Recommended next step:** pass the resolved game into `Resolve` at its call sites and in the two
tests, rather than changing detection. The detection fix is still worth applying on its own merits,
since the census shows it is safe — but it is not what these two cases are waiting on.

Receipt: `TestOutput/pending-m2-1/fnv-game-detection-census-v1.json`.

### Bucket B re-frozen, 2026-09-12

Two earlier figures were on record and neither reconciled with the other:
`baseline-2026-09-11.md:375` recorded 15,586 total / 15,444 passed / 116 skipped / 26 failed, and a
later measurement recorded 15,586 / 15,450 / 121 skipped / 15 failed. Twenty-six minus the two fixed
and the four that became skips is twenty, not fifteen, so something else had moved and neither
number could honestly be carried forward. **This run supersedes both** and neither earlier row is
edited away.

| | Total | Passed | Skipped | Failed | Duration |
| --- | ---: | ---: | ---: | ---: | --- |
| `RUN_BUCKET_B=1 … --max-threads 4` | **15,605** | **15,472** | **120** | **13** | 15m 59s |

The total is 15,605 rather than 15,586 because the SpeedTree fixtures recovered this session enable
data-driven rows that previously did not enumerate.

All thirteen are named and dispositioned in `BethesdaMultitool/docs/bucket-b-dispositions.json`
(copy at `TestOutput/pending-m2-1/bucket-b-dispositions-v1.json`):

| Group | Count | Disposition |
| --- | ---: | --- |
| Redguard scenes | 3 | 2 owner-question (authored-empty `BWAGA001` ROB segment), 1 fix-required (rotation sign) |
| Van Buren maps | 3 | fix-required |
| FNV water types | 2 | fix prepared, deliberately unapplied pending the 499-cell census |
| Shadowkey | 2 | fix-required |
| NIF collision, B-spline animation, Starfield geometry | 1 each | fix-required |

**The skip count is frozen as a first-class number**, because a failure that becomes a skip is not a
fix — that is exactly how the earlier 26-to-15 "improvement" misled.

**Gating rule recorded with the ledger:** M2.1 cannot claim rendered parity for a format family
while a fix-required failure stands in that family. The two owner-question rows and the two prepared
FNV rows do not block on their own, but each carries its written rationale.

### M2.3 reader layering, measured 2026-09-12 — the reorganization premise does not survive it

M2.3's recorded acceptance was "dependency checks", which cannot be run: `dependencies check`
validates central NuGet versions and has no way to express a layering rule. **The enforcement that
acceptance named did not exist.** It was built here on the `inventory`/`graph` substrate as
`multitool-dev layering`, and one change was needed to make it possible: a `contains-type` ownership
edge now carries its declaring path, because a type node carries none and a path-based rule cannot
place a type without one. A partial type yields one such edge per declaring file, so the split stays
visible instead of collapsing to an arbitrary file.

Forty portable cases cover it and none of them is a clean-fixture pass. The fixture is a really
analyzed repository carrying legal and illegal dependencies at once, so the absence of a verdict on
the legal pairs is asserted alongside the presence of one on the illegal pairs. Re-running the same
inventory against a policy whose layers are declared in the opposite order yields the exact
complement. Mutating the rule so it names only inversions of more than one rank turns four cases red.
One fixture dependency has no call site at all — a property type — and is still caught.

| | Shared | BethesdaMultitool |
| --- | --- | --- |
| Authored callables inventoried | 707 (Core, Media, Core.Tests, SharpGLTF) | 56,342 across 18 evaluations, `complete`, 0 errors |
| Scoped files classified | 124, 0 unclassified | 1,952, 0 unclassified |
| First-party dependencies judged | 497 | 21,203 |

> Both BMT figures above are the pre-fix measurement, retained as the record of what was run
> that day. The corrected ones are 2,209 files and 46,009 dependencies with 15 crossings; see
> the Phase 4.0 entry above.
| Distinct crossings | **0** | **7** |

**The BMT tree is not disordered.** The first run against the three tiers M2.3 names produced 296
crossings, of which 146 came from one file (`Core/Media/Sprite/SpriteRenderPipeline.cs`, a cross-game
orchestrator in a media-category directory) and 126 from one directory (`Core/Formats/Archives`,
which holds a contract, sixteen backends and a dispatcher). Naming the two tiers the taxonomy omits —
a **contract** tier below and a **dispatch** tier above — took 296 to 16 **without moving a file**;
scoping in `Core/Imaging` and classifying `DaggerfallTextureFile.cs` as the format it is took it to 7.
So the recorded taxonomy was wrong about the number of tiers, not the tree about its order. The row in
[program.md](program.md) and the full census, including every intermediate draft policy, are in
[reader-layering.md](reader-layering.md).

One classification the tool rejected, recorded because the measurement corrected the plan rather than
the reverse: `Bsa/Index/ArchiveReader.cs` documents itself as choosing an archive "by content probe",
which reads like dispatch. Classifying it there raised 7 to 33, because seven format and game-adapter
files legitimately consume it. It is a reader facade; the defect is its own `ArchiveProbe.Open` call.

The 7 remaining crossings are **recorded, not repaired** — each is an inversion or an owner question,
and M2.3's acceptance is unchanged parser/export behavior, which needs a BMT suite run the standing
rule forbids taking unfiltered. Each is a counted allowance carrying a disposition, so an eighth
crossing fails the gate immediately and a repaired one reports zero. Ratchet verified: deleting one
allowance turns the run red with exactly its two entries and exit 1. Both clean results were
mutation-checked the same way — reversing the shared policy's order produces violations and exit 1,
so the shared 0 is a measured zero rather than a vacuous one.

**Review-ledger drift, measured while doing this.** `reviews/source-analyzer.json` was already broken
at HEAD, independently of this change: 1 live row naming a callable that no longer exists, 3 rows with
stale hashes, and 4 `SourceAnalyzer` callables with no row at all. The `contains-type` change altered
`AddTypes` (a signature change, so a new identity) and `AnalyzeProject` (one call site). Both were
repaired here — the superseded `AddTypes` row is kept and marked `removed` with its supersession
recorded rather than deleted, and its replacement is a **fresh** derivation against the current body,
not a re-binding, because the old row's hash already did not match HEAD. `AnalyzeProject` was re-bound
with the reason its bounds are unchanged. Drift after: **1 removed identity, 2 stale hashes, 4
unledgered callables, all of them pre-existing**, and this increment's own contribution is zero. Phase
7's bounded shared re-review owns the remainder; it is a second independent instance of the finding
that the shared ledger is already broken. The nine new files add unreviewed callables by design —
M6.2 is deferred and is handed a skeleton, not a claim.

**Re-measured at HEAD, 2026-09-12, and the summary above undercounts by one.** Against a current
`src/Slfx77.Multitool.DevTools` inventory (`complete: true`, 105 callables, 20 of them
`SourceAnalyzer`): **2 removed identities, 2 stale hashes, 4 unledgered callables** against 18 ledger
rows. Named, because the counts alone hide that two of them are one event:

| Drift | Callable | What happened |
| --- | --- | --- |
| removed | `AddTypes` | the superseded overload, kept and marked as this program recorded |
| removed + unledgered | `PrepareProject` | **one signature change, counted twice** — the old identity is gone and the new one has no row |
| stale | `AddCalls`, `AnalyzeAsync` | bodies changed since their review |
| unledgered | `AssemblyOwner`, `IsLanguageOnlySyntax`, `ScopeDescendants` | never reviewed |

**Deliberately not repaired here, and the plan's own sequencing is the reason.** Writing six reviews
now would be writing them against bodies that Phase 4's four cutovers are about to change; that is
exactly why M6.3 and M6.7 were moved *inside* the churn window rather than before it. A review
authored ahead of the churn is a review that goes stale as soon as the churn lands, so this stays
Phase 7's, with the numbers above as its starting position rather than the older estimate.

One measurement note for whoever picks it up: `review-check` takes a single ledger and a whole-repo
inventory, so running it against one of the 28 scoped ledgers reports every out-of-scope callable as
missing. Scoping has to be done by hand until Phase 7 builds `review-scope`; the figures here were
taken against a DevTools-only inventory for that reason.

### M2.6 repacker baseline, frozen 2026-09-12 — and the freeze found a silent drop

`Core/Repack/**` is 2,033 lines across 14 files, reached from a GUI tab and a CLI command, and had
**zero tests**. M2.6 is a parity milestone, so the first obligation was to record what the thing does
before anything changes it.

Seven phases captured against the complete 4.8 G retail Xbox 360 build
(`Sample/Builds/Fallout - New Vegas (2010-8-22, X360 - Final)`), driven through the shipped `repack`
CLI, written into `TestOutput/` so the corpus stays baseline. The artifact carries relative path,
sha256 and byte length for every emitted file plus the counts each run reported:
`BethesdaMultitool/docs/repack-baseline-2026-09-12.json`.

| Phase | Files | Bytes |
| --- | --- | --- |
| `menus-nodonor` | 42 | 2,665,049 |
| `menus-donor` | 126 | 2,702,680 |
| `esp` | 1 | 20,001 |
| `esm` | 2 | 252,297,303 |
| `video` | 2 | 353,321,853 |
| `bsa-misc` | 2 | 1,667,409 |
| `music` | 155 | 432,267,123 |

**Determinism checked before the hashes were trusted**: `menus-donor` run twice into separate trees is
126 files byte-identical. A hash oracle against a non-deterministic producer would be worthless.

**Stated limits.** Full emission order is *not* observable — `MenuProcessor` reports every tenth file
and the CLI's verbose printer shows `CurrentItem`, never `Message`. Content hashes are the oracle and
subsume order wherever order changes output, including which source wins a contested menu path, but a
pure reordering with identical bytes would pass. Four of the five BSAs (4.1 G) are uncaptured; only
`Fallout - Misc.bsa` is. Music hashes are bound to ffmpeg 8.1.2. The INI phase has no CLI toggle, so
every captured phase also emits `Fallout_default.ini`.

**What the freeze found.** The retail build's only plugin, `update.esp`, is **absent from every
converted build**, and the run reports `Conversion Complete`. Three things compound: `Data/FalloutNV.esm`
begins `4SET` (console) while `Data/update.esp` begins `TES4` (already PC format); `EsmProcessor`
byte-swaps unconditionally with none of the `IsBigEndian` guard `EsmConvertCommand` applies before
constructing the same converter; and the failure is invisible twice, once because the exception becomes
a progress `Message` the CLI never prints and once because `RepackAsync` sets `Success` after the phases
without consulting them. Measured directly: 42 bytes in as `TES4`, 42 bytes out as `4SET`, counted as
converted. Recorded **fix-required**, not fixed — the fix is well defined, and the baseline that makes
"unchanged behavior" checkable is what this increment delivers.

**Coverage: 0 tests to 8.** Three run everywhere, five carry the real-asset guard. Two assert the defect
as found and say in their own text that they must be inverted when it is repaired, not deleted. Two
synthetic stand-ins for the retail throw were tried and rejected by measurement — a small PC-format
plugin is silently swapped rather than rejected, and an over-declared record length is tolerated — so
only the real file reproduces it. `RUN_BUCKET_B=1`: **8 passed, 0 failed, 0 skipped** in 1.4 s; without
it, 3 passed and 5 skipped. Full detail in [repacker-baseline.md](repacker-baseline.md).

**Warning drift repaired in the same change.** A clean rebuild surfaced five analyzer warnings in files
this program authored (four CA1859, one S1244) plus two nullable warnings in its own NIF corpus test,
against the pin-bump's recorded "0 warnings from BMT's own code". All seven are cleared; the 47 cases in
the four affected classes pass.

### M2.6 ESP defect repaired, 2026-09-12 - and the frozen baseline proved the fix surgical

All three compounding causes are fixed. `EsmProcessor` now applies the same `IsBigEndian` check
`EsmConvertCommand` always had, so a plugin already in PC byte order is **copied through unchanged**
rather than byte-swapped into console format. A phase that reports failure now reaches
`RepackResult.Success` and `Error`, through a small synchronous observer over the progress stream
every processor already publishes to - `IRepackProcessor`'s signature is untouched.

The retail `update.esp` reaches the converted build **byte-identical to the source**, verified with
`cmp`. Its phase went from emitting no plugin at all to emitting it.

**The 246 MB ESM conversion is byte-identical to its frozen hashes.** The guard sits on the path ESM
and ESP share, so "it only changed ESP" needed evidence rather than reasoning; re-running that phase
against the recorded oracle shows no change. This is exactly what freezing the baseline before
touching the repacker was for.

The `esp` oracle entry is updated because that change is the intended one, and the superseded
capture is retained inside the same artifact under `supersededPhases` with its reason. The two cases
that pinned the defect are **inverted, not deleted**, as their own text required: they now assert the
copy-through and the truthful result while keeping the old behaviour described. `RUN_BUCKET_B=1`:
**8 passed, 0 failed, 0 skipped**. No new warnings in `Core/Repack` or its tests.

### M0.3 export baseline, captured 2026-09-12

The export half of M0.3, for the routes runnable with the corpora and binaries present.

| Route | Outputs | Determinism |
| --- | ---: | --- |
| `NeversoftMultitool rle` over the Spider-Man DC prototype build | 123 PNG | **Verified byte-for-byte** — two full runs produced 123 of 123 identical SHA-256 values |
| `BethesdaMultitool stats` over retail `FalloutNV.esm` (121,666 records) | 1 report | Text-deterministic, **byte-unstable** — see below |

Receipt: `TestOutput/pending-m0-3-baseline/export-baseline-v1.json`, carrying every per-file hash.

**Finding: this application's CLI output encoding is not stable, and it matters for M3.5.**
Four consecutive identical invocations of `BethesdaMultitool.exe stats` produced **5,519 bytes in
CP437 on the first run and 6,641 bytes in UTF-8 on the next three**. The decoded text is identical
in every case; only the encoding of the box-drawing characters differs, and the byte delta is
exactly the one-byte to three-byte expansion. No `Console.OutputEncoding` assignment exists in the
source, so the encoding is inherited and the first invocation after a cold start resolves it
differently from later ones.

M3.5's acceptance is that every command still resolves with an identical exit code and JSON shape,
checked by diffing captured output **byte-for-byte rather than by eye**. That check will report a
spurious difference whenever one side happens to be a cold first run. Three ways out: capture only
from a warmed process, decode to text before hashing, or have the CLI set `Console.OutputEncoding`
explicitly. Only the third makes the property true by construction rather than worked around.

**Limitations.** AweMultitool and OregonTrailViewer have no Release binaries in this pass, so no
export route is captured for them. One route per application is captured, which establishes the
method and the determinism property rather than full export coverage.

### Source-text contract gate, measured 2026-09-12

The M0.3 baseline recorded 19 red source-text contract cases across the two applications that have
them, and concluded that no application had a green suite to gate against. Re-measured now, they do
not reproduce.

| Run | Total | Passed | Skipped | Failed |
| --- | ---: | ---: | ---: | ---: |
| BMT contract subset (`*SourceContractTests`) | 400 | 400 | 0 | **0** |
| NMT contract subset (`*ContractTests`) | 96 | 95 | 1 | **0** |
| NMT full suite | 8,923 | 7,246 | 1,676 | **1** |

NeversoftMultitool's single failure is not a contract case. It is
`CLI.Ps2SceneCommandTests.ExecuteWorldzone_RecognizedPakWithNoExportableMesh_ReturnsFailureWithoutOutput`,
failing `Assert.True` at `Ps2SceneCommandTests.cs:24` — the already-identified defect where the
worldzone command returns exit 1 and reports correctly but no longer creates its output directory.
That is a CLI file-output compatibility decision for the command's owner and is deliberately not
settled by editing the test.

**The improvement's cause is not established here.** The working trees carry uncommitted work that
post-dates the baseline and no pin moved during this session, so the difference is recorded as
measured rather than as a fix claim. BethesdaMultitool's full-suite red count remains unmeasured by
choice: the standing rule forbids an unfiltered run, and the contract subset is what this gate needs.

A per-case inventory now exists at `tests/contract-inventory.json` in both applications: 466 cases
pinning 32,563 source literals, of which **252 are classified cutover-risk** because their file,
class or read sources name a component the migration retires. Those are the cases Phases 3 and 4
must rewrite as part of the increment that breaks them, rather than discovering them one at a time.

## Running BMT's suite without exhausting the machine

**The sanctioned entry point is `tools/validation/bmt-test.ps1`.** It refuses to run without a
filter, defaults `--max-threads` to 4 rather than one per CPU thread, passes
`--minimum-expected-tests` through so a filter matching nothing fails instead of reporting a hollow
success, and writes a JUnit report under the application's `TestOutput/`. Verified behaviour:

| Invocation | Result |
| --- | --- |
| no filter | exit 2, nothing runs |
| `-FilterClass '*Source*Tests'` (wildcard in the middle) | exit 2, nothing runs |
| `-FilterClass '*NoSuchClassXyz' -MinimumExpectedTests 1` | exit 8, "Minimum expected tests policy violation, tests ran 0" |
| `-FilterClass '*SourceContractTests' -MinimumExpectedTests 400` | exit 0, 400 passed |

Two runner facts the wrapper encodes, both learned by hitting them:

- `--filter-class` supports `*` only at the **beginning and/or end** of a filter. A pattern such as
  `*SourceContract*Tests` is rejected, and the runner responds by printing its help text and exiting
  5 — which reads like a crash rather than a bad argument.
- This runner has **no `--report-trx`**. It offers `--report-ctrf`, `--report-junit` and
  `--report-nunit`; the wrapper uses JUnit.

The wrapper lives in the shared repository rather than in BethesdaMultitool because that
repository's `.gitignore` deliberately ignores `tools/*` and `tools/scripts/*` behind an allow-list
reserved for scripts useful to the wider modding community, with repository development tooling
explicitly kept untracked. Placing it here keeps it versioned and reproducible. It resolves the
application checkout as a sibling by default and accepts `-Repo` otherwise.


**Do not run `BethesdaMultitool.Tests.exe` unfiltered on this machine.** Its runner parallelizes
by collection at one thread per CPU thread by default, and the retail-asset tests each build a
full `FalloutNV.esm` pipeline, so concurrent collections multiply a large working set. Repeated
unfiltered runs during this checkpoint starved the machine of RAM badly enough to take the session
down with it. A single unfiltered run also costs 25-60 minutes, so the cost is paid twice.

Two habits replace it:

- **Validate with `--filter-class`.** A targeted class runs in seconds to a couple of minutes and
  is the right gate for a change whose blast radius is known. Nearly every finding recorded above
  was reached this way; the unfiltered runs mostly confirmed what the filtered ones already said.
- **When an unfiltered run is genuinely needed** — a change touching shared parsing, where the
  blast radius is the point — cap concurrency with `--max-threads`. The runner accepts an integer,
  a `Nx` CPU multiple, `default`, or `unlimited`. Something like `--max-threads 4` keeps the
  retail pipelines from stacking.

`RUN_BUCKET_B=1` is what enables the retail-asset bucket, and is also what makes a run expensive;
the default bucket is far cheaper because those tests skip.

## Shared suites at this checkpoint

Measured 2026-09-11 with `dotnet test Multitool.Shared.slnx -c Release`, all four green:

| Suite | Passed | Skipped |
| --- | ---: | ---: |
| `Slfx77.Multitool.WinUI.Tests` | 85 | 0 |
| `Slfx77.Multitool.Core.Tests` | 356 | 1 |
| `Slfx77.Multitool.Media.Tests` | 131 | 0 |
| `Slfx77.Multitool.DevTools.Tests` | 77 | 0 |
| **Total** | **649** | **1** |

The 17 imported SharpGLTF warnings remain and are unchanged. Note that Core and Media are ahead
of the 340/117 figures recorded earlier in this document; nothing in `src/` changed between those
records and this one, so the earlier numbers were stale rather than the code having moved.

## Application checks

| Increment | Executed evidence | Remaining limits |
| --- | --- | --- |
| BMT Explore and actors | Combined Windows build; 107 focused tests; GUI statistics/inventory, level candidates, navigation, recovery-input independence, visible options and same-path/empty thumbnail refresh | Seeded inventory, rendered equipment parity and full map/recovery/corpus matrix |
| BMT generated inventory and FaceGen | 77 Windows actor/path tests, real Boone generated/empty equipment GLBs, 17 TRI and 11 EGM tests, and GUI seed/level/source-reset checks pass; Linux gates pass | Windows bundle also passes 46 CLI checks and two full actor GUI runs; EGM CLI/render adoption and immersive playback remain open |
| BMT dialogue/sidecars | Real FNV audio export, native play/pause/seek, repeated lookup and source replacement release; exact diagram node dimensions/offsets, routes, stale links and scrolling | Complete table-cell styling and other-game bindings |
| BMT LIP | 12 focused tests including independent comparison of 19,405 files; real FO3/FNV CLI samples and malformed-input exits; GUI 124-frame/33-track inspection and frame-30 selection | Actor morph/body playback and audio-clock alignment |
| BMT portable entrypoint | 247 focused Linux tests pass; 46 commands pass through the published Linux binary: existing asset/dialogue/LIP/sidecar checks, seeded inventory and strict TRI; locked restore/publish unchanged | Full corpus/rendering/platform coverage remains open |
| BMT compact navigation `.10` | Final Windows bundle passes eight native navigation/export checks; final Linux source passes 247 focused tests and 46 published commands, with four unchanged locks | Windows application analyzers disabled; Linux retains 70 baseline warnings; complete GUI/game/platform matrix remains open |
| AWT Explore/export | Windows navigation/source/settings and native thumbnail checks; Linux 330 default tests passed, 186 explicitly filtered; 43 focused corpus/workspace tests passed | Full localization, archive families beyond the verified cabinet adapter and all-explicit corpus coverage |
| AWT cabinet Explore | Windows build: zero warnings/errors, 351 default tests passed; 19 focused Windows/Linux tests decode 18,653 records across nine cabinets; GUI selection/filter/image/WAVE/export/source replacement and 14 published Linux CLI checks pass; locked restore unchanged | InstallShield 5/7 only; archive companion-dependent models, maps, scripts and dialogue remain explicitly unsupported |
| AWT dialogue | 16 focused audio tests; GUI clock advance, missing-row disabled playback and refresh cleanup; final Windows build has zero warnings/errors; final Linux eight dialogue tests and published JSON/export/refusal pass | Only verified LCPPC scene layout supported |
| NMT Explore/export | 63 focused Windows/Linux tests; folder/JAR propagation, native textured pigeon preview, published Linux GLB identical to Windows | Analyzer backlog and full game/platform matrix |
| NMT workflow settings | Final combined build: zero errors, 328 existing warnings; final Windows test build: zero errors, 357 existing warnings; all 13 Windows migration tests pass; final Linux phase passes 12 with one explicit Windows registry skip | Broader existing analyzer backlog remains open |
| OTV portable CLI/Explore | Both targets build without warnings/errors; 170 Windows tests pass; Linux 163 pass, seven explicit Windows-font skips; GUI/source/settings and published corpus conversion checks | Additional fonts/platforms and broader GUI matrix |
| OTV compact navigation `.10` | Native checkbox flyout, preserved preview/selection, owned picker actions and final 800×520 layout pass; Linux 163 tests pass with seven explicit skips, 421 resources convert and explicit-DLS MIDI renders; app/test locks unchanged | Earlier and final presentation-only binary boundaries recorded; minimum-OS and broader GUI/platform coverage remain open |

AWT and OTV also passed [published Windows executable checks](windows-publish-awt-otv.md),
including startup, native-pane navigation, dialogue playback, and CLI JSON routing.
Both self-contained publishes completed without warnings or errors.
[BMT and NMT published Windows checks](windows-publish-nmt-bmt.md) also passed,
including source/navigation, recovery-input separation, native dialogue transport,
LIP/sidecar inspection and unchanged NMT GLB export. All owned processes exited. The subsequent [actor/FaceGen Windows bundle](windows-publish-bmt-actors.md) also passes its focused published CLI/GUI gates, with the initial unsuccessful GUI attempt retained explicitly.

BMT's combined Windows build disabled application analyzers and shader-pack
regeneration. Its zero warnings are compilation/behavior evidence, not a globally
clean analyzer result. Focused suites overlap and their counts must not be summed
as distinct coverage.

BMT and NMT document development acceptance in `docs/shared-explore-adoption.md`.
AWT and OTV use `docs/modernization.md`. BMT's supported LIP revision, fixtures and
limitations are in `docs/formats/lip-fo3-fnv.md`. Stable-release claims remain separate.

## Published Linux execution

[The Linux report](linux-validation.md) records commands and source/package/input/
output hashes. Ubuntu under WSL uses isolated .NET SDK 10.0.400. Source-only archives
exclude corpora and build outputs and include required captured submodule source.
All builds acquire the machine-wide compiler mutex. The runner executes an
immutable hashed script copy, preventing later edits from changing active jobs.

| Published application | Executed processing |
| --- | --- |
| OTV | 521 managed-PE resources scanned, 421 successful conversions, explicit-DLS MIDI rendered to stereo 44,100 Hz WAVE with 2,015,998 frames |
| AWT `.4` | 141-mesh GLB, 47 PNGs, 26 dialogue rows and mono 22,050 Hz WAVE with 87,455 frames |
| NMT `.3` | 12,248-byte GLB with 45 triangles, one material and one embedded image; byte-identical to Windows |
| BMT `.4` | 17 synthetic CLI commands verify archive selections/export, source-relative voice identity, strict LIP and XML-sidecar behavior |

These execute self-contained published binaries. Later increments require their
own checks. No macOS host has been validated in this pass.

## Quality and provenance

The current shared inventory contains 373 authored callables across ten evaluated
project/framework combinations, with zero XML-documentation or partial-declaration
audit findings. Every inventoried source file hash was verified against the current
checkout before generating the graph: 1,443 nodes and 4,691 edges, with all four SVG
projections parsed. Baseline application inventories and exclusions remain in
[the DevTools report](../src/Slfx77.Multitool.DevTools/BASELINE.md). Project/package
and symbol/call artifacts retain explicit unresolved and runtime-dispatch edges.

Individual source-derived complexity reviews cover all 373 current shared
callables, including maintained C# tools and tests. Four historical identities
remain marked removed. The full review check passes with no missing or stale
reviews. The corrected standalone neutral consumer prompted a fresh semantic
inventory and graph; every source file hash was verified. Inventory SHA-256 is
`cbb2e00842d22ea92cf21f1e166b710c5f66bf96272d4e94bb08a5de8aacb2ca`.
Merged reviews, graph projections, hashes and the successful receipt are under
`TestOutput/pending-navigation/shared-quality-v10-consumer-fixed/`. Changes
invalidate affected reviews. Application-wide review coverage and other M6 gates
remain outstanding.
At the earlier .6 checkpoint, ReSharper 2026.2.1 CleanupCode completed and its diff
was reviewed. That InspectCode run reports zero errors, 36 warnings with [member-specific decisions](inspection-exceptions.md),
and 62 informational notes retained for follow-up. Independent shared types were manually extracted
into matching files. No GUI Extract Types action is claimed.

Pinned PMD 7.27.0 CPD scanned 54 shared C# inputs at a 100-token threshold but
reported five raw-string lexer skips. This is not complete duplicate coverage.
Installed Visual Studio is Community, so Enterprise clone analysis was not run.
Full application Roslyn/Sonar, documentation and complexity backlogs remain open.

[The dependency/license inventory](dependency-licenses.md) covers 19 lock files,
104 package versions and 24 declarations requiring further review. Only new
original shared code receives 0BSD; existing/imported terms remain intact.
Complete ownership and distribution review remains pending.

All four accepted application increments are integrated with conflict checks and
preservation backups listed in [the program ledger](program.md). Original OTV Git
metadata remains untouched; recovery applies only to its copied checkout. New
increments remain in isolated checkouts until their acceptance checks pass.
No public package or application release occurred.
