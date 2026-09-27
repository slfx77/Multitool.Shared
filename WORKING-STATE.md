# Current implementation work

Updated September 27, 2026. The completion program remains incomplete. All six milestones,
original requirement identifiers and TB1–TB6 remain in scope. AWE is the active
application; Neversoft, Bethesda and Oregon Trail retain their pinned checkpoints.

Foundation resumed September 27. Bethesda's takeover integrated the property WIP
and subsequent animation/material fixes into canonical Shared **9c2e84f**.
Foundation owns AWE adoption and current-state documentation; Bethesda retains
billboard phase 2. Current coordination is in [INTER-SESSION.md](INTER-SESSION.md).

## Tracked plan

- [Consolidated handoff — September 22, 2026](docs/foundation-handoff-2026-09-22.md): current checkouts, completed slices, outstanding work, original inputs and later support tasks.
- [Completion program](docs/completion-program-2026-09-12.md)
- [Serial application migration and accepted revisions](docs/serial-application-migration.md)
- [Application workflow checklists](docs/application-migration-workflows.md)
- [Shared component ledger](docs/shared-foundation.md)
- [Thumbnail and waveform additions](docs/browser-thumbnail-waveform-scope.md)
- [Accepted model-export design and ownership](docs/model-export-coordination.md): R1–R24, shared root rename, independent writers and `mesh`; source/writer contracts, bounded Processing, batch execution, inspection and formatting verified at the scoped checkpoints; GLB prerequisites verified, complete writers and application gates incomplete.

Migrate AWE → Neversoft → Bethesda → Oregon Trail. Shared implementation,
consumer integration and release acceptance remain separate states. Bethesda is
the rendering reference; AWE is the visual reference for native WinUI controls.
The earlier parallel Bethesda work remains preserved; all original milestones
and acceptance requirements remain active.

## Execution status

**Current preview checkpoint — AWE 7f0a575, runtime 2d51fbf, unchanged Shared b2ccb51:**
Archive and Files full-size ordinary-image previews execute Shared's bounded
first-frame decoder with cancellable metadata/pixel reads and the caller's area
limit. DDS remains an AWE adapter with cancellable parsing. Unknown-image probes
retire before native media preparation; source-byte limits and exports are unchanged.
Runtime file: `Core/Operations/ArchivePreviewOperation.cs`; regressions:
`ArchiveImagePreviewTests.cs`; details: AWE `docs/bounded-image-thumbnails.md`.
`ArchiveImagePreviewAweBuild02` passes portable Release (14 existing warnings,
no changed-file diagnostic); `ArchiveImagePreviewAweTests02` passes all 25 cases.
Both used default 4 GiB admission; the build reused restore assets. The initial
run's two new warnings were repaired. AWE is clean; files released, handles terminal.
No new GUI build or interaction is claimed. The preceding ordinary AWE launch
succeeded, but the folder-picker check was stopped with Escape; that workflow
acceptance remains open. Next: remaining AWE workflow/processing integration and
native acceptance when desktop work resumes. The full program remains unfinished.

**Current AWE checkpoint — f56d000; tested source 23cab48, runtime 2293dc3, pin b2ccb51:**
Shared owns bounded first-frame ordinary-image decoding; AWE loose and archive
thumbnails execute it, retaining only DDS/OmCv interpretation in their adapters.
The loose cached, uncached and large encoded-file paths all enforce source/output
pixel bounds and cancellation. Its v2 recipe invalidates older thumbnails without
changing the 512 MiB disk budget. Source streams retain ownership and position.

Shared Release and **35 focused decoder/fitter checks pass** at **b2ccb51**
(102 existing warnings, no new-file diagnostic). AWE portable Release at **23cab48**
passes with 14 existing warnings, no changed-file diagnostic; Windows GUI Release
passes with zero warnings/errors (**compiled, not launched**). At **2293dc3**,
67 of 68 scoped cases pass, including every selected thumbnail/sequential-reader
case; the new export fixture's filename-order assumption was corrected at **efa0dd1**.
That follow-up passes 21 of 22, with only GLB conversion stopped by its real memory
gate. After memory recovered, **all three actual GLB/package cabinet cases pass**
at **23cab48**, without overrides. Successful outputs, duplicate occurrence identity,
geometry, material-bound pixels, source reuse and per-item failure are checked.
These counts overlap and retain their actual source scopes.

Receipts: `FirstFrameSharedBuild02/Tests02`, `FirstFrameAweBuild04`,
`FirstFrameAweTests01/02/03`, `FirstFrameAweGui01`, under the existing
`TestOutput/archive-waveform-20260914/`. Initial build diagnostics and the corrected
fixture/memory outcomes remain in AWE `docs/bounded-image-thumbnails.md` and
`docs/streamed-model-textures.md`. Builds reuse existing restore assets. All handles
are terminal and Foundation files are released. AWE is clean; no new worktrees,
backups or corpus copies were created. Next is actual AWE native workflow interaction
and the remaining domain/operation checklist. Clean restore/publish, broader corpus,
other platforms, quality coverage and the full six milestones/TB1–TB6 remain open.

**Previous AWE implementation — bf67a08, main checkout 10d531b, unchanged Shared f5db6e9:** registered
Granny sibling streaming is committed at **716063e**. Registered OMT readers now
also accept known-length sequential archive inputs at **5565e0a**, through the
existing Shared temporary-file staging and original read context. Seekable paths,
shape/source identity, native detail, full-source hashes and caller ownership stay
intact. Unknown-length sequential OMT input is explicitly unsupported.

**Verification:** `GrannyCompanionStreamAweBuild04` passes portable Release at
**bf67a08 / f5db6e9** (14 existing warnings, zero errors, no changed-file warning).
The final hashing/retirement correction passes **53 companion/source-reader cases**
in `GrannyCompanionStreamAweTests03`. Before that narrow correction, **143 broader
Granny/OMT/model-workflow cases pass** at **d51ff35**, with two explicit cases
excluded in Tests02. This includes the actual Shared inspection operation over
compressed/uncompressed duplicate cabinet records and twelve direct sequential
OMT cases. `GrannyCompanionStreamAweGui01` passes at **bf67a08** with zero warnings
and errors (compiled, not launched). All handles are terminal; no files remain
under active Foundation editing. AWE's checkout is clean. The scoped implementation
and tests are complete; broader application/corpus, native interaction, clean
restore/publish and other-platform acceptance remain open. Next is AWE's remaining
archive-backed model workflow acceptance and browser/domain/operation checklist.

Initial evidence remains: Build01 never compiled because memory admission failed;
Tests01 passed 140, failed three fixture assumptions, and excluded two explicit
cases. **d51ff35** supplies conversion units and preserves OMT's existing duplicate
ID suffix policy in those fixtures. **bf67a08** waits safely on the hashing
ValueTask and resolves the remaining changed-file diagnostics without changing
selection rules. No new copies, worktrees or backup generations were created.

**Previous verified AWE checkpoint:** **0c6adb7** pins Shared runtime
**f5db6e9d75b6d3c8c3f5187ef424847e47c8998f**, including takeover **9c2e84f** and
three narrow diagnostic/cancellation repairs. Initial AWE **b19149d / 9c2e84f**
passed portable Release (51 warnings) and **227 focused cases**. Four diagnostics
from takeover files are repaired at **f5db6e9**; its Shared Blender build passes
(8 recorded warnings, zero errors) and **116 affected display/package/clock/
property cases pass** at documentation checkpoint **0e69a1a**.

AWE **6d3f5fe** removes the unused byte-array waveform adapter and moves its loop
sample-order regression to the production Shared file-backed decoder. Final
portable Release passes (37 warnings, zero errors) and **256 focused model/export/
CLI/Granny/PCM-file cases pass** at **0c6adb7**. Windows GUI Release passes with zero warnings/errors (compiled, not launched).
AWE main is **c094698**; all build/test handles are terminal.
Receipts: `TakeoverAweBuild02`, `TakeoverAweTests02`, `TakeoverAweGui01` under the
existing `TestOutput/archive-waveform-20260914` directory. The Shared cleanup
receipts are `TakeoverCleanupBlenderBuild01` / `TakeoverCleanupBlenderTests01`.
Shared's remaining warnings include five existing source-generator warnings,
two test assertion-order warnings and cached NuGet vulnerability-fetch failure;
none occurs in the three repaired files.
No BMT pin changes or edits to Bethesda's phase-2 billboard scope.

**Preserved work is integrated:** **c3ffc93** captured the property WIP unchanged;
**d645136 / add3684** completed it. Later commits add Squad lowering, clock fixes,
custom normals/readback, skins, billboards phase 1 and display-space blending.
Takeover evidence is in the Bethesda mailbox section. The September 26
[WIP handoff](docs/blender-property-animation-wip-20260926.md) is historical.
AWE adoption checks at that pin passed as recorded above; preceding results below
retain their original source scope. The newer September 27 owner rulings assign
Bethesda clock Part B (tau 2^-11 s), signed-lane allowance (2^-11 of rest extent)
and route-dependent PREMUL implementation. D1 additive set B is owner-confirmed (September 27); Bethesda tracks the wording change on `bethesda/d1-confirmed-v1` at `4c657da`, pending its next verified merge. All six
milestones and TB1–TB6 remain active.

**Previous verified Shared matrix-clock source — f94ecde:** signed source windows and
mixed-segment retiming now preserve all matrix policies through composed clocks.
Bounded native tangent conversion shares the existing precision allowance. The
Blender importer retains adjacent boundary keys and explicit handles. **541 Blender
+ 57 Core + 688 GLB/glTF cases pass**. Actual Blender save/reopen checks **30 matrix
poses**; prior native matrix/numeric-clock regressions pass. Maximum observed local
matrix error is 0.000000357627869. [Scope and retained failures](docs/blender-native-animation.md).

**Previous verified AWE adoption — 05adb60, pin f94ecde:** portable Release passes with
47 existing warnings, **227 focused model/CLI/Granny cases pass**, and Windows GUI
Release passes with zero warnings/errors (compiled, not launched). Main is
**cb98089**. Receipts: `MatrixClockAweBuild01`, `MatrixClockAweTests01`,
`MatrixClockAweGui01`. Application runtime remains fa19b8b. All handles are terminal.
Bethesda's stopped checkout, branch and pin are unchanged.

**Previous verified files:** committed Core `SceneMatrixComponentConversion`, shared clock
conversion/segment policies, Blender matrix-clock/native precision helpers and
`Python/import_model.py`, with matching source and saved-file regressions. Framework
changes are in canonical Shared, not consumer submodules. Source and consumer adoption are committed; all checks are terminal. Remaining implementation includes Squad/property bindings and the
full existing program; this is not complete application or release acceptance.

**Preceding numeric-clock Shared source — 1f8a898, corrections 5235a18 / fa6576e:** GLB and
Blender now execute one Core clock-retiming kernel. Native Blender transforms,
Euler axes and morphs use explicit playback windows, retained clock metadata and
raw quaternion components. Prior interpolation error and clock error share one
allowance; nested Float32 maps and exact STEP boundaries remain intact.
**514 Blender + 39 Core + 688 GLB/glTF cases** pass. Actual Blender save/reopen
checks **36 poses**, with maximum observed rotation error 0.000062038274 degrees.
[Scope, failed first expectations and receipts](docs/blender-native-animation.md).

**Preceding AWE adoption — 141463a, pin fa6576e:** portable Release passes with
47 existing warnings and **227 focused model/CLI/Granny cases** pass. Windows GUI
Release passes with zero warnings/errors (compiled, not launched). Main is
**a865c13**. Receipts: `SharedClockAweBuild01`, `SharedClockAweTests01`,
`SharedClockAweGui01`. Application runtime remains fa19b8b. All
framework edits are in canonical Shared; the AWE main checkout adopts its exact
commit. Shared synthetic fixtures are not new application-reader/corpus evidence.

**Preceding Gamebryo Shared source — 230fd5f, test repair 3fd9525:** native Blender export
now derives source-signed Gamebryo counter-warp curves from Shared's measured
analytic controls. Continuous admission includes source Float32 evaluation and
coefficient conversion; original signs, keys and nonunit keyed fallbacks are
preserved. **504 Blender + 70 Core cases** pass. Actual save/reopen compares
**36 poses**, with maximum observed rotation error 0.0000879013769 degrees.
[Scope and receipts](docs/blender-native-animation.md). All source files are committed.

**Preceding Gamebryo AWE adoption — 554299e, pin 3fd9525:** portable Release passes with
47 existing warnings and **227 focused model/CLI/Granny cases** pass. Windows GUI
Release passes with zero warnings/errors (compiled, not launched). All handles
are terminal. Main is **e6e520f**. Receipts: `BlenderGamebryoAweBuild01`,
`BlenderGamebryoAweTests01`, `BlenderGamebryoAweGui01`. Application runtime remains fa19b8b. Shared
synthetic fixtures establish writer behavior, not new application-reader/corpus
coverage. Squad, controller clocks, property tracks and broader migration/release
acceptance remain open. Bethesda's paused checkout and other consumer pins remain
preserved.

**Preceding Shared source — 4aac875 (initial 9358706):** native Blender export now
retains cubic/Hermite quaternion component curves, source signs and authored
tangents. Shared interval admission and the existing tangent converter provide
bounded normalization/derivative conversion; document unit-key and TBC-rejection
rules remain unchanged. **499 portable Blender + 65 focused Core cases** pass.
Actual save/reopen compares **36 poses** across clips 0→1→0, with measured maxima
0.0000606600017 degrees and 0.00000166893005 source-unit vertex components.
[Scope, limitations and first-run corrections](docs/blender-native-animation.md).

**Preceding AWE adoption — 873b8c7, pin 4aac875:** portable Release passes with
47 existing warnings; **227 focused model/CLI/Granny cases** pass. Windows GUI
Release passes with zero warnings/errors (compiled, not launched). All handles are
terminal. Receipts: `BlenderPolynomialAweBuild01`, `BlenderPolynomialAweTests01`,
`BlenderPolynomialAweGui01`. Main is **6d045f7**. Application runtime remains fa19b8b. This is writer
adoption, not additional reader/private-corpus coverage. Gamebryo/Squad, controller
clocks, property channels and broader native/GUI/platform/release gates remain
open. Other consumer pins and Bethesda's paused worktree are preserved.

**Preceding animated point implementation — 9e3153f, repaired c092531:** native
Blender skins now retain source point welding with complete ordered influences,
position/morph correspondence and independent corner seams. Conflicting deformation
refuses before legacy clip classification. The format catalog's obsolete static-only
animation description is corrected. **480 portable Blender + 37 Python cases** pass;
actual save/reopen preserves five used points from seven split vertices, UV seams,
skin groups and 42 source-pose comparisons. [Scope/receipts](docs/blender-native-animation.md).
All implementation is committed in canonical Shared; no source files are in flight.

**Preceding AWE adoption — f74b871, pin c092531:** portable Release passes
(47 existing warnings), and **227 focused model/CLI/Granny cases** pass. Windows
GUI Release passes (zero warnings/errors), compiled but not launched. All handles
are terminal. Receipts: `BlenderPointAweBuild01`,
`BlenderPointAweTests01`, `BlenderPointAweGui01`. Source runtime remains fa19b8b;
the shared synthetic point-skin fixture does not establish application-reader or
private-corpus coverage. Other consumers and Bethesda's paused checkout/pin remain
preserved. Existing restore assets/default 4 GiB admission are used.

**Preceding B-spline implementation — 7a366a9, test-helper repair a2f28c1:** Core
owns the numeric span/timeline converter used by GLB and Blender. Native Blender
now retains transform, Euler-axis and morph splines, including raw quaternion
amplitudes/signs with bounded normalization admission. **471 Blender + 30 Python
+ 8 Core + 299 affected Media cases** pass. Actual Blender save/reopen passes
21 spline poses and clip restoration. Source descriptors and bounded payload
limits remain enforced. See [scope and receipts](docs/blender-native-animation.md).
All implementation is committed in canonical Shared; no source files are in flight.

**Preceding AWE adoption — 5b5997b, pin a2f28c1:** portable Release passes
(47 existing warnings), **227 focused model/CLI/Granny cases** pass, and Windows
GUI Release passes (zero warnings/errors), compiled but not launched. Receipts:
`BlenderSplineAweBuild01`, `BlenderSplineAweTests01`, `BlenderSplineAweGui01`.
This adopts the shared writer; AWE's Granny reader does not yet produce spline
channels. Application runtime remains fa19b8b. All handles are terminal;
existing restore assets/default 4 GiB admission were used. Other consumers and
Bethesda's paused worktree/pin remain preserved.

**Preceding Shared runtime — 5cce42f, repaired checkpoint 7f0ad6d:** native Blender
animation now retains full affine inverse binds, scaled and matrix-only joints,
full local-matrix channels and post-transform bases. Shared's five-policy matrix
converter preserves original knot selectors within the declared playback window.
Every animated owner receives explicit rest actions in every clip. A linked-mesh
vertex-group duplication found by saved-file tests is repaired. Files:
`SceneMatrixComponentConversion`, `BlendAnimation*`, package mapping, importer and
focused tests. All source is committed in canonical Shared and released. See
[native Blender animation scope](docs/blender-native-animation.md).

**Verified:** Blender Release; **456 portable Blender cases**, **27 Python importer
cases** and **12 Core matrix cases** pass. Actual Blender 5.1 save/reopen passes
full matrix/RNA composition and clip restoration (25 samples, 50 mesh evaluations),
three affine fixtures (16 evaluated meshes each), and preceding numeric/quaternion
cases. The first affine run's duplicate-group failures remain historical; unchanged
affine checks pass after repair. Receipts: `BlenderAffineBuild01/02`,
`BlenderAffineTests01`, `BlenderAffineHeadless01/02`,
`BlenderAffineCoreBuild01/CoreTests01`. Core's coefficient certificate does not
claim bitwise native evaluation or an arbitrary world-position error bound.

**Preceding AWE adoption — d8e51d3, main 22d2a33, pin 7f0ad6d:** portable Release
passes (47 existing warnings), **227 model/CLI/Granny cases** pass, and the new
registered Granny reader/conversion test **d14be8a** passes actual Blender
save/reopen at seven times with exact companion identity/provenance and retained
input ownership. Windows GUI Release passes (zero warnings/errors), compiled but
not launched. Receipts: `BlenderAffineAweBuild01`, `BlenderAffineAweTests01`,
`BlenderAffineAweHeadless01`, `BlenderAffineAweGui01`. All handles are terminal.
Existing restore assets and default 4 GiB admission were used. Application
runtime source remains fa19b8b. Other consumers and Bethesda's paused worktree/pin
remain preserved. No public push, backup, new checkout or application GUI input.

**Next implementation:** richer Blender quaternion/Squad and controller clocks, broader skin weights, property tracks and remaining native fidelity. Broader
reader/private-corpus and viewport acceptance remain open. All six milestones and
TB1–TB6 remain active; this is not complete Blender or application migration.

**Preceding quaternion checkpoint:** Shared **005a4a8 / 9d1b9f0**, AWE
**9184a68 / 6b1d844**, retains its 443 portable Blender, 12 Python, 11 Core,
207 AWE model/CLI cases and portable/Windows Release receipts in the scope record.
Its rigid/unit-scale admission profile is superseded by the affine implementation.

**Preceding numeric checkpoint:** Shared **7f3935d / cad5178**, verified
**80f3a8c**, and AWE **406e2df / b1bcd1c** retain their historical checks in
`docs/blender-native-animation.md`. Core Hermite/TBC conversion, independent Euler
axes, morphs, inactive actions and original metadata remain included.

**Prior Euler runtime — c2910b7, verified checkpoint 52aa148:** the GLB writer
now lowers independent Euler XYZ axes into bounded quaternion channels, retaining
full windings, signed source times until clock conversion, rest TRS components,
original node/clip identities and axis metadata. Files: `ModelGltfEuler*`, shared
numeric packing/curve metadata, clock/precision, admission and channel integration,
plus actual GLB regression tests. All files are released.
See [Euler scope and runtime premise](docs/scene-euler-export.md).

**Verified:** `EulerExportBuild02` passes Media Release (102 warnings, zero errors,
no changed-file warning), and `EulerExportTests02` passes **635 Models/SharpGLTF
cases**, zero failures/skips. The first test run identified signed source-time
packing and oracle-coordinate preparation issues; the passing checkpoint includes
their corrections. The continuous rotation bound explicitly qualifies its MathF
error premise; broader runtime/platform qualification remains open.

AWE adoption **0dec9df**, main **d72a9e2**, pins **52aa148**. Portable Release passes
(47 warnings), **1,567 selected cases pass** (132 explicit corpus cases excluded),
and Windows GUI Release passes (zero warnings/errors). Receipts:
`EulerExportAweBuild01`, `EulerExportAweTests01`, `EulerExportAweGui01`.
All handles are terminal. Existing restore assets and default 4 GiB admission were
used. No GUI input, GPU capture, publication, backup or new checkout occurred.

**Earlier remaining scope (carried forward):** Gamebryo Squad and richer Blender integration, remaining
coupled material/visibility conversions, native source programs and actual reader/
GUI/corpus fidelity. Varying STEP mixed with continuous Euler axes still refuses
where one quaternion sampler cannot retain both. Prior material runtime
**bc54406 / cb02e3b**, native **633e89f / bdefa60** and scalar/spline export remain
included; their receipts retain their original source scopes in the linked records.
Bethesda's branch, worktree, pending handoff/license edits and pin stay preserved
while Foundation is the sole active project session. All six milestones and
TB1–TB6 remain active.

**Prior takeover / SA1 and raster checkpoint:** the owner confirmed that Bethesda is
stopped due to its usage limit and Foundation is the sole active project session.
Foundation completed the current SA1 repair and owns remaining Shared animation
integration. Bethesda's worktree, branch and BMT pin remain preserved.

- Canonical Shared: **b288b59** completes the current SA1 precision repair.
  Release Media compilation passes with 101 existing warnings and zero errors;
  **444/444 Models cases pass**, no skips. Receipts: `ClockCurveRepairBuild05`
  and `ClockCurveRepairTests03`. Exact cycle cells, STEP transitions, reached
  curve bounds and prior tangent/spline/Gamebryo error share the declared allowance.
  Dense original serialized-playback cases and all added regressions pass.
  Matrix clocks and broader consumer/source fidelity remain outside this receipt;
  see [clock lowering](docs/scene-animation-clock-lowering.md).
- Main AWE: **2c9ec3d**, runtime **fa19b8b**, Shared pin **b288b59**.
  `SceneCompositor.cs` captures immutable source-alpha coverage;
  `SceneRasterCoverageCache.cs` deduplicates it within 16 MiB;
  `SceneMapPresentation.cs` delegates picking to Shared with original identities.
  Portable Release passes (24 existing warnings); **1,450 selected cases pass**,
  132 explicit corpus cases excluded. Windows GUI Release passes with **zero
  warnings and errors**. Receipts: `RasterMapAweBuild02`, `RasterMapAweTests01`,
  `RasterMapAweGui01`. Eight new actual-TGA adapter cases executed. Main AWE is
  committed and clean. See AWE `docs/scene-map-raster-inspection.md`.
- Next acceptance: actual native Scenes picking/lifecycle interaction remains open
  after the earlier desktop cancellation. No desktop input was sent. Clean
  restore/publish, excluded corpus/platform checks and remaining AWE workflows
  remain open. Foundation also retains the unfinished SA3–SA6 Shared animation
  work formerly assigned to Bethesda; its preserved application pin is unchanged.
  All build/test handles from this slice are terminal. No publication occurred.
- Prior AWE texture work: **a498a4c / dacc231** streams OMT metadata and selected
  canvas reads, fingerprints consumed bytes and separates container cache identities.
  Its previously completed checks remain tied to that source, as recorded below.

**AWE verification completed:** Files/Scripts portable Release and **171/171**
selected tests pass at **eb5e551 / dacc231**. Texture streaming portable Release
passes with 24 existing warnings at **74b8c65**, and **65 focused tests pass**
(six explicit cases excluded). Three selected real-corpus material/portrait tests
also pass against that binary. Windows GUI Release at **92822ef** passes with
**zero warnings and errors**, including the Scripts cancellation cleanup and all
new Windows token forwarding. Documentation checkpoint **a498a4c** records scope.
Receipts are the terminal `LooseFilesAwe*` and `StreamedTexturesAwe*` runs under
`TestOutput/archive-waveform-20260914/`. The three broader GrannyModelLoader
corpus cases, native interaction and restore/publish acceptance remain open.
Checks used the default 4 GiB gate, isolated compilation, one node and unchanged
restore assets. No desktop input or consumer pin change occurred.

**Historical SA1 delivery evidence:** `90fad2e`'s 398-case receipt did not cover
wider-unused-range and descending-Loop defects in [the boundary receipt](docs/validation/sa1-precision-boundaries-20260925.json).
The correction preserves those assertions. Intermediate canonical runs exposed
terminal-key collisions, duplicate refusal rows and an overly loose spherical-speed
bound; those are repaired in the current 444-case passing checkpoint.

## Historical checkpoints

The entries below describe their named sources and conditions. Current ownership,
pins, verification and next work are in Execution status above; old pending/active
statements below do not supersede that status.

**Current Shared implementation — raster map picking:** runtime **1b7a4a9**
adds `Core/Maps/MapRasterCoverage`, `RasterPixelCoverage`,
`MapRasterInspectionPlacement` and `MapRasterInspection`, plus the additive
`InspectionHitKind.RasterPixel` and shared localized captions. This is actual
portable coverage/picking implementation behind existing map inspection
contracts. It retains two-bit immutable masks, stable occurrences, front-to-back
alpha/occlusion, clipping, explicit tolerance/bounds fallbacks and bounded
result/mask storage. Repeated fragments upgrade bounds to exact evidence.
See [raster map inspection](docs/raster-map-inspection.md).

**Scoped validation now passes at `1f0cab1`:** `RasterInspectionCoreBuild02`
completes Release compilation with 66 warnings and zero errors, and
`RasterInspectionCoreTests01` passes **96/96**, no skips, including all 29 new
raster cases plus existing inspection, map and rasterized-triangle provenance
checks. Twenty-two new `xUnit1051` diagnostics were test-cancellation forwarding,
not runtime diagnostics. **1612abe** forwards the test token without changing
expected results or runtime code. Its rebuild `RasterInspectionCoreBuild03`
timed out at default 4 GiB admission before compilation; warning-clean status
for that test-source cleanup remains unverified. The earlier Build01 timeout is
historical. All receipts are under `TestOutput/archive-waveform-20260914/`.

**Earlier build-admission block:** AWE `ScriptContentsAweTests02` at
**8c55afd / dacc231** also timed out before execution. The same memory condition
recurred across three consecutive goal turns, with 3.66 GiB free at that point.
The later SA1 boundary probe above passed admission; subsequent AWE checks
again timed out as recorded above. All build/test handles are terminal. The gate subsequently admitted the current AWE checks above. No default, override, consumer pin or source ownership
changed. AWE GUI compilation and actual interaction remain pending. The broader
six-milestone program is incomplete, not replaced by these passing Core checks.

The Shared test-only cleanup rebuild and source-alpha coverage adoption in actual
AWE Scenes remain pending behind the current AWE checks and separate SA1 pin hold. The source implementation,
consumer integration and native acceptance remain separate. All touched files
are committed/released; no desktop interaction occurred.

**Preceding AWE checkpoint — original script contents:** main **8c55afd**, runtime
**d17a7e4**, unchanged Shared pin **dacc231**. `App/Tabs/ScriptsTab.Contents.cs`,
the existing Scripts XAML/code-behind, `Core/Browsing/ScriptContentSource.cs`,
en-US strings and `ScriptContentSourceTests.cs` are committed in the main AWE
checkout. The Contents panel reuses Shared's bounded native text/hex inspector;
same-file items and filtering retain its page/search, while hidden reads and
replaced sources cancel. Original bytes remain distinct from decoded Details;
folder leases preserve ownership, not historical file contents. No Shared
runtime/API or consumer pin changed. See AWE `docs/scripts-export-workflow.md`.

Portable Release passes at **d17a7e4** with **24 existing warnings, zero errors**
and no changed-file diagnostic (`ScriptContentsAweBuild01`). The selected new
and existing Scripts tests did **not execute**: `ScriptContentsAweTests01` timed
out at default 4 GiB admission, with approximately 3 GiB free. Windows GUI
compilation was not launched into that shortage and remains pending. Ten new
cases cover original bytes, duplicate paths, bounded pages/search, cancellation
and failed-admission ownership; their passage is not claimed. Receipts are under
`TestOutput/archive-waveform-20260914/`. The portable build used unchanged
restore assets, isolated compilation and one node. All handles are terminal;
AWE is clean and its changed files are released. No desktop interaction occurred.
Next: the selected Scripts tests and Windows GUI compile, followed by actual
Contents lifecycle/keyboard/localization interaction when authorized.

**AWE disc Explore implementation:** main **237288e**, runtime **0c2c5a6**
(feature **501fe76**),
unchanged Shared pin **dacc231**. ISO/BIN/IMG/CUE sources now use the existing
archive browser, source leases, previews and export jobs. The source adapter
preserves ordinal identities, collision-safe destinations, selected CUE/track
identity and logical-sector metadata. Portable Release passes with 24 warnings,
zero errors and no changed-file diagnostic; **85/85** focused cases pass, including
19 new adapter/CLI/details cases. Receipts: `DiscExploreAweBuild02` and `Tests02`
under `TestOutput/archive-waveform-20260914/`. The first run's new pseudo-display
expectation failed (84/85); **0c2c5a6** corrects it and five new analyzer findings.
Existing tests and source behavior were not relaxed. Windows GUI Release also passes with **zero warnings and zero errors**
(`DiscExploreAweGui01`). Builds used existing restore assets and unchanged
dependency inputs; this is not a clean restore/publish claim. Default 4 GiB
admission, isolated compilation and one node retained. All handles are terminal;
no check is live. Actual disc interaction, private corpus and release acceptance
remain open. No source files remain uncommitted or in flight in AWE.

The earlier native desktop run observed startup, then the owner pressed Escape
before fixture selection. Its lease is released; interaction acceptance remains
open and no further desktop input is being sent. Shared changes remain canonical,
and no consumer pin was advanced for the pending animation work.

**Active Shared integration — SA1:** Bethesda's animation-clock delivery
**51ef128** is merged in canonical main at **88303fa**. Integration review found
an incorrect terminal pose when an inner Loop wraps as an outer Clamp starts
holding, plus quadratic hold trimming. **5280d37** fixes the terminal mapping,
uses linear-time range removal, and adds cancellation through trimming/output
materialization; four terminal-pose and eight key-list regression cases were
added. At **77e583a**, Release compilation passes (101 warnings, zero errors;
none in the changed clock files). The Models run passes **392/394**, including
all twelve repair cases; only the two precision regressions below fail.

**Remaining precision defect:** composing unrounded affine pieces omits the
Float32 rounding between Core's two `Map` calls. The large-origin reproduction
and two required regression cases are at **74dbe96** in
`ModelGltfClockPrecisionTests`; the current implementation does not satisfy them.
See [clock lowering and the integration gap](docs/scene-animation-clock-lowering.md).
Bethesda retains this SA1 repair; Foundation's touched clock/test files are
released. Consumer adoption is held, and all application pins remain unchanged.

`ClockIntegrationMediaBuild02` and `ClockIntegrationMediaTests01` record that
scoped result at **77e583a**. The earlier `Build01` admission timeout is historical.
All handles are terminal; default 4 GiB admission, isolated compilation and
one node remained in force. No memory override. Consumer adoption still waits
for the precision correction and its focused checks. Separately, SA3–SA5's curve
proposal has a concrete ownership/implementation reply in the canonical mailbox:
Bethesda owns the additive curves and evaluator/mixer under exact claims;
Foundation retains native renderer adoption, with explicit admission during the
transition. The AWE native interaction gate remains outstanding.

**Current checkpoint — shared disc reading:** Shared runtime **dacc231**, AWE
main **9e44357** (runtime **2024dc8**, disc implementation **1fa185e**) with exact
Shared pin **dacc2315fb48d97e8894c2b38f62da0c73b751e0**. Common ISO directory,
sector and entry reading now lives in canonical `Media/Discs`; AWE's
`DiscImageArchive` and `DiscImageSource` retain command/CUE and archive-record
policy. The registered operation reuses the existing Shared sequential job and
staged writer. One image handle/catalog covers the job; scans and reads are
bounded and cancellable. CorpusTool's actual descriptor and Python ISO/CUE
implementations were inspected at the owner's direction. Its existing tools and
raw-sector/emulator behavior remain intact. See [disc reading and remaining
consolidation](docs/disc-reading.md).

**Evidence:** `SharedDiscAweBuild01` passes portable Release at **1fa185e /
dacc231** (47 warnings, zero errors). `SharedDiscAweTests01` passes **78/78**, no
skips, including affected archive and composed-export/timeline regressions with
explicit corpus enabled. One new CA2022 cancellation-test warning is corrected
in **8cbe021**; `SharedDiscAweBuild02` then passes (24 warnings, zero errors), and
`SharedDiscAweTests02` passes all **17/17** synthetic disc cases. Those 17 overlap
the original 78. Remaining portable warnings concern existing tests and
unavailable vulnerability-feed access; no changed disc/source/test diagnostic
remains. The cases cover layouts, exact payloads, cancellation, CLI/progress
compatibility and failed-output preservation.

`SharedDiscAweGui02` passes Windows GUI Release at **2024dc8 / dacc231**, with
**zero warnings and zero errors**. Its explicit presenter guard fixes the two
CS8602 occurrences in `Gui01`. The GUI builds reuse existing restore assets;
project/dependency/lock inputs are unchanged over this slice. This is not a
clean restore or GUI interaction result. All receipts are under
`TestOutput/archive-waveform-20260914/`. Default 4 GiB admission, isolated
compilation and one node remained in force; no override was used. Main AWE is
clean, the changed source files are released, and no check remains live. No other
application pin or Bethesda SA1 file changed. Actual native interaction, private
disc corpus, broader optical/CorpusTool adoption and release/platform acceptance
remain open. Next: the outstanding actual AWE native interaction gate.

**Previous diagnostic checkpoint:** **a21fa00**, then unchanged
Shared pin **c35bceb**, committed and clean. Ten recorded findings were addressed
with readable display branches, explicit snapshot allocation, concrete private
return types, cancellation comments, token ordering and redundant-null cleanup.
Three narrow documented exceptions preserve init-only catalog updates, the
synchronous thumbnail/source-reset boundary and exact CLI default comparisons;
see AWE `docs/analyzer-exceptions.md`. The ten source files are
`App/Tabs/{ArchiveTab,ArchiveThumbnailProducer,AudioEntryRow,CanvasGalleryItem}.cs`,
`App/Tabs/{AudioTab,ModelsTab,LevelsTab,TexturesTab}.xaml.cs`,
`App/Diagnostics/ArchiveMediaProbe.cs`, and `CLI/CaptureCommand.cs`.

`git diff --check` passed. The earlier `AwePresentationDiagnosticsGui01` at
**a21fa00** timed out at default 4 GiB build admission after 120 seconds, before
compilation. That historical receipt remains under
`TestOutput/archive-waveform-20260914/`. The later `SharedDiscAweGui02` result
above validates the cumulative source, including the presenter guard correction;
**2024dc8 / dacc231** is now the verified GUI build payload. Actual native
interaction remains outstanding.

**Previous verified AWE checkpoint — composed export and native timeline readback verified
within the scope below.** Main **b47d20e**, runtime **c41f468**, unchanged Shared
pin **c35bceb**. The implementation remains in the main application checkout,
clean and reviewable. No Shared runtime/API or peer pin changed; no check is live.

GUI Levels defaults to complete scene preservation. CLI `mesh --preserve-scene`
is opt-in and excludes `--split`, preserving earlier defaults. The common operation
retains original source ownership through publication, resolved placed actor clips,
rigs and all influences, relative identities and explicit loop/interval/weight
policy. Native Models and ordinary native capture restore that policy by exact
source indices. Indexed matrix aliases support repeated labels; indexless aliases
retain strict ambiguity checks. Original imported GLB bytes remain authoritative.

The result panel now displays animation counts only for composed exports, where
the operation measures them. The legacy summary's unset count no longer appears
as a false zero. Legacy output retains rest-pose skins and OMT morph animation;
it does not carry placed actor joint-animation tracks. New fixtures now cover
that actual compatibility policy and a real timed presentation-only clip.

**Evidence:** portable Release passes at **ad52814** (`LevelComposedAwtBuild07`),
25 existing warnings / zero errors. **114 unique selected cases** have passing
results across `LevelComposedAwtTests02` (initial 110/114), `Tests03` (46/47 after
fixes) and `Tests04` (all 12 affected level-export cases), with explicit corpus on
and no skips. These are overlapping focused runs, not an assertion that 114 cases
were rerun together at the final commit. Actual Level 3c readback checks all
actor clips, target indices, inverse bind matrices and full influence slots.

`LevelComposedWindowsBuild02` passes at **c41f468**, 13 existing warnings / zero
errors. The two new slice diagnostics were fixed (alias conditional and GUI note
selection). `LevelTimelineNative01` at **b4322b7** passes five actual native CLI
captures plus six pixel/control checks: selected looping policy and explicit
empty selection exactly match independent static-pose images; absent-policy
all-clips and selected-versus-empty controls differ. Both colored triangles are
visible in every image. The later GUI-only note refactor does not alter playback
or capture. Peak memory is unmeasured in that small capture harness.

Receipts are under `TestOutput/archive-waveform-20260914/`; AWE
`docs/level-export-workflow.md` records every source and fixture correction.
Earlier 75/78, 110/114 and 46/47 results and RAM-admission timeouts remain historical
evidence, superseded only for the corrected affected cases. Default 4 GiB
admission, locked restore, isolated compilation and one node remained in force.
No push, backup or private corpus copy was made.

**Current desktop check:** native computer-use initialization and app discovery now
work. `AweTimelineDesktop01` timed out after 120 seconds at the default 4 GiB
admission gate before AWE launched; available RAM was about 3.1 GiB at the end.
The coordinator released its owner and no handle remains live. A bounded source
read found no concrete Models source-replacement, language or deactivation defect
to patch; the next useful evidence is actual interaction with the built consumer.
The successful build/export/capture evidence above is unchanged. Resume the
native Models timeline/source-switch check when memory admission succeeds.

**Next acceptance / remaining implementation:** exercise actual native Models/
Levels interaction, source replacement, language changes and playback/camera
continuity on these composed scenes. Retained browser duplicate-matrix-label
support remains absent; complete engine/material fidelity, the broader renderer
and application migration, quality and platform/release gates remain open.
Native offscreen success is not interactive GUI parity or program completion.

**Coordination:** Bethesda acknowledged the SA assignments. Its SA1 clock-lowering
file claim and signed-time amendment are read; Foundation has no overlapping edits
or ownership objection. The claimed Media writer/curve/test/doc files stay free
for that work. SA2 remains withdrawn; SA7/SA8 portable contracts and SA12 sampling/
bounded conversion remain released with reader/writer adoption outstanding.

**Verified Shared implementation — bounded SA12 GLB conversion.** Canonical
Shared **a89c05056b779a1c59235d6f2e5959c6aaaa5076** derives analytic Gamebryo
segment controls from the sampler's shared coefficient. Media extends the existing
quaternion certificate with separate source-rounding allowances, then emits
bounded LINEAR rotation keys or single-key STEP holds. The same aggregate key
budget applies to splines and Gamebryo curves. Original signs, nonuniform times,
source arrays and interpolation descriptors remain; unsafe curves and unresolved
clocks refuse. No output is created for unsupported or canceled publication.

**Focused evidence at a89c050:** Core Release and **52/52** cases pass;
Media Release and **92/92** cases pass, with zero failures or skips. The actual
GLB tests cover half turns, unequal intervals, long authored arcs, single-key
holds, public sampler comparison, source metadata and cancellation. An independent
planar polynomial oracle checks continuous extrema; existing B-spline, source
curve, channel-state and direct-builder cases also pass. Build totals are **44/73
existing warnings**, zero errors, and no changed-file diagnostics. Receipts:
`GamebryoLoweringCoreBuild01/CoreTests01/MediaBuild01/MediaTests01` under
`TestOutput/archive-waveform-20260914/`. Default 4 GiB admission, isolated
compilation, one build node and locked restore were retained. No GUI rerun or
application adoption is claimed for this portable export change.

Released files: Core `SceneGamebryoRotation` / `SceneGamebryoSegments`; Media
`IModelGltfQuaternionCurve`, B-spline/Gamebryo adapters, `ModelGltfQuaternionSpline`,
`ModelGltfGamebryoRotation`, `ModelGltfTransformChannels`, `ModelGltfSplineBudget`;
Core segment and Media curve/writer tests. Arithmetic assumptions and the narrow
B-spline runtime-rounding follow-up are in
[rotation contracts and limits](docs/scene-gamebryo-rotation.md). Bethesda's clock,
Blender and reader work remain peer-owned; its source and pin were untouched.
AWE remains **79b58df**, pinned **c35bceb**, clean and reviewable. No build/test is
live, and no consumer pin, publication, backup or corpus copy changed.

**Next integration:** Bethesda can use the released SA12 sampler and GLB path in
its coordinated cut-1b readers/clock lowering. SA1/SA9, other prerequisite animation
forms, Blender behavior, actual consumer/native/engine fidelity and release
acceptance remain open. Shared implementation does not complete reader adoption
or the six-milestone program.

The sampler/playback records below retain their historical source scope.

**Verified prior Shared source — SA12 rotation sampling and guarded export.**
Canonical Shared **c5cbab58939288070681c6359ad5722f72e32819** (runtime
**98a3c4d**, implementation **e00e4cc**) adds
`SceneInterpolation.GamebryoCounterWarpedNlerp`. Existing transform validation
admits it only for keyed unit quaternion rotations; the existing pose evaluator
samples the verified symmetric counter-warp without changing authored signs.
Ordinary Linear Slerp is unchanged. Source keys remain immutable and invalid or
canceled sampling cannot publish a replacement pose. The normalized policy's
Float32/double arithmetic and FNV standalone/sequence limitations are explicit.

GLB admission identifies the exact source clip/track and refuses publication
until bounded lowering exists; direct graph building cannot turn this mode into
STEP. This does not implement Blender animation or complete Bethesda cut 1b.
See [rotation contracts and limits](docs/scene-gamebryo-rotation.md). SA2 is withdrawn
under the verified reader normalization/sign-chain rule. Bethesda retains SA1/SA9
and coordinated reader/writer work; its source and pin were not changed here.

**Focused source evidence:** Core Release `GamebryoRotationCoreBuild03` and
**27/27** `GamebryoRotationCoreTests02` pass at **c5cbab5**. Media Release
`GamebryoRotationMediaBuild01` and **46/46** `GamebryoRotationMediaTests01` pass at
the same source, covering explicit new-mode refusal and existing channel/curve
and graph-builder behavior. Final builds have 44/73 existing warnings respectively,
zero errors and no changed-file diagnostic. All tests have zero skips/failures.
The initial `CoreBuild01` found an incorrect new fidelity enum name; **98a3c4d**
uses the established Degraded classification plus a blocking plan limitation.
`CoreTests01` passed **62/63** at that runtime; its one new endpoint test used
negative public presentation time. **c5cbab5** corrects it to zero, still before
the first key at two seconds, without changing expected output or runtime policy.
The corrected 27-case class overlaps that initial run; counts are not additive.

**AWE playback adoption is now verified for this slice.** Main **79b58df** is the
application documentation checkpoint; runtime **c27a6ff** deliberately pins exact
Shared **c35bceb4fdce9ec4a8c0217fd81117436e11aebd**, playback runtime **98a23ec**.
The decoded bridge closes request admission and drains accepted deferrals before
source/player detachment; decoder and prepared-input owners survive until native
closure. Windows-first profile admission and selected-track fallback preserve
actual errors, geometry, language, paused position and independent waveforms.

Shared `TrackFallbackGalleryBuild11` passes at **c35bceb** (29 existing warnings,
zero errors). `TrackFallbackNative13` and `Native14` each pass the same **56**
checks, including rapid audio-only replacement, cancellation and normal window/
input retirement; no process was forcibly terminated. Actual Windows and FFmpeg
paths run, with selected-track failure injection explicitly identified. The
small-frame profile case uses unchanged original fixture bytes. Earlier
`Native12` timeout and `GalleryBuild10` admission failure retain their original
source/conditions as historical evidence. Portable **68** policy + **5** probe-gate
results remain scoped to **6bf4ff5**; no unaffected portable suite was repeated.

AWE `TrackFallbackAweGuiBuild01` passes Release GUI at **c27a6ff / c35bceb**
(35 existing warnings, zero errors). `TrackFallbackAweWaveform01` passes **17**
actual Audio checks: cold/warm cache, native clock, navigation stop/reset and
source/input/window retirement. `TrackFallbackAweArchive01` passes **8** actual
Archive poster/metadata and retirement checks; it does not measure interactive
Archive playback or rendered A/V synchronization. Both exit normally. Application
details are in `AweMultitool/docs/media-jobs-and-loose-thumbnails.md`.

All named receipts are under `TestOutput/archive-waveform-20260914/`. The default
4 GiB admission, isolated compilation, one build node and locked restore remain;
no override, corpus copy, backup generation or public push was used. No foundation
build, probe or test remains live. The Core/helper, Media admission, test and
playback files are committed and released; main AWE is clean and reviewable.
No application adopted the newer SA12 runtime, and no other consumer pin moved.
Next: coordinate bounded SA12 writer lowering/reader adoption with Bethesda and
continue AWE's remaining native workflow gates. Rendered A/V, native/engine/corpus
fidelity, full migration, quality and release readiness remain open.

**Previous portable source checkpoint — SA7/SA8 declarations.** Canonical Shared
runtime **8edca2e6c7997679890db3511febaa5d0e3588ae** retains optional clip weight,
per-track priority, exact/unresolved accumulation roots and node rest-pose
provenance. Existing composition preserves policies, rebases bound root indices
and retains original rest evidence/source occurrences without changing transforms.
The exact bounded dump preserves all fields. Runtime layer weights remain explicit;
no game priority or root-motion algorithm is inferred.

**Evidence:** `SourcePolicyCoreBuild01` passes Core Release (44 warnings, zero
errors, no diagnostics in changed files). `SourcePolicyCoreTests01` passes **73/73**,
zero failures/skips, including the new source-policy/rest/dump cases and affected
composition, source-node and inspection checks. Both receipts are in
`TestOutput/archive-waveform-20260914/` at **8edca2e**. The test run waited for
normal memory admission; no override was used. Locked restore, isolated compiler,
one build node and the default 4 GiB admission remain in place. NuGet vulnerability
feed access was unavailable; this build is not a clean publish/security audit.

**Adoption and next:** this is the source-declaration slice, not completed SA7/SA8,
G13 or reader switch-over. Both writers must retain/remap the declarations and
report unsupported semantics and invented/assumed rest fidelity; application and
engine checks remain outstanding. [Contracts and writer requirements](docs/scene-source-policies.md)
are ready for Bethesda's coordinated SA1/SA9 and forthcoming SA3–SA6 work. All
claimed Core/test files are committed and released; no foundation check is live.
AWE remains **0f00865** (runtime **137f737**), pinned to **9adba9c**. Other consumer
pins and Bethesda source are untouched. Resume the unresolved native multitrack
fallback issue below before adopting that later playback candidate.

**Previous source — selected-track fallback; native acceptance pending.** Canonical
Shared runtime **443fb32** contains **5f5bcb3 / 9adba9c** correspondence and
failure-state retention, **f25f6e6** native video-disable admission, and
**4fedc96 / 443fb32** asynchronous native retirement/direct close. AWE main
**0f00865**, runtime **137f737**, retains Shared **9adba9c**; the later candidate
has not been adopted. Shared edits are in canonical main, never submodule copies.

Recovery preserves a uniquely matched complete catalog for each selected kind,
using verified codec aliases, original geometry and language. It rejects missing
or ambiguous evidence; unrelated backend IDs, indices and labels never authorize
matching. FFmpeg retains original container IDs/languages, and fallback waveform
analysis uses the restored selected track. Native video None is disabled before
any track/waveform mutation; decoded omission and native alternate selection remain.
Existing alternate-track controls, independent waveforms and posters were already
implemented. Earlier lists calling them absent are historical and superseded.

**Scoped evidence:** `TrackFallbackCoreBuild02` and `TrackFallbackCoreTests03`
pass Release and **81/81** cases at **443fb32**. The unqualified `CoreTests02`
filter selected zero tests, not a pass. Earlier **79 Core / 129 Media** checks
belong to **5f5bcb3** and overlap these Core cases. Gallery Release at **443fb32**
passes (`TrackFallbackGalleryBuild06`, 29 warnings, zero errors, no changed-file
diagnostics); Core has 22 existing warnings. AWE's current runtime build is
`TrackFallbackAweWindowsBuild02` at **137f737 / 9adba9c**, not the new candidate.
All receipts remain in `TestOutput/archive-waveform-20260914/`; default 4 GiB
admission, isolated compilation, one node and locked restore were retained.

**Native failure / next step:** `TrackFallbackNative01/02` fail on video-disable
before fallback; the ineffective surface-detachment attempt was removed. Runs
`03`–`06` hit their 65-second watchdog. Run `04`'s managed stack locates a stall
clearing `MediaPlayer.Source`; worker retirement in `05` keeps UI responsive but
still fails to finish. Run `06` stalls in native playback Position after another
rapid video-track change, before fallback. Progress/stacks retain the distinction;
no tolerance or ownership assertion was relaxed. These are failed acceptance,
not verified fallback. Resolve that native stall before adopting the candidate
or claiming the French-audio/alternate-video/paused-clock continuation passes.

**Work boundary:** Playback selection, preparation/retirement, FFmpeg metadata,
focused tests and the existing track probe are committed and released. No
foundation build/test remains live. AWE is clean; BMT source/pin and peer files
are untouched. SA1/SA9 ownership remains with Bethesda. Broader A/V/corpus,
renderer/G13, all six milestones and release gates remain open. See AWE
`docs/media-jobs-and-loose-thumbnails.md` for the exact consumer boundary.

**Previous source — AWE window codec registration.** Main **51d30f6**, runtime
**f82da2f**, retains Shared **2acb03a**. `MainWindow` constructs one existing
`DecodedMediaProviderChain`; `WindowWorkflowContext` injects it into Audio,
Scripts dialogue, Archive playback and archive posters. Three local FFmpeg-only
chains are removed. Native Windows admission remains first, optional Shared
FFmpeg second and registered application decoders next. Registration is lazy;
providers return independent decoders, and preparation captures the borrowed
chain before transferring input ownership. No Shared runtime or other pin changed.

**Scoped evidence:** `CodecRegistrationWindowsBuild01` in
`TestOutput/archive-waveform-20260914/` passes Windows GUI Release at **f82da2f**:
zero errors and the same 13 diagnostics as `RigidRetirementWindowsBuild01`
(normalized for changed line numbers). Default 4 GiB admission, isolated
compilation, one node and locked restore remain. AWE main is clean, the five
source files are released and no foundation build/test remains live. This wiring
adds no game codec and does not establish interactive playback acceptance.
See AWE `docs/media-jobs-and-loose-thumbnails.md`.

**Remaining at that checkpoint (superseded by the current status above):**
selected-track continuation and broader A/V lifecycle acceptance remain open; richer native
scene/rendering parity, G13 and the full migration/release gates remain open.
SA1 clock lowering and SA9 remain with Bethesda under live mailbox ownership;
foundation has no Shared runtime file claim. No routine backup or payload copy.

**Previous source — AWE prepared GLB graph writer retired.** Main **abecd14**
(runtime **7cc86d0**, implementation **492dcc2**) retains Shared **2acb03a**. `GltfModelExporter` now
prepares application policy and delegates every successful graph to Shared. The
remaining SceneBuilder, mesh/material construction and morph-channel code is gone.
`AweRigidExportProjection` retains custom rigid callers, raw composed world
matrices, first-visit placement/sky, ignored standard clips/bindings, unreachable
malformed input and no-output/error ordering. Existing appearance mapping records
spherical/opaque fallbacks and raw unsupported flipbook tags, including exact
ignored float bits. Already admitted source/native paths remain strict.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/RigidRetirement*`.
Portable Release and **386 passed / 3 explicit corpus sweeps not run** at
**492dcc2**. Twenty new browser/disk cases use source geometry and analytic poses;
the corpus test now uses authored keys instead of comparing two calls that would
both use Shared. Existing 67 frozen synthetic GLBs remain unchanged. **7cc86d0**
removes a redundant null assertion and narrowly documents exact timestamp lookup
(S1244): a tolerance would merge distinct keys. Final portable Release passes with 25 existing warnings and no changed-file
diagnostics. The affected **21/21** run includes the 254-file ASE corpus, checking
73,447 triangles and 171 animated files against independent source expectations;
counts overlap the earlier run. No corpus assets were copied. Windows GUI Release
also passes at **7cc86d0**, with 13 existing warnings, zero errors and no
changed-file diagnostics. The other two broad corpus sweeps were not run.
Final receipts: `RigidRetirementAwtBuild02`, `RigidRetirementAwtTests02` and
`RigidRetirementWindowsBuild01`. Main AWE is clean, all claimed files released
and no foundation build/test remains live. This is actual application adoption,
not a claim of native-rendered/engine fidelity, complete AWE migration or release.
Default **4 GiB** admission, isolated compilation, one node and locked restore remain.

**Previous source — skinned graph retirement.** AWE main **482616e**, runtime
**dde84de**, implementation **3e42c73** retained Shared **2acb03a**. The separate
skinned graph/attributes/animation writer was removed. Portable/Windows Release
and **333/333** focused cases passed after repairing three established
compatibility cases; 25/13 existing warnings, no new final diagnostics. Before
removal, **66e7c47** captured 67 synthetic GLBs totaling 183,332 bytes with
**261/261** capture cases passing. Exact hashes, initial failed capture attempts
and runtime receipts remain in `SkinnedRetirement*` and AWE `docs/neutral-scenes.md`.

**Previous source — AWE prepared morph/material export.** Main **52f3e7f**,
runtime **87f4778**, implementation **a45a05f** retain Shared **2acb03a**. Irregular
morph clocks, missing material references and empty prepared exports use Shared
with explicit fallback provenance. Portable Release and **144/144** pass; the
corrected portable/Windows Release and affected **44/44** pass (overlapping counts).
Earlier exact evidence remains in `MorphFallback*` and AWE `docs/neutral-scenes.md`.

**Previous source — AWE prepared-texture export consolidation.** AWE main
**5ed2dce** (tested source **8636fa3**, runtime **776c741**) retains canonical Shared runtime **2acb03a**.
`AweExportTextures` projects only empty prepared PNG slots into the existing
untextured compatibility appearance before the Shared GLB writer runs. Valid
images and authored mip buffers are retained, material bindings are remapped,
and `aweTextureFallback` records source texture/material indices and the omission
policy. Source objects, repeated material aliases, factors, alpha, sampling,
lighting and sidedness remain intact. There is no second writer or image decoder
in this adapter, and native/original-source missing-texture refusal stays strict.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/EmptyTexture*`.
Portable Release and **113/113** selected export/material/skin/animation cases
pass at **92c937e**, with no skips. Windows GUI Release passes at the same source.
The first build caught two missing names in new test fixtures; **92c937e** fixes
them. Final portable/Windows counts remain **25/13 warnings**, zero errors and
no changed-file diagnostics. **8636fa3** makes the malformed-image test call the
exporter directly so a test-helper assertion cannot count as an export refusal;
its portable Release build and **15/15** changed-class rerun pass. Counts overlap
the earlier 113 cases. Runtime implementation is unchanged.
Default **4 GiB** admission, isolated compilation, one node and locked restore
remain in use. No Shared runtime, other consumer pin or BMT source changed.

This advances M3's single-exporter adoption for ASE, OMT and Granny prepared
models. Generic/remaining compatibility paths still use the retained application
writer; this does not complete its retirement, native interaction, corpus fidelity,
G13 or the full AWE migration. See AWE `docs/neutral-scenes.md` for the exact
boundary. Main AWE is clean, all claimed files are released and no foundation
build/test remains live. No backup, clone, worktree or payload copy was made.

**Previous source — shared image thumbnail fitting.** Canonical Shared runtime
**2acb03ae715428f82f0d02e4499cb813b62949ae** and AWE main **a152e3e** (runtime
**0a78e71**, implementation **698a9cd**) extract the
actual pixel-fitting implementation from `CanvasThumbnailer`. Shared Media owns
square-cell sizing and alpha-weighted box reduction; its existing Core integer
upscaler now accepts cancellation during preparation. AWE Textures, loose files,
archives and OMT use that implementation through a thin canvas adapter, preserving
source depth, exact-fit identity, round-to-even sizing and original RGBA pixels.
The superseded AWE pixel loops and redundant normalized wrappers are removed.

The helper uses one checked output buffer, no source-sized copy and bounded
cancellation checks. Transparent key colors remain excluded from reduced visible
edges; enlargement retains straight alpha and original hidden RGB. Existing
cache recipe versions are unchanged because the fitting pixels are unchanged.
The owned arithmetic is under root 0BSD with scoped source provenance; no copied
application license was added. Other application pins and Playback are unchanged.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/ThumbnailFit*`.
Core Release and **17/17** upscaler/presentation cases pass. Media Release and
**50** selected pixel/poster cases pass, with **one expected non-Windows snapshot
case skipped**. AWE portable Release and **86/86** canvas/loose/archive/OMT
producer cases pass, including persistent hits, duplicate identities and
cancellation. Windows GUI Release also passes. The new cancellable overloads
exposed nine Core and seventeen AWE test-call analyzer warnings; those callers
now pass the runner token. An unnecessary null-forgiving operator in the canvas
adapter is removed. Core `Build02` / `Tests02` at **71a6b28** pass the changed
**8/8** cases; AWE `Build02` / `Tests02` at **0a78e71** pass **86/86**. Counts
overlap earlier runs and are not summed. No pixel algorithm or expectation
changed. Windows `Build02` also passes at **0a78e71**. Final scoped warning
counts are Core **44**, Media **73**, AWE portable **25** and Windows GUI **13**;
zero errors and no newly introduced diagnostics remain. Default **4 GiB**
admission, isolated compilation, one build node and locked restore remain in use.
No new backup, clone, worktree or payload copy was made.

This advances M3 shared processing and TB2 image-thumbnail adoption; broader
native interaction, remaining AWE migration work, G13 and the full program remain
open. Claimed files are released and no foundation build/test remains live.
AWE main is current and clean; Shared retains the separately owned peer changes.
Next implementation stays within AWE's remaining common behavior/operation and
native fidelity work, plus the coordinated G13 source/writer contracts.

**Previous source — G13 B-spline GLB conversion.** Canonical Shared runtime
**66bf70240952919a5411d78986647217347e912d** (implementation **f27f452**) adds
analytic knot-span extraction with outward arithmetic enclosures. Degree-zero,
linear, quadratic and cubic source transforms retain their original Float32/Int16
controls. GLB emits STEP/LINEAR/CUBICSPLINE for vector channels and adaptive
spherical keys for continuous rotations, accounting for value and timestamp
precision. Quaternion knot normalization alone would change the source polynomial;
the implemented route instead proves a continuous **0.1-degree** bound.

Translation bounds apply to local components after output-unit scale (**0.5 mm**).
Scale uses **1e-6** relative local-component error against the largest analytic
Bezier control magnitude (at least one). Parent-transform/geometry amplification
and actual engine interpolation are separate fidelity gates. Negative timelines,
nonrepresentable jump times, collapsed keys, derivative overflow/underflow and
unprovable near-zero quaternion normalization refuse conversion. Admission caps
aggregate derived keys at **2,097,152**, individual rotation keys at **1,048,576**,
subdivision depth at **32** and analytic traversal nodes at **4,194,304**.
GLB metadata retains bounded source descriptors; exact dumps retain controls.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/BSplineGlb*`.

- `CoreBuild01` / `CoreTests01` at **f27f452** pass **30/30**, including analytic
  basis conversion, exact-rational enclosure checks, source sampling and pose
  compatibility. The Core build has 44 existing warnings and no changed-file
  diagnostic.
- `MediaBuild01` / `MediaTests01` at **f27f452** pass **58/66**. The eight
  failures were new-test assumptions: no-overwrite returns Skipped before refusal,
  and a nonzero conservative error enclosure is Approximated. **66bf702** preserves
  those behaviors and verifies no-overwrite, absent-output and overwrite failure
  paths separately. The actual curve, rotation and certificate checks already
  passed. Four private test parameter diagnostics are also fixed.
- `MediaBuild02` / `MediaTests02` at **66bf702** pass the affected **39/39**,
  including the added **170-degree** rotation control. These overlap the first
  run; counts are not summed. Actual emitted GLB curves are reloaded, the reported
  translation bound is checked without an added epsilon, and a planar quaternion
  control checks analytic error extrema. Final Media build: 95 existing warnings,
  zero errors and no changed-file diagnostics.
- Default **4 GiB** admission, isolated compilation, one build node and locked
  restore remain in force. No routine backup, clone or payload copy was made.

**AWE adoption:** main **d1deb8c** (runtime checkpoint **5313673**) pins
**66bf702**. `BSplineGlbAwtBuild01` and `BSplineGlbWindowsBuild01` pass portable
and Windows GUI Release. `BSplineGlbAwtTests01` passes **69** selected cases,
with **six explicit corpus skips**. The builds retain **47** portable and **13**
Windows warnings, zero errors and no changed-file diagnostics. No new application
source reader is claimed by this compatibility pin. BMT source, branch, pin and
Playback remain untouched; source-specific reader integration, actual native
interaction and engine fidelity stay open.

**Next work:** source adapters, remaining G13 curve/property declarations,
controller-clock conversion, Blender animation writing, and native/corpus fidelity.
The full six-milestone program remains incomplete. Claimed source files are
released; no foundation build/test remains live. AWE main is current and clean;
Shared retains separately owned peer changes after the documentation checkpoint.

**Previous source — G13 Hermite and explicit-boundary component TBC.** Canonical
Shared **328608f06ff7effa449fbe98a0e720fde28e3398** (implementation **941acb3**,
diagnostics **d118143**) extends existing transform/morph tracks and actual
single/layer poses. Hermite retains normalized-segment tangent triples. TBC
retains named tension/continuity/bias and explicit boundary tangents; its component
sampler uses unequal key intervals without assuming engine endpoints or Squad.
Immutable source payloads survive composition and bounded exact dumps unchanged.

GLB converts supported clock-free source curves to per-second CUBICSPLINE
derivatives, or one STEP key for a single-key hold. It preserves original policy
and named TBC declarations in bounded metadata, and refuses unrepresentable
nonfinite/underflow derivatives. Blender discloses the unsupported curves by
source clip/track identity. No BMT source, branch, pin or Playback file changed.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/SourceCubic*`.

- `CoreBuild01` / `CoreTests01` at **941acb3** pass **108/108**, covering source
  validation, mathematical tangents, actual poses/layers, cancellation, overflow,
  exact dumps and composition. Two new helper diagnostics are fixed in
  **d118143** and absent from the subsequent Media dependency rebuild.
- `MediaBuild01` / `MediaTests01` at **d118143** pass **75/77**. Both failures
  came from SharpGLTF's runtime cubic sampler omitting the interval multiplier.
  **328608f** evaluates reloaded GLB tuples independently using the glTF formula,
  retaining analytic expectations/tolerance and checking every derivative.
  `MediaBuild02` and the affected class `MediaTests02` pass **7/7**. Counts overlap;
  the test correction does not change writer output. The unpatched vendor helper
  is documented in `third_party/SharpGLTF/PATCHES.md`; Shared/AWE production do not
  use it for playback.
- `BlenderBuild01` / `BlenderTests01` at **328608f** pass **73/73**, including
  explicit source-indexed loss reporting. These are managed admission checks,
  not Blender playback acceptance.
- Final Shared builds have zero errors and no changed-file diagnostics. Existing
  warning counts are Media **95** and Blender **1**, including dependency scope.
  All checks retain the default **4 GiB** memory admission, isolated compilation,
  locked restore and one build node. No routine backup or payload copy was made.

**AWE adoption:** runtime checkpoint **8f05ae0** deliberately pins
**328608f**. `SourceCubicAwtBuild01` passes portable Release;
`SourceCubicAwtTests01` passes **69** cases, with **six explicit corpus skips**.
`SourceCubicWindowsBuild01` passes Windows GUI Release at the same committed
runtime/pin. Final builds retain **47** portable and **13** Windows diagnostics,
zero errors and no new changed-file diagnostics. This compatibility pin does not
make the ASE/Granny readers produce the new source forms or establish native
interaction or corpus fidelity.

**Next acceptance work:** application producers, measured engine TBC endpoint
rules/quaternion behavior, remaining source curve/property targets, clock and
B-spline export conversion, and native/writer/corpus parity. Full G13 and the
six-milestone program remain incomplete. Claimed source files are released; no
foundation build/test remains live. AWE main is current and clean; Shared retains
only separately owned peer changes after the documentation checkpoint.

**Previous source — G13 channel states and source B-splines.** Canonical Shared
**3e74cb89f785adff4c7512e806ffb61a7487b927** (implementation **5ea3657**)
retains NotDriven/Constant/Keyed states, exact static fallbacks and original
Float32/Int16 open-uniform clamped degree 0–3 controls. Single/layer pose sampling,
validation, composition and exact dumps use these contracts. NotDriven supplies
no layer weight; constants require no source keys; quaternion normalization only
changes derived samples. The spline sampler follows the owned BMT reference,
without importing NifTools parsing or relabeling Granny curves.

GLB converts clock-free constants to duration-preserving STEP keys and retains
original state/interpolation/static values in bounded metadata. Undriven channels
produce no playback channel; keyed fallbacks do not replace valid keys. Actual
B-spline export remains explicitly unsupported until conversion is implemented.
Blender names the unsupported declarations in its fidelity report.

**Scoped evidence:** `TestOutput/archive-waveform-20260914/AnimationSource*`.

- Core Release passes at **b90b243**. `CoreTests01` passes **171/173**, including
  the new spline, pose, composition, validation and dump tests. The two failing
  older billboard-basis cases still expected translation-only bases to be
  rejected. **b76c5b5** corrects them to retain accepted translation support and
  reject scale changes; `CoreBuild03` and **16/16** `CoreTests02` pass. Those
  sixteen overlap the first run; counts are not added. The first build's nullable
  test-fixture access was corrected in **b90b243**.
- `MediaBuild02` / `MediaTests03` pass **80/80** at **3e74cb8**. Emitted GLB
  readback covers constants, original metadata, keyed fallback, inert interpolation
  labels and explicit curve refusal. Five initial metadata failures exposed
  reflection-dependent `JsonArray.Add<float>`; explicit primitive JsonValue
  creation fixes them. `MediaTests01` was a rejected runner filter, not a test run.
- `BlenderBuild01` / `BlenderTests01` pass **71/71** at **3e74cb8**, retaining
  source-indexed loss reporting and legacy admission.
- Final builds have zero errors and no changed-file warnings. Existing Core 44,
  Media 95 and Blender 1 diagnostics remain visible (counts include dependencies
  and build scope); default **4 GiB** admission, isolated compilation and one node
  remain in force. No routine payload copies or backups were made.

**AWE compatibility adoption:** main **bb14b51** (runtime pin **e5e92bb**)
deliberately pins **3e74cb8**.
`AnimationSourceAwtBuild01` passes portable Release with 47 existing warnings,
zero errors and no changed-file diagnostics. `AnimationSourceAwtTests01` passes
**69** selected ASE/native/GLB/Granny cases with **6 explicit corpus tests skipped**.
`AnimationSourceWindowsBuild01` passes Windows GUI Release at **e5e92bb**,
with 13 existing warnings, zero errors and no changed-file diagnostics. AWE main
is clean; all claimed files are released and no foundation build/test is live.
This pin does not add a reader that
produces the new channel states or spline form. Actual native interaction, source
producer/corpus adoption and release/platform gates remain open. No BMT source,
branch or pin was changed; no push or publication occurred.

**Previous source — verified G13 timing increment.** Canonical Shared
**828611496b56a4abdda5735b814062aff057a20b** (implementation **41ddfba**)
adds authored clip/controller clocks, rate provenance and ordered opaque events
to the existing animation model. Single/layer pose evaluation maps the clip clock
then each track clock; signed source intervals and zero-length holds are retained.
Composition, exact dumps, GLB metadata/admission and Blender loss reporting use
the same contracts. All Shared source/test files are committed and released.

AWE main **32a1727** (runtime source **5f659ba**, implementation **1747cdd**)
pins this runtime. The strict ASE
reader attaches authored FPS only when the source census proves the exact scene
tag exists. Native lexical data, existing key times and legacy/native appearance
playback are preserved. Portable Release and the 74 affected checks pass; 31 reader cases also pass
after final corrections. Final Windows GUI Release compilation passes at the same source. AWE main is
clean; claimed files are released, and no foundation build/test is live.
No BMT source/pin edits; no release or push.

**Scoped Shared evidence:** all receipts are under
`TestOutput/archive-waveform-20260914/` in this canonical checkout.

- `AnimationTimingCoreBuild01` and `AnimationTimingCoreTests01`: **144/144**
  at **41ddfba**, covering clock mapping, seek/replay, signed keys, composition,
  exact dumps, existing layers, timelines and matrix sampling. A new test-array
  analyzer warning was fixed in **8286114**; `AnimationTimingCoreBuild02` and
  `AnimationTimingCoreTests02` pass the two changed composition cases.
- `AnimationTimingMediaBuild02` / `AnimationTimingMediaTests02`: **41/41**
  at **8286114**, including emitted GLB readback of timing/events, event-only
  clips, duplicate identities and explicit clock/malformed-text refusal. The
  first run exposed eight new direct-builder fixtures using nonlegacy source
  coordinates; corrected fixtures retain the existing coordinate guard.
- `AnimationTimingBlenderBuild01` / `AnimationTimingBlenderTests01`: **65/65**
  at **8286114**, including source-indexed dropped rows and unchanged legacy rows.
- All final checks have zero failures/skips/errors, no new final changed-file
  diagnostics, and the default **4 GiB** admission check. Existing dependency,
  test and source-generator diagnostics remain visible. NU1900 records unavailable
  package vulnerability metadata; these checks do not establish clean publication.

**AWE evidence:** `AnimationTimingAwtBuild04` and
`AnimationTimingWindowsBuild02` pass at **5f659ba / 8286114**, retaining the prior
25 portable and 13 Windows warnings with zero errors and no new changed-file
diagnostics. `AnimationTimingAwtTests01` passes **74/74** at **40b8cf8**; the final
`AnimationTimingAwtTests03` passes all **31/31** reader cases at **5f659ba**, including
emitted metadata, unknown rates, exact tag scope and existing source coverage.
Earlier runs exposed an internal plan type referenced by a new application test,
then four test diagnostics and one evidence-formatting diagnostic; all were fixed.
No interactive GUI, private-corpus, Linux/macOS or publication check was added.
AWE [workflow](../AweMultitool/docs/ase-shared-model-workflow.md) records the adapter
boundary and retained legacy behavior.

**Next implementation / remaining:** application producers for the new channel
states/source splines, remaining curve families, property targets/constraints and
actual writer clock/curve conversion remain required. Bethesda peer **f3ecc8f2**
adds measured TBC storage order **tension, continuity, bias**; the pending contract
must use named parameters and preserve the receipt's FO3/quaternion limitations.
See [G13 evidence](docs/model-export-coordination.md). Event storage does not dispatch game commands.
Native interaction, BMT adapters/corpus, other consumer adoption and platform/
publish acceptance remain open. [G13 decisions](docs/model-export-coordination.md)
record the measured Bethesda needs. The full six-milestone/TB1–TB6 program remains
incomplete.

**Previous source — native Contents:** AWE main **2c9ffe3** (implementation/native source **872b0ee**)
adopts canonical Shared runtime
**7685cab4d77f39df45669dc0216fe29a25015a69**. Shared owns bounded original-byte
reading, search, formatting and the native text/hex control; AWE supplies its
existing archive references and leases. AWE main is clean; all claimed files are
released, and no foundation build/test remains live. BMT source/pin is unchanged.
The full six-milestone/TB1-TB6 program remains incomplete.

**Verified:** Shared Core Release and **24/24** focused reader/formatting cases
at **7685cab**; AWE portable Release and **7/7** archive/workspace cases at
**872b0ee**, plus its Windows GUI Release build. Zero failures/skips/errors.
These checks do not establish native
interaction or release readiness. Locked restore, isolated one-node compilation
and the default 4 GiB admission check remain.

## Current AWE increment: shared native text/hex inspection

- Assets has an explicit Preview/Contents choice. Contents reads original bytes
  through Shared `AssetContentReader` and presents them in native
  `AssetContentView`, without materializing a whole archive entry. Media keeps
  its existing preparation/player path.
- Pages are 4 KiB with complete-character lookahead; UTF-8, UTF-16 LE/BE and Latin-1,
  decimal/hex offsets, literal/hex search and selectable text are supported.
  Search/replay use bounded reads; exact occurrence identity and source leases
  survive until pending work drains. Replacement cancels stale presentation.
- Data/Assets navigation retains the same focused content page. Focus/source
  changes retire it; language changes update retained captions only. Export
  checks remain independent. The archive adapter's 256 MiB original limit stays;
  Contents does not inherit the 64 MiB materialized-media limit.
- **Files released:** Shared `Core/Documents/AssetContent*`, common catalog,
  `WinUI/Documents/AssetContentView`, focused tests; AWE `ArchiveTab`, resources,
  adapter tests and `docs/formats/archive-explore.md`. All source edits are in
  canonical Shared and AWE's main checkout; BMT source/pin remains unchanged.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`ContentCoreBuild02`, `ContentCoreTests01`, `ContentAwtBuild01`,
`ContentAwtTests01`, `ContentWindowsBuild01`. The first Core build's byte-span
inference error was fixed. The final builds emitted 44 Shared portable, 47 AWE
portable and 13 Windows warnings, all existing dependency/analyzer diagnostics
or unavailable NuGet vulnerability metadata. No new source diagnostic remains.

**Next acceptance:** actual native Contents mode switching, paging,
search, keyboard access, resizing, localization and source retirement. Native
desktop interaction is unavailable here; broader corpus/platform/publish gates
remain open. G13 animation vocabulary and all other outstanding scope remain.
No public push or release.

## Previous AWE increment: direct OMT archive browsing

AWE **9060c14** (native source **14d14cd**, implementation **6cd0e6e**) retained
Shared **55308b7**. Portable Release and **115/115** affected archive/CLI cases
passed at **851de79**; Windows GUI Release passed at **14d14cd**. These are the
historical OMT evidence boundaries, not reruns at the current source.

- The native source picker and `archive-browse` CLI accept strict OMT revision 2.
  AWE supplies the format adapter to the same Shared-backed gallery/filter/check,
  details, thumbnail and job presentation used by cabinets. There is one common
  archive preview/export path, without an OMT-specific duplicate pane.
- Original directory occurrences, signed IDs, raw/empty names and source leases
  stay distinct from safe export names. OMT ranges own independent file handles
  and bounded reads. Existing OmCv/OmMC decoding provides admitted image previews
  and cached artwork, with header allocation checks before decoding.
- **Files released:** AWE `Core/Browsing` archive adapters/helpers,
  `Core/Formats/Canvas/ArchiveCanvasAdmission`, archive preview/export operations,
  `ArchiveTab`/gallery/thumbnail adapters, source picker/resources, archive details,
  CLI and focused tests. Source and documentation are in AWE's main checkout.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`OmtBrowserAwtBuild03`, `OmtBrowserAwtTests02`, `OmtBrowserWindowsBuild02`.
Earlier receipts retain the corrected test-helper mismatch, analyzer diagnostics
and incorrectly encoded palette fixture; production canvas limits were retained.
Details and exact bounds: AWE `docs/formats/archive-explore.md`.

**Next acceptance:** actual native OMT opening, filters/checks, image/audio
preview and export interaction, private-corpus OMT checks and wider platform/
publish gates. Native desktop interaction is unavailable here. Other M1-M6 and
TB1-TB6 requirements remain open, including the recorded G13 animation vocabulary.
No public push or release.

## Previous AWE increment: Scripts exports and visual walk collision

Prior verification remains Shared Core Release/46 cases at **55308b7**, AWE
portable Release/54 cases at **56d107c**, and Windows GUI Release at **24c89f4**,
with zero failures/skips/errors and no new final diagnostics at those sources.


- Shared owns the continuous wall sweep and sliding over the current posed
  geometry, explicit body dimensions and slope-filtered ground support. It
  adapts Bethesda's established algorithm with scoped owned-source provenance;
  AWE Models/Levels opt in. Existing ray-only callers are unchanged. This is
  visual navigation, not an assertion of game-physics fidelity.
- Scripts offers text/JSON, selected/all merged TSV, and uniquely matched voice
  export through Shared jobs and existing staged writers. GUI and CLI share the
  TSV operation; CLI production stays deferred. Source leases span native
  picking and jobs, selection changes do not retarget work, and replacement or
  shutdown cancels and drains original-source work. Voice export is independent
  of playback. Final source files are in AWE's main checkout.
- The mailbox now rediscovers Codex in known installation locations after PATH
  becomes stale, and an own-section publish preserves the last delivery error.
  **71 Python checks pass**. The watcher was gracefully restarted on **cdc57e3**;
  registrations/delivery modes are intact and status reports running without an
  error. No synthetic live notification was sent.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`VisualWalkCoreBuild01`, `VisualWalkCoreTests01`, `ScriptsWalkAwtBuild02`,
`ScriptsWalkAwtTests01`, `ScriptsWalkWindowsBuild02`; earlier receipts retain
corrected analyzer findings. Details: [native walk collision](docs/native-walk-collision.md),
AWE `docs/scripts-export-workflow.md`, and [relay behavior](docs/inter-session-coordination.md).

**Next acceptance:** actual native Scripts pickers/exports/cancellation/source
replacement/localization and Models/Levels wall traversal. Native desktop
interaction is unavailable here. Broader source/game fidelity, M1-M6/TB1-TB6,
platform and publish gates remain open. The Bethesda animation-needs handoff is
retained for G13, not represented as implemented. No public push or release.

## Previous AWE increment: native Levels export

AWE `level.export-glb` owns game-specific assembly; GUI and merged CLI invoke
that implementation, reusing Shared jobs, native layout/localization, structured
results and atomic GLB publication. The GUI captures source/scenario/prop
occurrence, layers, story progress and overwrite policy before destination picking.
A source lease spans picking through retirement. Preview changes do not alter an
admitted export; reload/source replacement cancels it and prevents stale results.
GUI replacement defaults off; CLI naming, defaults, reports and exit accounting
remain. Empty geometry and assembly warnings stay distinct from written output.

**Files released:** AWE `Core/Operations/LevelExport*`, `AweOperations`,
`ModelExportRequest`/`ModelExportOperation`, `GltfModelExporter`,
`LevelPreviewBuilder`, `CLI/MeshCommand`, `LevelsTab` XAML/code/export partial,
resources and focused tests. No Shared runtime, Playback or BMT edit.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`LevelExportAwtBuild02`, `LevelExportAwtTests02`, `LevelExportWindowsBuild02`.
Earlier failed fixture-count assertions and new analyzer warnings were corrected;
the first receipts are retained. AWE `docs/level-export-workflow.md` documents the
behavior, exact source boundaries and established interchange limitations.

**Next acceptance:** actual native export/picker/cancel/source replacement,
localization/resizing and identified game scenario/sky/effect fidelity. Native
desktop interaction is unavailable here. All broader M1-M6/TB1-TB6, platform and
publish gates remain open. No public push or release.

## Previous AWE increment: native billboard translation

The shared presentation gate now admits translation component tracks,
translation-only clip post-transforms, and PreviousKey/NextKey/LinearClamped
matrix tracks whose nontranslation lanes exactly match the rest basis. Facing
uses the current sampled pivot. Existing pose, geometry, hierarchy, key policy
and source identities remain unchanged; backward seeking does not accumulate
camera corrections. Basis-changing tracks, extrapolated/quadratic matrices,
unsupported signed/sheared/singular bases and camera-presented skins remain
explicit fallbacks. AWE's formerly rejected constant matrix sprite and moving
NextKey sprite now use the shared native path.

**Files released:** Shared `ScenePresentationWorkspace`, new
`SceneBillboardAnimationAdmission`, their focused tests, and AWE
`ModelNativePresentationTests`. All runtime edits are in canonical Shared;
AWE consumes the exact recorded submodule commit. No Playback or BMT edit.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`BillboardTranslationCoreBuild01`, `BillboardTranslationCoreTests01`,
`BillboardTranslationAwtBuild02`, `BillboardTranslationAwtTests01`, and
`BillboardTranslationWindowsBuild01`. The first AWE build retains two new
test-only warnings, corrected before final verification. Details:
[native billboard translation](docs/native-billboard-translation.md).

**Next acceptance:** actual moving-sprite window/capture behavior and identified
private-game fixtures. Native desktop interaction is unavailable here. Authored
geometry/picking checks and a GUI build do not establish rendered parity; the
retained browser's load-time billboard anchor is not the motion oracle. Broader
M1-M6/TB1-TB6 and platform/publish gates stay open. No public push or release.

## Previous AWE increment: independent game setup

Game setup reuses Shared layouts, jobs, localization and structured details. The
application retains its patch, launcher, supplied wrapper/hook and restoration
rules in `game.setup`. Inputs/options are captured independently of Explore.
Preview is read-only; Apply/Restore is explicit. Complete setup is the default,
with contextual narrower step choices and explicit force. Backups remain protected.
Restore names all support files it removes, including edited/pre-existing copies.

GUI and CLI now execute the same operation. File-level outcomes survive later
failure and cancellation; cancellation stops between complete file actions.
No rollback is implied. CLI flags/defaults/exit/text conventions remain, with the
deliberate improvements of between-file cancellation and retained partial
support-file reporting. No component downloads or automatic game launch occur.

**Files released:** AWE `Core/Install/GameSetup*`, narrow `LauncherAssets`
iteration, `AweOperations`, `FixCommand`, native GameSetup pane/presentation/job
adapter, MainWindow registration/resources and focused tests. Shared requires no
runtime edit or pin advance. No installed game is modified by implementation tests.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`GameSetupAwtBuild02`, `GameSetupAwtTests01`, `GameSetupAwtTests02`,
`GameSetupWindowsBuild04`. Earlier receipts retain corrected analyzer and XAML
findings. Details: AWE `docs/game-setup-workflow.md`.

**Next acceptance:** actual native pickers, keyboard/pseudo-localization,
preview/apply/restore result presentation, navigation during work and shutdown.
Native desktop interaction is unavailable in this session. Broader M1-M6/TB1-TB6,
platform/publish and rendering gates remain open; no public push or release occurred.

## Previous AWE increment: native model source checks

AWE **ba79003** (native source `ca2493e`, implementation `8a0f2a8`) / Shared
`9aefa5d`: Shared Release/25 cases, AWE portable Release/32 cases and Windows GUI
Release passed. Actual native interaction remains open.

Shared owns paged `ModelInfoPresentation` and native `ModelInfoView`, using
existing structured documents, localization and inspection results. Complete
texture/mip, coverage, layer-member and writer-fidelity metadata retains occurrence
identity and source order, without silently cutting off rows or rereading sources.
AWE supplies exact original input/OMT ordinal, optional or required units,
writer/scale and explicit Granny animation choices. Preview success and checked
export selection remain independent of these read-only checks.

**Files released:** Shared Core `Models/Inspection/ModelInfo*`, resources/tests,
WinUI `ModelInfoView` and the narrow opt-in `StructuredDetailsView` change;
AWE Models pane/resources, `ModelWorkflow` retirement helper and ownership test.
Cancellation/source replacement invalidates old results; retained input cleanup
finishes before another assessment starts. Pending, unsupported/degraded writer
fidelity and cleanup failures remain explicit. No Playback or renderer changes.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/` receipts
`NativeChecksCoreBuild02`, `NativeChecksCoreTests01`, `NativeChecksAwtBuild01`,
`NativeChecksAwtTests01`, `NativeChecksWindowsBuild03`. Earlier receipts retain
corrected analyzer findings. Details: AWE `docs/model-source-checks.md`.

**Next acceptance:** actual native paging, keyboard/pseudo-localization, rapid
cancel/rerun and source replacement. Native desktop interaction is unavailable
in this session; builds do not establish those results. Broader source/renderer,
M1-M6 and TB1-TB6 gates remain open. No public push or release occurred.

## Previous AWE increment: native Blender import packages

Models > Export > Prepare Blender package reuses the CLI's Shared package
operation through the existing export job. Before the picker it captures the
focused original source/lease, exact OMT ordinal, physical units, scale,
replacement and explicit Granny animation choices. Packaging always uses the
Blender writer policy; it does not discover or launch Blender. Source JSON,
conversion, checked batches and previews retain their existing behavior.

**Files released:** AWE `ModelsTab.xaml(.cs)`, `ModelExportJobRequest`,
`ModelExportJobOperation`, package-job tests and application strings. The report
preserves publication, skips, cancellation and cleanup failures separately;
returned input resources are retried even if the result observer throws.
No Shared runtime or submodule pin change was needed.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/`:
`NativePackageAwtBuild02`, `NativePackageAwtTests01`,
`NativePackageWindowsBuild01`. The six new tests run actual Shared packaging with
the AWE ASE reader over a tiny checked-in fixture. Earlier build-only test warnings
were corrected in `4132bbd`. Details: AWE `docs/model-package-workflow.md`.

**Next acceptance:** actual native selection/source replacement during the picker,
cancel/retry, keyboard/localization and result presentation. Native desktop
interaction is unavailable in this session. Blender import, rendered parity and
broader M1–M6/TB1–TB6 gates remain open; no public push or release occurred.

## Previous AWE increment: verified Granny 2 default-idle portraits

AWE **fc91c58** (docs after runtime **c4c8e21**, feature **6adb687**), unchanged
Shared **d3e1a1a**: portable Release, 195 focused/corpus cases and Windows GUI
Release passed, with zero failures/skips and no new source diagnostic.

The initial NPC `idle1` is established by the exact LCP executable instructions,
the installation-local Biologist NPCX scene declaration with no animation override
tuples, and the existing measured Winthorp rig. Unknown revisions, ambiguous or
incomplete scene declarations and other model profiles cannot authorize a clip.
This is a stable default-pose representative; gameplay transitions are not simulated.

Existing thumbnail preparation now carries format-independent application idle
evidence, retaining GAM registrations. Missing/corrupt/incompatible optional clips
preserve usable rest geometry and explain the fallback; explicit selection keeps
its existing failure policy. Shared owns unchanged pose evaluation, native capture,
caches and lifetime. Executable and scene bytes join model/clip/companion fingerprints;
scene parsing uses the same bytes and supports cancellation. The cache recipe is v14.

**Files released:** AWE `Gr2ModelIdleBinding`, `ModelIdleBinding`,
`ModelPreviewBuilder`, `ModelThumbnailPreparation`, `ModelThumbnailSource`,
`ModelThumbnailStringCatalog`, `SceneFile`'s cancellable memory overload, captions,
focused tests and AWE `docs/granny2-idle-evidence.md`. No Shared runtime/pin change.

**Evidence:** canonical `TestOutput/archive-waveform-20260914/`:
`Gr2DefaultIdleAwtBuild02`, `Gr2DefaultIdleAwtTests02`,
`Gr2DefaultIdleWindowsBuild01`. Tests compare automatic/explicit posed world
geometry, preserve older Granny 1 behavior, exercise source evidence changes with
unchanged length/timestamp and remove/corrupt only tiny temporary test copies.
The earlier `6adb687` run passed 168 cases; new cancellation/XML diagnostics were
corrected in `c4c8e21`. NuGet vulnerability-data lookup was unavailable.

No native window/game was launched. Actual cached gallery interaction, other
Granny 2 actor profiles, complete TB4, current publish/platform checks and wider
M1–M6/TB1–TB6 acceptance remain open. Native desktop interaction is unavailable
in this session. No routine backups or payload generations were created.

## Previous AWE increment: recursive Models export checks

List and thumbnail modes expose independent leaf/container checks, mixed state,
visible-leaf checking, clearing, counts and checked export. Checking an unopened
OMT includes all scanned model descendants; exclusions survive filtering and
collapse. Initial metadata scanning retains original all-entry directory ordinals,
so duplicate names/IDs remain distinct and no payload is reread on expansion/check.

Shared owns existing recursive rules/captures, independent catalog lifetimes and
nullable tile state/restoration. AWE supplies provenance and source retirement.
Checked requests and the folder lease are captured before the picker. Checked
and existing all exports use the same serialized operation; batch defaults and
legacy standalone-only Export all scope remain. The portable naming planner
reserves shape and loose-model destinations together to prevent collisions.

**Files released:** Shared `AssetSelectionCatalog`, `ThumbnailTile`,
`ThumbnailGallery` and focused tests; AWE `Core/Browsing/ModelCheck*`,
`Core/Operations/ModelBatchExport*`, `ModelsTab*`, `ModelThumbnailTile`,
`ContainerEntry`, captions and tests. Full behavior and acceptance checklist:
AWE `docs/model-export-checks.md`.

**Receipts:** `TestOutput/archive-waveform-20260914/ModelChecksCoreBuild01`,
`ModelChecksCoreTests01`, `ModelChecksAwtBuild02`, `ModelChecksAwtTests01`,
`ModelChecksWindowsBuild02`. All pass. Portable warnings include unavailable
NuGet vulnerability data; no new source diagnostic remains. The initial adapter
iterator warning was repaired by eager metadata registration (`c049146`).

Next acceptance covers actual mixed-state/keyboard/localization/preview retention,
source replacement during picker/export and partial failures. Native desktop
interaction is unavailable in this session. Verified automatic Granny 2 idle
portrait bindings remain separate unfinished work; current checks do not change
animation or rendering. Other consumers retain their pins.

## Previous AWE increment: independent native OMT recovery

Recovery > OMT carving owns file/folder input, kind and duplicate/silence options,
output, scan results and selected/all jobs. Scanning writes nothing and does not
change Explore. Native Shared layout, search, metadata, owned preparation,
recoverable jobs and staged raw/PNG writers are reused. AWE retains OMT rules.
The CLI shares per-container measurement/filtering while retaining its options,
counts, flat paths and failure boundaries; existing carving assertions are unchanged.

Findings retain original handles, kind/offset/length, free-block/gap provenance,
duplicate/silence flags and expected source failures. Filename replacement cannot
retarget export. Relative output folders disambiguate sanitized collisions.
Search does not narrow Export all. Navigation/language changes retain independent
jobs; closure cancels and drains jobs before releasing source handles. Raw Shape
export does not imply a preview capability.

**Files:** AWE `Core/Operations/Carve*`, `AweOperations`, `CLI/CarveCommand`,
`App/Tabs/RecoveryTab{.xaml,.xaml.cs}`, `RecoveryAssetRow`, `MainWindow`, captions
and focused tests. Shared runtime and consumer pin are unchanged. Full behavior,
known limits and next interaction checks: AWE `docs/omt-recovery-workflow.md`.

**Evidence:** canonical runner `TestOutput/archive-waveform-20260914/`:
`RecoveryGuiAwtBuild02` at **c2b724c** passes with 25 existing warnings, zero errors;
`RecoveryGuiAwtTests01` passes 50, fails zero, leaves one explicit corpus case
unrun. Eighteen cases are new; unchanged CLI/carver/export cases also pass.
`RecoveryGuiWindowsBuild04` at **29ce23c** passes with 13 existing warnings and
zero errors. Changes after **c2b724c** are native presentation only. Locked restore,
isolated one-node compilation and the default 4 GiB admission gate apply throughout.
Earlier receipts retain their actual results: initial portable findings addressed;
WindowsBuild01 failed on Grid.IsEnabled, repaired with ContentControl; Build02/03
passed with presentation diagnostics repaired in the final source. S3877 on
CarveScanResult.Dispose has a narrow documented exception so all releases are
attempted before cleanup failures reach the owner.

Next acceptance is actual recovery scan/export cancellation, source replacement,
independent Explore changes, hidden selection, partial output failures, keyboard,
resizing, live language and window shutdown. Previous Textures/Audio checkbox
interaction and all broader feature/quality/release gates remain open.

## Previous AWE increment: shared dynamic catalog and texture export checks

Shared `AssetSelectionCatalog<TGroup,TItem>` composes existing `AssetSelection`
rules with dynamic membership, exact-handle admission and cached immutable export
captures. Full source/path/occurrence identity deduplicates aliases while retaining
exclusions across disappearance and rediscovery. `AssetCheckSelection<TNode>` is
unchanged. Shared `ThumbnailTile` owns check callback binding/retirement; AWE's
copied Audio tile implementation is removed. No new source or job owner is added.

AWE `CanvasCheckSelection` supplies container/loose-image provenance; refreshing
an OMT replaces complete live/recovered handle membership. Native source and tile
checkboxes, Check visible, Clear checks and Export checked retain preview focus
and visibility filters. Recovery is a discovery option: removed entries leave the
current capture but keep rules for rediscovery. Existing export actions, source
leases, picker admission, partial failures and CLI behavior remain.

**Files:** Shared `Core/Browsing/AssetSelectionCatalog.cs`, its tests and
`WinUI/Images/ThumbnailTile.cs`; AWE `AudioCheckSelection`, `AudioEntryRow`,
`CanvasCheckSelection`, `CanvasSourceRow`, `TexturesTab{.xaml,.xaml.cs,.Checks.cs}`,
localized captions and `CanvasCheckSelectionTests`. Details and interaction
checklist: AWE `docs/texture-export-checks.md`.

**Evidence:** canonical runner `TestOutput/archive-waveform-20260914/`:
`DynamicChecksCoreBuild01` / `CoreTests01` identify **e00bd7a**, 48/48, zero skips.
**43d0789** narrows one private return type to remove new CA1859; AWE compiles and
exercises this exact version. `DynamicChecksAwtBuild01` passes with 47 warnings
(25 existing AWE, 17 vendored SharpGLTF, five existing Shared generator warnings),
zero errors; `AwtTests01` passes 57/57 including unchanged Audio and Canvas CLI
cases. `WindowsBuild01` passed with 14 warnings; **e4c881c**'s attempted static
XAML handler failed CS0176 in `WindowsBuild02`. **f841c7c** restores the required
instance handler and ignores loads after disposal; `WindowsBuild03` passes with
13 existing warnings and zero errors. All runs retain locked restore, isolated
single-node compilation and the default 4 GiB admission gate. The final Shared
documentation only removes an overly broad complexity claim; runtime is unchanged.

## Previous AWE increment: recoverable media exports and loose thumbnail cache

Audio/Textures use the existing Shared recoverable adapter, typed presenter and
localized terminal status. Expected item failures retain captured relative paths,
container names/offsets and original errors while later items continue. Both retain
their source through admission and retirement; replaced-source picker results are
rejected. Existing admitted-job cancellation rules, output bytes/layouts and CLI
failure behavior remain. Texture requests keep their legacy skip default outside
the new explicit GUI recovery path. Readers/caches retire after jobs drain.

`LooseImageThumbnailProducer` uses the window-owned cache and existing worker,
sharing the 512 MiB application disk budget and cache-clear action. Identity and
pixels use one owned snapshot of at most 16 MiB, with source/occurrence, recipe,
size and content hash in the key. Larger inputs retain streamed decode/fitting;
decoded-pixel allocations remain an existing separate limit. There is no new
cache owner or scheduler. Native preview focus, filtering and image scaling stay.

**Files:** AWE `AudioTab*`, `TexturesTab*`, `TextureExport{Request,Operation}`,
`Core/Browsing/LooseImageThumbnailProducer`, its test fixture/cases and
`MediaExportRecoveryTests`. Details: AWE `docs/media-jobs-and-loose-thumbnails.md`.
**Evidence:** `MediaRecoveryLooseCacheAwtBuild01` / `AwtTests01` identify clean
**78731c1 / 4dd6281**: portable Release, 92/92 cases, zero skips. Coverage includes
10 new recovery cases and 18 new cache cases plus existing Audio/Canvas CLI,
export-layout, byte/pixel and OMT cache checks. Existing destinations, original
request/error identity, cancellation, reader disposal, same-size timestamp edits,
reopened hits and unavailable cache storage pass. **b1ffa95** changes test setup
only; **d449bf8** changes docs only. After available memory increased, that exact
checkpoint passes `MediaRecoveryLooseCacheAwtBuild02` (25 existing warnings),
`AwtTests02` (18/18) and `WindowsBuild02` (13 existing warnings), all with zero
errors and the default gate. The earlier admission timeout remains historical.

## Previous AWE increment: native chapter browsing and export

The Scenes catalog streams chapter indexes alongside the existing scene scan.
Search includes authored reference paths; a Chapters category uses the existing
shared filter control. Native structured details preserve ordered occurrences,
duplicate references and start markers. Read failures retain their source paths.
Resolved links open the original scene object; missing, ambiguous, invalid and
outside-root references remain visible without navigation. Resolution prefers the
nearest matching ancestor within the selected root, then a unique complete-path
suffix. It does not replace an authored directory path with a basename guess.

Selected/all exports reuse the existing scene/chapter serializers and Shared
recoverable jobs. Chapters use relative `.loc.txt` paths, distinct from same-stem
scene metadata, regardless of the scene PNG/text/JSON option. Export all captures
the complete catalog independently of visibility filters. Jobs retain their source
lease through cancellation/drain; replacement clears stale rows, rejects picker
results and invalidates navigation. Existing scene rendering and CLI outputs stay
unchanged. Switching chapter/scene presentation retains native control instances
and restores the scene inspector selection.

**Files:** AWE `SceneBrowser{Catalog,CatalogResult,Item}`, `Chapter{Source,ReadFailure}`,
`ChapterPresentation`, `ChapterSceneResolution`, `SceneBrowserExport{Request,Operation}`,
`SceneCatalog`, `SceneCommand`, `ScenesTab*`, captions and focused tests. Shared's
existing controls, source ownership and operations are reused; no Shared runtime
change or consumer pin update was needed. AWE `docs/scene-entity-record-export.md`
describes the workflow and resolution policy.

**Evidence:** initial runtime **50d7b47 / 4dd6281** passes **76/76** focused cases
in `ChapterGuiAwtTests01`. Corpus checks retain 38 chapters and 501 authored rows:
Movie 172 resolved / 27 missing; LightsCameraPants 244 resolved / 58 missing.
No ambiguous or invalid authored rows occur in these staged corpora; synthetic
cases cover those states, stale identities, cancellation and partial failures.
At final runtime **f9e925c**, `ChapterGuiAwtBuild02` passes portable Release
(25 baseline warnings, zero errors), `ChapterGuiAwtTests02` passes **30/30** changed
cases, and `ChapterGuiWindowsBuild02` passes Windows GUI Release (13 baseline
warnings, zero errors; 69.30 seconds compiler time). Receipts live under
`TestOutput/archive-waveform-20260914`. New diagnostics from the initial builds
were repaired without suppression. AWE **5439fca** changes documentation only.
Interactive chapter navigation, keyboard access, localization and source-replacement
GUI checks remain outstanding; these builds do not establish release readiness.

## Previous AWE increment: native definitions and scripts

The existing streamed readers supply every `.def` and recognized nonempty script
in stable source-path order. Prose and empty `.txt` files keep their existing
classification. Definitions show authored duplicate rows and separately labeled,
case-insensitive last-assignment resolution; scripts preserve raw text, tokens,
labels and parsed-row indices without inventing physical line numbers or links.
File and row search use shared native controls, with localized type filters and
retained selection. Source retirement clears stale rows and disables new exports.

Selected/all actions capture parsed inputs and original relative paths before
picking an output folder. They delegate to the existing entity serializers,
retaining `.def.txt` and `.script.txt` suffixes to distinguish same-stem inputs.
Parsed exports can finish after source replacement without reopening retired
files. Shared recoverable jobs report each failed path and preserve successful
outputs. Discovery read failures remain visible in a native expandable panel.
No new Shared implementation or consumer pin was needed.

**Files:** AWE `ScriptBrowserCatalog`, `Gen4Text{Source,Failure,Presentation}`,
`ScriptExport{Request,Operation}`, `ScriptsTab*`, two Gen4 row adapters, localized
captions and three focused test files. Shared's existing browse/detail controls,
source identities, localization and typed operation presenter are reused.

**Evidence:** `Gen4ScriptsGuiAwtBuild01` passes at **779d47b** (27 warnings,
including two new diagnostics since repaired); `Gen4ScriptsGuiAwtTests01` passes
**69/69**, zero skips. This includes 269 definitions, 250 recognized scripts and
4,387 authored properties from the existing Nighty Nightmare corpus; exact output
bytes, duplicate names/keys, source-handle release, cancellation, partial failure,
source identities and pseudo-localization also pass. `Gen4ScriptsGuiWindowsBuild02`
passes at current **311ab4e**, 13 baseline warnings, zero errors. The first Windows
attempt identified a missing typed-presenter success callback, now supplied.
`Gen4ScriptsGuiAwtBuild02` passes at **311ab4e** with 25 baseline warnings and
zero errors; `Gen4ScriptsGuiAwtTests02` passes 6/6 changed presentation cases,
zero skips. AWE **8867c11** changes only the workflow documentation. These are
compiler/portable checks,
not interactive keyboard, focus, source replacement or localization acceptance.
Chapter-index GUI adoption and wider scripts/records work remain open.

## Previous AWE increment: native scene and level metadata exports

The format dropdown defaults to PNG. Metadata uses the same SceneRecord and
EntityRecord serialization as the CLI, without requiring drawable art or marked
grids. A job captures the format and source before its folder picker; metadata
opens its own source rather than borrowing a preview that selection may retire.
Source replacement cancels the job while its existing lease survives retirement.

Shared `RecoverableOperation` wraps the existing handler without adding another
scheduler or source owner. The existing typed presenter retains expected failures
and continues later items, showing each failed relative path and original error.
Confirmed outputs remain; empty PNGs retain their prior skip rules. GUI PNG I/O
failures are now reported rather than silently counted as skips. Cancellation,
unexpected failures and cleanup faults keep the established job behavior. Language
changes resolve retained captions and terminal messages without restarting work.
CLI commands, options, paths, byte formats and exit behavior are unchanged.

**Files:** AWE ScenesTab/Gen4Tab XAML and export/lifecycle bindings,
`SceneExport{Format,Request,Operation}`, `Gen4LevelExport{Request,Operation}`,
app captions and the two new metadata job test files. Shared owns
`Core/Operations/{OperationAttempt,RecoverableOperation,OperationAttemptText}`,
`WinUI/Operations/RecoverableExportStatus`, common status text and Core tests.
See AWE `docs/scene-entity-record-export.md` for behavior and remaining workflows.

**Evidence:** Shared `MetadataGuiCoreBuild03` / `MetadataGuiCoreTests03` pass
exact **4dd6281** (44 baseline warnings, zero errors; **9/9**, zero skips).
AWE `MetadataGuiAwtTests01` passes **62/62** at **a451b8d / 4dd6281**, including
exact text/JSON parity, PNG raster parity, no-art/no-grid metadata, source disposal,
cancellation, safe relative paths and a real success/failure/success batch.
Current **4d4c5fc** only changes asynchronous test reads/disposal:
`MetadataGuiAwtBuild03` passes portable Release (25 baseline warnings, zero
errors), and `MetadataGuiAwtTests03` passes **25/25**, zero skips.
`MetadataGuiWindowsBuild01` passes Windows GUI Release at the same clean
source/pin (13 baseline warnings, zero errors; 76.92 seconds compiler time).
Initial new diagnostic/test-signature findings were corrected without suppression;
earlier receipts remain historical. No unaffected suite or corpus was rerun.

Interactive format selection, keyboard/localization/source replacement and release
publishing remain open. Chapter indexes, class definitions and decoded script GUI
exports still need their applicable presentation. The six-milestone program is not
complete. No public push, backup, clone, payload copy or corpus deletion occurred.

## Earlier Shared and AWE checkpoint evidence

Canonical Shared **1c2f5b7cb7e1a71ef1b5fc5ee089c16a9c219c84** adds the
peer-requested GLB policy for unused zero tangents. `ModelGltfGeometry.cs` fills
only finite zero XYZ slots with exact authored +/-1 handedness and no index
references, using UnitX and a counted, unbounded Degraded fidelity row. Referenced
zero tangents, nonfinite values and invalid signs remain unsupported. Original
vertex identity, indices, source bits and morph deltas are retained; mixed
nonzero normalization keeps its separate measured angular bound. Reference-mask
scratch is O(vertices), with one additional O(indices) scan when needed.

**Validation:** `UnusedTangentMediaBuild01` passes Release (95 existing warnings,
zero errors; no new diagnostic names either changed file).
`UnusedTangentMediaTests01` passes **74/74**, zero skips, including 14 new unused
slot/GLB readback cases and affected geometry admission/normal/tangent tests.
Both receipts identify this exact committed source and default 4 GiB admission.
BMT's actual `go.nif` adoption/corpus rerun belongs to its peer session and remains
pending; no consumer pin changed. New coverage is in
`tests/Slfx77.Multitool.Media.Tests/Models/ModelGlbUnusedTangentTests.cs`.

AWE main **5bede86**, exact Shared **c3f2134**, now reads generation-4 definition
and script files incrementally through Shared. Portable Release passes with 25
baseline warnings, zero errors; the runtime at **9b1ac80** passes 50/50 affected
cases, including the existing private text corpus. The only later changes fix
runner-token use in tests, whose 25 affected cases also pass. Canonical Shared
**c3f2134** passes Core Release and 15/15 byte-line reader cases.

Checks use the maintained default 4 GiB admission requirement. AWE main is clean;
no foundation process remains live. The last Windows GUI Release evidence remains
**4f4796e / a86ee74**, before this portable reader/CLI-only change. GUI interaction,
publishing, portrait appearance and all remaining M1–M6/TB1–TB6 gates remain open.

## Previous AWE increment: incremental generation-4 text input

Runtime **9b1ac804976ae5db5846f7b493dc6e6a341e4488**, with test-only cleanup
**5bede867b8484f8c0e6f4b4f7f2dae93a8fb9369**, pins canonical Shared
**c3f213422bd7223841359df71de606ec69288279**. The entity CLI opens one source
handle, incrementally decodes definitions/scripts, and closes the handle before
reporting or staged export. It no longer holds a whole encoded file, a whole
source string and a split-line array. Script classification is computed during
parsing. Definition/script discovery now receives the command cancellation token.
Existing byte-array/text entry points, Windows-1252 mapping, LF-only boundaries,
raw CR/whitespace, duplicate-key policy, classification, outputs and exits remain.

**Files:** Shared `Core/IO/ByteLineReader.cs` and its Core tests; AWE `EntityCommand`,
`Gen4Catalog`, `DefFile`, `Gen4ScriptFile`, `Gen4TextLines`, five focused test files,
and `docs/scene-entity-record-export.md`. The shared reader borrows nonseekable
inputs, reads at most 4 KiB per request, returns owned line arrays and retires its
pooled storage on completion, cancellation, read failure or early disposal.
Scratch space is O(longest line + 4096), not constant total memory: parsed rows,
strings and tokens still scale with the document. No format-specific line cap
was introduced; individual synchronous filesystem calls remain noninterruptible.

**Evidence:** `Gen4TextStreamCoreBuild01` passes (44 existing warnings, zero
errors); `Gen4TextStreamCoreTests01` passes **15/15**, no skips.
`Gen4TextStreamAwtTests01` passes **50/50**, no skips at **9b1ac80 / c3f2134**:
exact CLI export bytes/paths/counters, canceled and denied sources, retained prior
outputs, borrowed stream lifetime, long and short reads, all high encoding bytes,
and the actual Nighty Nightmare text corpus. The census remains **269 definitions,
4,387 entries, 145 keys, 38 duplicate-key files**, including the `click` button
condition; **260 text files = 250 scripts + 7 prose + 3 empty**.
`Gen4TextStreamAwtBuild02` passes current **5bede86 / c3f2134** portable Release
with 25 baseline warnings and zero errors. Its **25/25** affected test-cleanup
cases pass in `Gen4TextStreamAwtTests02`; unchanged corpus/export tests were not
repeated. Initial test cancellation diagnostics were fixed without suppression.

This completes the identified Gen4 input-buffering slice. GUI metadata-export
adoption, broader reader/processing work and all release/platform acceptance stay
open. This change adds no GUI layout or playback behavior, so no new GUI or
published-binary acceptance is claimed. Other consumers and BMT's branch/index/pin
are unchanged. No backups, clones, payload copies, corpus deletion or public push.

## Previous AWE increment: native original-source records

Runtime **00fb7aefbff77e7397c2e5fdf6464c41e033d8c0**, with the Windows diagnostic
correction **4f4796e82d1e41f5ba02da2df6f9ebcbf2253cf8**, pins Shared
**a86ee7474595a169c208e583f1599836ac75f98d**. Models uses its existing Details
pane; Levels gains an initially collapsed native Details pane. Shared's Open
Source command resolves the selected original node through the retained
composition, preserving duplicate placement identity, camera and animation.
The inspector shows source-local transforms, mesh/material counts, skin palette,
provenance and bounded metadata. Labels and source strings never authorize file
opening. Source replacement cancels the existing presentation lifetime.

**Shared files:** `Core/Models/Inspection/ModelInspectionSource{,Resolver,Presentation}.cs`,
shared en-US captions and the two matching Core test files. **AWE files:**
`App/Helpers/NativeModelPresenter.cs`, Models/Levels code, Levels XAML and
`docs/native-source-inspection.md`. Shared resolution and presentation are reused;
AWE only retains its existing preview lifetime and opens the native inspector.

**Evidence:** `InspectionSourceCoreBuild02` passes canonical **d37a8e4** with
44 existing warnings and zero errors; `InspectionSourceCoreTests02` passes
**38/38**, zero skips. Cases cover direct/provider node mapping, repeated
placements, stale domains, malformed references, bounded metadata and cancellation,
plus existing composition and structured-document behavior. **d37a8e4** changes
only test cancellation after the runtime checkpoint; the earlier 38/38 receipt
at **a86ee74** remains historical evidence.

`InspectionSourceAwtBuild01` passes portable Release at **00fb7ae / a86ee74**
with 47 warnings, zero errors. Relative to the prior incremental 25-warning
build, the rebuild emits the same 17 vendored SharpGLTF diagnostics and five
existing Shared source-generator diagnostics; none names the new implementation.
`InspectionSourceAwtTests01` passes **47/47**, zero skips, covering scene
composition/preparation, existing details, export jobs and source dumps.
`InspectionSourceGuiBuild02` passes current **4f4796e / a86ee74** Windows GUI
Release with 13 baseline warnings, zero errors (72.93 seconds). Initial new
test/GUI diagnostic findings were corrected; no unaffected suites were rerun.

This closes an original normalized-node inspection slice, not physical-file or
game-specific record navigation. Interactive Open Source, keyboard/focus,
localization and source-replacement GUI checks remain open, along with portraits,
remaining M4/M5 adapters and release acceptance. Other application pins and BMT
source/index are unchanged. No backups, clones, payload copies or public pushes.

## Previous AWE increment: staged scene/entity metadata exports

AWE main **9fe47095defa94d9982474ccb8923638cd81fd61**, unchanged Shared
**e0379b3**, contains runtime extraction **0592a7e** and its test diagnostic fixes.
Scene/chapter and entity text/JSON serialization now run through portable
executable adapters using Shared's `StagedStreamExport`. Output is streamed and
only completed files replace their destinations. Scene grid export forwards
cancellation through cell conversion to the shared PNG publisher. Command names,
paths, field order and text representations remain unchanged; capability reporting
adds `scene.export-records` and `entity.export-records`.

**Files:** `CLI/SceneCommand.cs`, `CLI/EntityCommand.cs`,
`Core/Operations/{SceneRecordExport*,EntityRecordExport*,AweOperations}.cs`,
three scene test files, `EntityRecordExportOperationTests`, capability tests,
and AWE `docs/scene-entity-record-export.md`.

`SceneEntityRecordBuild02` passes portable Release (25 baseline warnings, zero
errors). `SceneEntityRecordTests02` passes **59/59**, no failures or skips:
legacy text/JSON bytes, case-sensitive entity property identity and last-wins
ordering, definition/script formatting, source ownership, partial-generation
cancellation/failure, prior-output retention, relative CLI paths and grid colors.
The original Entity CLI regression tests remain unchanged. The first build's two
new test diagnostics were fixed; its 59/59 pass remains historical evidence.
`SceneEntityRecordGuiBuild01` passes Windows GUI Release at the same source and
pin (13 baseline warnings, zero errors, 69.78 seconds). Source and pin stayed clean
during all final checks; the default 4 GiB gate was retained. No GUI interaction or
publish acceptance is claimed. Other applications and Shared runtime are unchanged;
no foundation build/test process remains live.

This closes one metadata-processing extraction slice, not the complete M3 gate.
Definition/script source buffering and GUI metadata-export adoption are unchanged.
All six milestones and TB1–TB6 remain incomplete; existing portrait and interactive
Levels acceptance gaps remain open.

## Previous AWE increment: registered Granny idles in Levels

AWE main **a0b44a2d34a1aebe0074dfb8bc81a3b91d367c0d** pins unchanged Shared
**e0379b3**. Composed native Levels now supplies the verified installation-local
IDLE clip for placed Granny 1 actors, reusing Models' authored membership and
executable-revision evidence. Geometry, materials, texture resolution and rig stay
with the selected model; complete matching animation and both source identities
flow into the existing shared simultaneous timeline. Equal model references reuse
one immutable template per preparation, while placement node/skin/clip domains
remain separate. Ground lift continues to use the rest pose.

No registration means rest, with no guessed neighboring clip. An unusable verified
clip retains rest and reports its filename and failure. Cancellation is propagated,
and an invalid model still fails. Public legacy assembly and CLI export retain
their static behavior. The now-unreachable legacy-to-shared template adaptation
helper is removed; all composed source families already have direct producers.

**Files:** `LevelGrannySceneBuilder`, `LevelAssembler`, `LevelSceneComposition`,
`LevelGrannySceneBuilderTests`, `LevelGrannyIdleCompositionTests`, and AWE
`docs/levels-granny-idle.md`. `LevelsGrannyIdleBuild01` passes portable Release
with 25 baseline warnings and zero errors. `LevelsGrannyIdleTests01` passes
**26/26**, no failures/skips: exact registered Jimmy/Cindy channels and appearance,
unverified evidence, cancellation, invalid bodies, missing/corrupt/channel-less
idle fallback, retained source data, composition timelines, and the real level3c
route. That route verifies changed posed rigs, loop membership, original source
identities and skin mappings, then unchanged legacy population and static clips.

`LevelsGrannyIdleGuiBuild01` passes against the same commit and pin with 13
baseline warnings, zero errors and 65.69 seconds elapsed. Source and pin stayed
clean throughout all three checks. Actual interactive Levels playback and broader
rendered acceptance remain open; the
native computer-use pipe is unavailable. Existing portrait appearance gaps remain
separate. No Shared runtime or other consumer pin changed.

## Previous accepted application checkpoint

AWE main **11b01323256b9f4a3def514d582f9c485af71335** pins Shared
**e0379b3e296f0655f85b622e1e8e2eeb8b1c7503**. Its source tree was clean before and
after the checks. `LevelsDirectBuild04` passes with 25 warnings and zero errors;
`LevelsDirectTests02` passes all **69/69** selected cases in 35.187 seconds.
`LevelsDirectGuiBuild01` passes Windows GUI Release with 13 warnings, zero errors
and 74.10 seconds elapsed at the same source and pin. Receipts are in `TestOutput/archive-waveform-20260914/` in canonical Shared.
No Shared runtime or consumer pin changed during these application repairs.

**Native capture:** `Granny2NativePortrait03` at **11b0132 / e0379b3** completes
rest, idle-at-zero and idle-at-0.5-second runs with exit code zero. Each output is
480×320 with 2,452 triangles. Reviewed PNGs show a recognizable textured actor and
distinct animated poses, establishing current native execution. The camera looks
steeply downward and includes the full body; this does not establish accepted
head-and-shoulders presentation. Tracing confirms one framing operation and no
silent full-model fallback. The recorded Biologist face tilts upward 12.8 degrees,
so the specified face-relative isometric basis produces about 43.7 degrees of
world elevation. The face remains centered, and the crop fits the measured region
symmetrically, including the hat. No camera math change is justified by this
observation alone. `Granny1NativePortrait01` also completes three textured Jimmy
rest/idle captures with the same payload; its extended hair reaches beyond the
crop and substantial body geometry remains visible. General portrait appearance
and interactive gallery acceptance remain open. These receipts contain no
peak-working-set measurement; no measured-memory claim is made.

**Implementation:** **fbd9b75** prepares composed ASE entities through the same
direct appearance builder as Models. Complete case-insensitive mesh/PNG/opacity
recipes prevent different `PNGFile` values from inheriting the first placement's
texture while equal recipes retain sharing. Donor selection, class additive rules,
poses, UV wrapping and the public legacy assembly route remain preserved.
**6d0646b** builds sprite quads, materials, images, placements and axial billboards
directly with Shared scene types. Equal recipes share geometry; different recipes
retain independent image identities even when labels match. Complete eight-frame
atom groups retain authored frame numbers and the `16384f / 20f` millisecond
period through the existing Shared presentation clock. Incomplete groups remain
unsupported. Granny Levels reads use the bounded 512 MiB source reader and token.

**Cancellation:** **ddc3106** carries the existing source token through catalog
scenario discovery, assembly validation and Granny/ASE/sprite/sky companion lookup;
**0116271** propagates it through the four CLI scenario selection/listing calls.
Cancellation preserves its token. Direct-file precedence, extension patterns,
first-match order, uncanceled I/O fallback, original overloads, CLI options and
messages remain unchanged. An individual synchronous filesystem enumeration step
is noninterruptible; cancellation is cooperative between results. The ten focused
lookup/scenario cases, eight ASE cases and four sprite cases are included in the
69-case passing selection.

**Current files:** AWE `LevelAssembler`, `LevelSceneComposition`,
`LevelSpriteSceneBuilder`, `AseModelAppearanceBuilder`, `AseAppearanceMaterials`,
`AseAppearanceOptions`, `AseTemplateRecipeComparer`, `LevelBrowserCatalog`,
`MeshCommand`, `CaptureCommand`, their focused tests, and the Levels appearance
documents. **1276c4d** fixes fixture compilation and preparation diagnostics;
**11b0132** fixes a synthetic ASE face-list brace that caused its UV section to be
consumed by line-based parsing. The fixture now asserts its intended `(2, 1)` UV
before testing repeat wrapping. The runtime wrap policy and assertion remain
unchanged; no production behavior was relaxed to make the test pass.

**Historical attempts:** `LevelsAseDirectBuild01` at **fbd9b75** timed out before
compilation at the 4 GiB gate. `LevelsDirectBuild02` at **0116271** failed on a
fixture-local variable collision; **1276c4d** repairs it and its portable Build03
passed. `LevelsDirectTests01` then passed 68/69, exposing the malformed ASE fixture
corrected in **11b0132**. Build04 and Tests02 above supersede these failed attempts
for current-source acceptance without erasing their receipts.

The previous **58f91c7 / e0379b3** passes portable Release (26 warnings, zero
errors), Windows GUI Release (15 warnings, zero errors), and **136/136** affected
cases, including source JSON export and staged Granny portrait/capture tests.
Receipts: `AwtModelSourceJsonBuild02`, `AwtModelSourceJsonGuiBuild01`,
`AwtModelSourceJsonTests01`. `Granny2NativePortrait02` timed out before execution
at the default memory gate and produced no images. These historical Windows and
test results do not establish accepted portrait framing, Source JSON GUI interaction
or release readiness; the current Windows build and captures are recorded above.

## Current Shared increments: tangent and unused-normal export repair

Canonical Shared **0fe32128baebce89f0c814da72cf1717adb205f6** contains runtime
**20ef6db** (tangent normalization) and **8eaefd4** (unused zero-normal slots).
`TangentUnusedNormalMediaBuild02` passes Release with 95 warnings and zero errors;
`TangentUnusedNormalMediaTests01` passes **88/88** geometry/admission/writer and
actual GLB readback cases. `TangentUnusedNormalNativePolicyTests01` separately
passes **29/29** native numeric/publication cases. The two selections are disjoint,
for **117/117** affected cases with no failures or skips. Recorded peer-only
documentation/license changes were unchanged throughout; this is scoped runtime
verification, not a clean publish claim or BMT corpus acceptance.

Finite, nonzero tangent directions outside GLB's existing unit-length tolerance
are normalized with the same double-precision operation in planning and writing.
Already accepted lanes, exact handedness signs, vertex order and source documents
remain unchanged. `geometry.tangents-normalized` reports measured angular error
with a 0.1-degree budget; this does not establish complete shading fidelity.
Zero/nonfinite directions and missing handedness remain unsupported. Tangent
morph deltas stay exact, with separate **Degraded**
`geometry/morph-tangent-deformation` evidence and no invented animation bound.
Cross/dot `atan2` measurement detects the approximately `2.735010795e-7` degree
change in the binary16 `(0.60009765625, 0.7998046875)` regression case.

The zero-normal follow-up retains every vertex slot and side channel, filling only
unused zero-normal slots with `(0, 1, 0)` for strict unit-normal GLB storage. It
reports their count as **Degraded** `geometry/unreferenced-normal-slots` without
claiming a source direction or angular bound. Referenced degenerate/canceling zero
normals remain unsupported. Native repair APIs and their strict default scratch
policy remain unchanged. Readback checks cover retained positions, UVs, morphs,
indices and source bits as well as the unchanged native rejection policy.

**Files:** `ModelGltfGeometry`, `SceneVertexNormals`, geometry/primitive-admission
and GLB readback tests. BMT corpus validation and consumer/release acceptance remain
separate. AWE retains **e0379b3**. The earlier `TangentUnusedNormalMediaBuild01` at
**d8f4434** timed out at admission before compilation; its terminal receipt is
historical and is superseded by Build02 for these Shared runtime increments.

## Recent shared implementation: explicit zero-normal export repair

Shared **71e647b** addresses the Bethesda-reported GLB refusal for zero-length
vertex normals. `ModelGltfGeometry` now reconstructs only absent directions from
area-weighted incident triangles and reports **Degraded** with reason
`geometry.zero-normals-reconstructed`. It does not assert an angular bound where
the source supplied no direction. Existing authored-normal normalization stays
unchanged; source documents, vertex identities and seams remain intact. The
material's clockwise-front rule is applied to the reconstructed directions as
well as final triangle order. Normal morph deltas remain retained with explicit
unbounded deformation evidence when their base normals change.

`SceneMissingNormalAccumulator` shares the existing native preparation math with
export planning/application. Planning allocates normal/area scratch storage,
not derived vertex buffers. Degenerate, cancelling or unreferenced missing normals
remain unsupported. Public `SceneVertexNormals.NormalizeAndRepair` retains its
normalization threshold, exception behavior and atomic publication.

**Verified:** Shared Release at documentation checkpoint **2edd2d2** (runtime
**71e647b**) passes with 95 warnings and zero errors; all **99/99** affected normal,
primitive admission, GLB geometry and writer cases pass, no skips. Actual GLB
readback covers mixed authored/reconstructed normals, clockwise fronts, split
vertices and retained morph deltas. Receipts: `ZeroNormalMediaBuild01` and
`ZeroNormalMediaTests01`. The 22 warnings surfaced beyond the earlier 73-warning
Media receipt are 17 existing vendored SharpGLTF diagnostics and the five already
documented source-generator span diagnostics; edited paths add no warning.
BMT reports adoption at **6c94992** with 536 targeted tests passing. Its corpus
check identified the unused-normal case now addressed by **8eaefd4** above;
acceptance of that follow-up remains pending. AWE retains its earlier pin.

**Files:** Shared Media `SceneVertexNormals`, new `SceneMissingNormalAccumulator`,
`ModelGltfGeometry`/`ModelGltfGeometryPlan`, `ModelGltfPrimitives`,
`ModelGltfAdmission`, `ModelGltfLowering`, two existing admission/geometry tests,
and new `SceneMissingNormalRepairTests`/`ModelGlbZeroNormalTests`.
Shared source claims are released. AWE portrait evidence is **b78472a / e0379b3** below;
BMT source, staging and pin remain peer-owned and untouched.

## Current AWE increment: shared portrait anatomy and source bindings

AWE main **b78472a** (implementation **0f9545e**) pins Shared **e0379b3**.
Shared `Core/Presentation/PortraitAnatomyBinding` measures explicit posed face
landmarks and region geometry, with replacement-document and bounded-copy checks.
Source bone names stay in AWE adapters. Existing Granny 1 anatomy and the measured
Granny 2 Biologist/Winthorp profile use this implementation. Authored GR2 names
survive native normalization; historical GLB metadata remains unchanged.

The Models gallery and additive `capture --portrait` share `ModelPortraitCapture`:
transparent native artwork with orthographic isometric face framing. Unsupported
gallery entries retain the labeled full-model fallback; explicit portraits require
supported anatomy. Registered idle, explicitly selected clip and rest pose remain
distinct. Recipe v13 invalidates older crops. This is a narrow measured GR2 profile,
not complete actor or TB4 acceptance.

**Verified:** Shared Core Release and **51/51** portrait cases pass. Core binaries
were built at **e0379b3** and unchanged through **2edd2d2**; the
`PortraitAnatomyCoreTests03/source-correspondence.json` receipt records hashes.
AWE portable Release at **b78472a / e0379b3** passes with 28 warnings and no errors;
all **134/134** affected portrait/capture/GR2 metadata and appearance cases pass,
including staged Granny corpus tests, with no skips. Receipts:
`AwtGrannyPortraitBuild04`, `AwtGrannyPortraitTests02`.

The earlier AWE run at **0f9545e** passed 133/134 cases. Its one failure assumed
that the face pointed along global +Z. An independent source-matrix calculation
measured a 12.8-degree upward tilt; **b78472a** replaces that assumption with
specific measured face/anchor/up expectations. No runtime behavior changed to
satisfy the test. Provenance is in AWE `docs/granny-portrait-bindings.md`.

Windows GUI Release also passes at **b78472a / e0379b3**, 19 warnings and zero
errors (`AwtGrannyPortraitGuiBuild01`). `Granny2NativePortrait01` timed out after
120 seconds at the unchanged 4 GiB admission gate; no capture process or image
was produced. Actual portraits remain unverified. Earlier whole-actor captures
belong to earlier commits and do not validate this crop. **372613f** and **bb9c2fb**
subsequently simplify equivalent portrait dispatch/binding code to remove five
new analyzer findings; their portable and Windows builds pass at **58f91c7**
with the Models action below.

**Current files:** Shared `Presentation/PortraitAnatomyBinding` and its tests;
AWE `Gr2ModelBuilder`, `ModelRigPreparation`, `ModelNeutralSceneAdapter`,
`Gr2ModelAppearanceBuilder`, `GrnPortraitBinding`, `Gr2PortraitBinding`,
`ModelPortraitBinding`, `ModelThumbnailSource`, `ModelPortraitCapture`,
`NativeCapture`, `CaptureCommand`, focused tests and the binding note.
Source is committed in canonical Shared and AWE main. BMT peer source, staging
and pin remain untouched. No backups, clones or public publication.

**Implemented after the portrait checkpoint:** AWE Models source JSON export at **58f91c7**.
Files: `ModelsTab.xaml` / `.xaml.cs`, `Resources/en-US.json`, new
`Core/Operations/ModelSourceDumpRequest` / `ModelSourceDumpOperation`, the existing
`ModelExportJobRequest` / `ModelExportJobOperation`, and focused job tests.
The native action captures source, OMT ordinal and Granny animation before the
picker, independently of preview success. It reuses the pane-owned job and Shared
streamed dump/staging implementation. Optional units, native-data inclusion and
explicit overwrite remain workflow choices. The application implementation is committed in the
main checkout. At **58f91c7 / e0379b3**, portable and Windows Release builds
pass and all **136/136** focused source-dump, export-job, portrait and capture
cases pass, no skips. Source JSON picker interaction remains pending. A second
native portrait attempt again timed out before admission; all root build/capture
handles are terminal. No Shared contract changes.

Next: compile and test the committed direct ASE Levels adoption, then finish
native portrait/source JSON interaction when memory admission permits. Remaining Models/Levels and all M1-M6/TB1-TB6 requirements
remain active. Receipts live under `TestOutput/archive-waveform-20260914`.

## Previous increment: exact model JSON dump

Shared **3969790** (feature **ac54f37**) implements `Core/Models/Inspection/Dump`: source-generated
serialization, explicit exact-payload converters, bounded output and the existing
read/memory lifetime. The four new byte/expression views remain internal. AWE
**a10ccab** (adoption **7cbeecd**, feature **38228fd**), exact clean Shared **3969790**, adopts it through `mesh dump <input>
[--native]`, `ModelDumpCommand` and `ModelWorkflow`. Only AWE's pin moved.

The schema retains geometry, animation, original image bytes, attribute stride
padding, raw-native absence, source identities and typed diagnostic arguments.
Strings containing isolated UTF-16 surrogates have an explicit exact binary form.
A 64 KiB sink coalesces nested serializer drains. Output stays borrowed, and
completed JSON remains recorded through late cancellation or failed retirement.
The CLI writes JSON only to stdout and failures to stderr. See the
[wire schema and ownership contract](docs/model-dump-json.md).

**Verified:** Shared Release builds and all 25 new Core cases (14 serializer,
11 operation) plus the reflection-disabled Media case pass at **3969790**.
AWE portable Release and all **31/31** dump/package cases pass at
**7cbeecd / 3969790**. The following **a10ccab** only names an existing expected
test array to fix CA1861; application runtime is unchanged. No skips.

The first Core build succeeded at **9e89603 / ac54f37**, but its tests passed
11 and failed 14: a parameterless generated context omitted the declared naming
policy and converters. **3969790** copies generated default options into a
private per-write context; the same tests now pass. Seven new Shared test warnings
are also fixed. Five visible `SYSLIB1225` diagnostics concern unused span metadata;
their narrow exception and converter coverage are in the schema document.
The earlier `ModelDumpCoreBuild01` remains a pre-compilation admission timeout.

Receipts: `ModelDumpCoreBuild02` / `ModelDumpCoreTests01` (historical failure),
`ModelDumpCoreBuild03` / `ModelDumpCoreTests02`, `ModelDumpMediaBuild01` /
`ModelDumpMediaTests01`, and `AwtModelDumpBuild01` / `AwtModelDumpTests01`, all
under `TestOutput/archive-waveform-20260914`. All used default 4 GiB admission.
Windows GUI Release also passes at **a10ccab / 3969790** in
`AwtModelDumpGuiBuild01` (13 warnings, zero errors). All handles are terminal.

**Native capture:** `Gr2BinkBiologistNative01` runs that exact Windows payload
against `biologist_model.GR2` and explicit `biologist_idle1.GR2`: all three
480×320 offscreen captures return zero and show a textured, complete actor.
Rest, idle at zero and idle at 0.5 seconds are distinct; the two idle captures
show pose changes. Each reports 2,452 triangles and only the existing
`awt.gr2.derived-appearance` diagnostic. The receipt includes source, animation,
executable, assembly and PNG hashes; it contains no usable peak-memory value.
Images remain in ignored TestOutput (about 64 KiB total), not the repository.
This is production native capture evidence, not game-reference image parity:
automatic framing varies by pose. It does not validate gallery interaction,
face-centered portrait framing, all characters or full Models/Levels fidelity.

**Current files:** Shared `Core/Models/Inspection/Dump`, four internal views in
`DocumentText`, `SceneImageMipLevel`, `SceneAttributeStream` and `SceneNativeState`,
five serializer test/helper files, operation test/helper and the Media trimmed-host
case; AWE `ModelDumpCommand`, registration, `ModelWorkflow`, command/workflow tests,
README and `docs/model-dump-workflow.md`. All source claims are released.

The next portrait increment is recorded above; the remaining Models/Levels
interaction and fidelity gates remain in the application workflow.
Do not repeat the passing scoped portable checks without a relevant source change.
No push, new checkout, backup or corpus cleanup. All six milestones and TB1–TB6
remain active; exact serialization does not establish reader or rendering fidelity.

## Previous increment: shared model package preparation

Shared **2aa1358** adds `Media.Blender/Operations/ModelPackageOperation` with
immutable request/result types and invariant text formatting. It reuses the
existing source registry, memory gate, read lifetime, option snapshot and path
policy. Recognition, conversion-purpose preparation, staged ZIP publication and
input/cache retirement now have one implementation. Source owners remain borrowed.
Committed output stays recorded after late cancellation; cleanup failures remain
independent and return failed handles. Packages retain planned fidelity, not a
claim of successful Blender import or rendered parity.

AWE **283d98e** (feature **5508909**), exact clean Shared **2aa1358**, adopts the operation through
`mesh package <input> <output.zip> --source-meters-per-unit <value>` and its existing
`ModelWorkflow`. It preserves OMT/Granny source choices, resolves relative output
from the invocation directory, and retains the companion source through cleanup.
Terminal reporting preserves the operation's outcome if cancellation arrives late.
Only AWE's pin moved; BMT, NMT and OTV remain independently owned checkpoints.

Shared **5c10f4a** supplies the underlying package-only preflight. It validates
ordinary option syntax without settings, PATH, executable probing or launching
Blender. Normal `.blend` conversion still requires ordinary executable preflight.
The peer's zero-normal lowering question remains open; no implicit normal repair
is included.

**Verified Shared scope:** `ModelPackageBuild02` at documentation commit
**e7e2eaf** / runtime **2aa1358** passes Release with zero compiler errors. Its
one NU1900 warning records unavailable NuGet vulnerability metadata. All **75/75**
affected package/preflight/publication tests pass without skips in
`ModelPackageTests02`, including all 35 new cases. Tests01 rejected an invalid
wildcard expression before discovery; the corrected Tests02 ran the intended
classes. Build01 remains the earlier 4 GiB admission timeout.

**Consumer acceptance:** AWE `5508909 / 2aa1358` passes portable Release in
`AwtModelPackageBuild01`. Four new analyzer warnings are corrected in **283d98e**:
keep overloads adjacent and await the test ZIP reads. `AwtModelPackageTests01`
timed out before test execution at default 4 GiB (21:54:40-21:56:42 UTC); all 16
AWE package cases remain unrun. `AwtModelPackageBuild02` also timed out before
compilation at default 4 GiB (21:57:59-22:00:01 UTC). All root handles are terminal.
The corrected 283d98e build, Windows GUI and current-source native captures remain pending.
No texture rendering or platform-release acceptance is inferred from package tests.

**Current files:** Shared `Core/Models` reuse helpers, `Media.Blender/Operations`,
its README and focused package tests; AWE `ModelPackageCommand`, `ModelWorkflow`,
command registration, focused tests and `docs/model-package-workflow.md`.
File claims are released. Next: finish the corrected AWE build, run its 16 package
cases, then build Windows GUI and complete native texture/pose captures.
No push, backup, new checkout or public release.

## Previous verified increment: managed Granny 2 Bink texture decoding

AWE implementation **8c0751e** (thumbnail change **a877395**), exact clean Shared pin **f01a27d**, implements encoding-3
texture decoding for both entropy revisions. The bounded managed codec lives in
AWE `Core/Formats/Granny/Textures/`; `Gr2TextureDecoder` and
`GrannyTextureExporter` use it for production model/texture preparation and every
authored mip. External companions and explicit codec callbacks keep precedence.
Unknown revisions still retain unresolved material requirements. No Shared
runtime change or other consumer pin change is part of this increment.

**Verified at 93aeec0:** portable Release and **122/122** focused cases, no skips.
Every staged Bink texture matches the independent local Granny runtime byte for
byte: **1,453 textures / 1,453 mips**, split into subformats 0=603, 4=568, 5=282.
The pinned opaque/alpha hashes, production PNG output and SpongeBob's skinned
model preparation pass. The first run at ab4b490 passed 118 cases, failed two
terminal-lookahead cases and skipped the not-yet-built native oracle. 93aeec0
bounds terminal lookahead to one zero word; the rerun passes without skips.
The developer-only oracle also builds; its runtime and private fixtures are not
production dependencies or distributed assets.

**Current verified source:** a877395 passes portable Release and **37/37**
additional focused cases, no skips. All 1,480 supported staged textures decode
and export through the production path. Raw subformats 0–7 and scaled-RGB
subformats 2/7 match the native reference; companion precedence and Biologist's
embedded texture also pass. Earlier Build03/04 admission timeouts remain historical
receipts; Build05 and Tests03 ran at the unchanged default 4 GiB gate.

**Thumbnail implementation:** the managed-texture appearance profile invalidates
old cached artwork. Explicit Granny animation selection now samples the first
authored clip at zero, matching the Models viewer, instead of rendering rest.
The tooltip identifies the selected clip without inventing a registered idle.
Recipe v12 retains exact source/companion/animation identity and existing verified
idle face framing. Five new portable cases cover selection, multi-clip defaults,
source/texture invalidation and shared/application pseudo-localized messages.
Granny 2 still uses explicit full-model framing until its face binding is implemented.

**Historical acceptance:** Windows GUI Release passes at 3d33291 (documentation on
a877395). Its one new catalog-type warning is fixed in 8c0751e; that final rebuild
timed out at default 4 GiB admission before compilation. The first GUI attempt also timed out before
compilation; the retry admitted normally after memory recovered. The current-source
GUI/native capture closure is recorded in the first section above.
Main source includes the owned codec and its
MIT upstream attribution; owned newer entropy code remains 0BSD. Imported notices
are distributed explicitly. No broad license conversion is inferred.

Receipts: `TestOutput/archive-waveform-20260914/Gr2BinkManagedBuild01`,
`Gr2BinkManagedTests01` (historical failures), `Gr2BinkOracleBuild01`,
`Gr2BinkManagedBuild02`, `Gr2BinkManagedTests02`,
`Gr2BinkManagedBuild03`/`04` (terminal admission timeouts),
`Gr2BinkManagedBuild05`, `Gr2BinkManagedTests03`, and
`Gr2BinkManagedGuiBuild01` (terminal admission timeout), `Gr2BinkManagedGuiBuild02`
(passed, 14 warnings including the corrected catalog warning), and
`Gr2BinkManagedGuiBuild03` (terminal admission timeout). Portable Build02 has 24 existing warnings and none
in the new codec files. No rendered actor parity or platform-release gate is
claimed. All build/test handles are terminal. No push, backup or new checkout. All M1–M6/TB1–TB6 work stays tracked
in the existing program.

**Current files:** AWE `Core/Formats/Granny/Textures`, `Gr2ModelAppearanceBuilder`,
`ModelThumbnailPreparation`/`ModelThumbnailAnimation`, `ModelPreviewBuilder`,
`App/Helpers/ModelThumbnailSource`, `ModelsTab`, `ModelThumbnailStringCatalog`,
the application string catalog, codec/export and thumbnail tests. Shared runtime
at that checkpoint remains unchanged. Current native rendering is verified above;
face-centered portraits and the remaining Models/Levels gates stay open.

## Previous verified increment: unresolved Granny 2 texture preparation

AWE main **973a16a**, exact clean Shared pin **f01a27d**, retains an explicit
material-preparation requirement when authored Granny 2 textures have neither a
usable companion nor a successful decoder result. Truly untextured materials and
successful external/codec/embedded precedence are preserved. Exact material and
texture addresses, encoding/subformat, source identity and selected animation stay
available. Preview and thumbnail admission report the requirement; file export
rejects it. The existing deferred compatibility preview remains separate.

Shared checks selected material requirements before native pose allocation and
keeps unreferenced materials outside this capability check. This is not source
lowering or proof that every source scene can be rendered. Shared **086b327** also
integrates Bethesda's `3e63e46` trimmed-host text formatter fix without moving its
consumer pin.

**Verification:** Shared Release builds and **68/68** native material cases plus
**4/4** formatter/material-preparation cases pass. AWE **973a16a / f01a27d** passes
portable Release, **72/72** affected consumer cases and Windows x64 GUI Release.
No cases are skipped: **144 focused cases total**. The first AWE test run at
73d749c passed 71/72; 973a16a corrects its obsolete render-ready test assertion
and the new S6618 warning. The rerun passes. Existing warnings remain; final scoped
build counts are Native 19, Media 72, AWE portable 24 and GUI 13, not full warning
inventories. No new warning was reported in the changed runtime files.

Receipts under `TestOutput/archive-waveform-20260914/`:
`Gr2PreparationNativeBuild01`, `Gr2PreparationNativeTests01`,
`Gr2PreparationMediaBuild01`, `Gr2PreparationMediaTests01`,
`Gr2PreparationAweBuild02`, `Gr2PreparationAweTests02`,
`Gr2PreparationAweGuiBuild01`. First AWE Build01/Tests01 are retained as historical
failure evidence. All builds used serial isolated compilation and default 4 GiB
admission. All handles are terminal. No GUI launch, current corpus capture, public
push or other consumer pin change occurred; main AWE and its pin are clean.

**Files:** Shared `NativeSceneMaterialAdmission`, `PreparedScene`, inspection text
formatter and focused tests; AWE Granny preparation/inspection helpers,
`ModelPreviewPreparation`, `NativeGlbAdmission`, `NativeCapture` and focused tests.

**Next work at that historical checkpoint (implemented above):** bounded Granny 2
encoding-3 texture decoding. Production then handled raw/S3TC only. The existing x86 Granny2Oracle and
locally supplied LCP runtime expose a reference decoder; they are not production
codec integration. Granny 1 BIKi requires a complete container and cannot be fed
this headerless stream unchanged. Use independently checked opaque/alpha/mip
outputs, then validate actual textured actor rendering. No fresh corpus/rendered
claim is made here. All wider M1–M6/TB1–TB6 work remains open.

## Previous verified increment: model validation and registered formats

AWE main **4fbacd4**, exact clean Shared pin **30f1de5**, adds the accepted
`mesh validate` and `mesh formats` routes. Main application source is committed
and reviewable; no other consumer pin changed.

Validation uses the existing Shared read/structure-validation lifetime with an
explicit empty writer list. It retains source-root, OMT and Granny selection,
unknown or explicitly assumed units, cancellation, memory admission and resource
retirement. It invokes no writer discovery, planning or pixel decoding. It reports
normalized-document structure, not complete source-byte coverage or renderability.

Shared's new `Models/Catalog` captures actual registry IDs/order and implemented
inspection/resolution capabilities. Optional reader/writer metadata remains
explicitly unavailable for implementations without providers. Metadata is
immutable, count/field bounded, and capped at eight MiB of retained UTF-16 text.
Shared owns invariant text and `multitool.mesh-formats/1` JSON formatting; capture
opens no source and performs no tool discovery or model operation. GLB/Blender
own conditional admission descriptions. AWE supplies only its four registered
original-source reader profiles; all retain Unknown physical units by default.

**Verification:** Core Release and **39/39** catalog/lifetime cases pass. AWE
portable Release and **70/70** command/workflow cases pass. Windows x64 GUI Release
passes. No cases were skipped. Build warning totals are Core 39, portable AWE 41
and GUI 13; these are scoped incremental builds, not a repository warning census.
No new catalog/validation-file warnings were reported; existing findings remain.

The actual compiled CLI emits clean text/JSON catalogs with four readers and two
writers. `mesh validate` accepts the checked-in two-triangle ASE with exit zero
and no writer reports; a tiny malformed copy fails with exit one and
`Missing vertex index 3 at offset 470.` Payload hashes and reports are retained.
Receipts under `TestOutput/archive-waveform-20260914/`:
`ModelDiagnosticsCoreBuild01`, `ModelDiagnosticsCoreTests01`,
`ModelDiagnosticsAweBuild01`, `ModelDiagnosticsAweTests01`,
`ModelDiagnosticsAweCli01`, `ModelDiagnosticsAweGuiBuild01`.
Shared runs use **30f1de5**; consumer runs use **4fbacd4 / 30f1de5**. All used
serial isolated builds and default 4 GiB admission; no override or GUI launch.

**Changed files:** Shared `Models/Catalog`, both writer classes and static
metadata helpers, focused Core tests; AWE `ModelWorkflow`, four original-source
readers, `AweModelFormatMetadata`, `ModelFormatsCommand`, `ModelValidateCommand`,
registration/banner handling and focused tests/docs. Shared runtime edits were
made only in the canonical repository. All builds and tests are terminal.

**Remaining:** AWE native Models/Levels integration and material/animation/rendered
acceptance; remaining `mesh dump`, package acceptance and later census work;
GUI/corpus/platform/release gates and every outstanding M1–M6/TB1–TB6 requirement.
These diagnostics do not complete AWE migration.

## Previous verified increment: resolved writer fidelity

AWE main **97d2193**, exact clean Shared pin **7c8c00b**, adds
`mesh fidelity <input> --format glb|blend --source-meters-per-unit <factor>`.
It retains source-root, OMT occurrence, explicit Granny animation choices, scale,
complete text/JSON reports and existing exit conventions. It uses Shared's
existing source lifetime, memory policy and formatters. Default `mesh info`
remains pixel-free. Admission does not establish encoded-file, Blender round-trip
or rendered parity.

Canonical Shared **6e8f88a / 7c8c00b** adds `IModelFidelityResolver`, registry
dispatch and opt-in `ModelInfoRequest.ResolveFidelity`. Both writer adapters
reuse their existing resolvers. The registry rejects pending results and changed
feature identities. Core also clears `CollectMaterialPreparation` CA1859.
Shared **d141691** fixes a previously unrun material-test helper call and forwards
test cancellation; runtime source is identical to AWE's **7c8c00b** pin.

**Validation:** all **294 focused cases pass, none skipped**: Core 122, Media 16,
Blender 100 and AWE 56. This covers the new resolver, original-source ASE-to-GLB
resolution, inspection defaults, report/CLI compatibility, cancellation/retirement
and the previously pending material-preparation guards. No full-suite, corpus or
interactive GUI claim is made. AWE portable Release passes with 41 warnings and
zero errors; Windows x64 GUI Release passes with 13 warnings and zero errors.
Changed fidelity files introduce no analyzer warnings. Existing diagnostics remain;
Blender's build also records an unavailable NuGet vulnerability-service check.

The compiled AWE CLI independently succeeds for both `glb` and `blend` on the
984-byte two-triangle ASE fixture: valid `multitool.mesh-info/1` JSON, exit zero,
31 rows per writer and zero pending decisions. No model file is requested or
written, and Blender is not launched. Main AWE and its submodule remain clean.

**Receipts** under `TestOutput/archive-waveform-20260914/`:
- Shared **7c8c00b**: `ResolvedFidelityCoreBuild02`, `ResolvedFidelityCoreTests01`,
  `ResolvedFidelityMediaBuild01`, `ResolvedFidelityMediaTests01`.
- Shared **d141691**: `ResolvedFidelityBlenderBuild03`, `ResolvedFidelityBlenderTests01`.
- AWE **97d2193 / 7c8c00b**: `ResolvedFidelityAweBuild01`,
  `ResolvedFidelityAweTests01`, `ResolvedFidelityAweCli01`, `ResolvedFidelityAweGuiBuild01`.

Earlier evidence is retained: Core Build01 found two invalid test enum names;
Blender Build01 timed out at memory admission, and Build02 found the inaccessible
fixture helper. Both test defects are corrected. All runs used the maintained
coordinator, one isolated build node and the default 4 GiB floor; no overrides.

**Files:** Shared Core Models/Export and Models/Inspection, both writer adapters
and their tests; AWE `ModelWorkflow`, `ModelFidelityCommand`, command registration,
focused tests and workflow documentation. Runtime edits are in canonical Shared,
application edits in main AWE. No other consumer pin moved. All jobs are terminal.

**Next work:** remaining model debug routes from design section 3.7 and AWE
original-source/native integration; actual GUI/corpus/material/animation/rendered
acceptance remains separate. All six milestones and TB1–TB6 stay in scope.

## Previous verified checkpoint: conversion reports and Granny inspection checks

AWE main **bee6a72**, exact clean Shared pin **575891b**, exposes `mesh convert
--json` and `--report` through the existing Shared conversion operation and
version-one report schema. File and borrowed-stream reports remain independent;
existing reports are preserved regardless of model overwrite, stdout JSON stays
free of text, and file publication paths and report failures use stderr. Existing
text output, signatures, source-root ownership and conversion exit codes remain.
The implementation is **431dd94**; **bee6a72** fixes consumed report-option flags,
corrects two synthetic inspection checks and clears this batch's analyzer findings.

The pending Granny 1/2 encoded inspection, explicit inspection animation and
source-root work now compile and pass focused consumer checks. **204/204 cases
pass, none skipped**, across 19 classes covering original readers, geometry/rig/
material preparation, encoded companions, animation selection, source ownership,
ASE/OMT regressions, CLI parsing and reports. The first run at **431dd94** passed
201/204; its CLI missing-path bug and two fixture/assertion defects are corrected.
Strict external-skeleton validation remains intact.

**Verification:** `OriginalGrannyAweBuild07` at **bee6a72 / 575891b** passes portable
Release with 24 warnings and zero errors. This is an incremental build, not a
whole-repository warning census. `OriginalGrannyAweTests03` records the passing
204 cases. Receipts and logs remain under `TestOutput/archive-waveform-20260914/`.
All runs use the maintained coordinator, one isolated node and the default 4 GiB
floor. Earlier Build05 admission failure and Build06/Tests02 evidence remain.

**Windows GUI:** `OriginalGrannyAweGuiBuild01` passes x64 Release at the same
**bee6a72 / 575891b** source, with 13 warnings and zero errors. No GUI launch or
corpus/rendered acceptance is claimed. The separate 21 Shared material-preparation
cases and broader writer/corpus gates still need execution. The current build also
identifies Core `ModelInfoDocument.CollectMaterialPreparation` CA1859 for the next
canonical Shared cleanup; consumer submodule source remains untouched.
Main application source is committed and reviewable. Files changed in this batch:
`ModelWorkflow`, `ModelConvertCommand`, Granny inspection helpers, focused tests
and format/workflow documentation. No Shared runtime edit or foundation move of
another consumer pin. All jobs are terminal; all six milestones and TB1–TB6 remain open.

## Previous checkpoint: Granny 2 inspection integration

AWE main **182cb95**, exact clean Shared pin **575891b**, extends original model
inspection to Granny 2. Both Granny readers now advertise inspection without pixel
decoding. The Granny 2 reader shares conversion's geometry, placement, skeleton and
explicit animation preparation; conversion retains its existing material path.

Encoded external candidates and embedded image/mip constituents remain separate.
Mappings retain original section/object addresses, occurrence identities and ordinals.
Missing content, unknown encodings and malformed pixel bodies stay explicit, while
malformed reflected tables fail. Referenced materials require
`awt.gr2.material-preparation`; Shared inspection reports the requirement and writers
reject unresolved appearance. No proprietary codec is added.

The collector bounds retained encoded bytes to 512 MiB and image constituents to
65,536, with separate 16,777,216-character budgets for image metadata and native
mapping text. Per-texture preflight and existing companion limits also apply.
These are retention bounds, not a process-memory cap. Prepared output owns no
source tree, decoder or resolver callback.

Changed files: `Gr2TextureInspection`, `Gr2MaterialInspection`, `Gr2ModelBuilder`,
`Gr2PreparedModel`, `Gr2ModelAppearanceBuilder`, `Gr2ModelSourceReader`, common Granny
validation, fixtures, four new test classes and Granny format documentation.
**38 added cases** cover all-image/mip retention, malformed and missing content,
source ownership, address identity, bounds/cancellation, geometry/rig/animation
continuity and the actual Shared inspection operation. They are **unrun**.

The application main checkout is committed and clean; source whitespace checks
pass. RAM was 2.03 GiB at continuation start and 1.09 GiB at the later check.
No build admission, compiler, test or app started. No memory override or pin move.
Next: current-source Shared Core/Media/Blender preparation checks, AWE `BuildAwt`,
the pending original Granny/CLI/source-root tests plus Granny 1/2 inspection and
appearance/preparation classes, then `BuildGui`, serial and isolated at the default
4 GiB floor. Earlier successful payloads do not verify this source. GUI/corpus and
all remaining migration gates are still open.

## Previous checkpoint: Granny 1 inspection integration

AWE main **38a0350**, exact clean Shared pin **575891b**, implements the original
Granny 1 inspection path. `GrnModelSourceReader` now admits inspection through the
same geometry, skeleton and animation preparation as conversion. It retains full
encoded embedded records and external candidates, including malformed image bodies,
without decoding pixels or selecting a decoder-success result. Textured materials
carry Shared's explicit preparation requirement. Untextured behavior is unchanged;
Granny 2 inspection remains unsupported.

External candidates reuse the existing ordered source catalog, exact sibling rule,
occurrence checks and read cache. The largest sibling fallback is included only
when there is no exact canvas. Original bytes, hashes and candidate identities
survive source retirement; missing art remains explicit. Limits include the existing
128 MiB companion reads, a separate 128 MiB image-copy budget, 4,096 unique external
images, and 512 MiB/65,536 images across material preparation. These are retention
bounds, not a hard process-memory cap or a new preallocation proof for the existing
canvas catalog parser.

Files are `GrnMaterialInspection`, common Granny preparation, the source reader,
appearance composition, `GrannyModelSourceTextures`, `GrannyEncodedImageMetadata`,
format documentation and focused tests. **28 added cases** cover encoded retention,
candidate precedence, missing/ambiguous art, bounds, cancellation, full reader output,
matrix animation and the actual Shared inspection operation. Existing probe tests
now distinguish implemented Granny 1 inspection from unsupported Granny 2.

Source checks pass and the main application tree is clean. Build/test/GUI/corpus
acceptance is pending: this continuation observed 1.63–2.84 GiB free RAM (last 2.55),
and started no build admission, tests or apps. Next: current-source Shared focused
checks, then AWE `BuildAwt` and the previous affected classes plus
`GrnMaterialInspectionTests`, `GrannyEncodedCompanionTests`, `GrnModelInspectionTests`
and existing Granny 1 appearance/builder checks, then `BuildGui`, all through the
serial isolated coordinator with the default 4 GiB floor. No other consumer moved.

## Previous checkpoint: explicit source-material preparation

Canonical Shared **2d22ada** adds `SceneMaterialPreparationRequirement` to the
existing `SceneMaterialSource`. Inspection can retain unresolved texture choice
and pixel-dependent alpha without inventing a prepared opaque material. Composition
and summaries preserve the requirement; structural validation accepts it. GLB and
Blender reject it before planning, resolution or output, including direct Blender
packages. Existing materials default to no requirement.

Inspection exposes bounded requirements by original material ordinal even with no
writer selected. Text adds `material[index].preparation`; JSON adds the optional
`materialPreparation` array only for affected documents. The requirement retains
no decoder, image, callback or source lease. Completing reader preparation remains
necessary; removing the marker is not preparation.

Changed source is in Core/Models (source material, composition, validation and
inspection), Media/Models and Media.Blender admission/output. Twenty-one new test
cases cover retention, cancellation, metadata bounds, formatting and writer/package
bypass attempts. Source whitespace checks pass; these cases have not run. Neither
Granny reader advertises inspection yet, and no application pin changed.

The previous continuation observed 1.40 then 0.51 GiB free RAM and ran no build.
This continuation observed 4.74 GiB and started `OriginalGrannyAweBuild04` for the
already committed AWE **a171fab**, exact Shared pin **5927e81**, through the existing
isolated one-node coordinator with its default 4 GiB floor. Free RAM then fell to
3.52–3.55 GiB. Build04 timed out before admission, with no compiler, test or app
started; the AWE tree remained clean. No override or second retry occurred.
No test payload is being reused as evidence for newer source. Next Shared checks
are current-source Core, Media and Blender builds and focused material-preparation,
inspection, composition and writer regression tests.

## Previous checkpoint: original Granny conversion and native timeline execution

AWE main **a171fab**, original conversion **8c9362f**, unchanged Shared pin **5927e81**, adds executable original
Granny 1/2 readers to `ModelWorkflow`. Models and `mesh convert` pass immutable,
explicit own/external animation choices to the same Shared conversion operation.
Inputs retain source occurrences, hashes, independent section/tag coverage and
native records; existing complete appearance producers remain the typed model
implementation. External textures preserve existing loose-art precedence and
exclude unrelated actor portraits. No new exporter or application playback clock.

AWE **3e9b7fe** adds optional `--source-root` to `mesh info` and `mesh convert`.
Both retain one explicit folder owner through the existing Shared operation and
cleanup. The original input/output path resolution and named output basename stay
unchanged; the broader root supplies only companion scope. Models outside the root
are rejected, and omitted roots preserve the containing-folder default. GUI file
mapping reuses the extracted `ModelFileSource` mapping without acquiring another
browser source. Existing workflow/CLI overloads remain. Six ownership/path cases
and two parser cases are added, unrun. Source is committed and the AWE tree clean.

AWE **a171fab** scopes explicit animation-path enumeration to its normalized parent
folder while retaining exact path/occurrence matching. Texture resolution indexes
the already bounded and precedence-ordered catalog by name once; each distinct
texture no longer recomputes names across every catalog entry. Requested-name
limits, ambiguity checks, decoding fallback and source ownership remain unchanged.
Six additional cases cover folder scope, multiple names, missing entries, malformed
preferred art, duplicate occurrences and the 257-match limit. They are unrun; no
elapsed-time performance claim is made. Changed files are `GrannyModelSourceOptions`,
`GrannyModelSourceTextures` and their reader/texture/source-fixture tests.

The source-root continuation observed 1.07–2.61 GiB free RAM; the lookup continuation
observed 1.55–1.57 GiB. Neither started a build admission retry, test, app or memory
override. The prior fixes and both increments require a current-source build.

Active files are the Granny source readers/helpers in
`src/AweMultitool/Core/Formats/Mesh/Sources`, `ModelWorkflow`,
`Core/Operations/GrannyConversionSelection`, ModelsTab, ModelConvertCommand,
ModelFileSource, ModelInfoCommand, application strings and focused tests. All are committed in the main
application checkout. Original inspection without pixel decoding is still
unsupported. Synchronous parser/decoder cancellation remains at call boundaries;
encoded, expanded and pixel limits are not hard process-memory caps. Full original
file retention is optional and limited to 128 MiB. External animation adds a
conservative 4 GiB admission allowance; precise companion estimates remain work.

Canonical Shared **da5c6c9** adds opt-in `--run-and-close` to the existing native
scene probe. **20475bf** corrects a probe assertion to observe the retained renderer
request token: the completed preparation token is intentionally detached.
`TimelinePresentationGalleryBuild03` passes x64 Release (24 warnings, zero errors).
`TimelinePresentationNative02` passes **81 checks**, including actual independent
clock advancement, paired poses, copied capture layers, stop/departure, source
replacement and stale commands. All three sources release once; native leases and
the window device reach zero before the window closes. Twelve capture records are
retained, but no independent pixel-oracle acceptance is claimed by this run.
Native01's assertion failure is retained in its receipt; it also shut down cleanly.
The local launcher initially omitted the `win-x64` directory; that pre-launch
failure is corrected, with no application started in that attempt.

Execution receipts are under `TestOutput/archive-waveform-20260914/`:

| Receipt | Exact source | Result |
| --- | --- | --- |
| `OriginalGrannyAweBuild01` | AWE `8c9362f` / Shared `5927e81` | CS0136 option-variable collision; five warnings, one error. |
| `OriginalGrannyAweBuild02` | AWE `6b3bef2` / Shared `5927e81` | Portable Release passes; 26 warnings, zero errors. |
| `OriginalGrannyAweTests01` | AWE `6b3bef2` / Shared `5927e81` | 83 tests: 75 pass, eight fail, no skips. |
| `OriginalGrannyAweBuild03` | AWE `b9f8a42` / Shared `5927e81` | Timed out before admission; no compiler or test ran. |
| `OriginalGrannyAweBuild04` | AWE `a171fab` / Shared `5927e81` | Timed out before admission; no compiler, test or app ran; clean before and after. |

The eight failures reduce to source units sent through legacy preview validation,
a malformed Granny CLI option throwing inside its validator, and a synthetic GR2
fixture with its relocation/data regions reversed. **b9f8a42** uses structural
source validation, preserves CLI parser errors without typed reads during validation,
and repairs the fixture. It also fixes both new test-only warnings (CS1587/S6966).
These fixes are committed but not yet revalidated. **6b3bef2** had already fixed
the first compiler error and all three new runtime analyzer findings. Other build
warnings remain quality work, including NU1900 vulnerability-service availability.

Next commands use the existing coordinated runner: `BuildAwt`, then `TestAwt`
with the six classes in `OriginalGrannyAweTests01/result.json` plus
`AweMultitool.Tests.Core.Formats.Mesh.ModelFileSourceTests`, then `BuildGui`.
Do not run the stale test binary as evidence for b9f8a42, 3e9b7fe or a171fab. Free RAM fell to 1.81 GiB
after Build03 timed out; no retry or override. All foundation jobs are terminal.
All execution retained one isolated node and the default 4 GiB floor. No public
operation, backup, new checkout or payload copy occurred.
Actual consumer conversion, corpus/rendered fidelity, Levels transport/capture
replay, complete original-format inspection and release/platform gates remain open.
The six-milestone program and TB1–TB6 are unchanged. No peer source or pin moved.

## Previous checkpoint: timeline seeking, bounded input and GLB colors

Canonical Shared **917f99a** adds absolute-time entry for seekable timelines whose
aggregate duration is unknown. It uses the existing `PlaybackController`, native
activity/cancellation ownership and live localization. Known-duration media keeps
its slider and stock MediaPlayerElement transport. The bounded invariant timestamp
parser accepts seconds, minutes:seconds and hours:minutes:seconds with tick
precision. Input survives playback ticks and language changes; source replacement
clears it. These changes also make the prior Levels independent timeline seekable.

Canonical Shared **5927e81** adds a bounded cancellable `SourceFileRead` overload.
It opens the file once, validates its extent before allocating, reads at most
64 KiB per request, checks both caller and fingerprint cancellation, rejects
truncation/growth and preserves the original complete-input fingerprint framing.
The returned array remains owned and contiguous: this is not streaming Granny
parsing or a bound on decoded geometry and process memory.

AWE **4d00a78**, exact clean Shared pin **5927e81**, adopts that overload for
Granny models, explicitly selected animations and browser classification, with a
512 MiB limit per encoded file. Folder scans now pass their source token to
inspection. Existing synchronous parsing checks cancellation at its boundaries;
parser internals and legacy classification/animation selection remain unchanged.
Main checkout is now **a55f2af**, with unchanged production source from
**17ae076**: direct-file and animation-picker inspection explicitly retain their
independent lifetime rather than inheriting the previous preview cancellation
token. The final commit passes the test lifetime into corpus inspection calls.
No other application's pin or source was moved.

Touched production files: Shared `Core/Playback/PlaybackController`, new
`PlaybackPositionParser`, common strings, `WinUI/Playback/ExternalPlaybackTransport`
and `Media/IO/SourceFileRead`; AWE `GrannyModelLoader` and `ModelsTab.xaml.cs`.
New focused coverage: 33 parser cases, five controller cases, 23 bounded-read cases
and one AWE cancellation case. These pass in the scoped runs below.
`TimelineBoundedGuiBuild01` compiled **4d00a78 / 5927e81** with 35 warnings and
zero errors, but did not establish the requested x64 configuration. The local
runner unwrapped a single-item PowerShell array before appending platform
properties; the resulting fused string caused an AnyCPU Win2D warning. Raw logs
and `qualification.txt` preserve that finding. The helper now retains an array.
`TimelineBoundedGuiBuild02` passed against **17ae076 / 5927e81** with corrected
x64 properties, locked restore, one isolated node and the default 4 GiB floor:
13 warnings, zero errors, clean consumer before/after. No override. This compiles
the current Levels timeline and seek UI; actual GUI interaction is still pending.
Older GUI/gallery runs using this helper require the same platform qualification;
a GUI build label alone does not prove explicit x64.

Bethesda's latest G4 census supplies actual finite out-of-range primary colors
from FO3/FNV NIF inputs. Raw reader values remain unchanged. Foundation committed
Shared GLB handling at **0c09488** in `ModelGltfVertexColors/Result`,
`ModelGltfVertexShading` and
focused Media tests: clamp emitted colors only, explicitly report Degraded
storage and unmeasured shading, preserve the source. Original color arrays are
not recoverable from existing GLB fidelity carriers. Focused tests pass, including
an actual encoded GLB and retained-input assertions; real NIF/rendered parity
remains open. Nonfinite input retains unsupported behavior with the more specific
`colors.nonfinite` reason; finite clipping uses `colors.unit-range-clipped`.
The peer also reports a whole-solution x64 PRI merge failure for companion apps;
per-project builds pass. This remains a
solution/package acceptance gap, not a change made by this foundation checkpoint.

## Earlier execution — September 24, 2026

All receipts are in `TestOutput/archive-waveform-20260914/`. Each build/test ran
serially through the maintained coordinator with one isolated build node, locked
restore and the default 4 GiB admission floor. All jobs are terminal. No memory
override, GUI launch, backup, payload copy or public operation occurred.

| Receipt | Committed source | Result |
| --- | --- | --- |
| `TimelineBoundedGuiBuild02` | AWE `17ae076` / Shared `5927e81` | x64 Windows Release passes; 13 warnings, zero errors. |
| `BoundedColorsMediaBuild01`, `BoundedColorsMediaTests01/02` | Shared `bfe9683` | Release passes; 89 warnings, zero errors. **93 tests pass**, no skips. |
| `AbsoluteTimelineCoreBuild01/Tests01` | Shared `bfe9683` | Release passes; 22 warnings, zero errors. **127 tests pass**, no skips. |
| `GrannyTimelineAweBuild01/Tests01` | AWE `a55f2af` / Shared `5927e81` | Portable Release passes; 24 warnings, zero errors. **14 tests pass**, three corpus checks explicitly filtered out. |

Media Tests01 exercised 41 bounded-read/fingerprint/writer cases. Four other
requested class names had an incorrect namespace and did not match; Tests02 used
the actual namespaces and ran their 52 color/report/shading/carrier cases. No
unmatched class is counted as verified. Core covers controller replacement and
cancellation, the timestamp parser, independent timelines and layered/legacy
capture states. AWE covers bounded-reader cancellation and capture admission,
including all copied layer identities. Existing analyzer warnings remain quality
work; none appeared in the newly changed runtime/test files in these Shared builds.

Next acceptance: exercise actual Levels timeline transport and copied capture
replay, build/run `SceneViewProbeTimeline`, and validate G4 through the real NIF
reader and rendered output. The three excluded Granny corpus checks, WinUI/native
clock tests and cross-platform/release gates remain open. The entire six-milestone
program remains active; these scoped checks do not establish full migration.

## Previous source checkpoint: concurrent level animation and capture

The preceding AWE checkpoint is **0a1f96c**, with exact Shared pin **19e6033**.
Shared runtime **3497dd6** contains the timeline and layered-capture changes;
**19e6033** preserves the separately authorized consumer-warning repairs. This
is a committed source checkpoint, not a completed consumer gate. The real native
presentation probe is committed separately in canonical Shared **7e403c0**.

AWE capture diagnostics were committed at **1c5de2f**.
Capture now reports retained source codes/text on stderr for either backend;
normal stdout and exit codes remain. The shared GUI already presents those
diagnostics. Biologist checks explicitly require its unsupported encoding-3
texture fallback; the supported trashcan requires a bound 256×256 image.

`Gr2CaptureDiagnosticsBuild01` was interrupted without a completion receipt.
Its tool handle disappeared and the 14:43 UTC process inventory contained no
AWE build/runner. Raw logs and `qualification.txt` remain. This is **not a passed
build**; prior binaries do not verify 1c5de2f. No follow-up test ran.

Committed implementation and current acceptance:

- Shared `Core/Models/SceneAnimationTimeline*` snapshots up to 4,096 distinct
  clips and samples explicit independent intervals into a reused buffer.
- Shared native renderer, clock, controller, view, snapshot, borrowed transport,
  controls and presenter support this timeline through one continuous clock.
  Paired pose/normal publication remains atomic. Navigation resets global time;
  no channels are merged and no aggregate loop period is invented.
- `SceneCaptureState` retains sampled indices, times and weights. Legacy JSON
  remains version one/16 KiB; layered version two has separate 512 KiB/4,096-row
  bounds. Native capture receives exact layers and the independent effect time.
- AWE `LevelAssembler`, `LevelSceneComposition`, `LevelPreviewBuilder/Result`
  prepare complete levels through the single EntityPlacer. OMT terrain,
  sky and Granny 1 use direct producers; ASE and sprites temporarily adapt
  existing prepared data. Composition mappings and timeline accompany the result.
  `CaptureAnimationPolicy` supplies one application timing interpretation for
  composition and offscreen capture, delegating actual sampling to Shared.
- **0a1f96c** connects the production Levels pane and `NativeModelPresenter` to
  this preparation and its exact timeline, retaining camera, map and source
  ownership. Layered `--view-state` capture reconstructs the same composition;
  original v1/default capture uses its existing source path. Scenario/sky status
  survives; missing layered clip identities fail before rendering. The subsequent
  Windows consumer build and portable admission checks pass above; real interaction
  and copied-command replay remain unverified.

`SceneTimelineCoreBuild01` at **3497dd6** timed out at admission without starting
the compiler or any tests. The 4 GiB default remained in force. After memory
became available, `LevelCompositionBuild01` passed against **2acd92f / 19e6033**
(45 warnings, zero errors). `LevelCompositionTests01` passed **35/35**, without
skips, covering composition, prop preparation, animation policy and capture
commands. Two new CA1861 findings in the composition fixture are corrected in
**0a1f96c**. Existing dependency/project warnings remain quality work. Tests briefly
waited for admission, then ran; they did not time out. The subsequent Windows
`LevelTimelineGuiBuild01` against **0a1f96c / 19e6033** timed out at the 4 GiB
admission gate. No Windows compilation or GUI execution occurred. All foundation
jobs are terminal; there was no override or repeated admission retry.

The later Windows build and Core/layered admission checks pass above. Next,
exercise Levels/capture using the built payload. WinUI/native timeline checks
remain queued. `SceneViewProbeTimeline` now extends
the actual presentation probe with valid independent clips, retained-pose checks,
playback, capture, departure and replacement. It has not been built or run;
portable surface tests cannot substitute for it. Full migration, encoding-3
decoding, broader level corpus fidelity and release readiness remain open.

## Earlier Levels composition execution — September 24, 2026

Receipts are under `TestOutput/archive-waveform-20260914/`. All jobs used the
maintained coordinator, one node, isolated builds and the default 4 GiB floor.
No overrides, payload copies, backups, pushes or consumer pin changes.

| Scope | Committed source | Evidence | Result |
| --- | --- | --- | --- |
| Core composition/report streams | bc36a03 | ReportStreamCoreBuild01 / Tests01 | Release, 90/90 |
| GLB affine, recovery, colors, companions, resolution and draw resources | 872deb4 | AffineMediaBuild02 / Tests02 | Release, 116/116 |
| Blender bind projection, receipts and packages | 4ea7634 | BindProjectionBuild03 / Tests03 | Release, 102/102 |
| Python projection importer helpers | 23cc561 | BindProjectionPythonTests01 | 8/8; unchanged by 4ea7634 |
| AWE bounded GAM/floor rules and existing GAM/script corpus | 6f2d9db / 71ad042 | LevelsPropBuild02 / GamFloorFinalTests01 | Release, 31/31 |
| AWE Granny 2 appearance/metadata/corpus | 6f2d9db / 71ad042 | Gr2AppearanceFinalTests02 | 19/19 |
| AWE Windows GUI | 6f2d9db / 71ad042 | GamLevelsGuiBuild01 | Release, 23 warnings, zero errors; not launched |
| AWE Granny 2 native capture | 6f2d9db / 71ad042 | Gr2AppearanceNativeCapture01 | Two idle captures exit 0 and retire; white unsupported-texture fallback, not textured parity |

**Repairs found by execution:** `AffineMediaTests01` passed 75/81; six unchanged
companion tests exposed missing image preparation/remapping inputs. **872deb4**
fixes `ModelGltfDrawSelection`, `ModelGltfAdmission` and `ModelGltfDrawPlan`;
recognized scalar inputs are admitted and precision-checked before packing, while
final compaction still removes unsampled originals and preserves ownership checks.
`BindProjectionTests01` passed 88/102: fourteen receipt tests incorrectly applied
legacy validation to declared NIF units. **23cc561** / **4ea7634** use structural
source validation and retain every assertion; the private collection-return
analyzer warning is also fixed. Build02 failed on my initial incorrect instance
API call. Tests02 then mistakenly used the prior binary: its local qualification
explicitly rejects it as current-source acceptance. Build03/Tests03 supersede it;
all original failed/invalid receipts are preserved.

Repository-wide analyzer cleanup remains open. The Core build reported 48
warnings, final Media build 98 and final Blender build 8, including existing
project findings and unavailable NuGet vulnerability-data access. These are
observed build totals, not new-warning counts or blanket exceptions. The private
report-test CA1859 remains for the quality pass. Actual Blender saved-file/render
corpus, native Granny 2 capture, direct whole-level adoption and final platform
publishes remain outstanding. Historical source checkpoints below retain their
initial execution status; this table records the subsequent acceptance results.

## Active Shared checkpoint: normalized scene composition

Canonical Shared **ac2bda3** implements `Core/Models/Composition`: public
`ModelSceneComposer`, `ModelScenePlacement`, `ModelCompositionResult` and exact
forward/reverse `ModelCompositionMap`; internal admission, resource, animation,
metadata and graph builders. AWE is now clean **6f2d9db** / **71ad042**. Neither
application pin nor Bethesda source was changed.

- Identical immutable source objects share meshes, material preparation, images
  and samplers. Independent sources with equal labels retain separate domains.
  Small sharing constructors in `ScenePrimitive`, `SceneNativeState`,
  `SceneMorphTrack`, `SceneTransformTrack` and `SceneMatrixTrack` retain owned
  geometry, native bytes and animation keys without multiplying those payloads.
- Every placement gets its complete node/joint forest, independent skins and
  animation targets. Helpers apply its explicit affine transform to every forest
  root, including joints outside the selected scene. Scene zero combines selected
  roots; every original alternative scene remains available. Authored TRS,
  matrix/shear channels, full skin lanes, default morphs and material fields survive.
- Layers/exclusive groups and source-node flipbooks get injective placement scopes.
  Native targets are remapped; opaque payload indices remain original. Version-one
  `multitoolComposition` extras retain source declarations, original extras as JSON
  text, provenance and indexed ranges. Document-level native rows are qualified by
  their placement's native-row range; shared resources require the picked placement
  for unambiguous inspection. Units/basis conversion is explicit in the supplied
  placement transform, never inferred or silently applied again.
- Admission limits 4,096 placements, 65,536 aggregate indexed rows, 16 Mi copied
  reference entries, 4 Mi scoped-identity characters, 8 Mi copied metadata characters
  and the existing native-payload limits. Carrier source text is capped at one Mi
  UTF-16 characters and output at sixteen MiB. These bound identified allocations,
  not total process memory or caller-owned source payloads. Renderer admission and
  source-layer lowering remain separate. Placement-root flipbooks are rejected;
  authored node flipbooks remain supported.

Six focused synthetic facts cover actual rest/animated poses, outside-scene joints,
independent/shared identities, source mappings, original payloads, layers/flipbooks,
cancellation and bounded producer disposal. `ReportStreamCoreBuild01` at **bc36a03**
passes; `ReportStreamCoreTests01` passes all **90** affected checks, including these
six facts, report streams, default morphs and native state. No Core code changed in
the later media/Blender repairs. This closes the queued synthetic execution step.

Next: deliberate AWE composer adoption and direct terrain, sky and entity
preparation using its single placement implementation. Simultaneous per-template
animation selection, full-level consumer integration, rendered parity and release
readiness remain unfinished.

## Active AWE checkpoint: bounded GAM and level preparation

Main checkout **6f2d9db**, exact Shared **71ad042**, is committed and clean.
GAM implementation **bc01ac2** replaces whole-file buffering in `LevelAssembler`,
`GamScriptCatalog` and CLI `GamCommand`. `GamFile` uses one generic parser over
`IGamInput`, `GamSpanInput` and `GamStreamInput`; existing span calls remain valid.
The stream overload borrows a declared window, supports nonseekable short reads,
leaves trailing bytes unread and never closes the caller's stream. `ParseFile`
owns its handle. Original Latin1 names/text, raw bytes, checksum overflow/status,
consumed offsets, CLI fields and output conventions survive.

Reads are at most 16 KiB, with cancellation before/after each read. Admission
limits are 64 MiB input, 65,536 objects and one Mi aggregate property rows, with
the existing 1,024-property per-object limit. These are explicit input limits,
not a total catalog/process memory ceiling. An already-blocked synchronous read
cannot be interrupted inside an arbitrary caller stream. The Levels story picker
passes its source token; full assembly links source and operation cancellation.

The earlier **4c3f1ce** placement extraction remains: shared application rules in
`LevelEntityVisibility` and `LevelFloorQuery`, original story/spawn precedence,
raw collision floors, polygon fans and the one-unit cutoff. Its four-Mi-triangle
ceiling bounds numeric capacity to 144 MiB (up to 216 MiB during growth), excluding
source/shape/collection overhead. Source retirement and cached cancellation pass.

**Verification:** `LevelsPropBuild01` at bc01ac2 passed with 35 warnings;
`LevelsPropTests01` passed 65 checks and excluded 21 explicit corpus cases.
**6f2d9db** removes the nine new test-token warnings and floor-loop S3267.
`LevelsPropBuild02` passes with 25 existing warnings and zero errors;
`GamFloorFinalTests01` passes all 31 tests, including the unchanged GAM/script
corpus (35 files / 3,299 first-game objects) and 20 parser/floor synthetic cases.
The aggregate property ceiling is implemented but not exercised by a million-row
fixture. `Gr2AppearanceFinalTests02` also passes all 19 appearance/metadata/corpus
checks on this built source. `GamLevelsGuiBuild01` passes Windows Release with
23 warnings and zero errors. No GUI or native capture was launched in this pass.

Direct whole-level Shared composition, sky/entities, per-template animation,
full level corpus/rendered parity and broader release readiness remain open.
The consumer pin is unchanged; the newly verified canonical composer is not yet
adopted. No BMT source, index, branch or pin was changed.

## Shared source checkpoint: static affine GLB transforms

Canonical Shared **ff3fd6c** adds static affine lowering. **Source and
focused tests are implemented; builds, execution, consumer adoption and rendered
acceptance remain pending.** The existing 4 GiB admission floor stayed closed
(1.52-2.88 GiB observed); no build, test, app or admission retry started. AWE remains
at **89d28a9** / exact Shared **71ad042**; Bethesda's checkout and pin are untouched.

- `ModelGltfAffineFactorization` uses a bounded double SVD to produce two ordinary
  TRS transforms. Reflections use signed scale. Singular, ill-conditioned,
  nonconvergent and unrepresentable cases fail explicitly. Original matrices are
  unchanged. The local relative reconstruction limit is `1e-5`, measured from
  stored float32 factors, with a minimum singular-value ratio of `1e-8`.
- `ModelGltfAffineNode` and `ModelGltfAffineLowering` retain source-indexed recipes
  in `ModelGlbPlan`. Helpers append before coordinate parents; original mesh,
  joint, skeleton, morph-channel and descendant identities survive. Child edges
  and scene roots route through helpers, including shared roots across scenes.
- `ModelGltfAffineMeasurement` compares static node origins and selected instance
  vertices before and after factoring, using double accumulation of actual
  float32 local matrices. Default morph weights and every skin influence are
  included; skin positions use inverse bind then joint world. The coordinate
  factor is applied once. A displacement above `0.0005 * options.Scale` prevents
  publication. Unknown units remain unverified. This is not an animated, normal,
  tangent, raster or GPU error bound.
- Measurement is bounded to 65,536 nodes, 2 Mi instance vertices and 32 Mi units
  of deformation work; it allocates world tables rather than duplicate posed
  geometry. Cancellation and nonfinite/overflow failures produce no partial
  acceptance. Matrix/basis animation and singular static matrices remain explicit
  unsupported cases; this does not complete broader animation support.
- `ModelGltfAdmission`, `ModelGltfLowering` and `ModelGlbWriter` use the same
  recipes for resolution and writing. `ModelGltfCarriers` keeps all sixteen
  original values and source/output/helper indices in `multitoolAffineTransforms`
  under the existing 4 MiB metadata budget. Before publication it checks actual
  graph matrices and parent links against the measured factors.
- `ModelGltfAffineFactorizationTests`, `ModelGltfAffineMeasurementTests` and
  `ModelGltfAffineLoweringTests` cover numerical reconstruction, known independent
  errors, full skin lanes, default morphs, repeated instances/scenes, actual GLB
  readback, cancellation and failure preserving previous output. **None has run.**

**Next acceptance:** retain the pending Core report-stream build/tests first;
then run `AffineMediaBuild01` / `AffineMediaTests01` using BuildShared/TestShared
in the existing `run-main-check.ps1`. Include the three new affine classes plus
ModelGlbWriter, ModelGlbPlanResolution, ModelGltfCoordinates, ModelGltfCarrier,
ModelGltfRecoveryImage, ModelGltfPrimaryColorReporting and ModelGltfNormalCompanion
classes. Source/corpus shear coverage, encoded output and rendering must pass
before deliberate consumer adoption. G4's color-range census remains pending.
The earlier Blender and AWE acceptance steps below still apply.

## Shared source checkpoint: detailed JSON report streams

Canonical Shared **1ee0d63**, over **2b4a22e**, implements the remaining G6 stream
API. This is **source-complete for the API, not built, tested or consumer-adopted**.
AWE remains at **89d28a9** / exact Shared **71ad042**; peer source and pins are
unchanged. Free RAM stayed between 2.67 and 2.84 GiB during this work, so no build,
test, app or admission retry started. Scoped Git whitespace checks passed.

- `ModelConvertRequest.ReportStream` is an optional caller-owned destination.
  Existing calls retain their defaults. A stream can coexist with a report file;
  the operation neither seeks, truncates nor closes it. Callers keep exclusive
  write access through execution and report retirement.
- `ModelConvertOperation` invokes one serial conversion loop and streams each
  item's detailed evidence before starting the next item. Both destinations use
  `ModelConvertReportWriter` and the unchanged version-one JSON schema. Detailed
  rows are not accumulated across items or exposed through a duplicate formatter.
- `ModelConvertReportSink` isolates each destination's initialization, write,
  completion and cleanup failures. Read-only/failed streams do not stop models or
  a healthy file report. Report-file planning errors retain existing global error
  behavior; later file publication failures can still reach a healthy stream.
  Reports finalize independently of item cancellation, retaining committed outputs.
- `ModelConvertReportWriter` releases its buffer if header construction fails.
  Faulted disposal discards pending bytes instead of retrying a broken stream or
  writing a success footer. Partial external JSON is possible after a failure;
  `ModelConvertResult.ReportFailure` and its exit policy remain authoritative.
  A file already published cannot include a later external-stream failure.
- Six new operation tests cover progressive output, dual-report equivalence,
  independent failures, cancellation and read-only ownership. A header-flush test
  and stronger faulted-disposal assertion cover writer cleanup. **None has run.**

**Next acceptance:** `ReportStreamCoreBuild01` / `ReportStreamCoreTests01` using
BuildCore/TestCore in the existing `run-main-check.ps1`, with ModelConvertOperation,
ModelConvertReportStream, ModelConvertReportWriter and ModelReportPath classes.
Then execute the pending Media, Blender and AWE gates below, serially under the
default 4 GiB floor. Actual CLI stdout integration, correct separation of progress
messages from JSON, and published-binary checks still require consumer adoption.

## Shared source checkpoint: reader export integration

The September 24 GLB follow-up ends at source **d871120** and is **implemented
in source, not built or accepted**. The final correction keeps cancellation
parameters ordered and disambiguates image types in the new tests.
These changes are authored in canonical Shared; AWE remains clean at **89d28a9**
with exact pin **71ad042**. No other application's checkout or pin was changed.

- **G1, recovery images — 7d057f9:** `ModelGltfImages` can select explicit produced
  PNG/DDS/TGA bytes for an unsupported original container, preserving original
  ownership and giving supported originals/lossless representations priority.
  `ModelGltfRecoveryDiagnostics` reports numeric/Boolean loss counters with exact
  JSON-pointer paths. Recovery stays Degraded, with no equivalence bound. Counters
  exceeding 256 leaves or the 4,096-character report budget fail explicitly;
  arbitrary producer strings are not embedded. Original and selected hashes,
  dimensions, memory admission and source-indexed report rows are retained.
- **G2, primary colors — 4f419fd:** `ModelGltfGeometry` reports the color lowerer's
  actual storage outcome for a selected source stream instead of claiming its
  values were Dropped. Native layout, padding, unused point tuples and identities
  remain separate actual omissions. `ModelGltfPrimitives` passes its already
  computed color evidence to avoid another per-vertex admission scan. No custom
  attributes or weakened raw-data acceptance claims were added.
- **G5, scalar companions — 6e23e85:** `ModelGltfNormalCompanion` and
  `ModelGltfMaterials` route a unique explicitly selected specular channel through
  the existing normal-alpha preparation. Sampling must match; no resampling is
  inferred. Final normal/specular bindings share the prepared image while other
  RGB uses retain their own image. Core's strict source summary and original
  layers stay unchanged. Unknown normal-green conventions remain Degraded.
- **G6, fidelity resolution — e523397:** public `ModelGlbWriter.ResolvePlan(plan,
  environment, cancellationToken)` invokes existing bounded lowering and returns
  resolved evidence without graph encoding, file staging or publication. Exact
  preflight identity is required. This includes pixel decoding when necessary;
  it is distinct from metadata-only inspection and rendered-output validation.
- New tests cover real GLB/image readback, precedence, source retention, counter
  bounds, sampling mismatches, source attribute reporting, resolver identity and
  cancellation. **No new test has executed.** The prior Blender projection fixture
  argument-order repair is committed separately as **b2fa028**.

**Remaining findings:** G3 needs standards-valid static transform lowering and
independent world/skin reconstruction evidence; a raw sheared node matrix or an
identity fallback would not preserve accepted interchange behavior. G4's color
range/corpus finding is still pending. G6's stream API is now implemented at the
checkpoint above; consumer adoption and execution evidence remain outstanding.
DDX block-only relayout during Inspection is consistent with
the existing no-pixel-decode contract only when bounded source layout/equivalence
checks and provenance are preserved; no decoder or source recovery is executed
by the GLB planning method itself. Reader and writer coverage gates stay separate;
actual raw-data omissions are not reclassified to make a gate pass.

**Next checks when memory permits:** `run-main-check.ps1` in the existing
`TestOutput/archive-waveform-20260914` directory, with new receipt names
`ReaderGapsMediaBuild01` / `ReaderGapsMediaTests01` for BuildShared/TestShared and
the affected ModelGltf/ModelGlb classes, then the pending Blender and AWE checks
below. All heavy checks remain serial, isolated, one node and at the default
4 GiB admission floor. Free RAM ranged from 1.08 to 2.71 GiB; no build, test,
app, admission wait or memory override ran in this turn. Scoped Git whitespace
checks passed; compilation, analyzer and actual output evidence remain pending.

## AWE source checkpoint awaiting acceptance: Levels prop integration

AWE main-folder source **89d28a9**, over **ba2abd6**, retains exact Shared
pin **71ad042**. This checkpoint is **implemented, not built or accepted**.
Free RAM fell from 2.08 to 0.95 GiB during source work, below the default 4 GiB
admission floor. No build, test, app, capture or admission retry ran in this turn.

- `LevelBrowserCatalog` / `LevelEntry.ShapeOrdinal` retain the complete original
  OMT directory ordinal through display sorting and duplicate chunk IDs/names.
- `LevelPreviewBuilder.Prepare` / `LevelPreviewResult` prepare individual props
  through the existing `OmtModelAppearanceBuilder` directly into Shared, without
  constructing a legacy document or GLB. Handles close before return; lazy output
  retains owned geometry and images. Original ID-only ambiguity behavior remains.
  Full levels and skies still call the existing assembler with their entity,
  sprite, sky, layer, story and warning behavior; this does not complete their
  direct preparation migration.
- `LevelsTab` adopts this preparation and exact ordinal, keeps the source/request
  guards and same-source camera restoration, and copies `--shape-ordinal` capture
  commands. `NativeModelPresenter` now accepts shared scenes with the same camera,
  walk-height and optional map context as legacy scenes. Native resource failures
  remain visible; explicit capability rejection can use the retained compatibility
  path. Scene diagnostics identify the actual producer instead of claiming every
  direct model passed through GLB import.
- Focused source tests cover duplicate occurrence selection, original catalog
  order after sorting, geometry/texture ownership, collision visibility,
  cancellation and the retained whole-level route. They have **not run**.

**Next acceptance, once memory permits:** one current-source portable build
`LevelsPropBuild01`, focused `LevelsPropTests01` (LevelPreviewPreparationTests,
LevelBrowserCatalogTests, OmSceneSourceTests and OmtModelAppearanceBuilderTests),
then the three Granny 2 classes with explicit corpus cases as
`Gr2AppearanceFinalTests02`. Build Windows once as `LevelsPropGuiBuild01`, then
capture Granny2Idle using that exact new source/build receipt. These replace the
unstarted ba2abd6 build/capture commands below; completed historical receipts stay
unchanged. Actual Levels GUI selection, collision recomposition, camera retention,
source replacement and native failure retirement remain unverified. No milestone,
application migration or release gate is complete. Shared runtime/API and BMT
source/index/branch/pin are untouched.

## Shared source checkpoint: Blender bind rounding

Bethesda's September 24 ~07:45 mailbox update reports 2,255 skinned files and
90,509 bone transforms, with all rotation Gram deviations below 1e-5. Its probe
is at `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/TestOutput/bind-orthonormality-20260924/`.
It motivated canonical Shared source **d29887c**, over **0bb6648**. This is
**implemented, not built or accepted**. The change does not infer whether a small
stored scale/shear was authored or introduced by rounding.

- `BlendBindProjectionAnalysis` measures explicit projected rest matrices across
  every affected instance, using original inverse binds, complete joint worlds,
  stored weights and the packed output-root transform. Proper near-rigid matrices
  within the 1e-5 Gram tolerance can receive an Approximated row when static
  displacement fits 0.5 mm times output scale. Exact binds keep their existing
  path; unsupported or over-budget projections retain previous handling.
- `BlendBindProjection`, admission/recipe and package mapping retain original
  inverse binds separately from owned projected rests and double joint worlds.
  Projected packages require v3; unprojected packages remain v2. Old importers
  must reject v3 rather than ignore a projection they cannot verify.
- `Python/import_model.py` consumes the supplied rests and checks actual Blender
  dependency-graph world positions against original source deformation before
  saving. Original influence streams are read in bounded batches (at most 1 MiB
  and 4,096 vertices). Evaluated meshes and stream cursors retire on failure.
  `BlendBindProjectionReceipt` requires one complete, finite, in-budget measurement
  per projected skin before `ModelBlendWriter` publishes; the returned report uses
  actual error, while the original plan retains its analytical estimate.
- Admission caps nodes/joints/primitives at 65,536, affected vertices at 2 Mi and
  influence lanes at 32 Mi per skin analysis. Morphs, point-domain geometry,
  presentation transforms and clamped/invalid weights are outside this path.
  No posed-animation or normal-direction bound is claimed.
- New analyzer, receipt and publication tests plus eight Python tests cover
  transforms, weights, ownership, malformed evidence and existing-output retention.
  **None has run.** Python syntax parsing and scoped whitespace checks pass.

**Next acceptance:** build the Blender test project at this committed source,
run its affected C# and Python tests once, then validate saved-file/depsgraph
behavior in real Blender against the cut-1a fixtures. Free RAM remained below
4 GiB (1.49 GiB last observed); no build, test, app or admission wait started and
no override was used. AWE's source/pin and all BMT source/index/branch/pins remain
unchanged. This supports existing row-6/cut-1a fidelity work; it does not complete
application adoption or the wider program. Readers must retain original binds.

The G1–G6 reader-integration findings received after this Blender checkpoint are
tracked in the GLB source checkpoint above. They are not resolved by d29887c.

## Pending acceptance: direct Granny 2 prepared appearance

The Granny 2 source checkpoint is **ba2abd6**. This slice begins at **49d00a0**
over **4908ed8**, with corrections **8b24b6f** and exact Shared **71ad042**
unchanged. Current-source portable/Windows Release and all 19 final appearance,
metadata and corpus checks pass at **6f2d9db**. Native capture acceptance remains
open; Granny 1 below remains the latest inspected native-payload checkpoint.

- `Gr2ModelBuilder.PrepareModel` now accumulates globally indexed nodes, multiple
  rigs, mesh instances, exact placements/binds, materials and selected animation
  into owned `Gr2PreparedModel`. The existing `Build` API creates its legacy
  document from that preparation. `GrannyPreparationCopy` supplies independent
  node, skin, mesh, material, image, scene and animation copies to both Granny
  versions; `GrannyBindCompatibility` records bind provenance without requiring
  a legacy document during preparation.
- `Sources/Gr2ModelAppearanceBuilder` composes admitted content directly into
  Shared `ModelDocument`, with `ModelPreviewPreparation.Document` null. It reuses
  `ModelRigPreparation`, `ModelAppearanceGeometry`, `ModelAppearanceMaterials`,
  prepared-image registration and wrap policy. Exact skeleton/placement shear,
  four-byte skin-lane interpretation, sparse root transforms, quadratic matrix
  animation and source-local geometry under the existing Z-up to Y-up parent
  retain their established behavior. Physical units remain unknown.
- `GrannyModelLoader` adopts the direct preparation for Models, thumbnails and
  capture; thumbnail identity includes `awt-gr2-appearance-v1`. A requested
  browser representation is produced lazily from independent compatibility
  copies, with a cache separate from full Shared file export. Neither deferred
  path retains parser trees, borrowed source buffers or resolver callbacks. Existing
  singular-bind/native limitations keep the explicit legacy preparation instead
  of claiming native support. External art remains first, then the application
  proprietary decoder, then supported embedded decoding; missing codec support
  retains `granny.texture.unsupported-encoding`. The separate
  `awt.gr2.derived-appearance` diagnostic identifies prepared presentation.
- `Gr2AppearanceMetadata` copies versioned `awt.gr2.appearance-container` and
  `awt.gr2.appearance-section` rows in model-then-selected-animation order. These
  retain parsed container fields, original encoded section bytes, descriptors,
  relocation/marshalling table order and exact source identities. Unparsed
  headers, magic, padding and gaps are not reconstructed. Semantic-only clip
  inputs retain animation identity and prepared controls without claiming an
  original animation container. Source data remains separate from presentation.

**Initial verification at 49d00a0 / 71ad042:** `Gr2AppearanceBuild01` passes
portable Release with **29 warnings, zero errors**. `Gr2AppearanceTests01` passes
**330 portable checks**, with **nine explicit cases excluded** (339 total), zero
failures. The checks cover multiple rigs/placements, bind shear, complete stored
skin lanes, sparse/quadratic seek replay, actual GLB geometry/pixel readback,
external/proprietary/embedded texture precedence, unsupported diagnostics,
cancellation, retired caller buffers and retained source metadata.

`Gr2AppearanceCorpus01` reports **one pass and one failure**. The failed assertion
expected 28 combined translation/rotation records in Shared; its representation
has **54 separate tracks: 27 translation and 27 rotation, across 28 bones**.
The correction retains both the 54-track and 28-distinct-bone requirements;
the failed run is not acceptance. **8b24b6f** also removes three scoped diagnostics
and updates the loop projection. `Gr2AppearanceBuild02` passes with **26 warnings, zero errors**; its
remaining S3267 finding is corrected by the three-line count projection in
**ba2abd6**, now included in the successful current-source builds above.
Existing warnings are not waived.
Receipts are under `TestOutput/archive-waveform-20260914/`.

**Initial admission failure:** `Gr2AppearanceFinalTests01` terminated at
11:46:55 UTC without executing tests, below the default 4 GiB floor. That receipt
remains unchanged. Later admission allowed `LevelsPropBuild02` and
`Gr2AppearanceFinalTests02` at **6f2d9db** / **71ad042**: all 19 final checks pass,
including the corrected 54-track / 28-bone corpus assertions. The exact-source
Windows `GamLevelsGuiBuild01` also passes (23 warnings, zero errors).

**Subsequent native evidence:** `Gr2AppearanceNativeCapture01` on exact
**6f2d9db/71ad042**, from `GamLevelsGuiBuild01`, renders 480×320 samples at
idle times 0 and 0.5 seconds. Both exit zero and retire normally. Inspected
images show different poses but white surfaces: the known
`granny.texture.unsupported-encoding` applies to its 256×256 encoding-3 image.
Production supports encodings 1/2. No matching model-art companion is resolved;
the unrelated UI cutout remains excluded. This is a codec gap, not a texture
dropped by migration. Peak working set was not captured; exact payload, source
and image hashes remain in the receipt. The prior empty-image comparison did
not establish textured fidelity and is corrected at 1c5de2f. Interactive GUI,
encoding-3 decoding and broader fidelity remain open.

Budgets are independent: **512 MiB each** for prepared geometry, encoded images
and animation; **64 MiB per native-state packet**, **128 MiB aggregate raw plus
UTF-16 metadata**, and **65,536 retained rows**. These limits do not establish a
total process peak or bound allocations in the existing container/parser or
caller-supplied resolvers. Original-source Granny 1/2 reader and writer-operation
registration, full export-format coverage, Levels/entities and broader direct
adoption, interactive GUI behavior, richer rendering fidelity and platform/release
gates remain open. Shared runtime, application pin and Bethesda-owned files remain
unchanged; no milestone or release gate is completed by this slice alone.

## Latest verified checkpoint: direct Granny 1 prepared appearance

The verified AWE source was **4908ed8** on `migration/foundation-pin`,
with exact Shared runtime/pin **71ad042** unchanged. Initial implementation
**34b9d88**, runtime/diagnostic corrections **170d4f5**, and test buffer/cancellation
corrections **fdafcde** are committed. **4908ed8** changes only the source-record
length projection to resolve S3267. Final committed builds, focused checks and
native idle captures pass; evidence below stays attached to its actual source.

- `GrnModelBuilder.PrepareModel` and `GrnPreparedModel` now own the common parsing,
  table interpretation, materials, geometry, exact skeleton/binds and selected
  animation. `GrnGeometryPreparation`, `GrnMaterialPreparation`,
  `GrnSkeletonPreparation` and `GrnAnimationPreparation` serve both the existing
  legacy `Build` API and the new direct `Sources/GrnModelAppearanceBuilder`.
  This removes the native path's legacy document construction while preserving
  embedded-first texture slots, external name checks, complete skin influences,
  parent order, bind shear and matrix-child animation behavior.
- `ModelRigPreparation` supplies common node/skin/channel conversion and complete
  influence preparation. Admitted Models, thumbnails and capture retain a Shared
  `ModelDocument` directly, with source-local geometry under the existing Z-up to
  Y-up skeleton parent. `ModelPreviewPreparation.Document` remains null on this
  path. The old browser representation is built lazily from the same owned
  preparation only when requested; its cache is separate from the full Shared
  file-export cache. Neither deferred path reopens model, animation or texture
  sources. Legacy callers and their explicit export projection remain available.
- `GrannyModelLoader`, `ModelPreviewBuilder`, `ModelThumbnailSource` and
  `CaptureCommand` adopt direct preparation. The `awt-grn-appearance-v1` recipe
  distinguishes prepared thumbnail content. Separate model and animation identities
  survive; `aweAnimationSource` and skin `aweJointNames` retain their existing
  metadata contracts. `GrnPortraitBinding.TryCreate(ModelDocument)` uses the same
  authored anatomy, hierarchy and face/shoulder region logic; the legacy overload
  retains its model-to-scene correspondence checks.
- `GrnAppearanceMetadata` retains exact parsed record payloads, tags, descendant
  counts and section/record ordinals in independent `awt.grn.appearance-section`
  and `awt.grn.appearance-record` rows for model and selected animation. Encoded
  file prefixes, section tables and terminators are not reconstructed. Original
  records remain separate from repaired normals and derived presentation; caller
  buffers and resolver-owned image arrays can be retired after preparation.

**Verified at fdafcde / 71ad042:** portable Release passes with **26 warnings**,
Windows Release with **23 warnings**, both with zero errors. **310 portable checks
pass**, with nine explicit cases excluded by that run's filter (319 discovered,
zero failures). A separate targeted Jimmy/Cindy corpus run passes **13 checks,
zero failures/skips**, covering registered idle preparation, external animation
identities and portrait binding/measurement equivalence. The affected portable
checks cover complete influences, parent/bind shear, matrix interpolation and
seek replay, texture precedence/ownership, source-buffer retirement, cancellation,
existing browser/file export behavior, and retained ASE/OMT/Granny 2 paths.

Receipts under `TestOutput/archive-waveform-20260914/` are
`GrnAppearanceBuild03`, `GrnAppearanceTests01`, `GrnAppearanceCorpus01` and
`GrnAppearanceGuiBuild01`. Their warning totals include the S3267 projection
subsequently corrected in **4908ed8**. At that final commit,
`GrnAppearanceBuild04` and `GrnAppearanceGuiBuild02` pass with **25 portable / 22
Windows warnings, zero errors**, removing the new scoped diagnostic.
`GrnAppearanceTests02` passes all **13** direct-appearance/export-cache checks,
zero failures/skips. NuGet vulnerability metadata was unavailable; the remaining
existing warnings are not waived. Initial compilation/test API errors and their
corrections remain in the earlier receipts; no failed assertion was treated as
acceptance.

`GrnAppearanceNativeCapture01` exercises the actual Windows payload at
**4908ed8 / 71ad042** with `capture --renderer native`, Jimmy Negatron's
`jimmybase.grn` and explicitly selected `jimmyidle.grn`, at **0 and 0.5 seconds**.
Both 480 × 320 PNGs show the textured full character with differing idle poses;
both processes exit normally after capture retirement. The receipt retains model,
animation, executable, assembly and PNG hashes, exact arguments and exit codes.
These are two inspected native rendering samples, not reference-image fidelity,
portrait-framing or interactive Models GUI acceptance. Process peak working set
was unavailable (null), so these captures do not establish a measured memory peak.

Bounds remain independent: 64 MiB per retained source record, 128 MiB aggregate
raw/text metadata, and 65,536 section/record rows; separate 512 MiB geometry,
encoded-image and complete-skin preparation allowances apply. Mesh/material/bone
table counts and fallback track matching also have explicit admission limits.
These component limits are not a measured total peak and do not bound allocations
inside caller-supplied texture resolvers. Physical units remain unknown. Higher
degree curves outside the established native profile retain explicit limitations
and the existing fallback instead of being represented as supported animation.

Original-source Granny 1 reader/operation registration and complete export-format
coverage remain open, along with direct Granny 2 and Levels/entity adoption,
richer material/rendering fidelity, full interactive GUI acceptance and
platform/release gates. The next implementation is a document-free Granny 2
preparation aggregate, retaining its multiple rigs, placements, bind provenance,
external-first texture precedence and matrix animation before direct Shared
composition. Granny 1's single-rig aggregate must not constrain that format.
Interactive Models selection, conversion and retirement remain acceptance work.
All jobs are terminal. Work uses the existing checkout and ordinary Git
checkpoints, with serial isolated builds, one node and the unchanged 4 GiB
admission floor. No Shared runtime, consumer pin, Bethesda source or public
publication operation changed in this slice.

## Earlier checkpoint: direct OMT prepared appearance

AWE main-folder source **fa7200f** on `migration/foundation-pin` retains exact
Shared pin **71ad042**. Initial integration **25a152d** and scoped corrections
**d3e51b4** are committed in `C:/dev/Multitool/AweMultitool`; **fa7200f** changes
only the Windows capture identity formatting to resolve S6618. Completed d3e51b4
receipts record clean application source before and after each check. Framework
runtime and consumer pins did not change in this slice.

- `Core/Formats/Mesh/Sources/OmtModelAppearanceBuilder` now constructs Shared
  `ModelDocument` directly for Models preview, cached model thumbnails and selected
  OMT shape capture. The prepared scene owns its geometry, ordinary materials and
  PNG images; it does not require a legacy model or GLB encode/import round trip.
  The builder retains original selected-node order, including meshless hidden
  shapes, and preserves the existing negated-Z basis, stored-order triangle fan,
  `1 + V` UV mapping and authored-polygon normal fallback metadata.
- `OmtPolygonPreparation` and `OmtMaterialPreparation` are shared by the legacy
  OMT builder and direct preparation. `ModelAppearanceImages` serves ASE and OMT;
  `ModelTextureWrapPolicy` supplies their common wrap calculation/application.
  OMT images are keyed by exact canvas occurrence. Alpha modes, untextured diffuse
  tint and the explicit white, unlit, double-sided collision fallback retain their
  existing behavior. Ambiguous referenced material or canvas IDs fail explicitly.
- `ModelPreviewRequest.OmtDirectoryOrdinal`, `OmSceneSource.GetOrdinal` and
  `ModelsTab` carry the original all-entry directory position through preparation,
  thumbnails and exports. Identical names and chunk IDs remain distinct; stale
  ordinals reject, while an omitted ordinal preserves historical first-ID lookup.
  Capture adds `--shape-ordinal`, mutually exclusive with `--shape-id`. Source
  conversion retains its separate `--omt-shape-ordinal` option. Prepared GUI/batch
  exports use `<container>.shape-<ordinal>.glb`; source conversion uses the same
  occurrence suffix with its selected format. Texture-output source identities
  and generated capture commands also retain the ordinal.
- `ModelThumbnailSource` includes `awt-omt-appearance-v1` and the exact ordinal in
  its existing pixel recipe, separating old prepared appearances and duplicate
  occurrences. `PrepareThumbnail` fingerprints the exact consumed directory and
  selected shape/material/canvas reads. Preview and thumbnail preparation close
  admitted cursors before returning; deferred shared exports use owned content
  after source retirement, through the existing executable export operation.
- `OmtAppearanceMetadata` retains versioned `awt.omt.appearance-shape` and
  `awt.omt.appearance-material` rows with original occurrence identity and exact
  parsed geometry/material values, including nonfinite normal bits. These packets
  describe parser output; they do not claim original encoded bytes or unparsed
  fields. Derived ordinary appearance remains separate from original-source
  `OmtModelSourceReader` inspection/conversion and its existing coverage ledger.

**Verified at d3e51b4 / 71ad042:** portable Release passes with **25 warnings**;
Windows Release passes with **23 warnings**; both have zero errors. **170 affected
checks pass, zero failures/skips**, covering direct-versus-legacy appearance,
alpha/pixels/wrapping, hidden/collision selection, duplicate occurrences, original
normal retention, cancellation, source retirement, stable thumbnail fingerprints,
capture option compatibility and registered GLB readback. ASE, Granny and existing
OMT stream/preview tests are included. Final receipts are `OmtAppearanceBuild02`,
`OmtAppearanceTests02` and `OmtAppearanceGuiBuild01` under
`TestOutput/archive-waveform-20260914/`. The first GUI receipt reports S6618 in
the new capture identity formatting at `CaptureCommand.cs:693`. **fa7200f**
corrects that line; Windows `OmtAppearanceGuiBuild02` passes with **22 warnings,
zero errors**, removing that diagnostic. Portable/test evidence stays attached
to **d3e51b4**; the formatting correction is Windows-only. Earlier attempt
receipts remain historical; outstanding existing warnings are not waived.

Admission remains explicit: 65,536 directory entries/native-state rows, a 512 MiB
geometry working estimate, 64 MiB per parsed-state packet and 128 MiB aggregate
parsed-state retention, plus a separate 512 MiB encoded-image budget. These limits
do not establish a measured total peak or eliminate every synchronous decoder
cost. Original-source fidelity, broader OMT Levels/entity presentation, direct
Granny preparation, richer lighting/material/animation behavior, private-corpus
parity and platform/release gates remain open.

**Native offscreen consumer smoke at fa7200f / 71ad042 passes:**
`PreparedAppearanceNativeCapture01` runs the actual Windows executable with
`capture --renderer native --width 480 --height 320`. The committed ASE fixture
renders both separate placements. Jimmy Neutron's existing 182,272-byte
`doors.omt`, selected with `--shape-ordinal 6` (3DSh ID 2, DoorPP1), renders its
20-triangle textured door. Both PNGs were inspected; both processes exited zero
after native retirement. The receipt records source/executable/assembly/image
hashes and arguments. Peak working set was unavailable (null), not measured zero.
These are two rendered smoke samples, not a reference-image comparison or broad
private-corpus parity result. No interactive window was opened.

The next acceptance step is actual Models selection/conversion/retirement against
the committed payload, alongside remaining Levels/Granny and richer fidelity work.
Prior ASE and GUI receipts below retain their original commits. All jobs are
terminal; checks were serial, builds isolated/one node, with the unchanged 4 GiB
memory admission floor. No new checkout, backup, payload copy or public operation
was required; Bethesda work remains independently owned and its pin unchanged.

## Earlier checkpoint: direct ASE prepared appearance

AWE main-folder source **a317935** on `migration/foundation-pin` retains exact
Shared pin **71ad042**. Initial implementation **5e7fbdf**, corrections **a5ca84e**
and **2ba0a1e**, exported-payload assertions **a317935**. The application and its
submodule are clean; all code is reviewable in the existing main checkout.

- `Core/Formats/Mesh/Sources/AseModelAppearanceBuilder` constructs Shared
  `ModelDocument` directly for Models, cached thumbnails and ASE capture. It
  copies positions before welding and preserves donor pairing/topology/UV rules,
  rest normals, ordinary unlit materials and relative pose animation. Original
  object ordinals survive, including hidden rig and empty nodes; parsed original
  and borrowed frame packets remain separate from derived geometry.
- `AseMaterialPreparation`, `AseAppearanceMaterials` and `ModelTextureWrapPolicy`
  share existing material, first-name image registration and UV-wrap decisions.
  Direct presentation retains owned PNGs, authored mips and alpha classification.
  `AseSurfacePreparation` adds cancellation and bounded boundary comparisons.
- `ModelPreviewBuilder/Preparation` retains the immutable Shared scene and defers
  its Shared GLB encoding until requested. `ModelsTab`, `ModelThumbnailSource`,
  details and `CaptureCommand` consume it. The thumbnail recipe invalidates older
  ASE appearance images. Native presentation no longer requires a legacy model
  or a GLB encode/import round trip for this format.
- `ModelTextureExportRequest/Operation` accepts retained Shared images through
  the existing executable job, output naming and atomic PNG publication. Each
  item copies only its own image on execution; failures retain successful outputs
  and relative identities. Original-source inspection/conversion remains on
  `AseModelSourceReader`; legacy ASE CLI/interchange callers remain supported.

Prepared ASE GLBs now include explicit appearance-derivation metadata and are
not byte-identical to the old prepared representation. Registered export tests
reopen actual files and compare geometry, normals, UVs, colors, indices, placement
matrices and materials, retaining path/count checks. Direct input GLBs and legacy
interchange requests retain their existing exact-byte regression assertions.
Physical units remain unknown; the declared prepared basis describes the already
normalized Y-up document. This is derived appearance, not a lossless source reader.

**Verified at a317935 / 71ad042:** portable and Windows Release builds pass with
26/23 existing warnings and no new scoped diagnostic. **126 affected checks pass,
zero failures/skips**, including donors, rest normals, morph timing/seek replay,
source-buffer ownership, allocation admission, texture bytes, partial export
failures, cancellation, existing OMT/Granny wrapping and capture command behavior.
Final receipts are `AseAppearanceBuild04`, `AseAppearanceTests03` and
`AseAppearanceGuiBuild01` under `TestOutput/archive-waveform-20260914/`.
Earlier attempts remain recorded: Build01 caught three test API errors and four
new analyzer warnings; Tests01 exposed the incorrect source-versus-prepared basis;
Tests02 exposed the obsolete prepared-GLB byte assertion. The corresponding fixes
preserve the strict Shared validator and check actual payload semantics.

Limits remain explicit: source point domains must agree across poses; derived
geometry is admitted before allocation against its 512 MiB estimate, including
rest topology times every pose even if later face arrays are empty. Original raw
packets have separate 64 MiB/frame and 128 MiB aggregate limits; images have a
separate 512 MiB encoded retention limit. These are component admission limits,
not a measured total peak. The existing synchronous texture decoder only checks
cancellation before/after lookup. Rendered private-corpus fidelity, richer material
behavior, broader direct OMT/Granny migration and release/platform gates remain open.

The next acceptance step is actual Models/native/capture interaction with this
payload. This turn built the GUI but did not launch it. The previous
`ModelsConversionGui02` attempt used **65a31ce / 71ad042**: native monitor capture
failed (`0x80070057`), no source/conversion was exercised, and Alt+F4 retired the
owned process normally. It does not establish current rendered fidelity.
The prior surface extraction at **ddb4751** and its 76 passing checks remain in
`AseSurfaceBuild01`, `AseSurfaceTests01`, `AseSurfaceGuiBuild01` and
`AseSurfaceOmtRegression01` receipts.

All jobs are terminal, serial/isolated/one node/default 4 GiB. No Shared runtime
or application pin changed. Bethesda source/index/branch/pin and reserved edits
remain untouched. No new checkout, backup, payload copy or public operation.

## Earlier checkpoint: direct OMT inspection and conversion

AWE's main-folder branch `migration/foundation-pin` is at
**65a31ceb5a51652a823097c2e10ebbc372a4fb83**, with exact Shared pin
**71ad042a723f203ad555238922c847d450e973b2**. Shared runtime changes were authored
in the canonical repository; AWE adopted the committed source in `9c0977f`.
The initial OMT integration is `ff03a95`; subsequent commits correct descriptors,
verification and output naming. Both source trees remain directly reviewable.

- AWE `Core/Formats/Mesh/Sources/OmtModelSourceReader`, `OmtModelSelection`,
  `OmtModelSourceState` and `OmtModelNativeData/Buffer` read one exact original
  directory occurrence through a borrowed container. Material/canvas links resolve
  by type and signed ID; ambiguous links fail explicitly. Complete directory and
  payload coverage keeps unsupported and unselected content visible.
- `OmtModelGeometryBuilder`, `OmtModelMaterialBuilder` and `OmtModelCanvasBuilder/Layout`
  retain original points, polygons, normals, material words and encoded images.
  Conversion produces an explicitly derived PNG; inspection does not decode pixels.
  Geometry, image, metadata and work limits are enforced. Unknown lighting, fog,
  sorting, color-space behavior and physical units remain explicit limitations.
- `ModelWorkflow`, `ModelInfoCommand`, `ModelConvertCommand`, `ModelEntry` and
  `ModelsTab` integrate the reader into the existing shared operations. CLI shape
  selection uses `--omt-shape-ordinal`; the GUI captures that same original ordinal
  and uses distinct `<container>.shape-<ordinal>.<format>` output names. Original
  source conversion remains independent of preview preparation.
- Shared `Media/Models/ModelGltfWinding`, admission, material and mesh lowering
  coordinate clockwise fronts with output triangle reversal. Original source data,
  authored normals/tangents/morphs and influences stay intact. Flat normals derive
  from corrected faces; coordinate-parent reflection remains separate. Isolated
  material lowering and unsupported stencil/cull combinations still fail closed.

**Verified:** Shared Release at `71ad042` passes with 97 emitted existing warnings,
zero errors and no changed-file diagnostic; **55 affected checks pass**. AWE portable
Release at `65a31ce` passes with 26 existing warnings and no changed-file diagnostic;
**97 affected checks pass**, without skips. These include actual OMT-to-GLB geometry,
world-coordinate, texture-pixel/alpha and existing-output readback, plus retained
ASE, CLI and direct-job behavior. The Windows Release GUI build at `65a31ce` also
passes with 23 existing warnings and zero errors; no new scoped diagnostic remains.
Existing ModelsTab, Win2D platform and unavailable NuGet vulnerability metadata
warnings remain visible. No new GUI interaction or publish is claimed.

Initial checks exposed the writer's unsupported clockwise path and a descriptive
PNG layout string where a layout identifier was required. Those are fixed without
weakening the export assertion. New winding fixtures also required the correct
depth enum and a common joint ancestor; source contracts were unchanged. The first
Shared test filter omitted two classes; the corrected 55-check run includes them.
All new scoped analyzer diagnostics are fixed. Historical failures remain in receipts.

Receipts under `TestOutput/archive-waveform-20260914/`: `OmtWorkflowBuild01`–`04`,
`OmtWorkflowTests01`–`04`, `OmtWindingSharedBuild01`–`03`,
`OmtWindingSharedTests01/02`, and `OmtWorkflowGuiBuild01`.
Builds/tests are serial, isolated, one node and the unchanged 4 GiB admission floor.
All jobs are terminal. AWE and its exact submodule are clean; Shared retains the
previously recorded peer-only documentation/license work.

Next: actual Models-pane conversion interaction and retirement checks; private-corpus
source/rendered fidelity, donor-derived appearance, broader textures/lighting,
animation and Blender round trips. No native-preview replacement or release gate
is claimed. Earlier GUI startup evidence remains limited as recorded below.
See the [OMT workflow scope](../AweMultitool/docs/omt-shared-model-workflow.md).
Bethesda source/index/branch/pin and peer edits remain untouched. No new checkout,
backup, payload copy or public operation was performed.

## Earlier checkpoint: original OMT model data and independent source conversion

AWE's main-folder branch `migration/foundation-pin` is at
**68c1478ff3b941e8208e9fc3e546996f2fc80bd2**, following source checkpoint `0208c8d`.
Its exact Shared pin remains **763e29992a1d6ff816568ddc4cb8869d6cb1dad8**.
The application source is committed and reviewable in `C:/dev/Multitool/AweMultitool`.
No Shared runtime, other application pin or peer-owned source changed in this slice.

- `Core/Formats/Omt/OmtFile.ReadStrict` retains original directory occurrences,
  names, signed IDs, extents and an independent record census for `0MF2` containers.
  Duplicate IDs remain separate; this reader does not invent unambiguous links.
- `Core/Formats/Mesh/Omt/OmShapeFile.ParseSource` retains revision-two points,
  normal pools, ordered polygon corners, bounding spheres, clipping, sorting and
  flag fields, and exact material links. Original zero/nonfinite normal bits are
  retained and counted; they are not silently replaced with generated directions.
- `OmMaterialFile.ParseSource` retains revision-one types 0–2, exact inverse-alpha
  bits, unsigned 16-bit colors, flags, texture links and complete trailer bytes.
  All three opt-in APIs bound allocation, support cancellation and borrow streams.
  Legacy entry points retain their interpretation and existing CLI behavior.
- `ModelsTab.xaml.cs` enables original ASE conversion from the selected catalog
  item independently of preview preparation. The animation path, options and source
  ownership are captured before the destination picker. A failed preview therefore
  does not disable the source-conversion action.

**Verification:** portable Release at `68c1478` passes with 26 existing warnings,
zero errors and no changed-file diagnostics. Initial source `0208c8d` passed 83 of
84 focused checks; its truncated-shape test exposed an unchecked short signature.
`68c1478` adds the required extent guard without weakening that test and resolves
all ten new analyzer warnings. The corrected run passes **161 affected checks**,
with six private-corpus carving checks explicitly skipped. Coverage includes the
strict readers and existing scene, native admission, thumbnail, audio, carving and
CLI paths. Windows Release at `68c1478` also passes with 23 existing warnings,
zero errors and no new scoped diagnostic. Available memory briefly fell below
4 GiB; execution resumed after recovery through the unchanged admission gate.

Receipts: `TestOutput/archive-waveform-20260914/OmtSourceBuild01/02` and
`OmtSourceTests01/02`, plus `OmtSourceGuiBuild01`. The earlier GUI check
`AseConversionGuiInteraction01` rendered
AWE at `bc128fd`, but its native folder picker could not be confirmed through the
automation surface. No source was accepted or conversion exercised; the owned
test process was terminated, so graceful GUI retirement is unverified. Startup
evidence is limited to that earlier payload. No new GUI interaction is claimed.

Next: implement OMT's `ModelWorkflow` reader/registration,
exact shape selection and link resolution, material/canvas derivations and explicit
coordinate/unit declarations. These parsers do not complete OMT integration or
rendered fidelity. See the [OMT source scope](../AweMultitool/docs/omt-shared-model-workflow.md).
All jobs are terminal; no backup, new checkout, payload copy or public operation.

## Earlier checkpoint: AWE source conversion in the native Models pane

Canonical Shared `main` implementation **763e29992a1d6ff816568ddc4cb8869d6cb1dad8**
is deliberately pinned by AWE **bc128fd4154f113558be350d75d071df5a0f78b1**, following
initial integration **7873335**, donor cleanup **8755707**, and explicit independent
GUI cancellation in **bc128fd**. AWE's main folder is
`C:/dev/Multitool/AweMultitool`, on its existing `migration/foundation-pin` branch.
All framework edits were authored here; other application pins and peer edits
remain unchanged.

- Shared `WinUI/Operations/ModelConversionOptionsControl` provides native writer,
  scale and overwrite controls, live common localization and an application options
  slot. AWE `ModelsTab.xaml` and `.xaml.cs` instantiate it for original ASE export.
  Source units remain an explicit application assumption. GUI and CLI use the same
  `ModelWorkflow`/Shared conversion operation; the existing pane job owner retains
  source leases through the picker, execution and cleanup and reports per-item
  outcomes. The old prepared exports remain available until parity passes.
- AWE `AseModelDonorResolver` preserves the existing topology/class/prefix/area
  rules under retained source ownership. It bounds siblings to 256 and scanned
  text to 128 MiB, keeping only the best parsed donor plus the candidate being
  examined. Known-class admission reserves another 1 GiB for donor working data.
  `AseModelSourceReader` records exact donor path/occurrence/hash and explicit
  outcomes without replacing original typed geometry. Derived reconstruction
  remains unfinished; `geometryReconstructed` is false.
- Shared `ModelGltfCarriers` now retains typed billboard declarations and exact
  normal provenance/recipe. Normal provenance is Metadata, while camera-facing
  behavior is still Degraded. Of the earlier triangle smoke's eight dropped rows,
  seven are intentional GLB exclusions under design sections 2.4 and 6.2: native
  payload, four original attribute streams, source face lists and source-point
  mapping. The eighth, normal provenance, is now retained. The earlier report of
  eight drops was accurate; interpreting all eight as missing required GLB data
  was not. No forbidden native payload or per-vertex source copies were added.

**Verified:** Shared Media Release and **30 focused GLB checks** pass at `763e299`.
AWE portable Release and **69 affected checks** pass at `8755707`, with no failures
or skips. New coverage exercises the actual source reader, unchanged original
geometry/animation, donor identity, request snapshots, borrowed-source lifetime,
non-model reporting and cancellation. Final portable compilation emitted 26
existing warnings and no changed-file diagnostics; Shared emitted 97 existing
warnings. Windows Release passes at `bc128fd`, with 23 existing warnings and no
new conversion-control diagnostic. Existing ModelsTab diagnostics at lines 1259
and 1548, Win2D platform warnings and unavailable NuGet vulnerability metadata
remain visible. No new GUI interaction or publish is claimed.

Receipts under `TestOutput/archive-waveform-20260914/`:
`AseConversionMediaBuild01`, `AseConversionMediaTests01`,
`AseConversionAwtBuild01/02`, `AseConversionAwtTests01/02`,
`AseConversionGuiBuild01/02`. The first GUI build passed; its two new cancellation
argument diagnostics are resolved by `bc128fd`. Portable source is unchanged
since its 69-check run, so those checks were not repeated for the GUI-only cleanup.
The initial AWE source passed 68 checks; the follow-up adds the production-reader
check and resolves its new analyzer warnings. Builds/tests are serial, isolated,
one node and the unchanged 4 GiB admission floor. All jobs are terminal. No
backups or public operations.

The previous reader/CLI checkpoint `fc06637` / Shared `63a5447` remains verified:
104 focused checks passed, ten private-corpus checks skipped, and Windows Release
compiled. Its CLI JSON/GLB/existing-output smoke was at `ab66d08`; exact receipts
remain `AseWorkflowRestore01`, `AseWorkflowBuild01/02`, `AseWorkflowTests01/02`,
`AseWorkflowSmoke01` and `AseWorkflowGuiBuild01`. Blender 5.1.1 was located, not
launched. These historical receipts are not evidence for the new GUI controls.

Next: actual Models interaction for direct conversion, including source replacement
and cancellation; then donor-derived appearance and game texture fidelity, OMT
registration and richer scene/material/animation integration. The new GUI controls
at this earlier checkpoint required a successfully prepared ASE selection. Full native rendering,
actual Blender round trips, owner-run fidelity and platform/release gates remain
open. See the [AWE workflow scope](../AweMultitool/docs/ase-shared-model-workflow.md).
The original six milestones and R1–R24 remain in place.

## Earlier checkpoint: transmission and source blend preparation

Canonical Shared `main` contains implementation **3fd5b9089ea58237da5e3d3faae5c4a02c62e5de**,
test disambiguation `1154f77`, SPDX correction `d75e952`, and native test alias repair
**9534150c60f9d04a1438be67ad7251479a488e5e**. All framework edits are in this repository.
AWE's source and Shared pin at this earlier checkpoint were `e33e63a` / `90a83f0`; peer BMT source/index/pin
and its documentation/license edits are preserved.

- Core adds `SceneMaterial.TransmissionFactor` and `TransmissionTexture`, including
  validation, summary agreement and binding/UV checks. Existing defaults are zero/null.
- Media transports ordinary transmission through GLB import/export and resource
  remapping. `ModelGltfBlendPlan/Preparation` implement per-primitive emission and
  transmission for separable unlit source blend equations. The bounded image
  workspace caches squared-color, color-times-alpha and inverse-alpha PNGs. It
  removes unused originals and reports genuine omissions separately from derived images.
- Lit or nonseparable vertex contributions use the explicit degraded brightness-alpha
  fallback. Framebuffer alpha, clamping, filtering, source-color storage changes,
  compositing order and unverified renderer behavior remain visible fidelity limitations.
- Blender's ordinary factor and linear-red map feed Principled Transmission Weight.
  Unsupported combined closures fail before staging/import. Existing source blend
  graphs remain independent. Native admission explicitly rejects transmission until
  its rendering implementation is available.

**Verified:** Media Release / **433 checks** and Core Release / **135 checks** at
`1154f77`; Blender Release / **282 checks**, plus **4 Python importer checks**, at
`d75e952`; native portable test build / **78 checks** at `9534150`. No failures or
skips in those final runs. Incremental builds emitted 97/21/8/28 warnings respectively,
zero errors and no changed-file diagnostics; these are not full diagnostic censuses.
NuGet vulnerability metadata remained unavailable. All execution was serial and
isolated through the unchanged 4 GiB admission gate. All jobs are terminal.

Receipts are under `TestOutput/archive-waveform-20260914/`: `TransmissionMediaBuild02`
and `TransmissionMediaTests01`; `TransmissionCoreBuild01` and `TransmissionCoreTests01`;
`TransmissionBlenderBuild02` and `TransmissionBlenderTests02`; `TransmissionPythonTests01`;
`TransmissionNativeBuild02` and `TransmissionNativeTests02`. Earlier receipts retain
the test-only image-name ambiguity, missing owned-source SPDX header and the native
test collision with the earlier Core `SceneDrawOrder` type. Native Tests01 ran zero
tests after its failed build and is not acceptance evidence. Native aliases repair
compilation without changing assertions.

Actual Blender/importer execution, owner-run rendered fidelity, native transmission,
richer layer/animation lowering and application adoption remain outstanding. The next
integration gate is the accepted source-reader/writer slice with actual consumer and
rendered evidence; these component checks do not complete row 7 or a migration.
No public operation, backup, clone, worktree or payload copy was created.

## Prior verified implementation: Blender writer integration

Canonical Shared `f8c43e76b1491bb560c3812c4104a2fb0aa28a52` integrates the handed-off
row-6 source, followed by dependency lock `d3cd267`, Blender correction `562d456`,
and Core test cleanup `35af989a6494f433446faa209fb2897867cd80b3` on `main`.
The original 118 source/test hashes matched the peer's manifest before integration.
Only test source was copied from its named draft directory; no sandbox, payload
copy, application pin update or backup was created.

Active files are `src/Slfx77.Multitool.Media.Blender`, `tools/blender/readback.py`,
`tests/Slfx77.Multitool.Media.Blender.Tests`, solution wiring and the small Core
writer/environment/result/inspection changes. The writer references Core and
Media.Processing only, with no Media/SharpGLTF or GLB intermediate. Common planning
already owns known-output skips (G7); direct writes now skip before preparation too.
Package/writer fixes preserve cancellation and primary cleanup failures, capture
output length before publication, and prevent observer failures after publication.

Core's additive `RequiresExecutable` contract resolves G15: a missing required tool
is a conversion planning error, while info retains pure admission with explicit
availability. `ModelWriterMemoryUsage` and `WriterMemory` on writer/item results
resolve G3b for completed invocations; report counters retain nulls and stay separate
from host observations. Foundation owns the integrated tests (G14).

Blend algebra uses conservative polynomial bounds instead of finite samples.
Near-rigid binds retain their affine remainder; unverified non-rigid constraint
behavior remains Degraded. Missing billboard axes remain explicit limitations,
and omitted source face/corner records are Dropped, leaving their acceptance gate
open. These changes do not claim real Blender fidelity. The static cut explicitly
drops animation clips for the approved later animation cut.

**Verified canonical component checks.** Blender Release at `562d456` passes with
8 emitted warnings, zero errors and no scoped Blender source/test diagnostic;
all **275 Blender tests pass**, with no skips. Core Release at `35af989` passes
with 47 emitted warnings, zero errors and no scoped model-contract/inspection
warning; all **147 affected Core tests pass**, with no skips. Warning counts are
for these incremental build graphs, not a full-tree diagnostic census. Broader
existing findings and unavailable NuGet vulnerability metadata remain quality gaps.
All execution was serial, isolated, one node, at the unchanged 4 GiB admission
floor. All jobs are terminal; no admission override was used.

Exact local receipts under `TestOutput/archive-waveform-20260914/`:
- `BlenderIntegrationRestore01/result.json` records initial test-lock generation;
  the subsequent builds use the committed lock in locked mode.
- `BlenderIntegrationBuild02/result.json` and `BlenderIntegrationTests02/result.json`.
- `BlenderContractsCoreBuild02/result.json` and `BlenderContractsCoreTests02/result.json`.
The first Blender run passed 274 with one obsolete pending-row test skipped; that
case now verifies complete static admission without a located executable. The first
build's seven new cancellation diagnostics are fixed. The first Core run passed
147; five scoped assertion/nullability diagnostics were then corrected. All original
receipts remain; no test failure was concealed or fixture requirement removed.

The peer's earlier 258 passed / 1 skipped sandbox result is historical. Real Blender
execution, owner-run rendered/readback fidelity, complete animation and consumer
adoption remain open. Shared bounds/reason-code consistency (G8), safe single
structural validation (G12), and later animation vocabulary (G13) remain outstanding.
Standalone Plan still validates input. AWE `e33e63a` / `90a83f0` and BMT's peer-owned
source/branch/index/pin remain unchanged. No public publication or release occurred.

## Verified prior implementation: direct model GLB writer

Canonical Shared **53c00121285a0248a5d7e757baccf1526846d285** on `main` adds the executable
`ModelGlbWriter` and its `ModelGltfAdmission` / `ModelGltfLowering` pipeline.
All changes are in this repository; application source and pins are unchanged.
This is an implementation checkpoint, not completed row 7 or consumer adoption.

Active source groups:
- Core `SceneSourceProvenance` and `ModelDocument.SourceProvenance`: explicit
  source-relative path and original SHA-256; coordinate/additive copies retain it.
- Media `ModelGlbWriter/Environment/Plan`, geometry/primitive typed admission,
  layers/draw selection, material preparation, resource compaction and fixed-key
  fidelity resolution. Standard TRS/morph channels and selected skin palettes keep
  exact node targets; source geometry/native extras are not embedded.
- Media image/header/plan/result/workspace and vertex shading: bounded PNG <=8-bit
  pixel preparation, selective first-decode DDS/TGA pixel reuse, normal processing,
  sampled-resource retention and scoped stored-value color measurements.
- `ModelGltfCarriers`: bounded source provenance, units/basis, original and selected
  layers, scene correspondence, render limitations and final fidelity.
- Existing `GltfExporter`: one shared atomic publication path; byte length comes
  from the owned stage before commit, without a later filesystem lookup.

Metadata planning rejects unsupported geometry, material/texture-transfer, matrix
animation/rest-transform and conflicting layer variants before image work.
Existing outputs and empty selected draw domains skip before preparation.
Converted results contain exactly the planned feature identities and no pending
rows. Material-specific normal replacements update the original image's fidelity
when the byte-preserved initial PNG no longer has a final sampled use.

**Verified scoped checkpoint.** Core Release at `ef89be5` passes with 51 emitted
warnings and zero errors; all 22 SourceProvenance/PrimaryColorAttribute checks
pass. Media Release at `53c0012` passes with 97 emitted warnings, zero errors and
no new diagnostic in the changed model-writer scope. All **224 affected Media
checks pass**, with no failures or skips. These include real registered-writer
GLB readback, skin/animation/provenance, skip-before-decode, prior-output
preservation, selective pixel reuse, final normal pixels/retention, layers,
resource maps, earlier geometry/image preparation, and legacy publication/additive
checks. Core source is unchanged since its passing checkpoint.

Exact local receipts under `TestOutput/archive-waveform-20260914/`:
- `ModelGlbWriterCoreBuild02/result.json` and `ModelGlbWriterCoreTests01/result.json`.
- `ModelGlbWriterMediaBuild04/result.json` and `ModelGlbWriterMediaTests03/result.json`.
The initial Core build found a missing PNG import and scoped diagnostics; Media
test compilation found two test imports and assertion diagnostics. The first
224-test run passed 205: metadata depended on disabled reflection, an inherited
PNG fixture had invalid CRC/zlib checksums, and a 4×4 DDS fixture declared four
mips instead of three. Production metadata now uses explicit JSON scalar nodes
and escaped text; the independently corrected fixtures keep their assertions.
The second run passed 223; its remaining test-only reflection serializer was
replaced with parsed-ID equality. Failed receipts (`CoreBuild01`,
`MediaBuild01`, `MediaTests01/02`, all with the `ModelGlbWriter` prefix) remain.

The first source commit is `0695169`; runtime/diagnostic correction `ef89be5`,
test cleanup `35d75d1`, trim-safe metadata/fixture correction `f4de4e9`,
and test-only `53c0012` are ordinary local checkpoints. Every build/test ran
serially, isolated, with one build node and the unchanged 4 GiB admission floor.
Memory recovered before execution; no override or repeated failed admission was
used. All jobs are terminal. NuGet vulnerability metadata was unavailable;
dependency auditing and the existing broader warnings remain quality work.
These are committed-source component checks, not clean publish or consumer gates.

Remaining row-7 work includes source layer baking, the approved transmission/alpha
paths, automatic BC4 companion material wiring, richer animation/matrix/Granny
adapters, precision-preserving image rewrites and measured complete shading.
Existing application viewers/export/capture paths remain until their parity gates
pass. Owner-run cut-1a corpus checks, application adoption, platform builds and
quality/release acceptance remain outstanding. AWE stays at `e33e63a` with exact
Shared pin `90a83f0`; Bethesda's source/index/pin and reserved Blender paths remain
peer-owned. No public push, new checkout, backup or payload copy.

## Prior source checkpoint: GLB geometry, colors and image preparation

The status below was recorded at `ac515ed`; the verified writer checkpoint above
supersedes its pending compilation/test status.

Canonical Shared **`ac515ed4281477396fa433f45bc7a3fefdd637dc`** contains the next
source checkpoint on `main`: `ModelGltfGeometry`, `ModelGltfVertexColors`, their
`ModelGltfPrimitives` composition, `ModelGltfImages` / headers / pixel preparation,
and `ModelGltfNormalMaps`, with matching result types and focused tests.
The four Core changes are in `ScenePrimitive`, `SceneSourceGeometryValidation`,
`SceneAttributeStream` and `SceneImage`. Their additive public API selects the
primary color stream by exact ordinal and exposes borrowed immutable byte spans.
Existing readers retain null/default behavior and strict legacy rejection of
unlowered source forms.

Geometry preparation retains reader triangles, vertex order, complete skin
influences, UVs and tangents. It measures normal/weight normalization and absolute
morph reconstruction. Primary colors are interpreted from the original source
before its source-only declarations are cleared in the derived primitive.
sRGB RGB becomes linear FLOAT; alpha remains unchanged. Material-dependent
shading has its own pending row and no invented bound.

Image preparation preserves original PNG bytes or uses the existing portable
DDS/TGA decoders and PNG encoder. Material work can consume prepared pixels
without decoding twice. Typed unsigned BC5 normal-Z reconstruction measures its
quantization error. Normal green conversion and scalar-to-alpha packing require
explicit source interpretation, matching sampling and equal dimensions. Produced
recovery bytes are explicitly Degraded without claiming equivalence to originals;
authored mip omission retains its unbounded limitation.

**This checkpoint has not been compiled or tested.** The last observed available
memory was **1.02 GiB**, below the required 4 GiB admission floor. No build or test
process was launched, no override was used, and all foundation jobs are terminal.
The last passing source remains `0f6194a`: 127 Core and 303 Media checks. Those
historical results do not verify this new batch.

Next acceptance: one coordinated Release Core build and `ScenePrimaryColorAttributeTests`
plus existing `SceneSourceGeometryTests`; one coordinated Release Media build and
`ModelGltfGeometryTests`, `ModelGltfVertexColorTests`, `ModelGltfPrimitiveTests`,
`ModelGltfImageTests`, `ModelGltfNormalMapTests` and the affected existing builder/
skin/image checks. New tests include actual serialized GLB accessor readback;
their presence is not a passing result.

Next implementation remains the complete registered GLB writer: material/layer/
animation admission and lowering, output carriers, remaining fidelity resolution,
and consumer integration. PNG channel rewriting and higher-precision image paths
are still explicit gaps. This component checkpoint does not complete design row 7
or any application migration. AWE stays `e33e63a` / `90a83f0`; Bethesda's reserved
Blender paths, source, index, branch and pin remain untouched. No backup, payload
copy, clone, push or release occurred.

## Previous checkpoint: GLB texture and coordinate prerequisites

Canonical Shared **`fe21cc5502cc8f125b9542028d0b16f60bc8cf1a`**, with correction
**`0f6194a8411cb70efb07c26ec54fe97f24347d8b`**, contains bounded BC4/BC5 UNORM decoding, DDS level-zero
inspection/decoding, coordinate planning/application, exact-path GLB publication,
and an internal PNG-only model-writer profile in the existing SceneGltfBuilder.
Active files are `Media/Images/Bc4Bc5Decoder`, `BcUnormChannelBlock`, `DdsImage*`
and `DdsPixelLayout`; `Media/Models/ModelGltfCoordinates` / result;
`GltfExporter`, `SceneGltfBuilder`, the Media test-access project entry and focused
Media tests. BC3 now uses the extracted common channel interpolation without
changing its arithmetic. The public builder retains its authored DDS mip behavior.

Coordinate parents preserve each scene's membership and the original node, skin,
animation and instance indices. Exact source unit/basis declarations remain in
the plan for later output metadata. Unsupported axes or unrepresentable scales
are explicit; unknown units/basis do not become verified meter/orientation claims.
DDS metadata distinguishes encoded channels, DX10 alpha meaning, sRGB and unknown
color space. It validates level zero only and does not claim lower-mip completeness.
No normal-Z reconstruction, material lowering or complete writer registration is
implied by these helpers. Source textures remain owned by the original document.

**Release builds pass; 127 Core and 303 Media checks pass, with no failures or
skips.** The actual GLB checks cover serialized skin coordinates, rigid children,
scene membership, sky camera translation, independent texture bindings, original
PNG bytes, retained legacy DDS mip behavior and exact-path publication/cleanup.
The 127 Core checks also close the previously pending execution, memory, read
lifetime, inspection and formatting checks. These are synthetic and existing
unit/integration fixtures, not application or private-corpus fidelity acceptance.

The first Core run at `fe21cc5` passed compilation (54 warnings, zero errors) but
failed two of 126 tests: caller cancellation reached the active item token too
late. `0f6194a` fixes that shared ModelMemoryGate boundary while draining callbacks;
both consumer regression assertions remain unchanged. It also removes a new
publication-cleanup analyzer warning without changing encoding. The final Core
build reports 53 warnings and Media 71; no diagnostic is emitted against the new
scoped source/test files. Remaining baseline diagnostics belong to the quality work.

Receipts under `TestOutput/archive-waveform-20260914` are
`ModelInspectionCoreBuild01` / `ModelInspectionCoreTests01` for the initial result,
then `ModelInspectionCoreBuild02` / `ModelInspectionCoreTests02` and
`ModelGlbPrerequisiteMediaBuild01` / `ModelGlbPrerequisiteMediaTests01` for the
passing checkpoint. All jobs are terminal. Memory recovered above the unchanged
4 GiB floor; checks ran serially with isolated compilation, locked restore and
no override, clone, backup or public operation.

Next implementation: complete ModelGlbWriter admission/lowering/carriers, including
source geometry/material interpretation, normal reconstruction and fidelity
accounting; then real consumer integration. Linux/macOS and private-corpus gates
remain unverified. AWE stays `e33e63a` / `90a83f0`; Bethesda's reserved Blender paths,
source, index, branch and pin remain untouched.

## Previous checkpoint: full model inspection and result formatting

Canonical Shared **`505ca4d7f37c60505ef0af38e8399148aa322c77`** implements
`Core/Models/Inspection/ModelInfoOperation` and invariant text/JSON output. The
operation uses the same full-read validation and input/cache retirement as
conversion through `Core/Models/Sources/ModelReadLifetime`. Read purpose is additive:
conversion remains the default; readers explicitly opt into inspection without pixel
decoding. Pure writer discovery/planning produces independent results without
calling Write or launching tools. Results retain metadata, source coverage and
bounded fidelity rows without geometry, encoded image bytes or source-bound plans.

Active files are the new `Core/Models/Inspection` directory, `ModelReadLifetime` /
`ModelReadPurpose`, the existing reader/context and conversion integration,
`ModelConvertTextFormatter`, common `ModelTextOutput`, encoded image span access,
and Media `Images/Bc1BlockInspector`. The BC1 helper inspects exact linear level-zero
blocks, including partial edges, without pixel allocation. Adapters still own
container offsets, layout interpretation and descriptor channel declarations.
Usage and limits are in [the inspection README](src/Slfx77.Multitool.Core/Models/Inspection/README.md).

Implementation is committed and reviewable in the main Shared checkout. It was
unverified at `505ca4d`; the passing `0f6194a` runs above now cover it. Tests include 34 texture metadata,
14 inspection operation, 14 formatter, nine read lifetime, 13 conversion-formatting
and 60 Media BC1 cases. The earlier executor/report/memory/platform-observer
classes pass in the same current run. At the original checkpoint free memory was
2.893 GiB; no new build was
launched below the unchanged 4 GiB gate. No override, backup, clone or push occurred.

The earlier `ModelExecutionCoreBuild03` at `40088ac` is now terminal: it timed out
before compilation after two minutes at memory admission. Its receipt is under
`TestOutput/archive-waveform-20260914/ModelExecutionCoreBuild03`. That attempt did
not validate `305734e`, the new inspection checkpoint or any pending tests.

Next acceptance: one Release Core build and the affected executor, memory,
inspection, formatter, texture and lifetime classes; one Release Media build and
`Bc1BlockInspectorTests`, through the maintained serial/default-memory coordinator.
Next implementation remains the independent GLB writer/lowering and real consumer
wiring. Actual source adapters must opt into and verify pixel-free inspection;
typed palettes and unsequenced pose/property-track reporting remain later contract
work. Native/GLB/Blender fidelity, GUI/CLI adoption and Linux/macOS execution remain
separate incomplete gates. AWE stays **`e33e63a` / `90a83f0`**. BMT source, index,
branch and pin are untouched; its reserved Blender draft and other peer changes
remain outside this checkpoint. All foundation jobs are terminal.

## Previous checkpoint: serial model execution and memory admission

Canonical Shared `Core/Models/Export` now contains `ModelConvertOperation`, its
request/compact result contracts, streamed report writer, and `ModelMemoryGate`
with explained estimates and observed usage. `Media.Processing/Models` supplies
`ModelProcessMemoryObserver`, reusing the existing OS/process observations.
Focused executor, report, memory-policy and platform-adapter tests are in
`Core.Tests/Models/Export`. Core.Tests now has internal access for these checks.
Implementation **`9e9a4be5eb8ef6dbde88abbaa2e09869978ddd3e`** compiled successfully;
cleanup **`305734e4947ce4f90ddab1a336f0840de82c7ae9`** addresses its two new analyzer
warnings. The cleanup build and test execution remain unverified.

The executor preserves existing skips before full reads, uses one fresh cache
and document at a time, reports individual failures, returns failed retirement
handles, and stops later work when memory or cleanup fails. Detailed coverage and
fidelity stream into the optional report instead of accumulating in batch results.
Windows/Linux/macOS execution and real writer/consumer fidelity are separate gates.

Receipts under `TestOutput/archive-waveform-20260914`:

- `ModelExecutionCoreBuild01` at `9e9a4be`: **49 warnings, zero errors**. The two new
  warnings were a private token-parameter order and a TimeSpan argument guard;
  `305734e` fixes them without changing the policy.
- `ModelExecutionCoreBuild02` at `305734e`: **timed out before compilation** after
  its two-minute admission wait. The most recent observed free memory during
  that wait was 3.27 GiB, below the unchanged 4 GiB floor. No override or repeat
  admission was attempted. All foundation jobs are terminal.
- New executor, streamed-report, memory-policy and real host-observer checks are
  authored and compile in Build01, but **have not run**. Their class filters are
  `ModelConvertOperationTests`, `ModelConvertReportWriterTests`,
  `ModelMemoryGateTests` and `ModelProcessMemoryObserverTests` in Core.Tests.

Next acceptance step: rebuild cleanup and run those four scoped classes when
admission permits. Next implementation: model inspection and user-facing result
formatting, then the independent GLB writer and real consumer wiring. Bethesda
owns Blender. AWE and all other consumer pins remain unchanged. Actual model
fidelity, GUI/CLI integration and Linux/macOS execution remain unverified.

## Previous checkpoint: model batch destination and report planning

Canonical Shared `Core/Models/Export` now contains `ModelInputExpansion`,
`ModelInputItem`/`ModelInputOrigin`, `ModelOutputRequest`/`Item`/`Plan`/`Planner`,
`ModelPathPolicy`, `ModelPlanIssue` and `ModelReportPath`. Focused checks are in
`Core.Tests/Models/Export`. Implementation is committed at **`21cb518`**, with
literal/documentation correction **`e17f4e4`** and test-only normalization correction
**`8188f71e590b0b96685ad9cc504ef14325a4566e`**. Release and focused checks pass.

The metadata-only expansion borrows existing sources and preserves occurrences.
The planner applies deterministic output paths, directory mirroring, archive
filename preservation, nested-output exclusions, global file/directory collisions,
and existing-output skips before opening bounded content probes. Writer dependency
preflight comes last. It never invokes reader conversion or writer Plan/Write.
Report publication stages once and never replaces existing reports, inputs or
planned outputs. Path protection is lexical; it does not resolve links.

Receipts under `TestOutput/archive-waveform-20260914`:

- `ModelBatchCoreBuild01` exposed malformed character literals and an XML end tag;
  both were fixed in `e17f4e4`. Build02 at that commit passes Release with **47
  existing warnings, zero errors** and no new scoped diagnostic.
- `ModelBatchCoreTests01` at `e17f4e4`: **109 passed, 1 failed**. The failing fixture
  expected Win32 trailing-dot normalization to throw; .NET instead normalizes the
  path to the protected input. No runtime fix was required. The corrected fixture
  checks the actual global input-collision rejection and absence of payload reads.
- `ModelBatchCoreBuild03` at `8188f71`: Release **47 existing warnings, zero errors**.
  `ModelBatchCoreTests02`: all **31 planner tests pass**, no skips. The other **79**
  report, expansion and existing source/writer contract checks passed in Tests01;
  their source and the runtime implementation are unchanged. No new scoped warning.

All jobs finished serially under the default 4 GiB gate with no override. NuGet
vulnerability metadata remains unavailable; Linux/macOS and actual GUI/CLI
conversion remain unverified. This completes destination/report planning, not the
batch executor or cut-1a writer integration.

Next implementation: shared serial model operations, per-item memory admission,
result formatting and the independent GLB writer. The Blender writer remains
Bethesda-owned. AWE stays at `e33e63a` / exact `90a83f0`; no consumer pin moved.

## Previous checkpoint: bounded external execution and tool discovery

Canonical Shared `src/Slfx77.Multitool.Media.Processing/Processes` now contains
opt-in execution limits, whole-run deadlines, Windows job ownership, memory
admission and observations. `Tools` contains shared path discovery and a bounded
metadata-version cache. Focused tests are under `Media.Tests/Processes` and
`Media.Tests/Tools`; the Processing README documents usage and platform limits.
Implementation **`8b54e36e49a0fa10dd680351dfcdec19356f410a`** passes Release and
the focused Windows checks. Existing streaming defaults are retained; no consumer
pin has moved. This is the named Processing API checkpoint for Bethesda's reserved
Blender execution integration, in addition to its already-released static work.
It is not completed Blender conversion, batch orchestration, or consumer parity.

Receipts under `TestOutput/archive-waveform-20260914`:

- `ProcessLimitsMediaBuild01` at `8b54e36`: **105 warnings, zero errors**. Six new
  warnings were addressed by cleanup `a3a4ab8`; the others are existing diagnostics.
- `ProcessLimitsMediaTests01` at `8b54e36`: **188 reported passes, zero failures**
  in 42.7 seconds. Actual Windows deadlines, original cancellation tokens, memory
  observations, parent-exited descendant cleanup, old process/streaming behavior,
  type forwarding, FFmpeg probing and tool metadata checks are included. Two
  Unix-only tool cases returned early on this Windows host; they did not validate
  Unix behavior. Test-only `46aed24` now reports unavailable platforms as explicit
  skips. Linux and macOS execution remain unverified.
- `ProcessLimitsMediaBuild02` at `a3a4ab8`: **timed out before compilation** at the
  unchanged 4 GiB admission gate. Last low-memory observation was 1.37 GiB. No
  repeated admission attempt or override; all foundation jobs are terminal.

Cleanup `a3a4ab8` and platform-reporting correction `46aed24` are now verified
at exact **`aaac4f3cc1540de57e5bbcc0004f0968eb0570b9`**:

- `ProcessLimitsMediaBuild03`: Release, **99 existing warnings, zero errors**;
  all six scoped warnings are gone. Memory recovered to 6.58 GiB before admission.
- `ProcessLimitsMediaTests02`: **60 passed, 2 explicit Unix-only skips, 0 failed**,
  covering the four affected execution/job/tool test classes in 16.6 seconds.

All jobs finished under the unchanged 4 GiB gate with no override. Linux/macOS
execution remains unverified. The process-policy signatures are unchanged. AWE
remains at verified `e33e63a` / `90a83f0`; Bethesda's source and pin remain peer-owned.

## Previous checkpoint: reader/writer contracts and Processing separation

Canonical Shared `main` contains implementation **`f8b0bc7fd570cbcd76b9d16da652154dfb6f03b9`**
and test-only cancellation cleanup **`3e081b203a4e698c70de129edf89ac1fd1c52187`**.

- `Core/Models/Sources` implements explicit reader registration, owned content
  probes capped at 64 KiB, unsupported/ambiguous recognition and complete coverage
  against an independently declared source census. Contexts borrow existing source
  owners, exact occurrences, streams, per-item cache scopes and companion resolvers.
- `Core/Models/Export` implements writer preflight/plan/write contracts and registry
  dispatch, exact plan identity, bounded fidelity rows, measured approximation
  bounds, common options, explicit layers and file-exists commit classification.
  Returned results must preserve the planned destination and every feature identity.
  Pending fidelity cannot be reported as a committed conversion.
- `Core/Settings/ExternalToolSettings` reuses the existing atomic settings store
  for one shared per-user path catalog. Discovery and process execution are separate.
- `Media.Processing` now owns the existing process implementations and notices.
  Runtime files moved byte-for-byte, keeping their namespaces; Media forwards the
  six public types. The project references Core only, with no Media/SharpGLTF or
  image-library dependency. Solution, applicable locks and the local package list
  include it; third-party package versions did not change.

Validation under `TestOutput/archive-waveform-20260914`:

- `ModelContractRestore01`: dependency graph and lock generation succeeded at the
  default 4 GiB gate. NuGet vulnerability metadata was unavailable (`NU1900`), so
  this is not a current vulnerability-audit result.
- `ModelContractCoreBuild01` / `ModelContractCoreTests01` at `f8b0bc7`: Release,
  zero errors and **115 passed**, no skips. New test-only diagnostics were fixed
  in `3e081b2`; no runtime behavior changed in that follow-up.
- `ModelContractMediaBuild01` / `ModelContractMediaTests01` at `3e081b2`: Release,
  **99 warnings, zero errors**, and **124 passed**, no skips. Actual binary pipes,
  limits, cancellation, streaming/input retirement, validator invocation, FFmpeg
  metadata and compiled assembly/type forwarding pass. No new scoped diagnostic.
- `ModelContractCoreBuild02` / `ModelContractCoreTests02` at `3e081b2`: Release,
  **19 emitted warnings, zero errors**, and all **21 affected source tests passed**.
  The build waited through low memory, then admitted at 5.33 GiB; no override.
  Emitted warning counts depend on which unchanged projects compiled and do not
  replace the full diagnostic inventory. All foundation jobs are terminal.

Bethesda may draft static admission, package v2 and importer work against exact
**`3e081b2`**, in its reserved canonical Shared paths. Executable Blender conversion
and writer registration wait for the next named Processing checkpoint with deadline,
job limits and tool discovery. Batch output planning, operations, formatters and the
memory gate also remain foundation work. This does not complete cut 1a or any
application adoption. AWE remains at verified **`e33e63a` / `90a83f0`**; no pin moved.

## Previous checkpoint: exact material layers and shared summary

Canonical Shared `main` contains material implementation **`2d37b74`** and the
test-only analyzer cleanup **`83ea2f005840a18ce1b8034e51590d70edd19770`**.
`SceneMaterialSource`, `SceneTextureLayer` and channel swizzles retain exact factors,
ordered layer equations, glossiness, emission and normal-green provenance.
`SceneMaterial.FromSource` uses one shared `SceneMaterialSummary` derivation;
structural validation rejects conflicting ordinary fields and checks every source
binding. Unsupported stacks, channels, lighting responses and alpha combinations
remain explicit limitations. Legacy exporters reject these source declarations
until a writer performs explicit lowering; no new renderer fidelity is claimed.

At exact `83ea2f0`, Release Core and Media builds pass with **47 and 71 warnings**,
respectively, and **zero errors**. No new scoped diagnostic remains. **218 Core**
and **99 Media** checks pass with no failures or skips. They cover source ownership,
layer algebra, summary agreement, malformed bindings, legacy source rejection and
existing material/additive exports. Receipts under
`TestOutput/archive-waveform-20260914`: `SourceMaterialCoreBuild02`,
`SourceMaterialCoreTests01`, `SourceMaterialMediaBuild01`, `SourceMaterialMediaTests01`.
The earlier `SourceMaterialCoreBuild01` at `2d37b74` had one test-array warning,
fixed by `83ea2f0`. All jobs are terminal; default 4 GiB admission was retained.

AWE remains at verified **`e33e63a` / `90a83f0`**. No application pin moved.
The contracts and Processing extraction are now implemented above. Batch plans,
operations, process limits, writer integration and owner-run fidelity gates remain
open. Animation/timing and palettes stay in later cuts.

## Previous checkpoint: exact render state and source presentation

Canonical Shared `main` has committed render-state implementation **`b191c63`**.
`SceneMaterial.RenderState` retains independent blend equations, alpha testing,
depth/stencil state, culling, draw order, vertex-color interpretation and view-angle
opacity. Signed/HDR inputs and disabled declarations remain intact. Structural
validation accepts them; legacy pose/export paths reject unlowered render state.
Material-summary derivation is implemented above; writer lowering and rendering
integration remain unfinished.

Under `TestOutput/archive-waveform-20260914`, `SourceRenderStateCoreBuild01`
passes Release with 47 warnings and zero errors; `SourceRenderStateCoreTests01`
passes **172/172**, with no skips. The checks cover blend algebra, source-state
validation and affected existing material/image/geometry behavior. Both receipts
identify exact `b191c63` and default 4 GiB admission. All jobs are terminal.

Source-presentation implementation **`aa35e1e`**, with analyzer-only follow-up
**`3586348a357e4c3dcc9da1492e3e1fa222d746f0`**, is committed and checked:

- `SceneNode` retains source roles and `SceneBillboard` state, including exact
  pivot/anchor, direction and roll declarations and unknown raw modes. One
  `SceneNodePresentation` function derives the two exactly expressible normalized
  legacy policies; structural validation rejects conflicting summaries.
- `SceneLayerSet` and `ModelDocument.LayerSets` own bounded, ordered node membership
  with ordinal identities and explicit exclusive defaults. Repeated labels and
  overlapping memberships remain legal; no visibility is inferred from kind strings.
- `SceneSkin.BindMode` distinguishes authored inverse binds from direct joint-local
  identity skinning. Structural validation retains complete finite signed weights,
  repeated slots and non-unit sums; strict legacy checks remain unchanged.
- `SceneValidation` and Media's `SceneAdditiveInterchange` integrate these fields.
  New Core tests cover ownership, malformed input and presentation agreement;
  `SceneSourceAdmissionTests` checks all legacy export intents and additive preparation.

Focused evidence in the same output directory:

- `SourcePresentationCoreBuild01` / `SourcePresentationCoreTests01` at `aa35e1e`:
  Release, zero errors, **110 passed**, no skips. This includes the new source
  contracts and existing billboard, flipbook, hierarchy and deformation checks.
- `SourcePresentationCoreBuild02` at `3586348`: Release, **47 warnings, zero errors**.
  The seven new findings are fixed through private parameter ordering, a concrete
  private collection return type and reusable assertion arrays; behavior is unchanged.
- `SourcePresentationMediaBuild01` at `3586348`: Release, **71 warnings, zero errors**,
  with no diagnostic in the new source-admission test or changed runtime files.
- `SourcePresentationMediaTests01`: **13 passed** for source rejection and additive
  preparation. `SourcePresentationLegacyMediaTests01`: **23 passed** for existing
  skin fidelity and billboard/sky/flipbook export. No skips in either run.

All jobs are terminal and retained default 4 GiB admission. No application pin moved.
All unlowered behavior-bearing source forms remain rejected by legacy consumers.
Reader mappings, general billboard conversion and rendering parity are outstanding.
AWE remains on the verified checkpoint below; Bethesda owns its application adoption.
The material work above closes the next source-contract slice. Source/writer/operation
contracts and Processing remain. Timing/curve and palette additions
remain assigned to the later animation and classic-format cuts in the approved design.

## Latest verified AWE adoption: polygon topology, attributes and source textures

Canonical Shared `main` contains implementation `cd61bee` and naming-only
follow-up **`90a83f0889a5987bda07793c4c314026873b6a2b`**. AWE main-folder
**`e33e63a`** adopts that exact Shared pin after its complete root-rename
checkpoint `b57f6d6`. Framework source is authored only in canonical Shared;
consumer submodules adopt committed versions. Bethesda's source and pin are unchanged.

- `SceneFaceList` retains original polygon sizes and ordered corners;
  `ScenePointIndices` retains explicit point-domain size and vertex identities,
  including unused points. Readers still supply triangulation. Structural checks
  establish domains, not polygon/triangle geometric equivalence.
- `SceneAttributeStream` retains exact little-endian component bytes, tuple
  padding, element domain, normalization and color-space evidence. Storage copies
  are bounded; validation checks finite floating components without copying data
  or interpreting padding. Vertex, point, face and face-corner domains stay distinct.
- `ScenePrimitive` owns the source fields, purpose and normal provenance.
  `SceneSourceGeometryValidation` checks domains and point-position agreement;
  morph completion retains every new field. Legacy validation and pose evaluation
  reject unlowered source forms. Structural validation preserves finite source
  colors and normal/tangent lengths without clamping or normalizing them.
- Earlier `b8c4ed2` / `88ab93c` retains original texture bytes and hashes, exact
  descriptors/mips, independent standard and recovery payloads, provenance and
  unbaked normal-Z interpretation. The previously pending image tests now pass.
  Standard-payload evidence remains a reader declaration, not proof of losslessness.

Validation under `TestOutput/archive-waveform-20260914`:

- `SourceGeometryCoreBuild01` at `cd61bee`: Release, 58 warnings, zero errors.
- `SourceGeometryCoreTests01` at `cd61bee`: **217 passed, zero failed or skipped**;
  source faces/attributes/geometry, morph retention, source images/mips, material
  interpretation, native state, coordinates and pose deformation.
- `SourceGeometryCoreBuild02` at `90a83f0`: Release, 47 warnings, zero errors.
  The 11 new naming diagnostics have narrowly scoped explanations: scalar encoding
  names identify their widths, and graphics attribute streams are not IO streams.
  No runtime code changed after the 217-test pass.

- `SourceGeometryLegacyTests01` at `90a83f0`: **74 passed**, covering unchanged
  normal, tangent, geometry fidelity, morph-direction and UV-domain validation.
- `SourceGeometryAweGuiBuild01` at exact `e33e63a` / `90a83f0`: **Release passed**,
  48 warnings, zero errors, clean source before and after. This compiles the complete
  AWE rename adoption, current Media, shared WinUI and native viewer dependencies.
- `SourceGeometryAweNative01` at the same source/payload: **8/8 actual Archive
  checks passed**, normal exit zero, no forced termination, about 155 MiB observed
  peak private memory. Native and decoded posters, metadata, no tile autoplay,
  source replacement, bitmap release and window-owner retirement pass.

The accepted root rename is implemented across current Shared and AWE source.
AWE's separate 2D SceneDocument remains unchanged; its old mesh conversion type
is LegacyModelDocument. AWE and its submodule are clean. All jobs are terminal;
all builds/tests/probes retained default 4 GiB admission. Prior denied-admission
receipts remain historical evidence rather than current blockers.

Render/material state and node/layer/skin vocabulary are now implemented above.
Source/writer contracts and associated admission/lowering remain, with timing and
palette vocabulary assigned to later cuts.
The Processing extraction, GLB and Blender writers and owner-run fidelity gates
remain outstanding. Neither this contract slice nor a successful build completes
an application migration or release gate.

## Implemented additive model contracts

Source checkpoint **`094b834`**, carried through the rename, partially implements
design row 3. Core Release and **88 focused model checks passed at `cfc2959`**;
affected additive Media clone checks passed there too. The renamed contracts are included in the current focused checks above.

- Core `Models/SceneUnits.cs`, `SceneSourceBasis.cs`, `SceneHandedness.cs` and
  `SceneValueProvenance.cs` preserve declared source coordinates and evidence.
- `SceneElementRef.cs`, `SceneElementKind.cs`, `SceneSourceLocation.cs` and
  `SceneNativeState.cs` retain exact element occurrences, optional original asset/
  byte provenance and owned raw state with per-row/document limits.
- `ModelDocument.cs` carries those fields; `SceneDocumentMetadataValidation.cs`
  checks nested target ranges. `SceneMorphTarget.cs` owns absolute positions.
  `SceneValidation.ValidateStructure` accepts well-formed source declarations;
  strict validation and pose evaluation reject unlowered coordinates and absolute
  morphs. Media `Models/SceneAdditiveInterchange.cs` preserves metadata on copies.

Remaining render/timing vocabulary, palette and richer image interpretation,
writer/operation contracts and Processing extraction remain open. This is not the complete API checkpoint needed
for Blender integration. Source-hashed reviews affected by renaming require the
normal M6 refresh; old review records were not rewritten as current evidence.

## Verified decoded posters and AWE Archive interaction

Before the root rename, Shared runtime **`d26bad8c085f24a7dc5468a4c4d1e9c0b22957a4`**
and AWE **`fdf4fc6d68af4941f8c8b2af85fa8d9ce2a7e790`** passed a Release GUI build
and **all eight actual Archive checks**. Source `b62a465` only cleans three new
probe-reporting warnings; its attempted rebuild did not reach compilation.

Implemented:

- Optional actual video-decoder identity, shared FFmpeg fingerprint machinery,
  independent decoded poster reads and bounded persistence are used by AWE Archive.
  Known-duration posters seek to 10%, capped at one second, with audio deselected;
  unknown/unseekable sources use the first decodable frame. Samples remain bounded.
- WinUI `Playback/WindowsFirstMediaThumbnail.cs` owns prepared input through native
  admission, optional FFmpeg/BYOC fallback and retirement. Only explicit unsupported
  native errors trigger fallback. Unsupported tracks remain in retained metadata;
  optional identity failures leave posters uncached. Static self-contained NUT is
  the initial persistent FFmpeg video scope. Native codec/driver fingerprint gaps
  remain; this does not establish broader codec/cache/fidelity completion.
- AWE `ArchiveThumbnailProducer` uses the existing player provider chain, original
  source identity and leases. Images and WAVE paths remain. `ArchiveMediaProbe`
  exercises the actual cabinet/gallery/source-retirement/window lifecycle.
- The first actual probe failed because a 4:3 display rectangle was reported as
  4 × 3 pixels. `d26bad8` fixes metadata to use the decoded canvas and makes integer
  fitting compare aspect ratios rather than rectangle sizes. The unchanged fixture
  then reports 64 × 48 for decoded NUT and 96 × 64 for Windows H.264.

Evidence under `TestOutput/archive-waveform-20260914`:

- `ModelContractsCoreBuild01` / `ModelContractsCoreTests01`: Core Release, 45
  warnings, zero errors, 88/88 selected model checks at `cfc2959`.
- `DecodedPosterMediaBuild02` / `DecodedPosterMediaTests01`: Media Release, 72
  warnings, zero errors; 76 passed, one non-Windows snapshot test skipped.
- `DecodedPosterDimensionsCoreBuild01` / `DecodedPosterDimensionsCoreTests01`:
  `d26bad8`, 45 warnings, zero errors, 12/12 metadata/scaling checks.
- `DecodedPosterMediaBuild03` / `DecodedPosterSeekTests02`: `d26bad8`, 71 warnings,
  zero errors, 10/10 poster checks after consuming the test seek's ValueTask.
- `DecodedPosterAweGuiBuild02` / `DecodedPosterAweNative02`: exact `fdf4fc6` /
  `d26bad8`; Release 49 warnings, zero errors. Three new probe reporting warnings
  are corrected in `b62a465`; two NU1900 warnings reflect unavailable vulnerability
  data. All eight actual cabinet/poster/metadata/no-autoplay/replacement/bitmap/
  owner-retirement checks pass. Normal exit zero, no forced kill; approximately
  190 MiB observed peak private memory. Earlier failure receipts remain intact.

`ArchivePosterFixture/fixture.json` retains the exact small independent IS5 fixture:
Windows H.264 `windows.mp4`, NUT RGBA `fallback.vid`, and a replacement cabinet.
The extension is only a scheduling hint; byte-based decoder admission still applies.
No routine backups, clones, worktrees or public operations were added.

The current renamed Core/Media and AWE GUI compilation and exact-payload Archive
probe now pass as recorded above. Wider model/export and renderer fidelity checks
remain outstanding. The previous Audio checks below remain historical, separate
results. AWE migration and the wider completion program remain incomplete.

## Last verified checkpoint: compressed waveform caching in the main folders

Shared runtime **`bd305f5cb11a023eb80296cc947fc0b23bc2bd81`** is committed in
`C:/dev/Multitool/Multitool.Shared` on `main`. AWE **`d5fc95548de478f5523975b2642459e9f28134c1`**
in `C:/dev/Multitool/AweMultitool` on `migration/foundation-pin` adopts that exact
submodule commit. Its Release GUI build passes with 44 warnings and zero errors;
all **17 actual AWE Audio workflow checks pass**. AWE and its submodule are clean.
These are the implementation and review folders. Framework source is authored in
the canonical Shared repository; consumer submodules only adopt committed versions.

Files changed in this increment:

- Core `Media/IAudioAnalysisIdentityProvider.cs`; Media
  `Audio/AudioWaveformCacheRequest.cs` / `AudioWaveformPreparedMediaIdentity.cs`
  and `Playback/*AnalysisIdentity*` provide deferred identity from the actual
  decoder, selected occurrence, input content, source metadata and timing.
  Existing decoder/session/audio cursor owners serialize identity work and drain
  it before releasing prepared inputs.
- WinUI `Playback/MediaWaveformCacheOptions.cs`, `NativeWaveformPreparation.cs`,
  `NativeWaveformSource.cs`, `PreparedMediaInput.cs`, `WindowsFirstMediaInput.cs`,
  `NativeMediaSession.cs`, `NativeFilePcmSource.cs` and `MediaFoundation/*` connect
  bounded persistence to the independently opened analysis cursor. Unavailable
  identity leaves waveform generation enabled and uncached. Cache hits retire
  their identity cursor before publication; completion includes the cache write.
- AWE `App/Tabs/{ArchiveTab.cs,AudioTab.xaml.cs,ScriptsTab.Audio.cs}` adopts cache
  configuration. Archive shows compressed waveforms without requiring its legacy
  PCM-only adapter. `App/Diagnostics/AudioWaveformProbe.cs` and narrow window,
  Audio and entry-point hooks exercise the actual consumer when explicitly enabled.

Verification and fixes:

- At Shared `56c04a8`, Core Release passes (45 warnings, zero errors), with all
  35 selected cache/lifecycle tests passing; Media Release passes (71 warnings,
  zero errors), with all 75 selected checks passing, including real static FFmpeg.
  Later changes repair Windows-only format/identity handling and add diagnostics.
- Actual AWE `d5fc955` / Shared `bd305f5`: 17/17 checks pass on the unchanged
  MP3-in-WAVE fixture. Native playback advances, 65,664 frames produce 3,863 mono
  bins, and a different prepared filename restores the exact cached envelope.
  Audio → Textures stops and resets playback; selection retains its input until
  source replacement. Replacing an active source drains playback, removes both
  prepared files and prevents stale envelope publication. Normal window-owner
  retirement completes; process exits zero without forced termination, with
  approximately 159 MiB observed peak private memory.
- Consumer checks exposed and repaired uninitialized WAVE media-type handling,
  compressed WAVE cache admission, and Windows' relocated PE ImageBase field.
  The latter accepts only a verified actual load address, preserving comparison
  of every other header byte and the full original DLL hash. The initial portable
  byte-element typing error and new probe analyzer warning were also repaired.

Receipts under `TestOutput/archive-waveform-20260914`:
`CompressedCacheCoreBuild02`, `CompressedCacheCoreTests01`,
`CompressedCacheMediaBuild01`, `CompressedCacheMediaTests01`,
`CompressedCacheAweGuiBuild04`, `CompressedCacheAweNative04`.
Earlier attempts retain their failure evidence and original fixture bytes.
All foundation build/native jobs are terminal; default 4 GiB admission and one
foundation .NET job at a time were retained. No pushes, clones or routine backups.

Remaining: actual Archive/dialogue interaction, fallback when Windows waveform
admission fails, reusable decoded posters, broader private-corpus/A-V fidelity,
and the remaining application/quality/release gates. Native persistence currently
admits recognized self-contained WAVE/MP3/ADTS with directly identified Windows
components. MOV/MP4 external-reference validation, unrecognized native components,
shared-library FFmpeg and executable wrappers remain uncached. Playback and
independent waveform generation remain available. AWE migration is not complete.

## Previous verified checkpoint: compressed waveform adoption

**Shared runtime `77647efc1aab87bc6bdef4f1d9d91e163d7b53e9`** is committed in
`C:/dev/Multitool/Multitool.Shared` on `main`. **AWE main `56cdde8`** in
`C:/dev/Multitool/AweMultitool` adopts that exact submodule pin and the Audio/dialogue
adapter changes. Its Release build passes with 44 warnings and zero errors;
AWE and its pinned submodule are clean. Consumer interaction remains separate
acceptance work.

These main folders are the implementation and review locations. Framework source
is edited in the canonical Shared repository; consumer submodules adopt exact
tested commits. They are not source-editing locations. Other application passes
keep their main folders current as their work advances. The separate Bethesda
session owns its checkout and pin. No new clones, worktrees or backup generations.

Current implementation:

- Media `Playback/DecodedMediaAudioSource.cs` opens independently owned, selected
  audio-only cursors and rejects changed source descriptions or invalid timelines.
  Shared source-equivalence checks also serve the existing timeline scanner.
- WinUI `Playback/MediaFoundation/*`, `NativeFilePcmSource.cs`,
  `NativeFilePcmTrack.cs` and `NativePcmTrackBinding.cs` provide independent Windows
  PCM with one asynchronous request, a 4 MiB sample cap and existing bounded shared
  cursor reads. COM callbacks, native samples and source leases retire in order.
- `PreparedMediaInput`, `WindowsFirstMediaInput`, `NativeMediaSession` and native
  track metadata connect selected-track factories to the existing native player.
  Native waveform scans use Windows; decoded playback reopens its FFmpeg/BYOC
  provider independently. Selection replaces the waveform; the native player keeps
  its authoritative clock. Failed opening cleanup retains input prerequisites.
- AWE `AudioTab.xaml.cs` and `ScriptsTab.Audio.cs` adopt shared Windows-first
  preparation while preserving optimized WAVE caching, finite loops, source
  ownership and existing dialogue resolution. Archive already uses the same path.

Verified evidence:

- 17 selected Media tests at `e2b8252` and 24 Core waveform/cache/retirement tests
  at `bb6e776` pass; four new catalog-binding tests pass at `ddb307f`.
- Gallery Release at `77647ef`: 39 warnings, zero errors. New runtime diagnostics
  introduced during development were repaired. Existing/dependency warnings and
  unavailable NuGet vulnerability data remain separate quality gaps.
- All 29 actual native track/waveform checks pass at `77647ef`. Native AAC tracks
  each produce 64,000 frames at 16 kHz over four seconds, with per-track peaks
  matching independent FFmpeg decoding within 0.001. Switching preserves the
  native player and changes the waveform. Decoded stereo/mono tracks produce
  exact 6,000/4,000 frames at 8 kHz with their authored channel values and unknown
  original duration retained. Independent audio cursors never read video.
- The existing 20 track/seek checks still pass: playback precedes the duration
  scan, 750 ms is established from actual EOF without rebasing the two-second
  origin, paused selection retains position, pane departure resets, canceled
  selections drain and both fixture files release. Each opened decoder disposes
  once with no late calls. The native window closes normally; observed peak
  private memory is approximately 175 MiB.

Receipts under `TestOutput/archive-waveform-20260914`: `WaveformFactoryPortable01`
(including its corrected `tests-result.json`), `WaveformFactoryCore01`,
`NativePcmBindingCoreBuild01`, `NativePcmBindingCoreTests01`,
`WaveformTracksGalleryBuild06`, `WaveformTracksNative06`,
`WaveformTracksReference01`, and `WaveformTracksAweMainGuiBuild01`.
Failed native attempts 01–05 retain evidence of default-track assumptions,
separate ID namespaces, initial media-type notifications and the corrected AAC
amplitude reference. Fixture bytes and the original 20 checks are preserved.
Builds use default 4 GiB admission with one foundation .NET job at a time.
All foundation jobs are terminal.

Remaining work: actual AWE Archive/Audio/dialogue interaction, persistent compressed
waveform cache identities, provider fallback when native waveform admission fails,
reusable decoded posters, broader codec/private-corpus and A/V fidelity, and the
remaining application/quality/release gates. Native PCM catalog binding currently
recognizes AAC/PCM/Float/MP3 names and explicit subtype GUIDs; incomplete catalogs,
unsupported metadata and indistinguishable tracks are rejected. No index or ID
arithmetic chooses a stream. This increment does not complete AWE migration.

Previous timeline checkpoint: Shared `fef62ab` / AWE `62ed508` passed six Media,
39 Core and 20 native track checks; AWE Release passed with 44 warnings and zero
errors. Original receipts remain `TimelineScanMediaBuild01/Tests01`,
`TimelineScanCoreBuild01/Tests01`, `TimelineTrackGalleryBuild01`,
`TimelineTrackNative01` and `TimelineTracksAweMainGuiBuild01`.

## Previous verified checkpoint: Windows-first streamed codec fallback

Shared implementation `738062c`, fixture/diagnostic repair `938e8de`, and final
metadata integration `5b9fa7e` implement Windows-first playback admission followed
by optional installed FFmpeg and registered application decoders. AWE runtime
`cbc33ab` pins exact Shared `5b9fa7e`; its Release GUI build passes. AWE `bf2df55`
removes one redundant null-forgiving annotation from the same preview code; this
annotation-only cleanup was not rebuilt. Shared and AWE implementation worktrees
are clean. Shared `185b614` and latest `bad484e` change only HRESULT test fixtures. The final
scoped build could not obtain default 4 GiB memory admission; that fixture-only
cleanup is unbuilt. Runtime and consumer evidence remain at `5b9fa7e`. All jobs
are terminal. No BMT source, index, branch
or pin changed.

Current implementation files, in the existing Shared `media-process-v1` worktree:

- Core/Media: `IMediaDecoderProvider`, `MediaDecoderInput`, `MediaInputOwner`.
- Media/Playback: `DecodedMediaProviderChain`, `OwnedMediaDecoder`,
  `FfmpegDecoderProvider`, `FfmpegMediaDecoder`, all-track probe and bounded
  framehash/raw-packet cursor helpers.
- Media/Processes: `StreamingMediaProcess` and bounded streaming options/output.
- WinUI/Playback: `WindowsFirstMediaInput`, `NativeMediaTrackSupport`,
  `PreparedMediaInput.MediaMetadata`, and native probe/unsupported-error integration.
- Focused Core/Media/WinUI tests and the existing native-file ControlGallery probe.
- AWE: `App/Tabs/ArchiveTab.cs` is a thin adopter of the prepared input and shared
  provider chain. It preserves image/WAVE readers, waveform ownership, source and
  selection guards, and the existing native player/controls.

Windows admission happens before tool discovery. FFmpeg is optional and never
installed automatically. Application decoders register after FFmpeg and retain
input through the same owning chain. Audio and video use separate bounded pipes;
frame timing is transmitted with exact packet durations, including the final
frame. AWE passes verified preparation metadata to its existing preview operation
and adopts that same input, avoiding a second decoder open for metadata.

Current receipts under `TestOutput/archive-waveform-20260914`:

| Receipt | Result and source |
| --- | --- |
| `WindowsFirstMediaBuild01` | Initial build at `738062c` found two test delegate errors and new scoped warnings; corrected before the passing build. |
| `WindowsFirstMediaBuild02` / `WindowsFirstMediaTests01` | Build and all 124 selected media checks pass at `938e8de`; no changed-file diagnostics. Includes actual FFmpeg 0.1/0.7-second GIF frames, exact stereo PCM reads/replay, provider priority, cancellation, pipe backpressure and retirement. |
| `WindowsFirstGalleryBuild01` / `WindowsFirstGalleryBuild02` | Windows Release builds pass at `938e8de` and final `5b9fa7e`. Final build: 39 warnings, zero errors; remaining findings are outside this slice. |
| `WindowsFirstNative01` | All 52 actual native checks pass at `5b9fa7e`, including native-supported WAV/H.264 skipping providers and Windows-unsupported NUT opening through real FFmpeg and the existing native bridge. Normal close and handle release; approximately 171 MiB peak observed private memory. |
| `WindowsFirstAweGuiBuild01` | Exact-pin AWE `cbc33ab` / Shared `5b9fa7e` Release GUI build passes. One new redundant-null annotation warning is fixed in `bf2df55` without another runtime change. |
| `WindowsFirstCoreBuild01` / `WindowsFirstCoreTests01` | Build and all 9 input-contract checks pass at `5b9fa7e`, using default memory admission. |
| `WindowsFirstTrackPolicyBuild01` / `WindowsFirstTrackPolicyTests01` | All 12 policy checks pass at `5b9fa7e`; three test-only COMException diagnostics were then corrected. |
| `WindowsFirstTrackPolicyBuild02` / `WindowsFirstTrackPolicyTests02` | Build and all 12 checks pass at test-only `185b614`, but CA2201 also reserves ExternalException. A dedicated test exception replaces it in `bad484e`; production remains `5b9fa7e`. |
| `WindowsFirstTrackPolicyBuild03` | No compilation: `bad484e` could not obtain default 4 GiB admission while observed free RAM was 1.76 GiB. Final test-only fixture cleanup remains unbuilt; prior policy/runtime evidence is unchanged. |

All 145 selected portable checks pass: 124 media, 9 Core input contracts and
12 native-track-policy checks. The Core build waited for default 4 GiB admission
and then completed; no memory override was applied. The final fixture-only build timed out waiting for memory admission; no compiler
ran and no override was used. All jobs are terminal.
Existing compiler and NuGet vulnerability-feed warnings remain explicit rather
than treated as resolved. The prior track-policy build still had three fixture diagnostics; final source
uses a dedicated managed test exception.

The native NUT experiment is feasibility evidence, not a fidelity pass: NUT alone
discarded the final frame duration. Production uses metadata-first framehash plus
raw bytes. Only a 400-byte NUT fixture was added for actual fallback admission;
existing source/payload backups were not copied or regenerated.

Remaining within this media component:

- Actual AWE Archive interaction, in-flight source replacement/cancellation, and
  rendered A/V synchronization across offsets and mixed codec support.
- Alternate-track admission/switching. Initial FFmpeg admission verifies only the
  default/first audio/video selection; other occurrences remain explicitly
  unadmitted. Replay seeking is implemented for that selection.
- Late native playback failures and explicit degraded/unsupported-track UI
  presentation beyond the current structured opening checks.
- FFmpeg build/codec/revision coverage, including recognized unknown-codec cases;
  no claim that every installed FFmpeg build supports the required transport.
- Shared independent FFmpeg waveform cursors, poster-provider reuse, and real
  NMT/BMT application codec registrations when those consumer workflows migrate.
- Consumer reporting/retry of rare failed-retirement owners carried on exceptions.
  The shared chain retains input rather than releasing it before decoder drain.
- Broader platform, corpus, GUI, quality and release acceptance from all six
  milestones and TB1–TB6. This increment does not complete the program.

### Last verified native Archive checkpoint

The owner's September 23 policy is **Windows first, then FFmpeg, then registered
application codecs**, for audio and video. Shared owns playback and presentation;
applications provide decoders through the existing decoded-frame/PCM contracts.
See [the codec selection requirements](docs/architecture/shared-workflow-design.md#custom-decoded-media-input-and-native-bridge).

Shared runtime `72b28c1b9cf6d0581b7e32a11ed7a22b15205d13` implements native-file
metadata, bounded video posters and structured unsupported-codec errors. Shared
`70b51b2fbf7d2c15abe0beb8af8df9cceb5fb26c` records native checks and rearranges only
a test helper's cancellation parameter. Latest Shared `c455e41a892a9fb4f2d9c698b14f7d4e8efbdc51`
changes two HRESULT test fixtures from COMException to ExternalException to remove
an analyzer finding; that fixture-only change was not rebuilt.

AWE implementation `3e7cd3d27054e2d30acc4422429d2f318214fcf2` pins Shared `70b51b2`.
AWE `efd33d8` simplifies only media label/status expressions after the first GUI
build's analyzer findings. Its final Release GUI build passes; both implementation checkouts are clean and all jobs are terminal.
No BMT source/pin, existing shared native session or decoded bridge changed.

Current implementation files:

- Shared Core/Media: `MediaFileMetadata`; WinUI/Images: `ThumbnailContent`,
  `ThumbnailTile`, `ThumbnailLoader`; Media/Video: `CachedVideoPoster`.
- Shared WinUI/Playback: `NativeFileMediaProbe`, `NativeFileVideoPoster`,
  `NativeFileMediaOperation`, `NativeFileMediaResult`, `NativeMediaUnsupportedException`.
- Shared tests: `ThumbnailMediaMetadataTests`, `NativeMediaUnsupportedTests`,
  `CachedPreparedVideoPosterTests`; ControlGallery: `NativeFileMediaProbeWindow`.
- AWE: `ArchiveTab`, `ArchiveGalleryItem`, `ArchiveThumbnailProducer`,
  `ArchivePreviewOperation`/request/result, `CabinetEntryMaterialization`, type hints,
  strings and focused archive tests.

Metadata shares the bounded thumbnail cache and the existing source/realization
guards. Durations survive bitmap recycling; metadata-only audio uses a music note
rather than a broken-image glyph. AWE reuses one shared prepared file through
inspection, complete-byte hashing and video poster caching. Native playback still
uses the existing owning session, retains WAVE waveforms and keeps transport below
video. Expected probe/poster errors preserve the worker and available metadata.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Result and source |
| --- | --- |
| `NativeFileCoreBuild02` / `NativeFileCoreTests02` | 32 checks pass at Shared `70b51b2`: metadata, stale publication/recycling, cache accounting and native error classification. |
| `NativeFileMediaBuild01` / `NativeFileMediaTests01` | 23 pass, one Unix-only snapshot case skipped on Windows, at Shared `70b51b2`; prepared-file ownership, exact bytes/occurrences, cancellation and existing cache paths. |
| `NativeFileGalleryBuild02` / `NativeFileProbe01` | Release build and 31 native checks pass at `72b28c1`: actual WAV/H.264/AAC metadata, 0.4-second and capped 1-second posters, bounded pixels, failures, precancellation and file release. Normal window close; about 150 MiB peak observed private memory. |
| `NativeFileAweBuild01` / `NativeFileAweTests01` | 56 archive operation/materialization/filter/image checks pass at AWE `3e7cd3d` / Shared `70b51b2`. |
| `NativeFileAweGuiBuild02` | Final Release GUI passes at AWE `efd33d8` / Shared `70b51b2`, with 18 existing warnings and zero errors. The four changed-code label diagnostics from the first build are removed. |

The first native build used the wrong Colors namespace; runtime `72b28c1` fixes
it. Existing warnings and unavailable NuGet vulnerability data remain. All jobs
use the coordinator's default 4 GiB admission, one foundation job at a time;
the native probe also has time/memory guards. No routine backups or pushes.

**Next implementation:** register available decoder providers and connect typed
native failures to owned, cancellable fallback. Shared has FFmpeg probe/poster
helpers but no streaming FFmpeg playback decoder. Preserve actual timestamps,
track selection and source ownership through the existing BYOC interfaces.
Observe Windows track support/OpenFailed as well as MediaFailed: unsupported audio
can coexist with playable video, and degraded playback is not missing audio.
Do not retry cancellation, missing paths, access failures or resource exhaustion.

Automatic fallback, mixed unsupported-track fixtures, compressed-audio waveform/
embedded-artwork support, actual AWE Archive interaction, in-flight native
cancellation, broader corpus/DPI and release checks remain open. This increment
does not complete M3 or the overall program.

## Previous checkpoint: quadratic Granny 2 matrix animation

Shared runtime `22bc7622bdb7300ab2f1595219016200d77b2b9b`, final documentation `bf2127de8cd2091b329f65fc3cb88b68f845f84e`.
AWE `299c2bfcaa58e9ad26ee9f280e695a132cc28ae8` pins that exact Shared commit. Both implementation checkouts are
clean; all jobs are terminal. No BMT source or pin changed, push or backup generation.

Core retains degree-two matrix controls through `QuadraticGranny2`, immutable
`CurveDurationSeconds`, validation and a shared logarithmic-lookup sampler.
The source duration determines the terminal virtual knot independently of the
playback clip duration; repeated/negative knots and shear remain intact. Media
reads/writes `GRANNY2_QUADRATIC` and required `curveDuration` in its existing
version-one matrix protocol. Existing policies and output metadata remain unchanged.
Imported spline coefficients retain their MIT notice, configured for build/publish
copying. The built AWE notice matches its source SHA-256 `19cad95de903713d975f9b6b55755910178039e820094efea639a2142c2c6302`.
Other owned Core code retains 0BSD. No renderer/shader or clock change.

AWE's production Granny 2 builder accepts quadratic scale/shear, retaining controls
through normalization, canonical/legacy metadata and existing export/capture paths.
The retained Three viewer understands the same exact policy. Degree-zero/one tests
remain; GR1 higher-degree interpretation is still outside this addition.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Result |
| --- | --- |
| `Gr2QuadraticCoreBuild01` / `Gr2QuadraticCoreTests01` | 58 sampler/pose checks pass at `22bc762`; 43 build warnings. |
| `Gr2QuadraticMediaBuild01` / `Gr2QuadraticMediaTests01` | 103 interchange and compatibility checks pass at the same runtime; 71 build warnings. |
| `Gr2QuadraticAweBuild01` / `Gr2QuadraticAweTests01` | 120 actual adapter/oracle/export/skin checks pass at `6438df8`; 54 build warnings. |
| `Gr2QuadraticViewer02` | Retained Three mixer and malformed-metadata checks pass. |
| `Gr2QuadraticAweGuiBuild01` / `Gr2AweCaptures01` | Exact-pin Release GUI build passes with 18 warnings and zero errors; four native CLI captures pass. Both quadratic poses match independently baked geometry pixel for pixel. |

The first retained-viewer check found a stale test-harness global: extracted
controls did not provide the existing `presentationActive` state. The fixture now
supplies it. Two invalid XML comments on test-local functions were changed to
ordinary descriptive comments in the same cleanup commit. Application runtime did
not change. Those test-comment edits were not rebuilt; portable evidence remains
at `6438df8`. Shared's final commit changes documentation only.
Existing analyzer findings and unavailable NuGet vulnerability data remain.

All .NET/native jobs used the maintained coordinator, default 4 GiB admission and
one foundation job at a time; native captures also used time/memory guards.
The source-oracle tests parse synthetic raw-float Granny curve data. Native captures
exercise the actual AWE executable through synthetic GLB inputs; they do not
establish private-game GR2 corpus coverage or live playback/GUI/DPI acceptance.
Those gates, richer native fidelity and the remaining M1-M6/TB1-TB6 program remain
open. Continue the AWE workflow checklist; coordinate further Core/Models and
Media/Models changes with the peer's unassigned document/export proposal.

## Previous checkpoint: material index of refraction

Shared implementation `0d119812e46759c0477c6dc27fd12b5672fca9ca`, final shader repair
`775d1ccc68409463858aa4def3e095cd6ca2a000`. AWE implementation `026a39a`, final test cleanup `bf928545a4fd3b2e590db41c3d1a8562832501e2`
pins that exact Shared commit. Both implementation checkouts are clean, and all jobs
are terminal. No BMT source or pin changed; no push, release or backup generation.

Core `SceneMaterial.IndexOfRefraction` is additive, defaulting to 1.5. Validation
accepts finite zero or values at least one; unlit nondefault values fail. Media
`GlbMaterialIorReader`, `GlbMaterialReader` and `GlbSourceAdmission` preserve material
IOR with strict payload/location/incompatibility checks. `SceneGltfBuilder` writes
nondefaults through the existing patched SharpGLTF API. `GlbNativePresentationReader`
and `SceneAdditiveInterchange` retain IOR when copying materials. No vendor change.

Direct3D12 `NativeSceneMaterialAdmission`, `SceneShaderConstants`, `SceneRenderer`
and `Scene.hlsl` implement dielectric IOR in the existing PBR shader. The 50-DWORD
ABI and independent maps remain; default reflectance is unchanged. High values use
stable GPU arithmetic. `NativeSceneThumbnailIdentity` advances renderer revision to
v3. AWE consumes these implementations through its existing adapter, retaining
animation, maps, source identity and original GLB export bytes. Its only new source
file is `tests/AweMultitool.Tests/Core/Formats/Mesh/NativeGlbIorTests.cs`.

Focused evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Result |
| --- | --- |
| `IorCoreBuild01` / `IorCoreTests01` | 18 Core cases pass at `0d11981`; 43 existing build warnings. |
| `IorMediaBuild01` / `IorMediaTests02` | 41 import/export and related cases pass at `0d11981`; 71 build warnings. |
| `IorNativeBuild01` / `IorNativeTests02` | 121 ABI/admission/thumbnail cases pass at `0d11981`; one NuGet audit warning. |
| `IorGalleryBuild02` / `IorNativePixels02` | `775d1cc`: 10 native cases, 20 submitted frames and 22 assertions pass with fenced captures and normal retirement. 39 build warnings. |
| `IorAweBuild03` / `IorAweTests02` | `bf92854`: 31 actual consumer preparation/export cases pass. |
| `IorAweGuiBuild01` / `IorAweCaptures01` | Exact-pin Release GUI build passes (18 warnings, zero errors); three native CLI captures pass. Absent and explicit-default IOR pixels match exactly; zero IOR changes visible triangle pixels. |

The first native run caught incorrect maximum-finite IOR pixels: the direct quotient
is vulnerable to a GPU reciprocal being flushed to zero. `775d1cc` fixes shader
arithmetic; the unchanged ten-case suite then passes. Portable tests were not
repeated after that shader-only change. `IorMediaTests01` and `IorNativeTests01`
rejected invalid filter syntax before running tests; their corrected runs are above.
AWE's first test run exposed an incorrect fixture assumption: the importer retains
an additional explicit fallback sampler. The final fixture checks both samplers
and every authored binding. Its initial analyzer warning was also removed.
No changed-file diagnostic remains. NU1900 records unavailable NuGet vulnerability
data, not a completed vulnerability audit. Existing warnings remain outstanding.

All checks used the maintained coordinator, one foundation job at a time and default
4 GiB admission. Native runs also used time/memory guards. This closes IOR only;
transmission/volume rendering, broader material/animation corpus fidelity, live GUI
interaction/DPI and release/platform acceptance remain open. No new refraction or
transmission capability is advertised. Continue the remaining AWE native/domain and
ownership integration; all M1-M6/TB1-TB6 requirements remain active.

## Previous checkpoint: shared layer selection

Shared runtime `d8754a9`, native fixture repair `a5df5d25bd55b6afbeadef24f2f226a3512fd725`,
fixture-only static cleanup `09be4121ef731b5f1644e60c8f2b664d28de561b`. AWE
`a0ae6e8c4d781b427c7d5b1e0412bcae80c84a75` deliberately pins `a5df5d25bd55b6afbeadef24f2f226a3512fd725`;
its runtime is identical to the later Shared fixture-only cleanup. Both implementation
checkouts are committed and clean; all jobs are terminal. No BMT source or pin changed.

Shared now owns `Core/Presentation/LayerSelection` and `LayerSelectionOption`, plus
`WinUI/Presentation/LayerSelectionControl`. Stable ordinal IDs separate duplicate
labels; incoming defaults or retained same-source decisions are explicit. Immutable
snapshots, atomic replacement, bulk changes and reentrancy rules are shared. The
native control retains checkbox rows, focus, complete metadata, accessibility and
live localization, with optional bulk commands and counts. User actions notify only
after selection synchronization finishes; programmatic updates do not recompose.

`MapPreviewControl` adopts this component in its flyout and removes its independent
visibility set/checkbox construction. Same-domain visibility retention and the
existing `Map.Layer.<id>` automation identities remain. AWE Scenes adopts it inline,
removing `SceneLayerRow.cs` and its local template, counts, all/none and binding
handlers. The three ScenesTab source/XAML files retain exact body-offset mapping,
separate background composition, render/source ownership and export snapshots.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Source and result |
| --- | --- |
| `SharedLayersCoreBuild01` / `SharedLayersCoreTests01` | `d8754a9`: build and all 12 focused state tests pass. 43 existing warnings; none in the new state/tests. |
| `SharedLayersGalleryBuild01` / `SharedLayersNative01` | `d8754a9`: build passes; the native test passes 17 assertions before its dispatcher-only observation expires during the flyout closing animation. No passing full native acceptance is claimed for that run. |
| `SharedLayersGalleryBuild02` / `SharedLayersNative02` | `a5df5d2`: build passes; all 23 native assertions pass, including three inline and two flyout user actions, no programmatic echo, metadata/focus/language retention, closed-flyout reuse and disposal. Normal close, exact source/payload receipts and default 4 GiB admission pass. Build has 39 existing warnings plus one fixture-only static-member warning. |
| `SharedLayersAweGuiBuild01` | AWE `a0ae6e8` / exact Shared pin `a5df5d2`: Release GUI build passes with 44 existing warnings, zero errors and no changed-file diagnostics. |

`09be412` only marks the native fixture's private wait helper static, addressing
that diagnostic without changing any assertion or runtime. It was not rebuilt;
the passing native evidence remains attached to `a5df5d2`. Portable checks were not
repeated after fixture-only edits. AWE retains the exact built pin. Actual AWE
Scenes layer/export interaction, map visibility interaction, DPI and broad release
acceptance remain open; native component checks do not close those consumer gates.
The full M1-M6/TB1-TB6 program remains incomplete.

## Previous checkpoint: authored-scene thumbnails and native cache identity

Shared runtime `07c8005`, final `e4f55f4223e57c233c3960a6b3c2f3195ee46c5c`; AWE
`94b36a849e9eea8d3f1893d948e3773e2b3f5f5b` pins that exact Shared commit. Both implementation
checkouts are committed and clean; all jobs are terminal. No BMT files or pins changed.

AWE model thumbnails now use the existing explicit-scene admission path: original
scene zero for application model documents, or the authored default for imported GLB.
The complete source document stays retained; no scene union, alternate-scene fallback
or interchange round trip is introduced. Empty defaults and unsupported source/material
behavior remain explicit limitations. The exact selected ordinal flows into capture,
source leases and the application cache recipe (v11). Original GLB export bytes and
existing registered idle/portrait framing remain intact.

Shared's existing native thumbnail producer now owns renderer revision v2 and cache
identity for the full camera basis/lens, dimensions, lighting, alpha, animation clock,
ordered layers and framing options. Adapters still identify source/companion bytes,
selected scene, resolved appearance/seed and custom framing semantics. Callback code
is never invoked for identity. Oversized layer identities disable persistence instead
of truncating it. Allocation budgets do not alter pixel identity. Existing bounded
workers, source retirement and the 512 MiB per-application disk budget remain unchanged;
old entries age out under the existing cache policy.

Changed Shared files: Direct3D12 `Scenes/NativeSceneThumbnailProducer.cs`, new
`NativeSceneThumbnailIdentity.cs`, its portable tests and test-project source link.
AWE files: `App/Helpers/ModelThumbnailSource.cs`, new portable
`Core/Formats/Mesh/Conversion/NativeModelThumbnailAdmission.cs`, matching tests and
the exact Shared pin. No Core/Models, Media/Models, renderer shaders, Playback or
validator changes are included.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Source and result |
| --- | --- |
| `DefaultSceneThumbnailNativeBuild01` | `07c8005`: build passes; one new test-cleanup warning is repaired in `e4f55f4` by validating the owned path before entering cleanup. Runtime behavior is unchanged. |
| `DefaultSceneThumbnailNativeBuild02` / `DefaultSceneThumbnailNativeTests01` | `e4f55f4`: build passes with 27 existing warnings, zero errors and no changed-file warning. All 58 cache/capture-request checks pass, including 40 new identity cases and a real old-v1 disk entry miss. |
| `DefaultSceneThumbnailAweBuild01` / `DefaultSceneThumbnailAweTests01` | AWE `94b36a8` / Shared `e4f55f4`: portable build passes with 52 existing warnings, zero errors and no changed-file warning. 41 tests pass, including 12 new admission cases; one explicit private-corpus idle test is excluded by the default run. Multi-scene bounds, empty-default rejection, original GLB bytes and cancellation pass. |
| `DefaultSceneThumbnailAweGuiBuild01` | Same committed consumer/pin: Release GUI build passes with 18 existing warnings and zero errors; no changed-file warning. |

All runs use locked restore where applicable and the default 4 GiB admission.
No GUI window or GPU probe was launched for this source-admission/cache change.
Actual multi-scene thumbnail artwork, the excluded corpus case, broader portrait
appearance/equipment (TB4), GUI/DPI and release/platform acceptance remain open.
Shared implementation and AWE integration are complete for this increment; the
full six-milestone program remains incomplete.

## Previous checkpoint: native renderer-aware inspection

Shared implementation `da115e483f873b2882737153e079a3d0fae11a51`, shader repair
`33727ff166afe4901a7b0e73e16e85081205af9c`; AWE `35b5af6cce6d755e0ada032eef6031d252a2e36e`
pins that exact Shared commit. Both implementation checkouts are committed and clean. AWE's exact-pin
Release GUI build passes; all jobs are terminal. Completed checks retain their source.

The existing native presenter now queries actual raster coverage through its
retained renderer, geometry, material/texture bindings, camera and source owner.
Conservative posed bounds reduce candidates; bounds never become hit evidence.
A fixed two-by-two integer/depth target retains the original physical viewport
and derivative-quad alignment. One submission returns the nearest surviving
triangle per original node. Alpha masks, blend/additive zero alpha, samplers,
authored mips, UV transforms, material sidedness and wireframe use the existing
rendering path. Depth is reconstructed at the actual device-pixel center.
Other reference nodes do not occlude repeated-click candidates, preserving the
Bethesda behavior. Terrain-specific occlusion remains separate adapter work.

`NativeSceneLimits.InspectionBytes` adds an independent optional 8 MiB default
for aligned targets/readback, descriptors and copied pixel results. Results retain
source-domain, node, primitive and triangle identity; `RasterizedTriangle` is
appended without renumbering earlier hit kinds. Core `CameraFrame.Unproject`
uses the retained Float32 projection and rejects unrepresentable depth.
Queries retain source/sample/surface checks, selection/history and retirement;
they do not tick playback or present another visible frame. Submitted or partial
work drains before canceled results are discarded. The native cancellation check
currently proves pre-submission rejection/reuse, not cancellation after submission.

Changed files are Core inspection provenance, camera unprojection and common
strings; Direct3D12 `Scenes/SceneRenderer`, pipelines/shader, native inspection/
playback forwarding, six `SceneInspection*`/`SceneRasterInspectionResults` helpers,
limits and API documentation; matching portable tests and the native fixture route.
AWE's existing `NativeModelPresenter` instantiates Shared `NativeScenePresenter`,
so Models/Levels consume the implementation through the pin without a picker copy.
No BMT source, branch or pin changed. Playback-media and validator paths are unchanged.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Source and result |
| --- | --- |
| `RasterInspectionCoreBuild01` / `RasterInspectionCoreTests01` | `da115e4`: build and all 65 selected camera/inspection checks pass; 43 existing build warnings, none in changed files. |
| `RasterInspectionNativeBuild01` / `RasterInspectionNativeTests01` | `da115e4`: portable build and all 57 selected scalar result, candidate, pixel, limits and surface checks pass; no changed-file diagnostic. |
| `RasterInspectionGalleryBuild01` / `RasterInspectionPixels01` | `da115e4`: C# build passes, but native shader compilation rejects the reserved HLSL parameter name `triangle`. Normal retirement/close preserved; no passing raster acceptance is claimed for this commit. |
| `RasterInspectionGalleryBuild02` / `RasterInspectionPixels02` | `33727ff`: build passes with 39 existing warnings and zero errors, then 13 native cases, 18 GPU queries, 12 explicit fixture frames and 157 suite assertions pass (158 including final cleanup). Covers same-node cutout depth, independent opaque-node cycling, factor/vertex/texture alpha, sampler/UV/mip behavior, reflection, sidedness, wireframe and mounted replacement/disposal. Two acquired sources are released, graphics leases reach zero, and the window closes normally. |
| `RasterInspectionAweGuiBuild01` | AWE `35b5af6` / Shared `33727ff`: exact-pin Release GUI build passes with 44 existing warnings and zero errors; none names changed native inspection code. |

All runs retain the default 4 GiB admission, committed source and payload receipts.
The shader-name repair is the only change after the portable tests, so those checks
were not repeated. Shared runtime implementation and AWE source integration are
complete for this increment; physical click/drag and DPI, post-submission
cancellation, terrain policy, broader animated/corpus fidelity and release gates
remain open. The full M1-M6/TB1-TB6 program remains incomplete.

The Bethesda peer also announced a design-only proposal for additive lossless
scene metadata and independent GLB/Blender writers, with portable mesh/scene
commands. No files are assigned or changed by that proposal yet. Core/Models
and Media/Models have no active foundation edit; exact ownership will be
coordinated before implementation. Existing AWE 2D `scene` commands, opt-in
export changes, native fidelity admission and unresolved ownership/license
decisions remain explicit constraints.

## Previous checkpoint: native per-map texture transforms

Shared implementation `0855b61`, sampler repair `aa9a8b2`, final diagnostic cleanup
`7c6ce2173e78406a3957d6b8760b8940431c104d`; AWE adoption `e6a94be`, final
`0b708e3be3e57cad02d6ae98ba77c8de6d60d0a3` / exact pin `7c6ce21`.
Both implementation checkouts are clean and committed. The final exact-pin AWE
Release GUI build, focused tests and actual native CLI captures pass. All jobs
are terminal. Completed checks below remain tied to their source.

Shared now imports, exports and natively stages independent offset, scale,
rotation and optional UV-set overrides for all seven supported material maps.
The operation order follows the [Khronos extension specification](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_texture_transform).
`SceneTextureBinding.Transform` is additive and defaults to no transform;
`EffectiveTextureCoordinateSet` resolves the override while retaining the authored
outer index. Zero and negative scales are supported; malformed, misplaced and
nonfinite data fail explicitly. Coefficients are prepared once per binding;
finite double intermediates avoid premature float overflow during UV staging.
Original UV arrays, indices, tangents and geometry remain intact. Authored tangent
bases remain authored; derivative normal bases follow transformed normal-map UVs.
No GPU vertex/shader ABI changed. Existing picking remains geometric and ignores
texture alpha; alpha-aware picking is still outstanding.

Normalized GLB export also repairs source sampler alias preservation. Bindings
that share a source sampler retain that reference, while distinct equal-valued
source indices remain distinct. Automatic filters are omitted as before. This
avoids the pinned dependency factory's nullable-default comparison defect without
changing vendor source. Normalized output can have fewer duplicate sampler records;
AWE's direct export still retains the exact original GLB bytes. Explicit identity
transforms without overrides may normalize to an absent extension.

Changed production files: Core `Models/SceneTextureBinding.cs`, new
`SceneTextureTransform.cs`, `SceneValidation.cs`; Media `Models/Import/GlbSourceAdmission.cs`,
new `GlbSourceLocation.cs` and `GlbTextureTransformReader.cs`, `GlbMaterialReader.cs`,
`GlbGeometryReader.cs`, and `Models/SceneGltfBuilder.cs`; Direct3D12
`Scenes/SceneTextureCoordinateSelection.cs` and new `SceneTextureCoordinateChannel.cs`.
Focused tests and the native pipeline fixture/route accompany these changes.
AWE adds `tests/AweMultitool.Tests/Core/Formats/Mesh/NativeGlbTextureTransformTests.cs`
and adopts the shared implementation through its existing preparation adapter;
there is no copied importer or renderer. BMT and Playback paths are untouched.

Evidence under `TestOutput/archive-waveform-20260914`:

| Receipt | Source and result |
| --- | --- |
| `TextureTransformCoreBuild01` / `TextureTransformCoreTests01` | `0855b61`: build and 34 Core tests pass. Core is unchanged afterward. |
| `TextureTransformMediaBuild02` / `TextureTransformMediaTests02` / `TextureTransformSamplerTests01` | `aa9a8b2`: build and 157 import/export tests plus 19 sampler round-trip cases pass. |
| `TextureTransformNativeBuild01` / `TextureTransformNativeTests01` | `aa9a8b2`: build and eight coordinate-staging cases pass. |
| `TextureTransformGalleryBuild01` / `TextureTransformPixels01` | `aa9a8b2`: ten GPU cases, 31 fenced readbacks, 62 frames and 95 assertions pass on RTX 4080. Independent baked controls match within two RGB byte values with exact alpha; unchanged-coordinate controls differ. Shared image resources, authored/derivative normal bases, original UVs and exact repeat-frame pixels are retained. Normal release and close pass. |
| `TextureTransformAweBuild01` / `TextureTransformAweTests01` | AWE `e6a94be` / `aa9a8b2`: portable build and all 25 focused consumer tests pass, including ten new transform cases, retained source/export bytes, animation preparation and explicit unsupported fallback. |
| `TextureTransformGalleryBuild02` | Final Shared `7c6ce21`: build passes, 39 existing warnings and zero errors, none naming changed files. Private parameter ordering and fixture array types are the only changes after the ten-case GPU run; its source boundary remains `aa9a8b2`. |
| `TextureTransformAweBuild02` / `TextureTransformAweTests02` / `TextureTransformAweGuiBuild01` | Final AWE `0b708e3` / `7c6ce21`: portable build and all 25 tests pass again; Release GUI build passes. Portable/GUI warnings are 52/18 with zero errors, none in changed files; existing diagnostics and vulnerability-feed warnings remain. |
| `TextureTransformAweCapture01` | Three actual native CLI captures from the exact final AWE GUI payload pass. Transformed and independently baked 384x256 PNGs match exactly; 6,050 yellow surface pixels differ from the unchanged-coordinate negative. Fixed camera/time and synthetic GLBs; no live GUI, broad corpus or animation playback claim. |

The first Media run passed 86/128: new helper calls required explicit JSON nodes
under reflection-disabled serialization, and alias assertions exposed the sampler
factory defect fixed above. Final private-helper parameter ordering/array types
and a reused test expectation clear new analyzer findings without changing behavior.
No unrelated suites are repeated for those diagnostic-only changes. All jobs use
the default 4 GiB admission, isolated compilation and one build node; native probes
also use the bounded process watchdog. These checks do not complete manual GUI/DPI,
alpha-aware picking, broader corpus/native fidelity or release/platform acceptance.

## Previous checkpoint: shared Scripts workspace adoption

Shared runtime `918145620027c6f7c7a9cfeff1affdf2b8d21115`, final
`dccf8b4b90c95fb715dd46b82d5660263cbe3f18`, and AWE
`55a2f581fc241a284151f1a25bdcbcad681b3876` / exact pin `dccf8b4` are committed.
The source checkouts are clean. The exact-pin AWE Release GUI build and the
shared native acceptance below have passed.

Shared `WinUI/Layout/BrowserWorkspace.xaml` and `.xaml.cs` now own the optional
collapsible middle pane, retained header, explicit fill-panel choice, existing
panel/splitter identities, width transfer and clamp lifetime. The matching
`BrowserWorkspaceFillPanel.cs` enum makes the receiving pane explicit. One native
preview presenter moves once before mounting; content, selection and owners stay
retained. Both collapse orders restore expanded widths, including layouts without
an inspector. Existing browser/preview/inspector defaults remain.

AWE `ScriptsTab.xaml`, `ScriptsTab.xaml.cs` and `ScriptsTab.Audio.cs` consume the
shared slots and remove their local columns, splitters and width/clamp logic.
Existing filters, five content trees, automation IDs and script selection remain.
The application still retires hidden details/dialogue through its presentation
owner; collapsing only Files or Items leaves visible Details active.

| Receipt under `TestOutput/archive-waveform-20260914/` | Result |
| --- | --- |
| `ScriptsWorkspaceGalleryBuild02` | Exact final Shared Release gallery build passes: 39 existing warnings, zero errors. |
| `ScriptsWorkspaceNative02` | All 19 native cases pass, 270 assertions, normal release and close. |
| `ScriptsWorkspaceAweGuiBuild01` | Exact-pin AWE Release GUI build passes: 44 warnings, zero errors. |

The native cases cover retained content/focus/selection, language updates,
collapse orders, width restoration, splitter identities/visibility, narrow-host
clamping, presentation departure and the existing optional-inspector layouts.
The first run passed 18/19: the new hierarchy test looked up the moved presenter
through its old XAML namescope. The final commit fixes only that probe lookup and
checks exact presenter identity before/after the move; runtime code is unchanged.
No portable media/Core suites were rerun for this UI-only extraction. The retained
OMT and native rendering evidence below keeps its original source boundary.

All jobs are terminal. Builds used default 4 GiB admission, isolated compilation
and one foundation job at a time. No warning names the changed application or
layout code; existing findings and unavailable NuGet vulnerability metadata remain. Native checks retain the 2.5 GiB free/2 GiB private watchdog and unchanged
payload hashes. Actual AWE Scripts interaction/DPI acceptance and the broader
migration, analyzer and release gates remain open. No BMT edits, other consumer
pin changes, push, release, backup or payload copy.

## Previous checkpoint: bounded OMT scene preparation

Shared runtime `a5ce56e495b9cf3b387d39bd70565236f5806b76`, final
`5353c55520641a3bfe23a0fe3ab02a9814893fb2`, and AWE runtime
`60bf36b4e9daba67e854aea98b5237f6278be797`, final
`4f22fc164955ac704349c9491d98d13080414f3f` / exact pin `5353c55` are committed.
The final commits correct test comparisons/cancellation; runtime behavior is the
initial implementation. Shared and AWE source checkouts are clean.

Milestone 3/TB cache integration: Shared `SourceReadFingerprint.ObserveReads`
records exact successful decoder reads, source offsets and observed cursor/length
metadata with bounded incremental hashing. It never copies or rereads the payload.
Streams have explicit ownership, failure/cancellation invalidation and disposal
ordering; completion requires all observers closed. Existing span transcript
encoding remains unchanged. Stream reads have a distinct domain; segmentation
can cause conservative cache misses, never reuse of an unobserved file hash.

AWE `OmSceneSource` retains one opened object and its ordered directory; independent
leaf cursors have 16 KiB buffers below the observer. `OmSceneInput` keeps one
shape/material/canvas conversion implementation for stream and span callers.
Models, level props, assembled levels, mesh export and capture use it. Level floor
placement reuses the primary source; companions retain handles and converted
geometry/texture caches instead of whole encoded archives. Handles close on return
or failure; admitted cursors can finish after source retirement. Parsers receive
operation cancellation explicitly. Material, collision and source identity rules
remain, and model thumbnail recipe v10 separates the new read transcript.

Files: Shared `Media/IO/SourceReadFingerprint.cs`, `SourceReadObservationStream.cs`
and two focused test files. AWE `Mesh/Omt/OmSceneSource.cs`, `OmSceneInput.cs`,
`OmSceneBuilder.cs`, `OmMaterialFile.cs`, shared shape-link parsing, `CanvasTexture`,
`OmtTextureSource`, `ModelPreviewBuilder`, `LevelPreviewBuilder`, `LevelAssembler`,
`MeshCommand`, `CaptureCommand`, `ModelThumbnailSource` and their regression tests.
No renderer, playback, BMT or other consumer pin changed.

| Receipt under `TestOutput/archive-waveform-20260914/` | Result |
| --- | --- |
| `OmtSceneStreamSharedBuild02` / `OmtSceneStreamSharedTests02` | Final Shared build and all 36 fingerprint tests pass. |
| `OmtSceneStreamAweBuild02` / `OmtSceneStreamAweTests02` | Exact-pin AWE portable build and all 49 focused consumer/parser/thumbnail/CLI tests pass. |
| `OmtSceneStreamAweGuiBuild01` | Exact-pin Release GUI build passes: 18 existing warnings, zero errors. |

All 85 selected tests pass. The AWE tests compare complete synthetic OMT geometry,
placement, material policy, encoded texture pixels and metadata; cover collision
selection, source replacement, independent cursor retirement, malformed input,
parser cancellation, consumed-byte thumbnail invalidation and retained successful
exports when a later shape fails. The allocation check prepares a 2,097,280-byte
container (1,000 bytes before the unreferenced gap) using 113,952 managed bytes;
this is a bounded synthetic allocation check, not an end-to-end corpus benchmark.
Shared also exercises sparse 4 TiB virtual input without copying or rereading it.

The initial AWE run passed 43/49. Five new comparisons incorrectly serialized a
span-valued model property; the final helper compares the actual fields directly.
The sixth new test confused cursor admission cancellation with parser cancellation;
it now exercises the existing token-aware parser and separately verifies source
lifetime cancellation. Runtime code and parity expectations were not changed to
pass these checks. Three Shared test diagnostics and new AWE test diagnostics
were corrected. Existing implementation findings remain, including the unchanged
`OmSceneBuilder.NormalFallbackMetadata` parameter-type suggestion. Final portable
build totals are 97 Shared and 52 AWE warnings; all compilation errors are zero.

All jobs are terminal and used default 4 GiB admission, isolated compilation, one
node and one foundation .NET process at a time. The exact-pin Windows GUI build
passes; existing analyzer findings and unavailable NuGet vulnerability metadata remain. No public push, release, new checkout, backup
or corpus copy. Full entity/sky companion corpus parity, GUI interaction, platform
release gates and the remaining six-milestone program remain open. The retained
native flat-normal evidence below was not redundantly rerun for this IO change.

## Previous checkpoint: native flat-normal GLB previews

Shared runtime `720c0c8117be5daaeff5b35e247bd7844e3a6a7d`, final
`abac4ff817b330c4167ba972e5ce7b328d400b82`, and AWE
`9ec2f44be44a697e1203a18ec0557e6a5c4f25ab` / exact pin `abac4ff8` are clean.
AWE's application adoption is `79e0346`; the final pins include only the gallery
fixture correction. No BMT source, branch or submodule was changed.

`ScenePrimitive.NormalMode` now distinguishes authored vertex normals from flat
surfaces. Missing GLB NORMAL imports retain exact vertex/index domains, source
metadata, UVs, colors, tangents, complete skin influences and animation. Shared
GLB export keeps NORMAL absent; original AWE export bytes remain unchanged.
Flat shading ignores stored normals/tangents and derives each face from current
posed positions in the native shader, including morphs and unequal skin weights.
Authored-normal validation and singular-map behavior remain unchanged. Invalid
base-less normal morph channels fail explicitly instead of losing their data.
The existing native shader constant layout remains 50 DWORDs.

Files: Core `Models/SceneNormalMode.cs`, `ScenePrimitive.cs`, `SceneValidation.cs`
and `SceneTangents.cs`; Media GLB importer/exporter and `SceneNormal*` sampling;
Direct3D12 `Scenes/SceneRenderer.cs`, `SceneShaderConstants.cs` and `Scene.hlsl`;
matching portable tests, the native pixel probe and AWE `NativeGlbPreparationTests`.
There is no AWE rendering copy: its existing preparation adapter consumes the
new Shared behavior. Previously rejected thumbnails have no persistent disk
entry, so this newly admitted content requires no cache-recipe bump.

Verification receipts under `TestOutput/archive-waveform-20260914/`:

| Receipt | Result |
| --- | --- |
| `FlatNormalCoreBuild01` / `FlatNormalCoreTests01` | Build and four contract tests pass. |
| `FlatNormalMediaBuild01` / `FlatNormalMediaTests01` | Build and 42 import/export, pose, numeric, publication and topology tests pass. |
| `FlatNormalNativeBuild01` / `FlatNormalNativeTests01` | Portable renderer-policy build and 21 constant-layout/admission tests pass. |
| `FlatNormalGalleryBuild02` / `FlatNormalPixels02` | Windows gallery build and nine native cases pass: 13 fenced readbacks, 26 submitted frames, 48 assertions, normal disposal/close. |
| `FlatNormalAweBuild01` / `FlatNormalAweTests01` | Portable build and all 17 native-GLB consumer tests pass. |
| `FlatNormalAweGuiBuild01` | Exact-pin Release GUI build passes. |
| `FlatNormalAweCapture01` | Six actual native CLI captures pass; missing-normal/control RGBA pixels match exactly at both animation times and on repeated captures. |

`FlatNormalPixels01` passed its first five captures, then correctly rejected the
new skin fixture's unrelated root joints. `abac4ff8` supplies their common
ancestor; no runtime or pixel expectation changed. The complete retry passes
bent shared-vertex faces, zero normals, position-only morphs, unequal skinning,
reflections, back faces, ignored authored tangents, degenerate UVs and a retained
zero-area triangle. Morph/skin reseeking restores every pixel. The earlier
portable test results retain their `720c0c8` source boundary.

All 84 selected portable tests pass. The AWE captures use the built application's
`capture --renderer native` route at requested times 0/1/0, with a normal-mapped
planar translation fixture. They prove consumer execution and deterministic
requested-time rendering, not live GUI seeking or consumer skin/morph playback;
the latter deformation paths have separate native-probe evidence above. Built
assembly, fixture and captured-image hashes are retained in their receipts.

All builds retained default 4 GiB admission, isolated compilation, one node and
one foundation .NET job at a time. Native runs retained 2.5 GiB free/2 GiB private
watchdogs and closed normally. All processes are terminal. Final build diagnostic
counts are 43 Core, 71 Media, one native policy build, 39 gallery, 53 AWE portable
and 18 AWE GUI; none originate in the changed code. Existing findings and NuGet
vulnerability-metadata unavailability remain open; warning allowances did not
expand. No push, release, backup or unrelated consumer pin changed. The full
program, actual GUI interaction, broader corpus/native fidelity and release
platform gates remain incomplete.

## Previous checkpoint: source ownership and optional workspaces verified

Shared `a1001b5533b8179d2a6e049d8af04060c98d6bb9` and AWE
`6679667c6069fa8b4e4b7e3b22093b3f595c26c3` / exact pin `a1001b5` are clean.
The pending source-owner, validator and optional BrowserWorkspace batch has passed
its focused tests and builds. Memory recovered to 7.1 GiB at the September 23,
14:11 UTC resume; the default 4 GiB admission, isolated compilation, one node
and one foundation .NET job at a time were retained throughout.

The implementations below remain: shared serialized source switching adopted by
Audio export and texture caching; optional native workspace composition adopted
by Levels/Archive; diagnostic-only model thumbnails; and optional shared glTF
validation. Follow-up `101e93f` consumes a failure-test awaitable; `a1001b5`
reuses test arrays and narrowly documents CA1720 for the protocol's `Pointer`
identifier. No runtime algorithm, public report name or export format changed.

All receipts are under `TestOutput/archive-waveform-20260914/`:

| Final-source receipt | Result |
| --- | --- |
| `SourceOwnerCoreBuild02` / `SourceOwnerCoreTests02` | Build passes; all 11 lifetime tests pass. |
| `ValidatorMergedBuild02` / `ValidatorMergedTests02` | Build passes; all 132 Validation tests pass, including all three installed-validator checks (`MULTITOOL_GLTF_VALIDATOR_TESTS=1`). |
| `SourceOwnerAweBuild01` / `SourceOwnerAweTests01` | Portable build and all 26 audio export, texture export and retained-container regression tests pass. |
| `OptionalWorkspaceGallery02` / `OptionalWorkspaceNative01` | Gallery build and all 17 native cases / 201 assertions pass; normal closure and retirement, no forced termination. |
| `OptionalWorkspaceAweGui01` | Exact-pin AWE Release GUI build passes, targeting `net10.0-windows10.0.26100.0`. |

The optional-workspace case contributes 19 assertions covering fixed/star initial
widths, omitted inspector columns, preserved splitter identity, collapse/restore,
language changes and retained preview mounting. The existing three-column case
and other native cases also pass. The native receipt hashes the four built
assemblies used for the launch. It establishes component behavior, not a complete
AWE workflow tour, keyboard/pointer or DPI acceptance. The AWE application was
built but not launched in this batch.

Final build diagnostics number 43 (Core tests), 71 (Media tests), 53 (AWE tests),
13 (gallery) and 18 (AWE GUI), with none in the changed code after the focused
fixes. Existing findings remain open; warning allowances were not broadened.
NuGet vulnerability metadata was unavailable during some restores. Initial
build/test receipts remain tied to `658122b` / `101e93f`; the earlier admission
timeout remains historical. All jobs are terminal, and no BMT source/pin,
backup, validator payload copy, public push or release changed.

The full program remains active and incomplete. Actual AWE interaction, broader
native rendering/portrait fidelity and release/platform gates remain open.
The missing-NORMAL GLB follow-up identified at this checkpoint is implemented
and checked in the current entry above. It does not establish new shipped
legacy-model fixture coverage.

## Source-ownership checkpoint before verification

Shared `658122bd546c0e8d6c0137765b20e2f28c6f07fd` adds
`Core/Lifetime/SequentialResourceOwner<TKey,TResource>` and two matching test
files. The owner reuses one resource with caller-defined key comparison, retires
it before replacement, leaves no stale key after failed opening and caches final
asynchronous retirement. Switching remains serialized; callers close admitted
cursors before changing sources. It creates no worker or resource-history cache.
The source carries scoped 0BSD provenance for the owned AWE adaptation.

AWE `2b0de2937a5fb6664d85b993c92acd2fd63287a6` pins that exact Shared commit.
`Core/Operations/AudioExportReadSession.cs` and
`Core/Formats/Canvas/TextureSourceCache.cs` remove their copied switching and
retirement state. Existing case-insensitive path comparison, range diagnostics,
loose-image routing, decoding, export formats and per-job ownership remain.
The pin also contains the validator integration below; AWE does not register or
invoke validation automatically. Other application pins and BMT files are unchanged.

Before the resumed batch, both checkouts were clean and static diff checks passed;
the 11 lifetime cases were unrun. No .NET job was started in that earlier turn: observed free memory remained
below 4 GiB, most recently 2.92 GiB. All foundation jobs are terminal. The same
memory condition has prevented required compilation across three consecutive
goal turns, although the last two produced committed implementation work.
That checkpoint recorded the following pending batch, now completed above:

1. Build Core tests and run `SequentialResourceOwnerTests`.
2. Build Media tests and run the merged Validation tests.
3. Build AWE tests and run `AudioExportOperationTests`,
   `OmtTextureSourceLifetimeTests` and `TextureExportOperationTests`.
4. Build the gallery and run its existing collapsible-panel probe with 17 cases.
5. Build the exact-pin AWE Release GUI; retain actual consumer interaction and
   remaining release/platform checks as separate open acceptance.

Use the maintained coordinator's default 4 GiB admission, isolated compilation,
one node and one foundation .NET job at a time. Preserve prior receipts; no
memory override, process termination, backup, payload copy or push was performed.

## Previous Shared integration: optional glTF validation

Shared `b03b516738719c934acd82a462bf4f2a131e18f0` merges Bethesda's
`95913d4` and launcher follow-up `f8fa5c7d8c0e9d6a9827fa76accd690d09b3b80f`
onto the workspace checkpoint `159a233`. The merge preserves both histories.
It adds `Media/Validation`, matching tests, the embedded tool pin and
`tools/vendor/gltf-validator` restoration/lookup tooling. Existing
`MediaProcessRunner` and `ApplicationCacheLocation` remain the C# process/cache
owners. Applications retain error/warning policy and optional adoption.

The Python follow-up closes bounded-output and descendant-held-pipe timeout
failures. `ValidatorPythonMerged01` passes all 44 offline tests on the exact merged
source with Python 3.14.7, development mode and ResourceWarning treated as an
error (09:49:38–09:49:49 UTC, September 23). Source remained clean. The focused
delta review found no remaining blocker. Bethesda reports Windows and WSL passes
on `f8fa5c7` and the earlier C# Validation/full Media passes on `95913d4`; those
are peer evidence, not fresh tests of the merge. The macOS process-watch path is
still untested. No .NET build was attempted in this increment; about 2 GiB free
memory remained below the default 4 GiB admission threshold.

The production branch's `docs/dependency-licenses.md` now records the optional
validator and its unresolved embedded-notice distribution hold. No executable
was copied, restored, committed or published. The assigned validator paths are
released after integration. AWE stays `be7e534` / Shared `159a233`; Bethesda and
other consumer source/pins were not changed. All foundation jobs are terminal.
Next validation also includes a merged Media build and focused Validation tests;
application adoption and release acceptance remain separate work.

## Pending AWE workspace checks from the earlier checkpoint

Shared `159a2336cb0ad259b1916235831c56bdfc82ffdb` extends the existing
`WinUI/Layout/BrowserWorkspace.xaml/.cs` with optional inspector composition and
native `GridLength` defaults. Two-column layouts omit the inspector, its gap and
splitter. Existing collapse, localization and width-clamp owners remain in use;
an optional splitter automation ID preserves a consumer's existing identity.
The existing `CollapsiblePanelProbeWindow` adds one native case covering fixed
and star widths, omitted columns, collapse, localization and retained preview
content. There are now 17 cases; this addition has not run yet.

AWE `be7e534855238a6eca55e8b7e438b5d72450d01e` pins that exact Shared commit.
`LevelsTab.xaml/.cs` and `ArchiveTab.cs` adopt the shared composition, removing
their copied layout setup. Levels retains its fixed browser width; Archive
retains equal-star defaults and `Archive.Splitter`. Existing application content,
sources, preview lifetimes and jobs remain. `ModelThumbnailSource.cs` now returns
existing admission explanations and source diagnostics with unavailable artwork
through `ThumbnailContent`, preserving cancellation and renderer admission.

Both source checkouts and the pin are clean. `OptionalWorkspaceGallery01` under
`TestOutput/archive-waveform-20260914/` timed out waiting for the default 4 GiB
build admission (09:43:34–09:45:35 UTC, September 23); observed free memory was
about 2.5 GiB. Compilation never started. No native probe or AWE build was run
for this checkpoint; earlier results below apply only to their recorded commits.
All foundation jobs are terminal. No memory override, process termination,
backup, payload copy, public push or BMT source/pin change occurred.

Next: build the current gallery, run the existing native probe with 17 expected
cases, and build the exact-pin AWE Release GUI when admission permits. Actual
consumer interaction and broader migration/release gates remain open. The
validator follow-up is integrated separately above; AWE's pin is unchanged.

## Previous checkpoint: shared native browser workspace

Shared implementation `255c784`, final
`5ca2570614453a116a468f02f9144ddcc8c069b2`, adds the native
`WinUI/Layout/BrowserWorkspace` XAML, code-behind and group automation peer.
Five retained slots compose the existing browser/inspector collapse owners around
one central preview, with shared cards and eight-pixel splitters. Applications
supply initial dimensions, title keys and automation prefixes; repeat initialization
retains state. Disposal retires layout attachments, leaving supplied controls,
localization, sources and jobs with their existing owners. New authored files
carry scoped 0BSD provenance for the owned AWE adaptation.

`PanelWidthClamp.cs` now uses its existing ancestor-slot allocation for both
two- and three-column layouts and counts column spacing in both. Nested controls
respect their actual parent allocation, padding and margins. Collapse remains
session-only; persistent browser view-mode preferences are unchanged.

AWE implementation `012bbc3`, final `8404d39aae33886a178d971c42e89306127d75cb`,
pins that exact Shared commit. Audio, Textures, Models, Scenes and Gen4 replace
their copied columns/cards/splitters and per-pane panel/clamp ownership with the
shared control. All application content, names, automation identities, dimensions,
selectors and ordered retirement points remain. Both Models renderers remain
available under existing admission. Scripts keeps its distinct list/details
allocation; Levels and Archive layout composition remain separate future work.

The five shared files and ten AWE tab XAML/code files are committed. Receipts
remain under `TestOutput/archive-waveform-20260914/`; default 4 GiB admission,
isolated compilation, one node and one foundation job at a time were retained.
No backup generation, payload copy, public push or BMT file/pin change occurred.

| Receipt | Result |
| --- | --- |
| `BrowserWorkspaceGalleryBuild04` | Exact-source Release gallery build passes; 39 warnings outside changed files. |
| `BrowserWorkspaceNative04` | All 16 native cases / 182 assertions pass, including 18 assertions in the new workspace case; normal window closure and owner retirement, no forced termination. |
| `BrowserWorkspaceAweGui01` | Exact-pin AWE Release GUI build passes; 44 warnings outside the changed layout code. |

The native case mounts all five exact application slots, checks public automation
identities, uses actual collapse/expand buttons, retains the central preview
through collapse and language changes, restores widths and fits exaggerated
columns into a nested padded host. The earlier three native runs are retained as
failures: runtime bindings left the central preview unmounted, even after a real
composition frame. Compiled one-way bindings in `5ca2570` resolve this observed
failure without weakening mounting, retention or sizing assertions. Intermediate
commits add failure diagnostics and correct the probe's width-readiness check.
The final native receipt records hashes of four build assemblies. Both source
checkouts and the pin are clean; all foundation jobs are terminal. NuGet
vulnerability metadata was unavailable during restore; warning exceptions are
not expanded. Five diagnostics are in unchanged Audio/Models/Textures methods
within the edited files (empty catches, concrete collection return type, token
parameter order and existing asynchronous clearing); none concerns this layout
extraction. These remain part of the quality milestone.

Actual AWE interaction, keyboard/pointer and DPI checks, full publishes and wider
migration/release gates remain open. The gallery is component evidence, not a
claim of complete consumer parity. Bethesda's delivered validator `95913d4` awaits
its Python launcher repair (bounded output and Windows descendant-pipe timeout)
before integration; the two assigned Python paths remain reserved for the peer.
No repeat of its full C# suite was requested for that Python-only change.

## Previous checkpoint: cancellable map exports and executable capability reporting

Shared `d11e45e57dfe1650d452c42f9e2f37734277395e` adds
`Core/Operations/CapabilityReportWriter.cs`. It snapshots only executable
registrations, streams versioned JSON in invariant ID order, preserves exact
resource keys/kinds/platform/dependency strings and flushes each operation.
Cancellation or output failure leaves the borrowed stream open and preserves
the original exception without an uncancelable disposal write. This is a
registration report, not a current-machine availability or format-parity claim.

AWE implementation `20c2662`, final `42a6bc2345828f32faa719ef363a3ba02cb35603`,
pins that exact Shared commit. `AweMultitool capabilities` reports 14 registered
processing operations with no banner; its help is in the application catalog.
Existing commands and output formats remain. The registry now also includes the
existing audio, image, scene, Gen4 grid and script export handlers.

`SceneExportOperation` and `Gen4GridExportOperation` pass the existing independent
job token into Shared's PNG encoder and staged publisher. They borrow the same
pixel arrays, retain relative output names and selected/batch/CLI failure rules,
and count successfully published files without a post-write cancellation check.
Scene exports retire only documents they compose; borrowed previews remain usable.
No renderer capability was relaxed, and no BMT source, pin or reserved validator
file changed. Both implementation checkouts and the pin are clean; all foundation
jobs are terminal. No GUI was launched in this increment.

Changed files are AWE's two map operations/tests, `AweOperations`, `Program`, the
new `CLI/CapabilitiesCommand.cs` and its tests, one help resource and README;
Shared adds only the report writer and two matching test/stream-helper files.
Receipts stay under `TestOutput/archive-waveform-20260914/`, using default 4 GiB
admission, isolated compilation, one node and one foundation job at a time:

| Receipt | Result |
| --- | --- |
| `CapabilityMapSharedBuild01` / `CapabilityMapSharedTests01` | Release build and 15/15 report/registry checks pass; 43 build warnings outside changed files. |
| `CapabilityMapAweBuild02` / `CapabilityMapAweTests02` | Final portable build and 19/19 command/map-operation checks pass; 27 build warnings outside changed files. |
| `CapabilityMapAweCli01` | Actual built portable CLI exits 0, emits schema version 1 and 14 operations, and leaves stderr empty. This is a Windows build-output check, not published Linux/macOS evidence. |
| `CapabilityMapAweGui01` | Exact-pin Release GUI build passes with 18 warnings outside changed files. |

The first AWE run passed 17/19. Two new tests incorrectly expected a returned CLI
exit code for publication failure; the existing CLI propagates output exceptions.
`42a6bc2` corrects those assertions without changing runtime behavior or existing
regressions. The failed receipt is retained. Existing Shared PNG tests already
cover cancellation during encoding; this increment's adapter tests cover staged
publication failure, unchanged destinations and owned/borrowed source retirement.
Warning exceptions are not expanded; NuGet vulnerability metadata remained
unavailable during restore. GUI interaction, rendered fidelity, full publishes
and platform-specific acceptance remain open.

Continue AWE's remaining common presentation and operation integration and its
consumer acceptance gates. The source-only rendering review did not establish a
new shader gap in current ASE/Granny/OMT producers. Singular Granny binds still
require explicit compatibility/fidelity handling; canonical admission was not
relaxed to accept a projected approximation.

## Previous checkpoint: shared browser rows and native GLB topology

Shared `ad2193358526bcae87328970f8c49e4cd31fb2cc` includes `5b2e90c`'s
`BrowserRowView` and `5a1414d`'s bounded GLB triangle-strip/fan import. AWE
`4dffcf0b15ba2da5b043040b96fb10edbb3b288b` pins that exact commit and includes
`4c9fefa`'s seven shared row templates across Scripts (files/items), Textures,
Models, Levels, Scenes and Gen4. Shared owns the native title, summary, badge
and chevron layout; application identity, selection, filtering, tooltips and live
localization remain. No new source, selection or playback owner was introduced.

The importer expands indexed and nonindexed strips/fans into existing triangle
primitives. It validates source indices, expanded array size, decoded budget and
cancellation before allocation, retaining every window, including degenerates.
Winding, vertex order, UV/color/tangent data, skin influences and morph domains
remain. Points/lines stay explicitly unsupported. AWE's native preparation admits
eligible results without its former topology fallback; the registered model
export operation preserves the original GLB bytes and authored topology.

Active source files were Shared `WinUI/Browsing/BrowserRowView` XAML/code/peer,
`Media/Models/Import/{GlbGeometryReader,GlbTriangleIndices}.cs`, and two importer
test files; AWE's six pane XAML files, Scenes/Gen4 live-summary handlers and
`NativeGlbTopologyPreparationTests.cs`. Both implementation checkouts and the
exact submodule pin are committed and clean. No foundation job remains active.
Bethesda's validator paths, source and pin are untouched.

Receipts remain under `TestOutput/archive-waveform-20260914/`, with default
4 GiB admission, isolated compilation, one node and one foundation job at a time:

| Receipt | Result |
| --- | --- |
| `BrowserRowsTopologySharedBuild02` | Release portable build passes; 97 warnings outside changed files, including unavailable NuGet vulnerability data. |
| `BrowserRowsTopologySharedTests02` | 53/53 importer, topology, bounds, budget, cancellation and preserved-attribute checks; no skips. |
| `BrowserRowsTopologyAweBuild01` | Release portable consumer build passes; 53 warnings outside changed files. |
| `BrowserRowsTopologyAweTests01` | 13/13 native preparation, original-byte export and existing presentation checks; no skips. |
| `BrowserRowsTopologyAweGui01` | Exact-pin Release GUI build passes; 18 warnings outside changed files. |

The earlier Shared run passed 49/53: four new integration fixtures had disconnected
skin joints. `ad21933` corrects the fixture hierarchy only; production validation
and existing tests remain unchanged. Its successful rebuild and rerun are above;
the original failed receipt remains historical. Warning exceptions are not expanded.

Actual row interaction, focus/pseudo-localization and rendered strip/fan parity
remain open; Computer Use's native pipe was unavailable at the prior attempted
connection. These builds do not claim a fresh application startup or complete
migration. Continue AWE's remaining common presentation and operation extraction,
then close the outstanding consumer interaction and fidelity gates.

## Previous checkpoint: Archive metadata and Scripts side panel

AWE `0d7ae799576e872f588ea9acc6f8052835fb9fab` pins Shared
`19890d427fca721d9763d6989cea0de3ca891964`. Archive now instantiates the existing
`StructuredDetailsView` through `ArchiveDetailsPresentation`: copied original
paths, exact source/occurrence identity, storage facts and collision wording need
no payload read. Complete gallery tooltips remain unchanged. Data uses the full
inspector height; Assets keeps a separately bounded media area. Shared adds the
inspector's native group peer, exposing application automation identities while
retaining accessible child rows.

Scripts' right Details/Export panel now uses `CollapsiblePanel`. Its original
width returns after expansion; expanded Items temporarily uses released space,
including independent collapse order. Neither session widths nor collapse state
are persisted. Shared `PresentationActivity` observes actual details ancestry:
hiding details cancels pending dialogue and clears playback, return prepares the
retained selected line paused, and collapsing Files/Items leaves visible dialogue
active. The existing export owner remains independent.

Changed application files are ArchiveTab, ScriptsTab XAML/code/audio, the archive
presentation adapter and its tests, plus six label/number resources. Shared changes
only `Documents/StructuredDetailsView.xaml.cs` and its matching automation peer.
`ArchiveInspectorAweBuild01` passes with 53 warnings outside changed files;
`ArchiveInspectorAweTests01` passes all **28** focused metadata, localization,
cabinet browsing, script presentation and export checks. Receipts remain under
`TestOutput/archive-waveform-20260914/`, with default 4 GiB admission and clean
committed source/pin. The exact-pin Release GUI build `ArchiveInspectorAweGui01`
passes with 18 warnings outside changed files. All foundation jobs are terminal;
source and submodule are clean. Existing warning exceptions are not expanded.
Computer Use reports "native pipe ... cannot find the file"; actual GUI interaction,
rendered layout/focus and collapse/playback acceptance remain open. Bethesda's
validator paths and application pin are untouched.

## Previous checkpoint: bounded scene inputs and retained raw records

**Committed implementation and consumer:** Shared runtime `e8402dc` adds
`Core/IO/BorrowedMemoryReadStream.cs` and its seven focused tests. Final Shared
`3c39ad8e86c88529f25b45c5c935345f4af5f16a` corrects one test's exact bounds
exception. AWE implementation `953249d` adopts that exact submodule pin; final
`cefcc5415a8c6746390fa5fb2c2c4a07d19a2799` clarifies ownership and resolves the
new analyzer findings. Both implementation checkouts and the pin are clean.

`SceneFile.OpenFile` parses bounded metadata through the existing Shared reader
and retains source ranges in an owning `SceneDocument`. The original byte-array
entry point and backtracking rules remain. Record and trailing bytes are available
on demand without a permanent whole-file copy; names, body coordinates and grid
headers use bounded reads. Chapter indexes read one fixed-size entry at a time.
The generic borrowed-memory stream lives in Shared, not in a duplicate AWE helper.

Composition, CLI and exports now retain and retire the document explicitly.
CLI classification and parsing use the same opened source. Source retirement
rejects new raw cursors while admitted cursors finish; asynchronous retirement
waits for them. Stale or canceled preview preparation releases its document,
adoption retires the prior document, and layer recomposition retains the visible
map until its replacement succeeds. Prepared exports borrow the preview result;
independently composed jobs retire their own document. CLI formats and existing
export policies remain unchanged.

Active runtime files were AWE `Core/Formats/Scene/{SceneFile,SceneRecord,
SceneDocument,SceneBody,SceneWalkGrid,SceneTileMap,ChapterIndex}.cs`,
`Core/Operations/{SceneComposition,SceneRender,SceneExportOperation}.cs`,
`CLI/SceneCommand.cs`, and `App/Tabs/{ScenesTab.xaml,ScenesTab.Layers}.cs`.
Four focused fixture/test files were added under the existing scene test directory;
the existing regression tests were not changed.

**Verification:** final Shared build and **7/7** cursor checks pass
(`SceneSourceCoreBuild02`, `SceneSourceCoreTests02`). Final AWE portable build
`SceneSourceAweBuild02` passes with 27 warnings outside changed files, including
unavailable NuGet vulnerability data. **128/128** affected checks pass at the final
consumer/pin (`SceneSourceAweTests03`), including parser/export regressions,
source replacement, cursor draining and cancellation. Metadata and repeated name
reads on the 4,198,742-byte synthetic camera fixture allocate **22,704 bytes**;
this is a focused allocation measurement, not a complete rendering benchmark.

`SceneSourceAweCorpus01` passes its one corpus case across all five staged builds:
**837 scenes, 22,589 records, 13,079,907 raw bytes, 2,920 bodies, 788 walk grids
and 11 tile maps** match between file-backed and byte-backed paths. These paths
share the parsing algorithm; unchanged parser regressions provide separate
behavior coverage. Corpus inputs remain external and were not copied.
The final exact-pin Release GUI build `SceneSourceAweGui01` passes with 18
warnings outside changed files. All foundation jobs are terminal and the source
and submodule remain clean. No new actual GUI interaction or rendered scene
parity is claimed.

Earlier receipts remain: `SceneSourceCoreTests01` found the newly added test's
incorrect exact exception expectation; only that test was corrected.
`SceneSourceAweBuild01`/`Tests01` passed before analyzer cleanup.
`SceneSourceAweTests02` ran no tests because the optional live-output argument
lacked its required `on` value; the ignored runner was corrected before Tests03.
All receipts are under `TestOutput/archive-waveform-20260914/`. Existing warning
exceptions are not expanded; all checks retain the default 4 GiB admission gate.
Bethesda's validator files remain reserved, and its source/pin is untouched.

## Previous typed Archive export presentation

**Committed implementation and consumer:** Shared runtime
`d79db379ce23f8eabee20630b7c70692d33218f5` extends the existing export presenter
and result to preserve typed adapter outcomes. AWE
`217886a21b4275d470184b49957a2a78fa9d0c50` adopts it in Archive at exact Shared
pin `7bc6903ef06c47898f60d52fae672681bc0d4d9a`. Final AWE
`8765539cf7e845532f3f6f4cb3f40b963a666e89` makes picker states explicit and
marks preview cancellation as intentionally independent. `TypedExportAweGui02`
passes against that committed, clean consumer with 18 warnings outside changed
files. Earlier `TypedExportAweGui01` passed with 46 warnings, including the two
adapter warnings corrected by the final commit. Existing warning exceptions are
not expanded. All foundation build/probe processes are terminal.

Shared owns cancellation, retained input retirement, counted/coalesced progress
and live-localized status. The bool API delegates to the same implementation;
pre-admission errors still throw synchronously without taking the caller's owner.
AWE removes its separate export lifetime/progress loop and retains cabinet
occurrence identities, pre-picker source capture, source-independent jobs,
successful outputs and the first five relative-path/error details. Its GUI uses
the same `CabinetExportItemOperation` as the CLI. No decoder or CLI behavior changes.

Changed runtime files are `WinUI/Operations/ExportJobPresenter.cs`,
`ExportPresentationResult.cs`, `TypedExportJobPresenter.cs`,
`TypedExportPresentationResult.cs`, `ExportProgressSummary.cs` and
`ExportStatusText.cs`. AWE changes `App/Tabs/ArchiveTab.cs` and adds
`App/ArchiveExportStatus.cs` and `App/ArchiveExportPickerState.cs`. The ControlGallery adds `TypedExportProbeWindow`
and separate helper types, its route and captions.

`TypedExportGalleryBuild01` and **8/8** `TypedExportNative01` checks pass at
runtime commit `d79db37`. All 1,024 typed results retain their order and reference
identity, with 1,024 classifications, four progress-caption calls and three
native progress-value changes. Native checks cover language changes, cancellation,
clear/disposal, late callbacks and exactly-once cleanup of six counted owners;
the probe closes normally, exit 0, without forced termination. This is shared
control evidence; actual AWE Archive picker/export/source-switch interaction
remains open.

Final Shared `7bc6903` only splits probe helpers into matching files and fixes
two probe analyzer warnings. `TypedExportGalleryBuild02` passes with 39 warnings
outside changed files. Runtime is unchanged, so the successful native fixture
was not repeated. Receipts and payload hashes are under
`TestOutput/archive-waveform-20260914/`. Checks retain default 4 GiB admission;
the native probe also enforces a 60-second deadline, 2.5 GiB free-memory floor
and 2 GiB private-memory ceiling. No BMT source/pin or publication changed.

The old next-work statements about whole-container OMT recovery and merged TSV
were stale. Current `AudioTab.RecoverReferences`, `OmtCarver`, `ScriptCommand` and
`ScriptTableFile.ReadWithHash` already stream their inputs. Historical receipts
below record those completed changes; they are not being reimplemented.

## Previous shared native dialogue audio presentation

**Committed implementation:** Shared `586c6aff4bbc762defeba6e78f2149ebf94cf6f2`
adds `WinUI/Playback/NativeDialoguePreview.cs` and its matching automation peer.
The composite owns the existing native audio session/preview, heading/status/path,
live `DocumentText` captions, synchronous clearing and ordered retirement. It
prepares voices paused and keeps the source path selectable and invariant.
AWE `87bada615cbb414096a54d893ffd10af5430bf29` replaces the duplicate composition
in `ScriptsTab.xaml`, `ScriptsTab.xaml.cs` and `ScriptsTab.Audio.cs`. Voice matching,
table hashes, preparation operations, waveform producers and source leases remain
in AWE. No decoder, rendering or BMT source/pin changes.

`NativeDialogueGalleryBuild01` passes at `586c6af`; `NativeDialogueNative01`
passes **12/12** native checks and closes normally. Evidence covers measured
layout/identities, paused real audio and waveform, language/position/volume retention,
late replacement/clear/failure, six exactly-once input retirements, and borrowed
localization after disposal. The receipt records loaded assembly identities and
payload hashes. The two-second probe retained 4 GiB admission and enforced a
60-second deadline, a 2.5 GiB free-memory floor and a 2 GiB private-memory ceiling.

Final Shared `55c7fa07809f69a330b1d2abd0cbe6b85c4dcee9` only uses character lookup
in that probe to remove CA1847. `NativeDialogueGalleryBuild02` passes with 39
existing/imported warnings outside changed files. Runtime source is unchanged;
the successful native check was not repeated for that assertion-only edit. AWE
pins this exact commit. `NativeDialogueAweGui01` passes against the committed clean
consumer with 44 diagnostics outside changed files, including recompiled imported
SharpGLTF and vulnerability-feed warnings. This does not expand the program's
documented warning exceptions. All foundation jobs are terminal; both source checkouts and AWE's pinned
submodule are clean. Receipts are in `TestOutput/archive-waveform-20260914/`.

New owned composite/accessibility source has scoped 0BSD provenance; existing
native owner/input MIT obligations are unchanged. Actual AWE Scripts interaction,
synchronized actor playback and broader M5/release acceptance remain open.

## Previous packed-pixel reuse and streamed DDS previews

**Committed and checked:** Shared
`406298831264ad84170a395a2384229f4475cf88` adds
`Media/Images/PackedPixelDecoder.cs`, its 47-case test fixture, image provenance
and the scoped owned-code 0BSD record. AWE
`23fe8e7801461bab04223ccade0ac4dd2735b282` pins that exact commit and removes its
remaining Granny raw-pixel loops. Component defaults, nearest rounding, overlapping
fields, padded strides and aggregate mip admission are preserved.

AWE also changes `Core/Formats/Images/DdsFile.cs`, extracts `DdsHeader.cs`, and
routes `LooseImageFile.Decode(path)` through the same borrowed file stream.
DDS keeps its mask/floor-rounding and length-sensitive pitch policy. It buffers
only the header and a tight encoded row (at most 256 KiB), seeks over validated
padding and leaves later mips/suffix data unread. Safe allocation arithmetic
replaces the old overflowing products. `DdsStreamingTests.cs` and
`DdsReadProbeStream.cs` add 23 cases for literal pixel parity, short reads,
current offsets, disposal, cancellation and bounded reads/allocation, including
a virtual 1 GiB pitch.

`PackedPixelSharedBuild02` passes at Shared `4062988`, with 97 existing/imported
warnings outside the new files. All **47/47** packed-pixel cases pass in
`PackedPixelSharedTests01`. AWE `23fe8e7` passes its portable build and **88/88**
affected regressions (`PackedPixelDdsAweBuild01` / `PackedPixelDdsAweTests01`).
That first AWE build reported nine new test-only warnings. Follow-up
`137d7d05042d560d6ffdf5b76c0c302cf387acfd` uses the runner's cancellation token
and matches the base stream parameter name; its build passes with those nine
removed and 27 warnings elsewhere. All **23/23** DDS cases pass again in
`PackedPixelDdsAweTests02`; production source and Shared pin are unchanged.

`PackedPixelDdsAweCorpus01` passes **2/2**, zero skips, at the final AWE source:
the existing five-game Granny checks decode/export all 21 raw and six S3TC
textures, while counting 1,453 proprietary Bink textures separately. This is
texture/adapter evidence; broader rendered-scene acceptance remains open.
`PackedPixelDdsAweGui01` passes at the same final source/pin, with 18 warnings
outside the changed files (ten analyzer and eight vulnerability-feed diagnostics).
All foundation build/test processes are terminal. No application was launched;
broader GUI interaction and release acceptance remain open.

The first Shared attempt timed out at admission before compilation, exit 1.
After free memory recovered to 7.48 GiB, the source-frozen retry and subsequent
checks used the unchanged 4 GiB gate and isolated single-job policy. Both source
checkouts and AWE's exact submodule are clean. Receipts remain under
`TestOutput/archive-waveform-20260914/`; the failed attempt is preserved.
No BMT/playback/renderer file or other consumer pin changed.

The subsequent implementation extracts AWE Scripts' existing dialogue heading/status/path
and native player composition into a shared native dialogue preview, retaining
AWE's resolver, verified table identity, preparation operation and source leases.
Scripts' structured record/text view already delegates to Shared and should not
be migrated again. Preserve paused preparation, row/source replacement,
localization, automation identities and ordered player retirement.

## Previous shared S3TC decoder extraction

**Committed:** Shared `932eccdc375f95a4c7c5cceef6355a2790d84b59` adds
`Media/Images/S3tcDecoder.cs` and
`S3tcFormat.cs`, extracting AWE's existing block-to-RGBA implementation. BC1
four-color and one-bit-alpha policies are explicit, with BC2/BC3 interpolation,
edge cropping, exact payload validation, decoded byte limits and cancellation.
The result uses existing `DecodedImage` ownership. AWE's
`Core/Formats/Granny/Gr2TextureDecoder.cs` now delegates the pixel loops; Granny
mapping, aggregate mip admission, PNG construction and model metadata stay in
the adapter. Shared source provenance and scoped 0BSD disposition are recorded
in the existing image notice/licensing ledger. No imported Bink/Oodle code moves.

`S3tcSharedBuild01` passes with no diagnostics in the new files; 97 existing/
imported diagnostics remain elsewhere. `S3tcSharedTests01` passes **34/34**, zero
skips, covering literal RGB/alpha vectors, edge cropping, source/output ownership,
encoded extents, budgets and pre-cancellation. AWE
`39325db0ebf808d6312af52fdf3ab4fa1d09cf10` adopts that exact Shared commit and
removes its local block decoder. `S3tcAweBuild02` passes with 53 diagnostics outside
the changed files; `S3tcAweTests01` passes **21/21** unchanged texture/mip/export
tests. `S3tcAweCorpus01` passes both explicit checks against the external
`C:/dev/Multitool/AweMultitool/Sample` corpus: all five staged Granny 2 games,
21 raw and six S3TC textures decoded/exported, with 1,453 proprietary Bink
textures counted separately. No corpus file was copied into source control.

The first AWE build attempt timed out before compilation with 0.88 GiB free.
It was retried only after memory recovered above 4 GiB; all runs keep the default
admission check. `S3tcAweGui01` passes at the same AWE/Shared commits, covering
the combined image-reader and decoder adoption. Its 18 warnings are ten analyzer
diagnostics elsewhere and eight NU1900 vulnerability-feed diagnostics; none names
a changed decoder file. Both implementation checkouts are clean and all foundation
build/test processes are terminal. Receipts remain under
`TestOutput/archive-waveform-20260914/`; earlier results retain their exact source.
No application was launched in this increment: current GUI interaction and wider
rendering/release acceptance remain open. Bethesda retains ownership of its
application, renderer integration and exact pin.

## Previous streamed loose-image reads

**Committed:** AWE `b561e26aa442df2bd5c988fd7be9e90280d82c35` changes
`Core/Formats/Images/LooseImageFile.cs` to identify ordinary images through
ImageSharp's stream overload and DDS through its existing fixed header parser.
Non-DDS decoding streams into ImageSharp and shares the existing RGBA copy.
DDS pixel decoding, PNG pass-through export, transparency metadata and format
sniffing remain unchanged. `LooseImageStreamTests.cs` and
`LooseImageDdsStreamTests.cs` add 11 cases for pixel/metadata parity, malformed
headers, file disposal and allocation. The DDS allocation guard checks a warmed
metadata call stays below 512 KiB with a 2 MiB encoded suffix.

`LooseImageStreamingAweBuild01` passes with 27 existing warnings and no new
diagnostics. `LooseImageStreamingAweTests01` passes **58/58**, zero skips, including
existing PNG/TGA, Archive preview and cabinet thumbnail checks. Both run against
the clean committed source and exact Shared `908add8` pin with the default 4 GiB
gate. Receipts are under `TestOutput/archive-waveform-20260914/`; all processes
are terminal. No Shared runtime or other consumer pin changed. The GUI was not
rebuilt at that portable-only checkpoint; `S3tcAweGui01` above now covers it.
Current consumer GUI interaction, broader fidelity and release gates remain open.

## Previous portable Archive preview preparation

**Committed:** AWE `3767f8a7200c9ac894072568ed1c160a0b5b2d3a` moves Archive's
format probing, waveform admission and image preparation from
`App/Tabs/ArchiveTab.cs` into registered `Core/Operations/ArchivePreviewOperation.cs`,
with matching request/result types. `AweOperations.cs` supplies the executable
route; `LocalizedPreviewException.cs` moves from App helpers into portable code
without changing its catalog keys. The compressed/extended-WAVE fallback reuses
`WaveFile.Read(Stream, CancellationToken)` instead of loading all sample bytes.
Existing cabinet materialization, source leases, pixel/record limits and native
playback retirement remain with their owners. Synchronous image decode now rejects
a canceled result before returning; image decoder buffering itself is unchanged.

`ArchivePreviewOperationAweBuild01` passes with 27 existing warnings and no new
diagnostics. `ArchivePreviewOperationAweTests01` passes **19/19**, zero skips:
eight registered-operation cases plus the existing stream-metadata tests cover
format tolerance, independent PCM cursors, decoded pixels, pixel limits, localized
failures, cancellation and caller file ownership. `ArchivePreviewOperationAweGui01`
passes against that same clean source and exact Shared `908add8` pin, with 18
existing warnings and no new diagnostics. All foundation build/test processes
are terminal; AWE and its submodule are clean.
Receipts are under `TestOutput/archive-waveform-20260914/`. No Shared runtime or
other consumer pin changed. This increment does not establish new GUI interaction
or native codec playback coverage.

## Previous scene/grid filters and live captions

**Committed:** AWE `a0a7b17` replaces Scenes' generation and Gen4's grid-category
checkbox implementations with `BrowserTypeFilterControl` and
`BrowserTypeFilterSelection`. Complete source counts include zero-count options;
reloads retain category decisions, search and logical preview selection. Scene
layer labels and accessibility names/help now use retained localization bindings;
authored art names and hexadecimal record identities remain source data. Scenes
and Scripts export completion captions retain resource keys and captured arguments.
Changed files: `ScenesTab.xaml(.cs)`, `ScenesTab.Layers.cs`, `ScenesTab.Export.cs`,
`Gen4Tab.xaml(.cs)`, `ScriptsTab.Export.cs`, and `Resources/en-US.json`.

`SceneGridFiltersAweBuild01` and all **18/18** existing browser/presentation checks
in `SceneGridFiltersAweTests01` pass at `a0a7b17139889bf29a2e8cbbe43f131ab78efba0`.
Its first GUI build passed with one new S3267 count-projection warning. Follow-up
`0797f8c69994557ad761d8575f54c0901ab09d4a` simplifies that projection;
`SceneGridFiltersAweGui02` passes with 18 existing warnings and none in the changed
files. No repeat of unchanged portable behavior tests was needed. AWE and its
exact Shared `908add816805ceb9044b8dbf957b400948c771eb` pin are clean; all foundation
build/test processes are terminal. Receipts are under `TestOutput/archive-waveform-20260914/`.

No Shared API or other consumer pin changed. Automation category IDs are now
`Scenes.Filter.Kinds.Type.Generation2/Generation3` and
`Gen4.Filter.Kinds.Type.marked/empty`, supplied by the common control. Actual
selection/localization interaction remains open: the desktop-helper native pipe
was unavailable, and no application was launched or UI input sent in this attempt.

Renderer review found current
AWE producers deliberately emit unlit materials; loosening that guard adds no
current game coverage. Varying Granny 1 degree-greater-than-one scale/shear curves
remain an explicit source limitation requiring verified interpolation evidence.

## Previous native game-model scene selection

**Committed:** AWE `19d9cbf` extends `ModelDocument` native previews to use the shared
scene selector already adopted for GLBs. Changed files are `NativeModelPresenter.cs`,
`NativeModelPreviewAdmission.cs`, `ModelNeutralSceneAdapter.cs`,
`NativeCaptureAdmission.cs` and their focused tests in the AWE integration checkout.
Explicit scene selection preserves original roots, owned buffers and copied
capture indices; automatic capture and export keep their existing union behavior.
The callback reuses one normalized document, application identity, source lease
and capture recipe. Initial scene zero remains explicit: an unsupported first
scene does not silently select another. Current ASE/OMT/GRN/GR2 producers emit
one scene, so this is adapter coverage, not new demonstrated game-format parity.

`ModelSceneSelectionAweBuild01`, all **42/42** affected tests in
`ModelSceneSelectionAweTests01`, and `ModelSceneSelectionAweGui01` pass at
`19d9cbfed221c1d550a068896b0b963e488bcb71` / Shared `908add8`. The GUI has 18
existing warnings and no new scene diagnostics. Follow-up
`1af9f756cd16d7bdf2e22733f0a3c828b4fd0480` only reuses expected test arrays to
remove two CA1861 warnings; `ModelSceneSelectionAweBuild02` passes with 27
existing warnings, none in the changed files. Application runtime source is
unchanged by that follow-up, so the successful tests and GUI build were not
repeated. Receipts are under `TestOutput/archive-waveform-20260914/`.

AWE and its exact Shared `908add816805ceb9044b8dbf957b400948c771eb` pin are clean.
All foundation processes are terminal. No Shared runtime, other application pin,
backup generation or publication changed. Next: actual AWE selector interaction
and remaining native fidelity/adoption work; these builds do not establish a
new startup or complete workflow acceptance.

**Earlier imported-scene increment:** Shared `908add8` adds a native scene selector
in the existing command row, explicit scene identity and retained adapter
admission. AWE `6c2bcbe108e9a7b3dbdcebe8bac74e2dd5c8de4b` pins that exact commit
and uses it for imported GLB previews. Scene choices preserve the document,
validate selected roots/materials, reframe, preserve capture indices, report
unsupported scenes and cancel stale work. Legacy ModelDocument multi-scene and
union-capture rules are unchanged. `SceneSelectionGalleryBuild01` and all seven
`SceneSelectionNative01` assertions pass, including normal closure and zero
remaining graphics leases. AWE's portable build and 36 affected admission/capture
tests pass at `02eaa1e`; follow-up `6c2bcbe` only groups method overloads to resolve
S4136. `SceneSelectionAweGui01` passed with that new warning; final
`SceneSelectionAweGui02` passes with 18 existing warnings and no new scene warnings. Actual AWE selector interaction,
rendered/game-scene parity and native adoption-failure injection remain open.
Shared production is now `2e0896f`, whose only follow-up change reuses the probe's
coverage-label array to fix CA1861; application code is identical to `908add8`.
`SceneSelectionGalleryBuild02` passes with 39 existing warnings and no new scene
warnings. The seven native results belong to `908add8`; the probe-label-only
follow-up does not repeat those successful native checks.

The preceding viewport/image repair is Shared `ef4f8d6`, included in AWE's pin:
ancestor collapse suspends native presentation once, expansion redraws without
restarting animation, and image previews expose their outer automation identity.
`ViewportVisibilityGalleryBuild01` and all ten `ViewportVisibilityNative01`
assertions pass with normal closure and zero graphics leases.

Current files are committed: Shared `Direct3D12/Scenes/NativeScenePresentation.cs`,
`NativeScenePresenter.cs`, `NativeScenePreview.cs`, `NativeSceneSelectionControls.cs`,
common resources and the native probe; AWE `NativeModelPresenter.cs`,
`NativeGlbAdmission.cs`, `NativeModelPreviewAdmission.cs`, `NativeCapture.cs` and
existing tests. Both source checkouts are clean after the scoped checks; no foundation build, test or native probe remains active.
BMT's source, index, branch and pin remain owned by its parallel session.

**Implemented:** AWE Levels and Scripts now instantiate the same shared native
`BrowserTypeFilterControl` and retain `BrowserTypeFilterSelection` as Archive.
The six old local checkboxes and their direct state reads are removed. Domain
adapters supply labels and unfiltered counts, including zero-count categories;
ordinary source changes retain choices. Explicit reference navigation reveals
its target without resetting unrelated categories. Preview, camera, export,
source and dialogue ownership remain with their existing controllers.

Current application files: `App/Tabs/LevelsTab.xaml(.cs)`,
`ScriptsTab.xaml(.cs)`, `ScriptsTab.Audio.cs`, `Core/Browsing/LevelBrowserCatalog.cs`,
`ScriptBrowserCatalog.cs`, and their existing catalog tests. Implementation
checkpoint `8a560a4` is followed by `ab536c6`, which resolves one new Sonar warning
without changing count semantics. The exact Shared pin is part of the checkpoint.

**Shared scaling complete for the scoped lifecycle gate:** merge `8be814f`
preserves both parents (`7668c82` and BMT `6f35ffc`), the waveform cache and catalog.
It repairs failed/pre-adoption input retirement, isolates replacement observers,
and rejects captured playback restoration after a pane departure and return.
Pending opening callbacks detach on retirement. Portable presentation types have
matching files. Follow-up `9d32ace` corrects documentation and probe warnings.

- `DecodedPresentationCoreBuild01` and **58/58** affected tests pass at `8be814f`.
- `DecodedPresentationGalleryBuild02` passes at `9d32ace` with 39 existing/imported/
  feed warnings, none in the changed playback/probe files. **Native02 passes all
  8 assertions**, exits 0 and closes normally: scale 4 -> 7 -> 1 reuses one decoder,
  subscriber failure does not break playback, held resize work cannot restore
  playback after departure, and final release disposes once with no late calls.
- `DecodedPresentationNative02/result.json` records exact assembly and executable
  hashes. Native01's earlier admission timeout remains historical; it launched
  no process. All runs retained the default 4 GiB gate.
- AWE `TypeFilterDomainAweTestsBuild01` and **33/33** catalog/search/export checks
  pass at `8a560a4` / `9d32ace`. `TypeFilterDomainAweGui01` passes against final
  `ab536c6` / `9d32ace`, with 18 existing diagnostics and no new filter warnings.
  No unrelated successful suite is being repeated.

Receipts remain under ignored `TestOutput/archive-waveform-20260914/` in main.
Actual AWE workflow interaction, game-codec parity, noninteger-DPI pixel
correspondence and wider migration/release gates remain open. Earlier Archive
filter evidence remains valid at `05c40fc` / `7668c82`: 41 Core checks, 11 native
assertions, 19 AWE tests and Release GUI compilation. Its full interaction is also
open; the previous startup/normal-close checkpoint is `ce12973` / `a143c44`.

The mailbox watcher is running (PID13852, last checked September22). Bethesda
retains its Claude author UUID with external delivery; foundation uses Codex
notifications. No public push, release or routine backup was performed. All
M1–M6/TB1–TB6 remain active.

## Prior checkpoint: shared browser actions and thumbnail-cache control

Handoff refreshed September 22, 2026, about 9:47 p.m. America/Chicago:
[completed work, pending files, additional tasks and original planning inputs](docs/foundation-handoff-2026-09-22.md).
All six milestones and TB1–TB6 remain active; no entire consumer migration is complete.

At that checkpoint, Shared production was clean at `a143c44d4b71da2feda62de49efa70c34b819ad0` in
`.worktrees/media-process-v1`. It adds `ThumbnailCacheControl`, an optional native
Actions flyout in `BrowserFilterToolbar`, shared captions and a native lifecycle
fixture. AWE was clean at `ce1297306c5eb418bc400adf5917605179e170f2`, pinning that
exact Shared commit. Its six formerly uncommitted adoption files are now committed:

- `src/AweMultitool/App/Tabs/TexturesTab.xaml` and `TexturesTab.xaml.cs`.
- `src/AweMultitool/App/Tabs/ModelsTab.xaml` and `ModelsTab.xaml.cs`.
- `src/AweMultitool/App/Tabs/ArchiveTab.cs`.
- `src/AweMultitool/Resources/en-US.json`.

The edits remove Textures' local cache-clear handler and use the same shared
action in all three panes. They preserve preview/checks and drain pending work on
window retirement. Shared supplies the action, scheduling, status, localization
and disposal; the application retains only configuration and diagnostic adapters.

Existing `ThumbnailActionsCoreTests01` passes 39 affected cache/localization cases.
Final `ThumbnailActionsNative05` passes all 12 assertions, including actual stored
pixels, retained query/view/checks/focus, unopened localization, popup retirement,
shared reentrant disposal and draining cancellation under a held disk lease.
`GalleryBuild06` passes with 39 reported warnings. Earlier Native01–04 failures
exposed fixture assumptions: native IsEnabled notified twice, and popup open/close
and layout did not finish in one dispatcher turn. The fixture now checks every
returned task and awaits actual native events/frames. These corrections did not
require further changes to the production control after `9600c68`.

`ThumbnailActionsAweGui01` passes its exact-pin Release build with 44 reported
warnings (existing/imported/feed diagnostics; no new warning in the added action
code). `ThumbnailActionsAweStartup01` observes a responsive real AWE window and
normal close with exit 0, no forced termination. This is startup/retirement
evidence, not full three-pane interaction or release acceptance. All receipts
are under main's ignored `TestOutput/archive-waveform-20260914/`. No foundation
build, test or application process remains active. Default 4 GiB admission,
isolated compilation and one build/test at a time were retained.

Next: shared asset-type checkbox filtering and coordinated integration of BMT's
scaling commit, alongside AWE's remaining browser/domain/native fidelity work.
Preserve the existing CollapsiblePanel implementation for left and right panels.
The completed cache/morph/source/export extractions should not be repeated.

Peer state at this snapshot: BMT `c4a274f` follows Stage B implementation `0ea55151`,
pinning Shared `6f35ffc` (integer video scaling). Its submodule is clean and awaits
foundation integration; `MainWindow.xaml` has a separate uncommitted help-glyph
sizing edit. Preserve BMT ownership. The peer restored the temporarily missing
mailbox sections. Main `f86dee1` rejects incomplete publications; 20 focused Python
tests pass, including 24 rejection subcases. The watcher was alive with an obsolete
PATH; graceful restart retained both roles and restored queue delivery to foundation.
The pending notification arrived. The initial interpretation of Bethesda's failed
Codex lookup was incorrect: Bethesda is a Claude Code session, and its UUID is an
author identity. The relay now supports explicit `external` delivery, preserving
that UUID and pending hashes while skipping Codex queues to Bethesda. The watcher
was gracefully restarted and its status confirms this mode; 27 focused tests pass.
Its independent Claude watcher and consumption are not verified by relay status.

## Last integrated checkpoint: mixed morph-target domains

Shared `1d68be33cf626d21236e6654be07927339baeb15` in
`.worktrees/media-process-v1` is adopted by AWE
`a6c861165499a15491051b8dba1343504e2bee96` in its existing integration checkout.
Both were committed and clean when this checkpoint was validated. The mixed
morph-domain increment is complete; the cache-control edits above are later work.

Shared `SceneMorphDomains` completes missing trailing target ordinals with
cancellable zero position deltas. `ScenePrimitive` shares already-owned immutable
geometry and attributes when replacing its target list. Authored arrays, labels,
weights and metadata remain intact; strict validation still rejects invalid data.
AWE `ModelNeutralSceneAdapter` uses this implementation for mixed static/animated
primitives, including a static first primitive. It retains explicit source times,
records original counts in `aweAsePoseTiming.sourceTargetCounts`, and uses the v11
native admission profile. Repeated instances read the completed target count in
constant time. There is no shader or lighting change, and other fidelity declines
and legacy writer policies remain explicit.

`MixedMorphCoreBuild01` passes with 43 existing warnings; `CoreTests01` passes
39/39 affected cases. Final AWE `MixedMorphAweBuild02` passes with 27 scoped
existing warnings and none in changed files; `Tests02` passes 87/87 cases, no
skips. Tests cover static and authored poses, backward/repeated seeks, independent
placements and coincident vertices, three actual GLB output routes and imported
analytical poses, material bindings, metadata, malformed input and cancellation.
Initial AWE `Tests01` passed 84/87: three new assertions assumed the importer had
only the authored material. Its existing implicit glTF material remains valid;
the final tests check each primitive's bound material instead. Two new analyzer
warnings were fixed before the final run. Receipts are under main's ignored
`TestOutput/archive-waveform-20260914/`.

The exact-pin AWE GUI build `MixedMorphAweGui01` passes with 19 scoped
existing/imported/feed warnings and none in changed files. No build or test remains
active. All runs used default 4 GiB admission, isolated compilation and one
build/test at a time, with clean frozen implementation checkouts. This advances native/export
admission; rendered consumer interaction, wider corpus and final platform gates
remain open. Continue AWE's remaining native/domain and exporter adoption from
its workflow checklist. BMT's scaling/playback source and application pin are untouched.

## Last verified checkpoint: retained inputs and Scenes export ownership

Shared was committed and clean at `f4fc3841a64035e547ed6ab38ae3334b86db4586` in
`.worktrees/media-process-v1`; AWE was committed and clean at
`419ff551715cb86c6eb59f444f7484a3055d24b3`, pinning that exact Shared source.
This completed the formerly uncommitted Scenes work; the handoff now reflects it.

Shared `RetainedReadOnlySource` owns one file handle or borrows existing memory.
Independent bounded streams retain admitted reads; retirement rejects new reads
and waits for the final cursor. File reads reuse `ReadOnlyFileRangeStream`; the
small memory adapter preserves range-relative seek results and boundaries. No
payload copy, new browser owner or preopening of an entire batch was added. AWE
`OmtTextureSource` removes its duplicate handle/read-count retirement machinery;
`AudioExportReadSession` delegates file ownership while preserving its one-source
cache, range errors and GUI/CLI behavior. Source provenance and the owner's 0BSD
permission are recorded in the distributed Core IO notice.

Scenes selected/all exports now capture the source before the output picker,
reject stale admission and transfer a lease and cancellation to the existing job.
Captured layers, prepared renders, batch failure rules and relative paths remain.

Fourteen new Shared lifecycle cases pass. Thirty-five existing file-range/job
cases passed on the unchanged production source. The first new replacement case
failed because Windows rejects `File.Move(..., overwrite: true)` over the open
file; the fixture now uses the existing exporter's `File.Replace` path and passes.
Both Core builds pass with 43 existing warnings. AWE's portable build passes with
53 scoped existing/imported/feed warnings, and all 78 ordinary affected cases plus
six explicitly enabled Jimmy Neutron canvas corpus cases pass. No warnings occur
in the changed portable files. Receipts: `RetainedSourceCore{Build01,Build02,
Tests01,Tests02}` and `RetainedSourceAwe{Build01,Tests01,Corpus01}` under
`TestOutput/archive-waveform-20260914/` in main.

The exact-pin Windows GUI build `RetainedSourceAweGui01` passes with 19 scoped
existing/imported/feed warnings and none in changed files. The fourteen new cases
also pass under Ubuntu/.NET 10.0.12 (`RetainedSourceCoreLinux01`); this executes
the Windows-built portable assembly on Linux, not a fresh Linux source build.
Every run used default 4 GiB admission and one build/test at a time. No run remains
active. Next AWE work is remaining operation/input ownership and native/domain
consumer integration from its workflow checklist; GUI picker/source-change
acceptance and broader platform/fidelity gates remain open. A lease retains the
opened source; unopened files and concurrent external in-place edits are not
immutable snapshots. BMT's active scaling/playback files and application pin are
untouched. All six milestones and TB1–TB6 remain active.

## Preserved checkpoint: Gen4 browser, gallery checks and decoded playback

Shared implementation is clean at `341057c5d94616ee20241e200815d63a550ed82c` in
`.worktrees/media-process-v1`. AWE's committed checkpoint is
`155d596d8acbb43b8c09abd09ae6a7fffde33904` in the existing integration checkout,
pinning that exact Shared commit. The refreshed
[handoff](docs/foundation-handoff-2026-09-22.md) includes these results and the
uncommitted work below; its source table distinguishes the active checkouts.

**Subsequent work (now integrated above):** `src/AweMultitool/App/Tabs/ScenesTab.Export.cs` captures
the source before the output picker, rejects stale admission and transfers a lease
and cancellation to the existing export job. It preserves selected layers, batch
failure policy and relative output paths. The GUI result in this older section
predates that edit. The retained-input extraction above supersedes the earlier
read-only Audio/texture investigation.

AWE `d810684` adopts the shared search/filter toolbar for Gen4, preserves logical
selection while rows are hidden, and retains complete-catalog exports. Its portable
catalog and single parser now use borrowed seekable streams, bounded reads and
cancellation in browser, CLI and grid export. Metadata, offsets, Windows-1252,
incomplete-file behavior and output conventions are preserved. `80be0b4` transfers
the source lease to the existing owned export job and supplies source cancellation;
rejected admission releases the caller's lease. Parsed objects and grids remain
content-sized; this does not freeze unopened loose-file bytes across a batch.

Sixty-four focused Gen4 cases pass, including the external Nighty Nightmare corpus
and CLI output/identity/error checks. Eight new fixture warnings were corrected;
the final 34 affected fixture/CLI cases pass with no skips. The final portable
build passes with 27 scoped warnings (existing diagnostics plus unavailable NuGet
vulnerability-feed checks). AWE's SDK-required implicit ILLink 10.0.12 lock repair
is isolated at `5e8daf5`; other dependencies were unchanged. The final exact-pin
Windows GUI build `Gen4BrowserAweGui02` passes with 46 scoped warnings: twelve AWE,
17 imported SharpGLTF, nine Shared and eight vulnerability-feed failures. None
remain in the changed Gen4 files. No build, test or probe remains active.

Shared gallery checks now use one-way display state and explicit activation in
all three templates. Native checks pass 21/21 at both `53851fd` and final `341057c`,
covering List/Thumbnail modes, mixed groups, notification feedback, retained
preview focus, rejection, replacement and disposal. The fixture's new ownership
warning was fixed by exposing its cleanup through the application's existing
async disposal contract; its final build passes with 39 scoped warnings.

BMT's submitted end-of-stream fix `71e738cf` is merged at `de85b18` with its history
preserved. Nineteen focused gate/job cases pass. The merged native playback probe
passes all eleven assertions: seek/replay/pause, finite end, source replacement and
retirement; each decoder disposes once with no subsequent calls. Its trace holds
both track ends until the actual native clock reaches the three-second tail.
Rendered pixel readback, measured A/V precision and broader codec parity remain
explicit gaps. BMT's ongoing video scaling files and application pin remain its own.

Receipts are under `TestOutput/archive-waveform-20260914/` in main:
`Gen4BrowserAwe{Build01,Build02,Build03,Tests01,Tests02,Gui01,Gui02}`,
`GalleryCheckNative{03,04}` and `DecodedEndMerge{CoreBuild01,CoreTests01,
GalleryBuild01,GalleryBuild02,Native01}`. Build01 stopped at the stale SDK lock;
earlier gallery Native01/02 failures are retained. Sources stayed frozen through
terminal results; current runs use default 4 GiB admission and one build at a time.

Interactive Gen4 filter/selection/localization/collapse acceptance remains open:
a fresh computer-use initialization reports a missing native pipe. Native fixtures
are actual control/player checks, not manual consumer interaction. Next AWE code
work is the remaining Scenes export ownership and retained-input operation callers.
All M1–M6/TB1–TB6, wider fidelity/corpus/platform and release gates remain active.
No pushes, backups, new worktrees or payload copies.

## Preserved checkpoint: Scenes and Scripts browser adoption

AWE is committed and clean at `d91d829b17241fc4c5178ecfc33dc1107513f8e1`,
pinning existing Shared `95852ac336161a5d93c903e596267fcec0a0955d`. Shared source
is unchanged and clean. Scenes landed at `97fdc9a`; Scripts at `ccb4d12`; the
final commit only retains constant fixture expectations to resolve two warnings.

Scenes uses Shared's search/filter toolbar and projection directly over original
scene entries, removing its native row wrapper. Generation checkboxes affect
visibility only. Filtering retains the selected scene, map and layer state and
complete-catalog export scope. Row generation captions use live localization.
`SceneCatalog` enumerates files with cancellation into the final matching-entry
list, preserving path order, extensions and companion rules without first storing
all unrelated paths. Six portable cases pass; locked portable and Windows GUI
builds pass with 24/13 existing warnings. Receipts: `ScenesBrowserAwe{Build,Tests,Gui}01`.

Scripts adopts the same toolbar for files and items and adds file-category
checkboxes. Both lists retain logical focus when filters hide rows, including
active dialogue. Explicit reference navigation reveals both file and object,
including same-level links and Back. Deliberate deselection retires details;
source replacement clears old identities before discovery. Complete exports
retain the full parsed catalog. Discovery moves to portable `ScriptBrowserCatalog`.
`ScriptTableFile.ReadWithHash` borrows a readable stream and uses a bounded 4096-byte
encoded-line buffer; it shares line decoding with the existing span parser and
hashes the exact original bytes in the same pass. GUI discovery, CLI inspection/
export and dialogue resolution adopt it. Decoded text remains table-sized; this
removes whole encoded-payload buffering, not the retained parsed model.

All 30 affected Script cases pass with no skips: original raw hashes, Windows-1252
fields, short reads, exact consumption, malformed input, cancellation, mixed file
identities, existing CLI export bytes/skip conventions and verified dialogue
matching. Final locked portable and Windows GUI builds pass with 24/13 existing
warnings. Initial portable build had two new fixture allocation suggestions; both
are fixed. Receipts are `ScriptsBrowserAweBuild01/02`, `ScriptsBrowserAweTests01/02`
and `ScriptsBrowserAweGui01` under `TestOutput/archive-waveform-20260914`.
The final tests and GUI build use `d91d829` with the exact retained Shared pin.

No foundation build, test or probe remains active. Interactive selection,
playback/navigation retention, keyboard, localization, sizing and shutdown checks
remain open; this runtime still exposes no desktop interaction tool. The BMT
session is restoring that connection and has a published window open for the user;
leave it intact. Next code work is AWE Gen4's remaining browser/search and bounded
preparation adoption. All M1–M6/TB1–TB6, native fidelity, broader corpus, platform
and release gates remain active. BMT source/pin and existing main-tree changes
are preserved. No pushes, releases, backups or new payload copies.

## Preserved checkpoint: Levels browser and retained preview selection

Shared `95852ac336161a5d93c903e596267fcec0a0955d` and AWE
`a80be0302a0f05a88b916387a503fc3a4dcaa5e8` are committed and clean. AWE pins
that exact Shared commit. The application feature checkpoint is `61007f4`; the
final commit resolves two null-check suggestions and one test-helper type suggestion.

Shared `BrowserFilterToolbar.InitializeSearch` reuses live search/filter bindings
without requiring a gallery or exposing unsupported thumbnail controls. Existing
gallery initialization remains compatible, including unopened filter localization.
AWE `LevelsTab` uses that toolbar, checkbox category filters and the existing
`BrowserFilterController`. Logical preview selection is independent of visible
rows: hiding the selected row retains source, preparation, camera, story/layers
and map focus; restoring the filter restores the row selection. Source replacement
clears the logical identity and retires the preview through its existing owners.

AWE moves catalog discovery/classification and row types into matching
`Core/Browsing/{LevelBrowserCatalog,LevelEntry,ContainerKind}.cs` files. Existing
installed-root policy, scenario precedence, sky/prop classification, stream reads,
ordering and original identities are retained. Search covers labels, paths, scenario
identity and invariant shape identifiers. No new source or navigation owner exists.

Six focused portable cases pass with no skips, exercising real synthetic OMT
directories, malformed/shapeless entries, duplicate prop IDs, sequel scenario
pairings, installed-root isolation, cancellation and category/search projection.
Final locked portable and Windows GUI builds pass with 24 and 13 existing warnings,
respectively; no diagnostics remain in changed files. Initial builds also passed
but exposed the three suggestions corrected above. Receipts are
`TestOutput/archive-waveform-20260914/LevelsBrowserAwe{Build,Tests,Gui}01` and `02`.
The final `02` runs all use the exact final consumer and pin with clean source.

No build, test or probe remains active. Interactive search/filter selection,
keyboard, resizing and localization checks remain open because desktop interaction
tooling is unavailable; compilation does not establish that acceptance. Subsequent Scenes/Scripts
adoption is recorded in the current checkpoint above. All M1–M6/TB1–TB6, broader corpus, platform and release
gates remain active. BMT source/pin, other staged work and the existing license
file deletion remain untouched. No pushes, releases or backups.

## Preserved checkpoint: Models hierarchy and bounded canvas export

Shared `45a24835547b4a083eee02d02a9e04b1fcd8a34c` and AWE
`a2e23d8259ed40f2ed3548cc98e62f2d274144cf` are committed and clean; AWE pins
that exact Shared commit. BMT source and pin remain owned by its separate session.

Shared's existing `BrowserFilterController` now optionally projects cached
hierarchies. Matching descendants retain their ancestor context even when collapsed;
expansion reapplies the query instead of exposing unmatched siblings. Search examines
only indexed children, without source I/O or changing expansion state. Traversal is
iterative, detects ancestor cycles, preserves repeated occurrences and commits only
complete evaluations. Original flat callers remain compatible. AWE `ModelsTab`
uses its single retained visible tile collection; the separate row collection,
collection-change mirror and membership set are removed. Container expansion keeps
the selected preview and prepared exports, including when search hides its tile.

AWE `CanvasCommand` retains one file owner and uses existing Shared bounded range
streams for raw and container canvases. `TextureExportOperation` feeds its borrowed
stream decoder into the same cancellable PNG publisher used by GUI exports. Names,
nullable loose-mode defaults, per-item error classification and completed outputs
remain intact. Loose decoding still uses its existing decoder; cancellation is
checked before it and during publication. No whole OMT/raw encoded payload is
copied for canvas export. Decoded pixel storage remains image-sized.

Focused checks pass 44 Shared and 21 AWE with no skips. These include deep/repeated
hierarchies, callback rollback, metadata refresh, malformed/truncated canvas ranges,
partial success, exact PNG pixels and cancellation preserving existing output and
borrowed cursors. A guarded logical multi-GiB stream proves the stream export reads
only its tiny canvas; no large physical fixture was created. Tests ran at Shared
`45a2483` and AWE `c83ce7a`. Final AWE `a2e23d8` changes only a private array return
type to resolve the new analyzer suggestion; its exact-pin Windows GUI build passes
with the existing 13 warnings. Locked portable builds pass with 41 Shared / 50 AWE
existing warnings. Receipts are `TestOutput/archive-waveform-20260914/HierarchyCanvas*`.

No build, test or probe remains active. Native Models search/expansion, preview
retention, keyboard and localization interaction remain acceptance work because
this session has no desktop interaction runtime. Levels' subsequent shared browser
adoption is recorded in the current checkpoint above. All M1–M6/TB1–TB6, broader corpus, platform
and release gates remain active. No BMT changes, pushes, releases or backups.

## Preserved checkpoint: native standalone billboard and flipbook framing

Shared `2362b4912675f392627812c63d5060a3e8fb637a` and AWE
`2abca4c084a3bb3ee12ec975a4b4a8e72b7eb3db` are committed and clean; AWE pins
that exact Shared commit. Foundation changed no BMT source or pin.

Shared `ScenePresentationWorkspace.HasPreviewGeometry` / `MeasurePreviewBounds`
frames ordinary world geometry first, then effect-only selected non-sky indexed
geometry. All flipbook frames contribute; conservative billboard bounds include
nested pivots and nonuniform scale. Existing world-only bounds remain compatible.
AWE Models, imported GLB and thumbnail adapters use the policy, and the preview
profile changes to invalidate old thumbnails. Shared default native capture uses
it too. AWE's explicit legacy CLI capture-composition adapter remains intact.
Implementation details are in `docs/standalone-effect-framing.md` on the Shared
implementation checkout. Existing unsupported rendering capabilities still decline.

Focused checks pass 41 Shared and 95 AWE with no skips. The first Shared run exposed
three new fixture errors (invalid empty triangle indices and exact midpoint equality
across outward Float32 rounding); the corrected fixtures pass with exact rendered-
vertex containment checks retained. AWE's 95 cases ran at `0e9ef02` / `9ec400a`;
the final commits change only those Shared tests and the consumer pin. Locked
portable builds pass (41 Shared / 50 AWE existing warnings). The final exact-pin
Windows GUI build passes with 39 warnings: 17 SharpGLTF, nine Shared and the existing
13 application warnings; none are in changed files.

Five actual native AWE CLI captures pass with normal process exit. Synthetic
billboards remain visible from automatic and side cameras; a two-frame flipbook
changes from red to green, preserves the expected relative size, and returns to
byte-identical PNG output at time zero. Both fixtures contain distant unselected
geometry; sky geometry is excluded. Receipts and pixel measurements are under
`TestOutput/archive-waveform-20260914/StandaloneEffects*`. These captures verify
consumer admission and effect rendering with the existing CLI composition policy;
they do not exercise interactive viewer/thumbnail lifecycle or Shared's default
capture framing. The latter bounds are covered by the focused portable checks.

No build or probe remains active. Next AWE acceptance includes native preview and
thumbnail interaction for these effects when desktop tooling is available; remaining
AWE extraction and M1–M6/TB1–TB6 implementation continue independently. Wider corpus,
other platforms and release gates remain open. No pushes, releases or backups.

## Preserved checkpoint: persistent waveform envelopes (TB5)

Shared is committed and clean at `c691930e892571cc07712ea5db37de7fc0b8504e`.
AWE `9526033abfa560b2bb387994c324bd298707d9cf` adopts that exact pin and is clean.
BMT owns its separate checkpoint and adoption; foundation changed no BMT source or pin.

Shared extracts the existing thumbnail quota/lease/recovery/eviction implementation
into typed bounded storage, preserving the thumbnail public API and disk format.
Final per-channel waveform envelopes have a separate 64 MiB / 4,096-entry default
budget; the thumbnail budget remains 512 MiB. Checksums cover identity, metadata
and peaks; corrupt entries become misses and allocations are bounded. Prepared
media requests defer content hashing and cache access to the native waveform
worker after playback admission. Hits skip PCM decoding; misses retain progressive
publication and store only after successful decoder retirement. Input, decoder
recipe and envelope options invalidate cache identity. A cold miss adds a bounded
hash pass before scanning; neither pass blocks native playback admission.

AWE Audio, Archive and dialogue adapters identify the actual retained original or
loop-rendered WAVE. Active code is `Core/Caching`,
`Media/Audio/AudioWaveformCache*`, `WinUI/Playback/{PreparedMediaInput,
NativeMediaSession,NativeWaveformPreparation}`, and those four AWE adapter files.
The implementation checkout's `docs/waveform-persistence.md` describes ownership,
budgets, identity and adoption limits. No application-specific cache engine was added.

Receipts: `TestOutput/archive-waveform-20260914/WaveformCache*`. Shared's locked
portable build passes with 41 existing warnings and none in the changed code.
The affected waveform, retirement and thumbnail storage checks pass 154, with
four filesystem-link cases skipped because this Windows process lacks symbolic-
link privilege. AWE's portable build passes with 50 existing warnings during a
dependency rebuild; all 75 affected PCM, loop and preview cases pass with no skips.
The first Shared test invocation rejected an invalid filter before executing tests;
the corrected invocation passes. The exact consumer Windows GUI build passes with
13 existing warnings and no new diagnostics. No build or probe remains active.
Native interaction, broader source-replacement stress and other platforms remain
explicit acceptance work. No complete AWE/TB5 migration is claimed; all remaining
M1–M6/TB1–TB6 gates stay active. No new backup or publication.

## Preserved checkpoint: independent AWE Audio export checks

AWE is committed and clean at `f2e6f05726913b0593057a07c6595b3badc55b2d`, with
exact Shared pin `a99f403355557422d4a94012f026e0e4ce82ee7a`; the implementation
checkout is also clean at that Shared commit. BMT's source and pin are untouched.

Shared `ThumbnailGroup.cs` and `ThumbnailGallery.xaml` provide optional native
bank checkboxes beside their independent expansion buttons. AWE's
`Core/Browsing/AudioCheckSelection.cs` maps registered bank/occurrence identities
into existing Shared recursive selection rules. The Audio row, container, pane,
export and localization adapters expose bank/leaf checks, Check visible, Clear
checks, the full hidden-inclusive count and Export checked. Existing selected
sound/container/all actions retain their behavior. Whole-bank rules include later
recovered sounds; exact exclusions survive rediscovery. Source comparer rules and
extent/origin/chunk identity deduplicate aliases without merging duplicate names.
Bulk checks validate all handles and resolve once. Export captures an immutable
selection and source lease before the picker, rejecting a replaced source on return.
This does not freeze every unopened backing file's bytes; that broader job-input
acceptance remains open, as recorded for the earlier export paths.

Receipts are `TestOutput/archive-waveform-20260914/AudioChecks*`. Shared passes
24 focused group/selection/reference checks. AWE feature source `2abded4` passes
25 focused checks, including all 11 new adapter cases plus existing audio export,
layout and CLI behavior. Both portable builds pass; they emit 41 Shared and 50 AWE
existing warnings with dependency rebuilds, with none in the new adapter/tests.
The final GUI-only cancellation cleanup `f2e6f05` passes its exact locked Windows
build with 13 existing warnings. Native checkbox routing, keyboard, resize,
pseudo-localization and playback-focus interaction are still pending: the current
tool set has no desktop interaction runtime. No native acceptance or complete AWE
migration is claimed. Continue AWE's remaining integration gates and workflow
extractions; all M1–M6/TB1–TB6 remains active. No new backup or publication.

## Preserved Shared checkpoint: observable, pressure-trimmable thumbnail memory caches

Shared implementation is committed and clean at
`20e4e2c0fb2d304ed60c05e48d8c97a9a730b684` in the existing
`.worktrees/media-process-v1` checkout. AWE remains `22c8418` / Shared `c2bb244`;
BMT owns adoption from its separate checkout. No application pin moved.

Changed production files are `WinUI/Images/ThumbnailLoader.cs`,
`ThumbnailSession.cs` and the new internal `ThumbnailSessionRegistry.cs`.
The public loader exposes actual `CacheStatistics`, any-thread
`TrimCacheToBytes(long)` and optional per-source entry/byte limits. Existing
1,024-entry / 32 MiB defaults, the 512-request queue and the independent 512 MiB
disk budget remain intact. Detached and failed-retirement caches stay observable;
successful retirement releases registry source references and keeps scalar
lifetime counters. Trimming returns actual removals and preserves realized images.
`docs/thumbnail-cache-observation.md` in that checkout documents concurrency and
failure boundaries. This is shared implementation; BMT's gallery/diagnostics
adoption and actual consumer checks remain its next step.

Focused evidence is under `TestOutput/archive-waveform-20260914/ThumbnailCache*`.
Production checkpoint `f24ab10` passes 30 cache/worker checks. Final test-only
cleanup `20e4e2c` passes all 15 affected checks with no skips and no warnings in
the new harness; its portable build emits 41 existing warnings. The exact final
Windows gallery build passes with five existing emitted warnings (dependencies
reused, not a new whole-repository baseline). Actual native retirement/failure
probes pass 20/64 assertions, preserve realized bitmaps after off-thread trimming,
retain source leases until drain, and release their owners before normal process
exit. Receipts include assembly hashes. No manual GUI interaction or completed
application migration is implied. All M1–M6/TB1–TB6 and broader platform/release
gates remain active. Resume AWE's remaining workflow checklist; BMT coordinates
its independent adoption through the canonical mailbox.

## Preserved AWE checkpoint: native normal maps without authored tangents

Shared `c2bb244c7f07ea39f1bc0cdc0e6d4579a38e5581` is clean in the existing
`.worktrees/media-process-v1` checkout. AWE now pins that commit; its current
checkpoint is `22c8418` in the existing integration checkout. No BMT source or pin
was changed. This adoption also carries the previously verified decoded-media
bridge; it does not introduce an AWE custom-codec adapter.

Shared owns derivative normal mapping in `Scenes/SceneRenderer`,
`SceneShaderConstants`, `NativeSceneMaterialAdmission` and `Shaders/Scene.hlsl`.
It uses the posed surface and the normal map's selected UVs when source tangents
are absent. Authored bases keep their existing implementation; no source vertices,
skins, morphs or exports are rewritten. UV gradients retain relative scale and
have explicit mirrored, reflected, backface and degenerate behavior. This is a
pixel derivative basis, not generated MikkTSpace or complete browser parity.
`docs/native-derivative-normal-mapping.md` in the implementation checkout documents
that boundary. AWE's new `NativeGlbNormalMappingTests` exercises its actual source
preparation and registered export operation.

Focused evidence under `TestOutput/archive-waveform-20260914/Derivative*`:

- Shared production/test source `680dc12` passes 65 native contract checks. Final
  gallery source `c2bb244` builds with 31 existing warnings. Its automatic mounted
  probe passes 23 GPU captures and 11 authored-control comparisons, including UV1,
  mirrors, reflection, backfaces, singular UVs, zero scale, anisotropy and morph
  0→1→0. It restores every initial pixel after reseeking and retires both surfaces
  and all graphics leases before normal process exit.
- AWE `f04c0f1` / Shared `c2bb244` passes its locked Windows GUI build with 13 existing
  warnings. Later AWE commits change tests only. The 14 focused preparation/export
  checks pass at `ff921ff`; final test-only cleanup at `22c8418` passes its four
  affected checks and the portable build with the prior 24 warnings, no new warnings.
- Four actual AWE native CLI captures use the recorded `f04c0f1` Windows payload:
  normal-mapped time zero, time one, repeated zero, and an unmapped control.
  Mapping changes 4,538 surface pixels. The centroid translates 55 pixels against
  the independent camera prediction of 54.899; repeated zero PNG bytes match.
  These are separate CLI invocations, not live GUI seeking. The receipt includes
  input and assembly hashes. No web renderer is allowed by these commands.

The first gallery build's nullable probe error, initial test assumption about an
unused default material, and a rejected `--animate` command remain recorded as
failures; corrected runs have fresh directories. That switch remains Granny-only;
GLB capture samples its retained clip with the existing `--animation-time` option.
Computer-use runtime tools are not exposed in this session, so no manual GUI
interaction is claimed. Broader game-corpus, skin/perspective/skewed-UV pixels,
platform/publish and remaining renderer capabilities stay open. Continue AWE's
remaining workflow checklist before NMT; all M1–M6/TB1–TB6 remains active.

## Preserved Shared checkpoint: owning decoded-media sessions and native playback

Shared implementation `fd4fc9aed0de98bee10f7e48d9b4785291ea96c2` extends the existing audio/video contracts with
track metadata, owned bounded samples and coordinated seek generations. Media
owns serialized decoding and complete sample retirement; WinUI supplies one
`MediaStreamSource` bridge to the existing native player. PCM supports indexed
complete-frame seeks, including exact advertised EOF. Ordinary native file
playback remains appropriate for AWE's current audio consumers.

Current files: Core `Media/Decoded*`, `IDecodedMedia*`, `ISeekableAudioSource`,
`MediaSampleTime`; Media `Playback/*`, `PcmDecodedMediaDecoder`,
`PcmStreamAudioSource`; WinUI `Playback/DecodedMediaStreamSource`, request/budget
helpers, `PreparedMediaInput`, `NativeMediaSession` and its decoded seek-command
coordinator; focused tests and the gallery decoded-media probe. Implementation
checkout remains `.worktrees/media-process-v1`; AWE
`b14436e` retains Shared `bdb9cd8`. No BMT/NMT source or pins are being edited.

The portable batch passes 51 Core and 84 Media checks with no skips, at their
recorded `89ac2e4` / `a18c440` checkpoints. Subsequent production changes are native
bridge/command handling; two test assertions also received analyzer cleanup. The
current Windows gallery build passes with 31 existing warnings. Native runs 08
and 09 pass all 11 checks on the same `fd4fc9a` payload: opening, advancing clock,
aligned seeking, replay, Pause cancellation, overlapping targets, replay after EOF,
pane departure/reset without returning autoplay, replacement and drained shutdown.
Both decoders retire once with zero later calls; both windows/processes exit normally.

The failed runs are retained. They exposed completion arriving before source
announcement and discarded samples retaining buffer reservations across a seek.
The bridge now retires old-generation tracking without reusing Windows' private
buffers, and announces sample readiness only after its deferral completes. Explicit
Play stays pending until native Playing or cancellation. Logical buffer limits
cover the active generation; native copies deferred after a seek/closure and
allocator overhead are additional, so this is not a hard process-memory bound.

Receipts are `DecodedMedia*` under main's ignored
`TestOutput/archive-waveform-20260914/`; adapter/lifetime documentation is
`docs/decoded-media-playback.md` in the implementation checkout. Final portable
test compilation passes (69 emitted test-project warnings; dependencies reused
from the gallery build), and all 15 affected PCM decoder/time cases pass again
without skips. These warning counts are scoped to their builds, not a reduced
whole-repository baseline. Retail codecs, rendered pixels,
measured A/V precision, injected native failures, other platforms and release
acceptance remain open. No game playback adapter or application pin was changed.
Resume the remaining AWE workflow checklist; NMT/BMT codec adoption retains its
separate fixture and application gates. All M1–M6/TB1–TB6 stays active.

## Preserved AWE checkpoint: bounded image catalog and texture sources

AWE `b14436e6d4ef9378a5881f1dea841c9573658500` retains Shared
`bdb9cd8708097b67a13ed345013adc3ba8294452`. Canvas discovery reads directory/header
ranges without loading complete containers or allocating palette colors for
metadata. Opened OMT texture sources retain a read-only handle and use independent
bounded cursors. Path replacement preserves the opened input; new preparation
refreshes live references from its own handle instead of mixing stale scan offsets
with new bytes. Pixel decoding and full scene composition still allocate their
outputs; this does not make the entire image pipeline constant-memory.

Textures uses Shared `OwnedPreparation` for source loads, source leases during
preparation, and deferred source retirement after thumbnail and preview work.
Canceled or superseded successful loads release their handles. Scene art libraries
and export caches now own their handles explicitly. The shared export job owns
cache retirement, so shutdown does not depend on a later UI continuation. GUI PNG
encoding/publication receives the job cancellation token and preserves earlier
outputs until replacement succeeds. Names, output folders, collision order and
per-item failure classification remain compatible.

Thumbnail caching hashes and decodes one owned leaf, capped at 16 MiB; disabled or
oversized requests use streamed decoding without that copy or cache access. Existing
persistent cache recipes, budgets and invalidation remain. Jobs independently open
source paths through a one-container cache: this increment does not establish a
frozen snapshot of every unopened file in a multi-container export.

| Checkout | Current source | Files changed in this increment |
| --- | --- | --- |
| `C:/dev/Multitool-validation/20260912-integration/AweMultitool` | `b14436e`, `migration/foundation-integration-v1`; Shared pin `bdb9cd8` | `CanvasCatalog`, `OmCvDecoder`, `OmtTextureSource`, `TextureSourceCache`, `TextureSourcePreparation`, `OmtThumbnailProducer`, texture pane/export lifecycle, scene art ownership and focused tests |
| `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` | AWE-pinned baseline `bdb9cd8`; newer Shared checkpoint above | No Shared API or source change in the bounded-image increment |
| `C:/dev/Multitool/Multitool.Shared` | `main` | This record and the application/component ledgers |

Implementation is committed. Main does not yet contain all implementation-branch
source; use the checkouts above. BMT and other consumer pins remain untouched. No
new backup generation, clone, worktree or corpus copy. The remaining AWE workflow,
native rendering/media and M1–M6/TB1–TB6 gates stay active. Actual GUI source
replacement/shutdown interaction and frozen multi-input job snapshots remain
acceptance work; this checkpoint does not claim those broader gates.

## Verification

Feature checkpoint `ae3b12d` passes 118 focused checks with the external Jimmy
Neutron corpus explicitly enabled and no skips. These cover stream/span metadata,
1,614 canvas references, existing scene composition, pixel/cache parity, replacement,
stale preparation, shutdown, source retirement, malformed input, export output and
cancellation. Synthetic tests also bound sparse metadata reads (1 GiB source gaps,
100-million-entry declared palettes) and verify oversized leaf thumbnail allocation
stays below 4 MiB without creating the persistent cache.

Final `b14436e` changes test cancellation/cleanup only. Its 76 affected checks pass
again with no skips. Portable Release passes with 24 existing warnings (previously
26), no new warnings. Windows GUI Release also passes with the prior 13 warnings.
Both implementation checkouts are clean; current source and payload are recorded
in the build receipts.
Receipts are `AweTextureStreams*` under main's ignored
`TestOutput/archive-waveform-20260914/`. The first compile caught a missing PNG-writer
import; `ae3b12d` repaired it. No new desktop, Linux/macOS or release acceptance is
claimed. Shared source is unchanged, so its prior validation remains attributed
to the original receipts.

## Retained previous increments

AWE `bea228f` / Shared `bdb9cd8` streams CLI carving and merged TSV through
registered processing and shared publication. Raw ranges and recovered canvases
retain source handles; access-denied outputs report per-item failures and later
outputs continue. Merged TSV retains formatting, one source/table enumeration,
prior output and independent text/JSON successes. Shared PNG reuses generated
stream publication; ImageSharp's compressed IDAT buffer remains. Shared passed
7 PNG checks; AWE passed 93 focused checks with corpus enabled and 7 after cleanup.
Final portable/GUI Release builds passed with prior 26/13 warnings
(`AweCarveTsv*`, `SharedPngPublication*`). Individual script inputs and parsed tables
still materialize; TSV failures can arise during the source pass.

AWE `3e4d13f` / Shared `3a69e17` moved explicit Audio recovery to bounded reads,
extracted the shared borrowed binary reader and adapted OMT/WAVE/canvas/shape
parsers. Mixed-asset boundaries, duplicate/silence flags and source leases remain.
Shared passed 24 focused checks; AWE passed 124 with the corpus enabled, then 36
after analyzer cleanup. Portable/GUI builds passed with prior 26/13 warnings
(`BoundedRecoveryCore*`, `AweBoundedRecovery*`).

AWE `544479b` / Shared `d6d9a22` moved script/table text, JSON and captured TSV
exports to shared generated-stream publication. Table JSON streams per row; GAM
JSON retains one temporary entity tree; GUI and CLI retain output compatibility.
Shared passed 53 tests with one privilege skip; AWE passed 84 with seven explicit
corpus exclusions. Both Release builds passed (`GeneratedExportCore*`,
`AweStagedScript*`). Merged TSV still retains its preassembled string.

Shared `8832624` adds native emissive-strength rendering after the contract/GLB
work in `fb24416`. Its 49 admission tests, 16 actual GPU pixel cases, portable and
native gallery builds pass (`NativeEmissive*`); six payload assemblies match source,
all fences retire and the owned window/process exits normally. Lambert/PBR scaled
emission is supported in SDR; HDR output, bloom and BMT tone mapping remain separate.
The earlier contract/GLB checkpoint passes 171 focused checks (`SharedEmissive*`).

AWE `0f91361` / Shared `2460226` routes compatible rigid worlds and verified Granny
bind projections through the shared writer. Original native matrices/limitations,
full file influences, morphs, scene order and provenance remain intact. All 314
affected tests and both Release builds pass (`AweRestProjection*`, 26/13 warnings).

AWE `e9b7d09` / Shared `2460226` moved missing/excess skin and morph export rows to
the shared writer, retaining complete available influences, original-row provenance
and authored empty-morph timing. Its 295 affected tests and both Release builds
passed with the prior 26/13 warnings (`AweAttributeDefaults*`).

AWE `177cf7b` / Shared `2460226` moved eligible extended-skin browser previews to
the shared writer after palette-specific four-slot projection. Rigid/skinned
morph behavior, clip ordering and matrix-name errors remained compatible. All 286
affected tests and both Release builds passed (`AweBrowserSkin*`).

AWE `aeada2b` / Shared `2460226` moved supported damaged-triangle recovery and
duplicate animation names to Shared. It retained original geometry provenance,
complete attributes and independent native clips, with historical browser/CLI
policies. Its 277 affected tests and both Release builds passed (`AweRecoveryClip*`).

AWE `7418641` / Shared `2460226` integrated exact GR2 model/root placement through
post-TRS `SceneTransformBasis`, preserving between-key rotations and native GLB
round-trip. Browser/CLI projection and failure policies remain separate. Its 105
Core, 141 Media and 255 AWE tests and Release builds passed (`SharedTransformBasis*`,
`AweRootPlacement*`). Unequal unsolvable singular placement remains unsupported.

AWE `28ce578` / Shared `21a4de7` preserved original Granny 1/2 bone matrices,
inverse binds and rigid attachments with separate browser/CLI compatibility.
Its 240 tests and both Release builds passed (`AweGrannyBind*`). Placement/root
animation was still a gap at that checkpoint and is addressed above; singular
original bone binds still require explicit compatibility output.

AWE `fac321b` / Shared `21a4de7` adopted exact native rest-matrix files and
implicit export scene roots. Its 168 affected tests and both Release builds passed;
receipts remain `AweRestScene*`. That increment verified prepared documents; the
current reader changes preserve the original matrices before preparation.

AWE `ab823a2` / Shared `21a4de7` completed standard export key normalization,
including repeated components and unequal channel lengths. Its 144 consumer and
53 Shared tests passed, with both AWE Release builds; receipts are
`AweTransformExport*` and `SharedKeyOrder*`.

AWE `75d9e97` / Shared `3820322` completed ordered export scene unions while
retaining authored native scenes and source hierarchy metadata. Its 133 focused
checks and both Release builds passed, including complete cross-scene skins and
matrix playback. Receipts are `AweSceneUnion*`.

AWE `17fe1d1` / Shared `3820322` adopted complete generated GUI-export bindings
while preserving material intent and exact original GLBs. Its 113 focused checks
and both Release builds passed; receipts are `AwePreparedExport*`.

AWE `6f8835e` / Shared `3820322` adopted matrix-sidecar interchange and complete
document disk-export bindings: 98 Shared and 130 AWE checks and both Release
builds passed. Matrix keys, ordinary bind geometry, additive pixels and full skin
poses remain covered; source-bound receipts are `SharedMatrixDisk*` / `AweMatrixDisk*`.

AWE `ce232bb` / Shared `0958895` completed supported matrix preview adoption and
dual-protocol validation: 123 affected tests and both Release builds passed.
Canonical source order and legacy-only import coverage remain in the focused suite.

AWE `8de7319` / Shared `0958895` completed shared sky/billboard/flipbook/additive
export: 130 application and 23 shared checks and Windows Release passed. Actual
`AweEffectExportModelsGui03` showed red/green/red, identical repeated viewport
pixels, exact occurrence picks 3/4/3 and stopped/reset playback on pane departure,
with retained model/camera, unchanged source and normal exit/restoration.

Shared `0891fcf` / AWE `3ad5f84` extracted normal smoothing and ordinary
ASE/OMT/Granny export. Shared `8babd80` / AWE `c3a8aa5` completed canonical native
GLB import. Earlier archive streaming, authored mip, geometry and GUI evidence
remains tied to its source in the workflow ledger and Git history.

## Next work and operating constraints

Archive's shared inspector and Scripts' hierarchical BrowserWorkspace are integrated.
The shared native Scripts layout suite and exact-pin AWE GUI build pass; actual
consumer layout, collapse/focus, playback and DPI interaction remain open alongside
scene replacement/layer and Archive picker/export/source-switch interaction.
Continue AWE's remaining native/domain integration and input ownership work.
Scene/map layer checklist extraction is integrated at AWE `a0ae6e8` / Shared
`a5df5d2`; actual consumer layer/export interaction remains open. IOR is now integrated at AWE `bf92854` / Shared `775d1cc`.
Coordinate further Core/Models and Media/Models work with the peer document proposal.
The shared validator extraction and process follow-up are integrated in `b03b516`;
132 C# checks and 44 Python checks pass. BMT adoption remains its own deliberate
pin change. Native texture-alpha-aware picking is now integrated at `33727ff`;
its physical interaction, cancellation and terrain acceptance remains open.
Authored-default-scene thumbnails and Shared capture-state cache identity are integrated
at AWE `94b36a8` / Shared `e4f55f4`; consumer artwork acceptance remains open.
OMT recovery, script input and merged TSV streaming are implemented; their earlier
next-work entries were corrected against source on September 23.
`SceneComposition.Compose` now uses retained file ranges and bounded metadata,
preserving raw-record inspection and the backtracking parser's ownership contract.

Remaining writer gates include malformed/unsupported data and retained test
oracles; current readers do not produce unskinned skeletal clips. Do not remove
these gates by weakening fidelity checks. Higher-degree Granny 1 scale/shear still
needs verified interpolation evidence. Broader rendering/domain workflows,
consumer integration and release acceptance remain unfinished.

Original bone-bind preservation and GR2 affine root-placement integration are
implemented. Supported duplicate clip names and damaged-triangle recovery now use
Shared; broader application writer retirement remains open. The existing
private-corpus shear-export result remains historical compatibility evidence;
new synthetic source-record checks do not replace corpus/rendered acceptance.
Shared validation remains strict.

Proprietary Granny textures, original compressed blocks, broader corpus fidelity
and release gates remain open. Advance to the next application only after AWE's
applicable integration gates pass. Portable tests currently run on Windows;
Linux/macOS acceptance remains separate.

Use focused checks at meaningful component boundaries; do not replay unrelated
accepted probes. Use ordinary Git checkpoints. Routine full backups, new
clones/worktrees and payload copies remain suspended. Keep private corpora external.
Main's preexisting `src/Slfx77.Multitool.WinUI.Direct3D12/LICENSE.BMT.txt` deletion
remains untouched. Builds use the maintained coordinator; its default 4 GiB
admission remains, with the owner-authorized verification override separate.
No public pushes, hosting changes, packages or releases are part of this increment.
