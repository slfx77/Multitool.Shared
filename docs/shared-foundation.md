# Shared GUI and processing foundation

**Current execution policy:** the approved
[October 7 completion plan](serial-application-migration.md#october-7-progress-reconciled-completion-plan)
separates common application migration, shared fidelity and acceptance/release.
The [current route checklist](application-migration-workflows.md#application-checklists)
and [active work](../WORKING-STATE.md) identify remaining work. Component entries
below retain evidence for their recorded source; old pilot limitations and old
"pending" statements do not override later adoption receipts. All M1-M6 and
TB1-TB6 obligations remain.

**Stream normalization — Shared `069452b`, AWE runtime `69c114a` / main
`a4f6a9d`:** implementation owns borrowed stream conversion and bounded exact
copying; the loose model-texture adapter removes its redundant encoded-input
buffer. Integration preserves PNG identity, complete animation, alpha rules and
observed-read cache separation. Scoped acceptance passes 60 Shared / 81 AWE
cases, locked Windows Release and actual startup/native preview. Remaining ASE
buffering, broader format fidelity and full acceptance stay separate and open.
[Details](streamed-texture-normalization.md).

**Catalog-table consumer integration — AWE `f699fee` / main `8145729`, Shared
pin `33f64e8` unchanged:** existing `FileTableBehavior` now supplies Scenes and
Gen4's single visible projection and native table behavior. Original row identity,
preview/export state and source ordering remain application-owned. Scoped Windows
build/GUI evidence passes sorting, filtering, chapter navigation, scrolling and
complete tooltip localization with retained map state. Keyboard/copy/resize, DPI,
large-catalog/lifecycle and release acceptance remain separate and open. This
adopts existing Shared implementation without adding another framework or claiming
other consumer adoption. Details: AWE `docs/shared-scene-catalog-tables.md`.

**Source-scale component — Shared `33f64e8`, AWE `ea371ac` / main `3c99644`:**
Implementation retains reader-declared signed billboard rest-world scales with
one shared animation-ancestry analysis and exporter fidelity classifier. Both
writers preserve metadata/clips; native admission rejects declared unsupported
cases. AWE integrates the exact pin. Scoped acceptance passes 64 Core/47 Media/
87 Blender/82 AWE cases, Windows Release and actual archive/native-preview startup.
BMT reader adoption, nonpositive engine behavior, sampled-scale data and full
rendered/platform/release acceptance remain separate and open.
[Contract and evidence](billboard-source-scale.md).

**Previous reflection/evidence follow-up — Shared `a1103ec`, AWE `71040de` / main
`133a784`:** implementation shares Core's transform-orientation proof between
exporters, narrows Blender normal qualifications and deduplicates exact GLB
billboard evidence. Integration uses AWE's exact pin. Scoped acceptance passes
46 Media/12 Core/91 Blender/82 AWE cases, Windows Release and actual startup.
The synthetic carrier uses 92.2% less storage. BMT corpus adoption, rendered parity,
negative/zero billboard scales and full release gates remain separate and open.
[Implementation and schema](reflection-and-billboard-evidence.md).

**GLB reflection component — Shared `6d0b57a`, AWE `d105ecc` / main `3c24aa5`:**
Implementation now lowers declared invariant DrawnWinding per placement, sharing
reversed-index variants and retaining all hierarchy, morph and skin channels.
Consumer integration uses AWE's exact submodule pin and existing shared exporter.
Scoped acceptance: Shared 45 checks plus the final affected 22-case run, AWE
portable Release/82 cases, Windows Release with zero warnings/errors, and actual
archive/native-preview startup pass. Dynamic signs, singular/camera-facing cases,
AuthoredFront skin deformation, rendered reflection/lighting evidence and BMT
corpus adoption remain open. These are separate implementation/integration/
acceptance states within the existing scene and quality milestones, not a new
program. [Component details](glb-reflected-face-lowering.md).

**Files native model adoption — AWE 1511ba7 / Shared d2596c5:** Files reuses the
bounded GLB importer, Models' OMT appearance builder and Shared native controls.
OMT companion reads retain exact catalog ownership; duplicate IDs stay distinct.
Portable/56 cases, Windows Release and actual OMT rendering/inspection pass.
Shared `47aac1f` / AWE `902fc7c` adds compact native warning details and retained
properties expansion; actual Windows build/layout/keyboard/picking checks pass.
AWE `ddc3400` / Shared `7a2ec82` also integrates ASE/Granny source-local
companions without folder extraction: 180 focused cases, locked Windows Release,
actual native rendering/ASE seeking, distinct duplicate picks and independent
export checks pass. AWE `84817aa` / Shared `8b0ff66` adds Files native model
thumbnails using the same Shared producer and 512 MiB application cache. Shared
now fingerprints bounded forward-only decoder reads as well as seekable sources,
retaining exact source/companion occurrence identity without payload copying.
Shared 52 / AWE 66 focused cases and the final 16-case Shared cleanup check pass.
Initial Windows artwork/check/mode interaction passed but exposed archive
persistence. Final locked Windows Release, actual ASE/Granny artwork, six
persisted cache entries and restart continuity pass after the repair. GLB and
companion-textured OMT artwork also render; the component record retains the
one-sided OMT default-view limitation. AWE `3083cb4` / `5d4bc82` adds Files Granny
animation-source selection without a new Shared player or source owner; 59 focused
cases and Gui01 own/external clip, duplicate identity, failure recovery and seek
checks pass. AWE `60a9403` compacts the contextual toolbar; final locked Windows
Release has zero warnings/errors, and actual layout, accessible help, keyboard
selection and stopped navigation-return checks pass.
Private-game parity, narrow layouts/DPI, long localized warnings and remaining
acceptance stay open.
[Component and receipts](awe-files-native-models.md).

**Compressed DDS native preparation — Shared 0a5dd2d / AWE c291db0:** the existing
GLB importer now normalizes all authored BC1–BC5 UNORM / typed BC7 mip levels
through shared decoders. Actual Models/thumbnail entry points and retained original
exports pass consumer checks. Shared Release/72 and AWE locked portable Release/54
cases pass, no skips. AWE 45bd444 now also passes locked Windows Release and
actual startup, synthetic BC7 rendering and triangle picking. See the
[current GUI follow-up](awt-image-native-gui-20260928.md) and
[component record](dds-scene-import.md); private model parity remains open.

**BC7 implementation — Shared 7a236d0 / AWE db8983c:** the canonical portable
DDS decoder owns typed98/99 block conversion, bounded selected-mip/top reads and
cancellation. AWE's actual image adapters adopt it, preserving legacy behavior.
Shared locked Release/162 and AWE locked portable Release/114 cases pass with no
skips. The current Windows GUI follow-up confirms authored BC7 mip selection
and synthetic compressed GLB rendering. Other consumers, private material parity
and release gates remain. See [scope and receipts](dds-bc7-adoption.md).

**Image-frame implementation — Shared 69850e5 / AWE 9d9e8b9:** bounded explicit
frame discovery and replay extend the existing decoder; its first-frame and new
indexed APIs now avoid whole-source staging. Shared owns the native selector,
labels and portable policy. AWE Archive/Files adopts it through the existing
serialized frame/mip input and latest-only job, preserving exports and viewport.
Shared Release/76 cases and AWE Release/117 cases pass. Current Windows
startup, GIF/APNG frame choice, keyboard selection and localization/frame
retention also pass. At AWE `886c49f5` / pin `535f8b87`, the October 4 Files
GUI check also verifies failed-frame selector/pixel restoration, recovery to a
valid second frame, consecutive selections, same-folder source Refresh and
exclusive fixture access after native window closure. Exit code, in-flight
overlap, different-folder replacement and Textures failure recovery remain
unverified. Broader lifecycle and refreshed callable reviews remain open. See
[scope, limits and receipts](image-frame-selection.md); this is a Milestone 3
component increment, not complete application acceptance.

**Stable native table publication — be912d0:** the existing portable sorted view
exposes its updating boundary and a completion event. The existing WinUI table
accepts borrowed replacement sources while preserving sorting, filtering and
widths; its completion callback lets an owner retain logical preview selection.
Failure/disposal and retired queued updates do not report a successful new
projection. Shared Release and 35 table cases pass. AWE main ef83bf7 / runtime
fdd85bc adopts the same implementation in Scripts, with 46 selected cases and
the six-case classification cleanup recheck passing. Actual Windows Release has
zero warnings/errors; native interaction remains outstanding. Changed table
fingerprints in earlier complexity artifacts are historical and require refresh.
Recovery also adopts this exact implementation at AWE ff65939 / main 77d3220,
removing its extra filter projection while retaining independent scan/export
ownership. Its Windows Release build passes with zero warnings/errors; actual
interaction remains open. See [current work](../WORKING-STATE.md) and AWE's
`docs/shared-script-item-table.md` / `docs/shared-recovery-results-table.md`.

**Shared finite PCM loops — runtime ccd30fa / verified d45e72f:** the existing
`WaveExporter` now owns AWE's byte-preserving loop splicing and bounded copy,
using one common RIFF header writer for exact source PCM and normalized PCM16.
The application retains its first-loop admission and preview repeat policy.
Shared Release and 22 exporter cases pass; AWE adoption 0745764 pins that exact
checkpoint, removes its duplicated writer, and passes portable Release plus 51
unchanged selected audio cases, including the 50-loop corpus checks. Windows GUI
Release passes with zero warnings/errors, compiled not launched; AWE main
1138860 records the adoption. [WORKING-STATE](../WORKING-STATE.md) records receipts and
the distinct interaction/release gates; refreshed callable reviews remain open.

**Shared latest-result scheduling — runtime b2417dd / verified 38addc6:**
AWE's actual scheduler and original regression cases now live in Shared Core.
Optional concurrency bounds skip obsolete queued preparation; asynchronous
retirement drains all admitted requests, including cancellation-ignoring work.
Release and 22 focused cases pass. AWE aee1f07 removes its duplicate implementation,
adopts the exact pin in all six existing consumers, and bounds Textures to one
preparation with source-lease cleanup inside the drained work. Portable Release
and 35 affected image/source cases pass. AWE main d7a62a5 records GUI-tested
b3b39f9: Windows Release passes with zero warnings/errors, compiled not launched.
Remaining interaction is recorded in [WORKING-STATE](../WORKING-STATE.md).
Models also retains its camera through
same-source option recomposition using the existing shared presenter contracts.
Milestones 3/4 and full application acceptance remain incomplete.

**Native two-sided skin increment — b0bb283:** explicit AuthoredFront no
longer blocks skins whose materials draw both sides. Per-primitive admission,
existing shading and final-geometric picking are preserved; single-sided cases
remain unsupported. Portable Release/33 cases and actual GPU lighting, inspection
and retirement pass. AWE adopts this exact pin at 3d4ffc3; its subsequent browser
increment passes Release and 111 focused cases at 8c322a1; GUI-only cleanup
4f40ced passes Windows Release with zero warnings/errors, compiled not launched. See
[scope and receipts](native-two-sided-skins.md) and [current consumer status](../WORKING-STATE.md).

**Current camera-facing joint implementation — f389e25 / verified 397bfca:**
The existing presentation workspace now publishes camera-dependent joint skinning
atomically with node presentation. Native upload, directions, picking and selection
use the same geometry. AWE adoption a4e34c0 removes its obsolete strict-preparation
gate while retaining exporter-specific admission. Core 82, Media 56, native 51 and
AWE 161 selected cases pass. Actual GPU evidence covers camera-only coverage,
restoration and sample-pair changes; 16 raster + one mounted lifecycle case pass.
Consumer GUI and remaining fidelity gates are tracked separately in
[WORKING-STATE](../WORKING-STATE.md); [scope and limits](native-facing-joint-skins.md)
remain explicit. All six milestones and TB1–TB6 continue.

**Earlier typed facing implementation:** Shared **c7bb6e9** adds saved native Blender
constraints for ten declared billboard constructions and preserves exact unfaced
world transforms in the shared presentation workspace. The actual Blender 5.1.1
save/reopen fixture passes 195 placement observations; Core 42, portable Blender
102 and importer Python 96 cases pass. AWE adoption **76d1dc2** pins this source;
its current build status is in [WORKING-STATE](../WORKING-STATE.md). Blender
reflected-face culling, engine-specific numerical/corpus evidence and complete
application migration remain open. See [the scoped implementation](blender-typed-billboard-presentation.md).

**Current image-processing adoption:** Shared **35fd68f** adds native RGBA/RGB and
individual-channel inspection over retained straight pixels. AWE runtime **2c1c41c**,
tested **7575c69**, adopts it in Textures and Archive/Files, including retirement of
pending conversion. Shared also owns image decoding, PNG encoding and alpha
analysis; OMT/Granny preparation retains source cancellation. Media admission is
separate from encoded-image limits. Shared's 31 channel/pixel checks and AWE's 217
selected cases pass. Portable Release passes with 14 existing AWE warnings and no
changed-file diagnostic. Windows GUI Release passes with zero warnings/errors (compiled, not launched). Native interaction,
full migration and release gates remain open; see
[image-channel scope](image-channel-inspection.md) and [current work](../WORKING-STATE.md).

The [active-work record](../WORKING-STATE.md) identifies current Git commits,
checkouts and changed files. The [video archive continuation](completion-program-2026-09-12.md#video-archive-ownership-and-preview-retirement)
separates implementation, consumer integration and acceptance. Historical build,
codec and native results below retain their original source boundaries.

Execution now follows the [all-application architecture review and serial migration](serial-application-migration.md):
map reusable native layouts, shared behavior and adapter requirements across all
four tools, then complete AWE, Neversoft, Bethesda and Oregon Trail in order.
This changes sequencing only; the existing feature and quality scope remains.

The approved architecture uses one maintained implementation of common controls,
controllers, viewer assets and processing. Applications register supported
capabilities and supply game-specific readers, interpretation and rendering
extensions. Hosting four independent preview implementations inside Explore does
not complete a component migration.

AWE runtime **c27a6ff** now adopts Shared **c35bceb**, playback runtime
**98a23ec**. Gallery Release and two 56-check native runs pass, including the
previous rapid audio-only retirement failure. Actual AWE Release GUI, 17 Audio
checks and eight Archive poster/retirement checks pass on that exact pin.
Waveform navigation stop/reset, cached posters and resource release are exercised;
rendered A/V synchronization and broad game-corpus parity remain open. This closes
the scoped adoption, not the whole media or application milestone. See
[current evidence and remaining work](../WORKING-STATE.md).

Shared **c5cbab5** (runtime **98a3c4d**) implements the **G13/SA12** normalized
Gamebryo counter-warped rotation mode through the existing pose evaluator. It
preserves authored signs and ordinary Linear Slerp behavior. GLB explicitly
refuses the new curve until bounded lowering exists; Blender's existing dropped
animation policy remains. Core **27/27** and Media **46/46** focused cases pass,
with Core/Media Release builds and no changed-file diagnostic. Reader/native
adoption and complete engine/export fidelity remain outstanding. No consumer pin
includes this later slice. See [contract and limits](scene-gamebryo-rotation.md).

Shared **8edca2e** implements the SA7/SA8 portable declaration slice: original
clip weight, per-track priority, exact/unresolved accumulation roots and node
rest-pose provenance. Composition and exact diagnostic dumps preserve these values
and source occurrences. Core Release and **73/73** focused cases pass. Consumer
integration is **not adopted**, and exporter/native/engine acceptance remains
**open**; this does not complete G13 or either cut-1b prerequisite. See
[source policies](scene-source-policies.md) and [current evidence](../WORKING-STATE.md).

Shared **2acb03a** owns the actual pixel-art thumbnail fitter; AWE **0a78e71**
(main **a152e3e**, extraction **698a9cd**) uses it in Textures and its loose/archive/OMT producers. The application retains
only canvas/decoder/cache policy. Integer enlargement reuses Core's common pixel
replicator, and alpha-weighted reduction preserves the existing visible edges.
Both observe cancellation during pixel work. Scoped tests/builds are recorded in
WORKING-STATE; native interaction and the full migration remain open.

Shared **66bf702** (implementation **f27f452**) adds analytic B-spline span
conversion with precision enclosures, vector GLB curves and bounded adaptive
quaternion keys. Core **30/30** and the corrected Media **39/39** affected cases
pass; the initial **58/66** run and test corrections are scoped in WORKING-STATE.
Translation/scale bounds are local, and source controls remain immutable.
AWE main **d1deb8c** (runtime **5313673**) pins this implementation. Portable
and Windows GUI Release pass, with **69** selected cases passing and **six explicit
corpus skips**. Source-reader producers, controller-clock conversion, Blender
animation and native/corpus fidelity remain open; this does not complete G13 or
a consumer migration gate.

Shared **328608f** implements normalized-segment Hermite and explicit-boundary
component TBC on existing transform/morph tracks, actual pose/layer sampling,
composition, exact dumps and GLB derivative conversion. Core **108/108**, corrected
GLB readback **7/7** (overlapping the initial **75/77** run), and Blender **73/73**
pass. AWE runtime **8f05ae0** pins it; portable Release and **69** selected cases
pass, with six explicit corpus skips. Windows GUI Release also passes at that
runtime/pin; exact evidence is recorded in WORKING-STATE. Application source producers, measured engine endpoints/Squad and
remaining clock/curve conversion stay open; full G13 remains incomplete.

Shared **3e74cb8** adds original Float32/Int16 B-spline controls and explicit
NotDriven/Constant/Keyed source channels, integrated with actual pose sampling,
composition, exact dumps and writer admission. GLB converts constants and retains
source state/fallback metadata; source B-spline conversion is still unsupported.
Focused Core, Media and Blender checks pass as scoped in WORKING-STATE. AWE
**e5e92bb** (main **bb14b51**) pins this checkpoint and passes portable/Windows
GUI Release plus 69 selected cases (six explicit corpus skips); its readers
still need to produce the new source forms. This extends the implementation,
without claiming complete G13 or application/native/export fidelity.

Shared **8286114** adds G13 clip/controller clocks, authored rate metadata and
ordered opaque events to the existing scene model. Shared owns single/layer pose
sampling, composition, exact dumps and writer fidelity handling; AWE source
**5f659ba** adopts the exact pin and supplies census-proven ASE frame rates.
Implementation and this consumer integration are present. Clocked GLB export is
explicitly refused until lowering exists; timing/events have bounded indexed
metadata, and Blender reports dropped declarations. The channel/source-curve increment above follows this checkpoint; remaining
curve families, producer adoption, property targets and native/writer/corpus
acceptance remain open.
See [G13 scope](model-export-coordination.md#g13-timing-implementation-and-remaining-work)
and [current builds and checks](../WORKING-STATE.md).

AWE **d17a7e4** (main **8c55afd**, unchanged pin **dacc231**) also adopts the
existing `AssetContentView` in Scripts. **Implementation and consumer wiring
are present** for original GAM/table/Generation-4 file bytes; no shared reader,
search or formatting code is copied. **Acceptance remains open:** portable
Release passes, but the selected test run timed out before execution at 4 GiB
admission; Windows GUI compilation and actual interaction remain pending.
Same-file retention, source cancellation and ownership are implemented, not yet
native-verified. See AWE `docs/scripts-export-workflow.md` and WORKING-STATE.

Shared **1b7a4a9** implements [alpha-aware raster map inspection](raster-map-inspection.md)
with compact immutable coverage, bounded painter-order queries, exact pixel versus
bounds provenance, occlusion and stable source/occurrence identity. **Implementation
is present; consumer integration is absent; native acceptance is pending.** Core
Release and **96/96** focused cases pass at **1f0cab1**, including all 29 new cases.
Test-cancellation warning cleanup **1612abe** has an admission-blocked rebuild;
no runtime code or expected result changed. AWE's Scenes map is the adoption
target, with its pin still held for the separate SA1 precision repair. No consumer
behavior is claimed changed by this slice.

Shared **7685cab** owns bounded original-byte reading/search/formatting and native
`AssetContentView` with live-localized text/hex controls. AWE **2c9ffe3** (source
**872b0ee**) adopts it in Archive Assets through exact source leases, without a
parallel source owner or application copy of common inspection. Implementation
and consumer integration are present: Shared Core Release/24 cases, AWE portable
Release/7 cases and Windows GUI Release pass. Actual native interaction, other
consumer adoption, structured semantics and wider acceptance remain open. See
AWE `docs/formats/archive-explore.md` and [WORKING-STATE](../WORKING-STATE.md).

AWE **9060c14** (native source **14d14cd**) reuses unchanged Shared **55308b7** browsing, gallery/checks,
structured details, thumbnail cache, jobs and original-byte publication for
direct OMT 2 archives. AWE owns format admission, exact directory occurrences,
streaming ranges and canvas decoding. Existing cabinet adapters share the same
presentation and export implementation rather than gaining a second OMT pane.
Implementation and consumer integration are present; portable Release and 115/115
focused cases pass at **851de79**, and Windows GUI Release passes at **14d14cd**,
with no new final diagnostics. Actual native interaction and
broader platform/corpus/publish acceptance remain open. See AWE
`docs/formats/archive-explore.md` and [WORKING-STATE](../WORKING-STATE.md).

Shared **55308b7** owns continuous visual wall collision over the existing
posed-scene query, explicit body dimensions and slope-filtered floor support.
AWE **6375b2a** (native source **24c89f4**) adopts it for Models/Levels and reuses
Shared jobs/layout/localization for Scripts text/JSON/TSV and matched voice export.
Implementation and consumer integration are present: 46 Shared cases, 54 AWE
operation/CLI cases and portable/Windows builds pass at their recorded sources.
Native interaction, actual traversal and game-physics fidelity remain open;
see [the collision boundary](native-walk-collision.md) and [WORKING-STATE](../WORKING-STATE.md).
Canonical-only relay repair **cdc57e3** passes 71 Python checks and is running;
it does not change an application's runtime pin.

AWE **14d3809** (native source **b5614ee**) reuses unchanged Shared **81161a7**
jobs, native layouts/localization, structured results and GLB publication for
Levels export. Application-owned `level.export-glb` assembles captured source,
scenario/prop occurrence and options for both GUI and merged CLI. Implementation
and consumer adoption are present: 48 affected cases, portable Release and Windows
GUI Release pass at their recorded sources with no new final diagnostics. Actual
native interaction and game scenario/effect fidelity remain open. See AWE
`docs/level-export-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).

Shared **81161a7** owns translation-only native billboard admission using the
current sampled pivot; AWE **f3c43b7** adopts the exact pin through its existing
adapter. Implementation and consumer integration are present. Shared's 66 focused
presentation/picking cases, AWE's 45 adapter cases and both consumer Release builds
pass. Basis-changing animations and other unsupported effects retain explicit
fallback. Actual window/capture/game-fixture acceptance remains open. See
[native billboard translation](native-billboard-translation.md).

AWE **e802a86** (native source `c19c72f`, implementation `fa58e03`) reuses the
unchanged Shared **9aefa5d** layouts/jobs/localization/structured details for an
independent Game setup pane. The existing `fix` orchestration is now one registered
application operation invoked by GUI and CLI. Implementation/adoption are present;
36 focused cases and both Release builds pass at recorded source boundaries.
Interactive and broader release gates remain open. Exact receipts and files are in
[WORKING-STATE](../WORKING-STATE.md) and AWE `docs/game-setup-workflow.md`.

Shared **9aefa5d** owns paged model assessment metadata and a native result
control; AWE **ba79003** (native source **ca2493e**, implementation **8a0f2a8**)
adopts them in Models > Source checks through the existing inspection operation.
Implementation and consumer integration are present. Shared Release/25 focused
cases, AWE portable Release/32 cases and Windows GUI Release pass at the recorded
commits; interactive acceptance remains open. Source-check results retain exact
occurrences, pending/unsupported writer fidelity and cleanup diagnostics without
retaining input handles. See [WORKING-STATE](../WORKING-STATE.md) and AWE
`docs/model-source-checks.md` for exact evidence and remaining gates.

AWE `299c2bf` pins Shared `bf2127d` and preserves quadratic Granny 2
scale/shear through the shared matrix sampler, explicit source-duration metadata,
normalized export/import and native poses. Existing policies/clip clocks remain.
All 281 focused portable cases, the retained-viewer mixer check and four
actual AWE native captures pass; the exact-pin Release GUI build passes. Independent
baked geometry matches both sampled poses exactly. Private GR2 corpus, live GUI/DPI,
GR1 higher-degree behavior and broader release gates remain open. Exact boundaries
are in [WORKING-STATE.md](../WORKING-STATE.md).

AWE `bf92854` pins Shared `775d1cc` and consumes additive
material IOR through its existing native GLB adapter. Shared owns strict import,
normalized export, material-copy retention, PBR shading and thumbnail revision v3.
All 211 focused portable cases, 10 native pixel cases and three actual AWE
native CLI captures pass; the exact-pin Release GUI build passes. Original source
bytes, maps and animation remain. Transmission, broad corpus/GUI and release gates
remain open; NuGet vulnerability data was unavailable. Exact source and failure/fix
boundaries are in [WORKING-STATE.md](../WORKING-STATE.md).

AWE `a0ae6e8` pins Shared `a5df5d2` and replaces its scene-layer rows,
checkbox template, bulk controls, counts and localization handlers with Shared
`LayerSelectionControl` / `LayerSelection`. Shared MapPreview uses the same
implementation for visibility choices. AWE retains authored body-offset composition,
its independent background choice and export snapshots. All 12 portable state checks
and 23 native component assertions pass; the exact-pin AWE Release GUI build passes.
Actual consumer layer/export/map interaction and release acceptance remain open.
Shared `09be412` adds only an unbuilt static-modifier cleanup in the test fixture;
runtime and passing source boundaries are recorded in [WORKING-STATE.md](../WORKING-STATE.md).

Shared `e4f55f4` centralizes native thumbnail renderer revision and fixed
capture-state cache identity in the existing producer. All consumers get camera,
lighting, animation, alpha and framing invalidation; application adapters retain
source/companion/scene/custom-recipe identity. Large identities skip persistence
without truncation, and the existing 512 MiB application disk budget remains.
AWE `94b36a8` adopts the exact pin and explicitly admits authored default scenes
for thumbnails, retaining original source content and strict native fidelity gates.
All 58 Shared and 41 AWE focused checks pass; one explicit corpus test is excluded.
The exact-pin Release GUI build passes. Actual multi-scene artwork and broader
portrait/GUI/release acceptance remain open; TB4 is incomplete. Exact files and
receipts are in [WORKING-STATE.md](../WORKING-STATE.md).

Shared `33727ff166afe4901a7b0e73e16e85081205af9c` implements renderer-aware
inspection through the retained scene renderer. Fixed bounded integer/depth
queries use actual materials, sampling and rasterization, return original
per-node triangle identities and preserve Bethesda's repeated-click cycling
behind other references. Posed bounds only reduce GPU candidates. Core adds
rendered-depth unprojection and appends raster hit provenance; the geometric
provider and existing hit kinds remain available. The independent native
inspection budget defaults to 8 MiB. No new source, camera or playback owner
is introduced; source/sample/surface authority and retirement remain in place.

AWE `35b5af6` adopts the exact pin through its existing native presenter. All
122 selected portable checks pass, and final native coverage passes 13 cases,
18 GPU queries and 158 assertions including cleanup. The exact-pin AWE Release
GUI build passes. The initial native run caught a reserved shader identifier;
the final pin fixes it, with no subsequent portable behavior change. Shared
implementation and AWE integration are complete for this increment; physical
click/drag/DPI, post-submission cancellation, terrain-specific occlusion, broader
animated/corpus fidelity and release gates remain open. Exact evidence is in
[WORKING-STATE.md](../WORKING-STATE.md).

Shared `7c6ce2173e78406a3957d6b8760b8940431c104d` adds per-binding native texture
transforms across all seven supported material maps, through Core contracts, strict
GLB import/export and the existing Direct3D12 staging implementation. Offset,
scale, rotation and UV override follow the [Khronos extension](https://github.com/KhronosGroup/glTF/tree/main/extensions/2.0/Khronos/KHR_texture_transform).
Original UVs, indices, tangents and image identities remain intact. Authored tangent
bases stay authored; derivative normal mapping follows transformed UV gradients.
Normalized export repairs sampler aliasing while retaining distinct equal-valued
source indices. No GPU ABI, Playback or BMT source changed.

AWE `0b708e3` adopts the exact pin through its existing preparation adapter. Shared
has 218 focused portable checks and ten native GPU cases / 31 fenced captures /
95 assertions; AWE has 25 focused consumer checks, a passing exact-pin Release GUI
build and three actual native CLI captures, with transformed pixels exactly equal
to an independently baked control. Final private-helper diagnostic cleanup does
not change rendering behavior; the detailed record retains each evidence commit.
No changed-file warnings remain in final builds. Implementation and AWE integration
are complete for this slice; GUI/DPI, broader fidelity, alpha-aware picking and
release/platform acceptance remain open. See [WORKING-STATE.md](../WORKING-STATE.md).

Shared `dccf8b4b90c95fb715dd46b82d5660263cbe3f18` extends native `BrowserWorkspace`
with an optional collapsible center panel and an explicit flexible-panel role.
It reuses the retained content slots, panel controllers, width clamp, localization
and lifetime owner. Hierarchical Files/Items/Details layouts give Items space
released by collapsed Details and restore its prior expanded width. Default and
absent-inspector layouts remain supported; panel state remains session-only.

AWE `55a2f581fc241a284151f1a25bdcbcad681b3876` adopts that exact pin for Scripts,
removing copied columns, splitters and width/clamp orchestration. Its five content
trees, automation identities, selection and source/job owners remain. The
application still retires dialogue when details hide and prepares the selected
line paused on return. `ScriptsWorkspaceGalleryBuild02` passes with 39 existing
warnings and zero errors. `ScriptsWorkspaceNative02` passes 19 cases / 270
assertions, including 47 hierarchical-layout and 22 collapsible-center checks,
normal retirement/close and stable source/payload hashes under the default 4 GiB
gate. The clean exact-pin AWE Release GUI build `ScriptsWorkspaceAweGuiBuild01`
passes with 44 warnings and zero errors; none names `ScriptsTab` or
`BrowserWorkspace`. Existing diagnostics and vulnerability-feed availability
warnings remain. Actual consumer collapse/selection, keyboard/focus, localization
and DPI checks remain open;
this extraction does not complete AWE or a milestone.
[WORKING-STATE.md](../WORKING-STATE.md) records current files and receipts.

The first native run passed 18 of 19 completed cases before correction of an
incorrect probe namescope lookup in the hierarchical case. Runtime source remains
`9181456`; `dccf8b4` changes only the probe lookup and retains its identity checks.
Portable processing tests were not repeated for this UI-only extraction; the
previous OMT evidence below retains its original source boundary.

Previous AWE `4f22fc1` pins Shared `5353c55`. Models, level props, assembled
levels, mesh export and capture prepare OMT scenes through retained sources and
bounded directory/leaf reads. Shared observes exact decoder reads for cache
fingerprints; AWE keeps one conversion path, original materials/collision policy,
companion caches, cancellation and explicit ownership. Model thumbnail recipe v10
separates the new transcript. Shared's 36 and AWE's 49 focused tests pass, including
complete synthetic scene/texture parity and partial export preservation. A padded
2 MiB input uses 113,952 managed allocation bytes during preparation. The final
Release GUI build also passes; entity/sky corpus parity, GUI interaction and
release gates remain open. Files and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `9ec2f44` pins Shared `abac4ff8`, including native flat-normal
GLB preparation and unchanged original exports. All 84 selected portable tests,
nine native pixel cases, six actual AWE native CLI captures and the Release GUI
build pass. The native captures retain deformation, repeatability and resource
retirement evidence; GUI interaction, broader fidelity and release gates remain
open. Exact files, source boundaries and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Shared `b03b516` integrates the optional glTF validator from Bethesda's
`95913d4` and `f8fa5c7`, preserving both histories. C# uses the existing process
runner/cache location; applications retain validation policy. All 44 offline
Python tests pass on the merged source. The subsequent source-owner checkpoint
at `a1001b5` passes all 132 merged C# validation tests, including installed-tool
cases; peer Linux evidence retains its original commits.
The production dependency ledger records the unresolved payload-notice hold;
no validator executable was copied or distributed. At that checkpoint AWE remained on `159a233`,
and other consumers retained their pins. See [WORKING-STATE.md](../WORKING-STATE.md)
for exact source and outstanding checks.

Previous AWE `be7e534` pins Shared `159a233`. `BrowserWorkspace` now supports
an absent inspector and native `GridLength` defaults. Levels and Archive adopt
the shared two-column composition, preserving their content, automation identities,
preview/source ownership and Archive's equal-star initial widths. Model thumbnails
retain existing import, pose and material rejection reasons plus source diagnostics
through diagnostic-only `ThumbnailContent`; native admission, cancellation and the
capture/cache/lease pipeline remain unchanged. `OptionalWorkspaceGallery01`
timed out at the default 4 GiB admission check before compilation; the native
probe and exact-pin AWE GUI build remain pending. Source and pin are clean; all
foundation jobs are terminal. Actual consumer interaction and broader acceptance
remain open. Exact files and the admission receipt are recorded in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `8404d39` pins Shared `5ca2570`. Audio, Textures, Models,
Scenes and Gen4 instantiate the shared native `BrowserWorkspace`; their copied
columns, cards, splitters and per-pane panel/clamp lifetime are removed. Shared
owns five retained slots, existing collapse behavior, live title bindings and
nested-host width clamping. Application content, selectors, initial dimensions,
identities, sources, preview ownership and jobs remain. The final shared Release
gallery build and all 16 native cases / 182 assertions pass. AWE's exact-pin
Release GUI build passes with 44 warnings outside the changed layout code. Actual consumer interaction and broader acceptance
remain open. Scripts' different allocation remains separate work; Levels/Archive
composition was still separate at that checkpoint. Exact files, failed intermediate probes and final receipts
are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `42a6bc2` pins Shared `d11e45e`. Shared's new
`CapabilityReportWriter` streams only executable registry entries as invariant
versioned JSON, preserving caller stream ownership and cancellation. AWE adds
`capabilities` without changing prior commands, registers its existing map,
script, image and audio export handlers, and forwards Scene/Gen4 export tokens
into Shared PNG encoding/publication. Shared's 15 checks and AWE's 19 checks
pass; the built portable CLI reports all 14 operations without a banner. The
Release GUI build passes with 18 warnings outside changed files. Existing
output policies and preview ownership remain; broader migration/release gates
remain open. Exact source and receipts
are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `4dffcf0` pins Shared `ad21933`. Shared `BrowserRowView` replaces
seven copied row templates across Scripts (files/items), Textures, Models, Levels,
Scenes and Gen4, retaining application identities, checks, tooltips and live
summaries. The GLB importer expands indexed/nonindexed triangle strips and fans
under the existing decoded budget, preserving winding, degenerates and every
vertex attribute. AWE admits eligible results to its native viewer and preserves
original GLB export bytes. Shared's 53 focused checks and AWE's 13 checks pass;
the exact-pin Release GUI build passes with 18 warnings outside changed files.
Actual row interaction, rendered model parity and broader migration remain open. Exact files and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `0d7ae799576e872f588ea9acc6f8052835fb9fab` pins Shared
`19890d427fca721d9763d6989cea0de3ca891964`. Shared exposes the existing structured
inspector through an automation peer. AWE's `ArchiveDetailsPresentation` adopts
`StructuredDetailsView` while retaining original facts, collision details, full
gallery tooltips and exact source/occurrence identity. Scripts' right Details/Export
panel now uses shared collapse behavior and session widths, cancels hidden dialogue
work and prepares dialogue paused on return. The portable build, 28 focused
checks and exact-pin Release GUI build pass (`ArchiveInspectorAwe*`), with no
changed-file warnings. Source/pin are clean and all jobs are terminal.
Computer Use's native pipe is unavailable; actual GUI interaction remains open.

Previous AWE `cefcc5415a8c6746390fa5fb2c2c4a07d19a2799` pins Shared
`3c39ad8e86c88529f25b45c5c935345f4af5f16a` for retained scene-source adoption.
Shared's existing `RetainedReadOnlySource` and `BorrowedBinaryReader` own reusable
file/cursor lifetime and bounded metadata reads. AWE keeps scene layouts, dynamic
counts, block fallback, LCP owner chains and interpretation in its adapters.
`SceneDocument` owns the opened source; its record data/trailer cursors are
independent bounded reads, names read at most 256 bytes, and compatibility byte
properties materialize only their requested ranges. Retirement rejects new
cursors while admitted readers retain the original file and drain asynchronously.
Borrowed byte-array parsing keeps its compatibility behavior.

`SceneComposition` now uses `SceneFile.OpenFile` without whole-file buffering.
Scenes preview, export and CLI callers retire the document they own; CLI
classification transfers the same retained source into scene parsing. Chapter
indexes also use bounded borrowed-stream parsing with position restoration.
Decoded body fields, grid cells and tile maps retain their existing contracts.

The exact-source portable build `SceneSourceAweBuild02` passes with 27 warnings.
Final focused tests pass 128/128 with no skips (`SceneSourceAweTests03`), and the
single corpus case passes across all 837 staged scenes (`SceneSourceAweCorpus01`).
The 4,198,742-byte virtual camera allocates 22,704 bytes for metadata and names.
Corpus parity compares retained-file and byte-backed compatibility paths that
share the metadata algorithm; unchanged parser regressions supply separate
behavior coverage. The exact-pin Release GUI build `SceneSourceAweGui01` passes
with 18 warnings outside changed files; the final portable build also has no
changed-file warnings. All foundation jobs are terminal and source/pin are clean.
There is no new rendered-scene or actual GUI interaction evidence. The scoped
counts and earlier zero-test invocation are preserved in the
[application record](application-migration-workflows.md); broader acceptance
remains open. Exact validation is in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `8765539` pins Shared `7bc6903`: Archive uses the shared typed
export presenter over the same cabinet item operation as the CLI. It retains
source leases, successful outputs and ordered per-file failures while removing
its separate cancellation/progress loop. The shared native probe passes 8/8;
1,024 results produce four progress-caption updates. Final Shared and exact-pin
AWE Release GUI builds pass with no changed-file warnings. Actual Archive
picker/export/source-switch interaction and broader acceptance remain open.
Files, diagnostics and receipt boundaries are in
[WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `87bada6` pins Shared `55c7fa0`: Scripts uses the shared
`NativeDialoguePreview` for heading/status/path, native session, live captions
and ordered retirement. AWE retains verified voice resolution, preparation
operations and source leases. The 12 native checks pass at runtime feature
commit `586c6af`; final `55c7fa0` only fixes a probe warning and builds cleanly
apart from existing diagnostics. The exact-pin AWE Release GUI build passes.
Actual AWE Scripts interaction and synchronized actor playback remain open.
[WORKING-STATE.md](../WORKING-STATE.md) records files, provenance and receipts.

Earlier AWE `137d7d0` / Shared `4062988` closes packed-pixel reuse and streamed
DDS previews with focused, private-corpus and Release build evidence recorded
in the active-work history. Those successful decoder tests were not repeated
for the native dialogue presentation change.

Earlier AWE `39325db` adopts Shared `932eccd` and removes its local S3TC pixel
decoder. Shared owns bounded BC1/BC2/BC3 decoding; AWE retains Granny mapping,
mip admission and model construction. The 34 Shared and 21 unchanged AWE tests,
two private-corpus checks and exact-pin Release GUI build pass. Scoped owned-code
0BSD provenance is recorded; imported Bink/Oodle code is excluded. Current GUI
interaction and broader fidelity remain open. See
[WORKING-STATE.md](../WORKING-STATE.md) for exact files and receipts.

Earlier AWE `0797f8c` / unchanged Shared `908add8` adopts the common type-filter
control/state in Scenes and Gen4 and retained localization for layer/accessibility
text and export captions. All 18 affected existing tests and the final Release
GUI build pass. No new Shared implementation or parallel language owner was
introduced; actual consumer interaction remains open. See
[WORKING-STATE.md](../WORKING-STATE.md) for current files and receipt boundaries.

Earlier AWE `1af9f75` / Shared `908add8` extends the existing selector to retained
ModelDocument adapters and copied capture replay, without adding a Shared API
or changing automatic capture/export union behavior. All 42 affected tests and
the Release GUI build pass at feature commit `19d9cbf`; the final test-only
warning fix passes its portable build. This is application adapter coverage;
current game readers emit one scene. Actual interaction and broader fidelity
remain open. See [WORKING-STATE.md](../WORKING-STATE.md) for exact evidence.

Earlier, Shared `908add8` adds retained native scene selection, and AWE `6c2bcbe` pins it
for imported GLB previews. The selected roots drive admission, material checks,
bounds, camera framing, capture and inspection. Legacy ModelDocument multi-scene
and union-capture rules are unchanged. Seven native checks and 36 AWE checks pass;
final `SceneSelectionAweGui02` passes with 18 existing warnings and no new scene warnings. Shared `2e0896f` only fixes a probe-label
allocation warning and passes the final gallery build. AWE interaction, rendered
parity and native adoption-failure injection remain open. This pin also includes
`ef4f8d6`'s ancestor-visibility and image-accessibility repairs (10 native checks).
Exact source boundaries and receipts are in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `8a560a4` adopts Shared `9d32ace` and replaces the Levels/Scripts category
checkbox implementations with `BrowserTypeFilterControl` and
`BrowserTypeFilterSelection`. Adapters supply domain labels/counts and retain
source policy, reference reveal and preview/export ownership. The portable build
and 33 affected catalog/search/export checks pass. Follow-up `ab536c6` resolves
one S3267 projection warning; its exact-pin Release GUI build passes with 18
existing warnings and none added in migrated files. Actual workflow interaction
remains open. Receipts under `TestOutput/archive-waveform-20260914/` are
`TypeFilterDomainAweTestsBuild01`, `TypeFilterDomainAweTests01` and
`TypeFilterDomainAweGui01`.

Earlier AWE `05c40fc` pins Shared `7668c82` for the new shared asset-type checkbox
filter in Archive. Implementation and application wiring are committed; Core's
41 affected checks, 11 native-control assertions, 19 AWE cabinet/export checks,
and the exact-pin Release GUI build pass. Actual AWE Archive interaction remains
open. The earlier admission timeout is retained as historical evidence.

Shared merge `8be814f` integrates Bethesda's decoded-video scaling (`6f35ffc`),
with retained input/decoder retirement, isolated replacement observers and
playback-restore invalidation after pane departure. All 58 affected Core checks
and WinUI compilation pass. Follow-up `9d32ace` fixes documentation and probe
serialization warnings; its final gallery/WinUI build and all eight native
scaling/lifecycle assertions pass, with exit 0, one retained decoder and no calls
after disposal. Receipts are `DecodedPresentationGalleryBuild02` and
`DecodedPresentationNative02`; the earlier admission timeout remains historical.
AWE adopts this pin above. Noninteger-DPI pixels, game-codec parity and native
detachment failure injection remain open. [WORKING-STATE.md](../WORKING-STATE.md)
records current files and receipts.

Earlier AWE `ce12973` pins Shared `a143c44` and uses `ThumbnailCacheControl` in Textures,
Models and Archive. Shared owns the native Actions flyout, clear scheduling,
localized status and retirement; the old Textures handler is removed. Core's 39
affected cases and 12 final native checks pass. Consumer Release build and actual
startup/normal close pass; full workflow and cross-consumer acceptance remains.
[WORKING-STATE.md](../WORKING-STATE.md) keeps exact receipts and fixture corrections.

Earlier AWE `a6c8611` pins Shared `1d68be3` and uses `SceneMorphDomains` for mixed
static/animated primitives. Shared owns trailing-target completion; AWE retains
source timing and original primitive domains. Core's 39 affected cases and AWE's
87 native/export cases pass. This removes one legacy fallback without claiming
complete writer retirement or rendered parity. Current consumer build evidence
is in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `419ff55` pins Shared `f4fc384` and removes its independent texture source
handle/read-retirement implementation. `RetainedReadOnlySource` shares file and
borrowed-memory lifetimes through bounded cursors; Audio also uses this owner.
Scenes exports retain their source through the existing shared job and reject
stale picker admission. Fourteen new cases pass on Windows and Linux, 78 affected
AWE cases plus six canvas corpus cases pass, and portable/GUI builds pass.
Current-source receipts and remaining interactive gates are in
[WORKING-STATE.md](../WORKING-STATE.md). Unopened inputs are not immutable snapshots.

Earlier AWE `155d596` adopts Shared `341057c` and adds Gen4 shared search/category
filtering, retained logical preview focus, bounded stream parsing in browser/CLI/
export, and source ownership through export retirement. The common gallery check
repair passes 21 native assertions. BMT's submitted decoded end-of-stream fix is
merged into Shared and passes the existing native playback lifecycle probe; its
scaling contribution is now integrated at the checkpoint above. Gen4 passes 64 focused/corpus checks and
34 final fixture/CLI checks; current consumer GUI validation is recorded in
[WORKING-STATE.md](../WORKING-STATE.md). Interactive acceptance and the broader
application gates remain open.

AWE `d91d829` retains Shared `95852ac3` and adopts shared search/filter controls
for Scenes and both Scripts lists. Visibility preserves logical preview focus,
map/layer state and dialogue; reference navigation reveals hidden targets and
exports retain the complete catalog. Portable Scripts discovery, CLI and dialogue
resolution now share bounded table decoding with same-pass original-byte hashing.
Six Scenes and 30 Scripts checks pass; both Windows GUI builds retain the existing
13 warnings. Interactive acceptance remains open. [WORKING-STATE.md](../WORKING-STATE.md)
records exact source and receipts; Gen4 subsequently advances in the checkpoint above.

AWE `a80be03` pins Shared `95852ac3` for Levels search and checkbox category
filters. The shared toolbar now supports lists without a thumbnail selector;
AWE retains logical preview selection independently of filtered rows and moves
catalog discovery into its portable adapter. Six focused tests and both locked
portable/Windows GUI builds pass. Interactive acceptance remains open; exact
source, diagnostics and next Scenes adoption are in [WORKING-STATE.md](../WORKING-STATE.md).

AWE `a2e23d8` pins Shared `45a2483` for cached hierarchical Models filtering.
Shared owns search/ancestor/expansion projection; the local row-to-tile collection
mirror is removed and container expansion retains preview focus. AWE canvas export
also uses bounded source ranges and common cancellable PNG publication. Focused
checks pass 44 Shared / 21 AWE; the final Windows GUI build restores the existing
13-warning baseline. Native interaction and broader gates remain open. See
[WORKING-STATE.md](../WORKING-STATE.md) for exact commits and acceptance boundaries.

AWE `2abca4c` pins Shared `2362b49` for native standalone billboard/flipbook
previews and thumbnails. Shared adds conservative selected effect bounds while
preserving ordinary-world framing; all flipbook frames contribute and sky stays
excluded. Preview cache identity changes. Focused checks pass 41 Shared / 95 AWE;
the final Windows GUI build and five native consumer CLI captures pass. Existing
CLI camera composition stays intact. Interactive preview/thumbnail lifecycle and
wider fidelity gates remain open; [WORKING-STATE.md](../WORKING-STATE.md) records
exact source boundaries, initial fixture corrections and retained receipts.

AWE `9526033` pins Shared `c691930` for persistent per-channel waveforms in
Audio, Archive and dialogue previews. Shared reuses one bounded storage engine
for thumbnails and waveform envelopes, preserving the existing thumbnail format.
Content/decoder/options identity is resolved after native playback admission;
hits avoid PCM decoding and only successfully retired scans become persistent.
Shared passes 154 affected cases (four filesystem-link privilege skips); AWE
passes all 75 affected cases. Portable and exact Windows GUI builds pass (13 existing GUI warnings). Native interaction and other consumer/platform gates remain open.
See [WORKING-STATE.md](../WORKING-STATE.md) for the source and acceptance boundary.

Shared `a99f403` adds optional native grouped-gallery bank checks; AWE `f2e6f05`
adopts them for independent Audio checked export through the existing shared
recursive selection rules. Focused Shared/AWE checks pass 24/25 and the exact
consumer Windows build passes. Native interaction and broader migration gates
remain open; [WORKING-STATE.md](../WORKING-STATE.md) records the evidence boundary.

Shared `20e4e2c` adds actual thumbnail-cache statistics, any-thread pressure
trimming and configurable per-source memory limits. Current and retiring caches
share observed residency; completed lifetimes retain counters without keeping
source decoders. Focused checks and both real WinUI probes pass. BMT owns the
requested gallery/diagnostics adoption; application pins remain unchanged.
[WORKING-STATE.md](../WORKING-STATE.md) records the exact evidence and open gates.

AWE `22c8418` pins Shared `c2bb244` for native normal maps without authored
tangents. Shared implements guarded derivative bases with independent normal UVs;
authored skin/morph bases and original exports remain intact. The focused native
suite passes 65 checks, the mounted GPU probe passes 23 captures, and AWE's locked
Windows build plus actual native CLI captures pass. Fourteen consumer checks pass
at `ff921ff`; final test-only cleanup at `22c8418` passes its four affected
cases and restores the prior 24-warning portable build baseline. This closes one native material admission gap, not AWE's complete
renderer migration. Manual GUI, broader corpus/platform fidelity and remaining
M1–M6/TB1–TB6 gates remain. Exact source and payload boundaries are in
[WORKING-STATE.md](../WORKING-STATE.md).

Shared `fd4fc9a` implements owning decoded-media contracts, serialized bounded
samples, PCM indexed seeking and a common MediaStreamSource bridge into the
existing native player. Native commands retain intent across asynchronous seeks;
discarded sample tracking retires by source generation. Portable checks pass 51/84
at their recorded checkpoints, and the current Windows gallery build plus two
identical-payload native runs pass all 11 scoped cases. That checkpoint did not change application adapters or
pins; AWE adoption is recorded above. Codec, rendered-pixel/A-V, native-failure and release gates
remain open; [WORKING-STATE.md](../WORKING-STATE.md) records source and memory limits.

AWE `b14436e` retains Shared `bdb9cd8` and completes the bounded image-source
increment: directory/header probes skip whole-container and palette buffering;
preview/thumbnail/scene reads share retained handles and bounded cursors. Textures
uses Shared owned preparation to retire stale results. Export jobs own their handle
cache and use cancellable shared PNG publication. Thumbnail hashing/decoding shares
one capped leaf copy, with streamed fallback for oversized inputs. Feature checks
pass 118/118 with corpus enabled; final test cleanup passes 76/76. Portable and
Windows GUI Release builds pass with 24/13 existing warnings. Actual desktop
lifecycle checks and unopened multi-container input snapshots remain acceptance
work; no complete application migration is claimed. See
[WORKING-STATE.md](../WORKING-STATE.md) for commits, files, receipts and limits.

AWE `bea228f` / Shared `bdb9cd8` adopts bounded CLI carving and streamed merged
TSV. Recovered ranges use registered processing plus shared raw/PNG publication;
access-denied item outputs are reported without preventing later successes. TSV
uses one table enumeration and the common serializer, retaining formatting and
completed independent outputs. Shared PNG removes its duplicate publication code.
Seven shared checks and 93 AWE checks, including the corpus, pass; source/build
receipts are in [WORKING-STATE.md](../WORKING-STATE.md). Image catalog/container
cache buffering and remaining application gates stay open.

AWE `3e4d13f` / Shared `3a69e17` moves explicit Audio recovery to bounded stream
reads. Shared owns the extracted binary reader and nested payload ranges; AWE's
OMT/WAVE/canvas/shape parsers use it without a duplicate application reader.
Mixed-asset extents, occurrence identities, duplicates, silence, metadata and source
lifetime remain intact. All 124 affected checks pass with the corpus enabled;
36 checks affected by final analyzer cleanup pass again. See
[WORKING-STATE.md](../WORKING-STATE.md) for source/build receipts. CLI carving and merged TSV buffering are addressed
by the checkpoint above.

AWE `544479b` / Shared `d6d9a22` adopts shared generated-stream publication for
script/table exports. Table JSON and plain text stream incrementally; GAM output
retains only one temporary entity tree. Cancellation/failure preserves existing
output, and GUI/CLI formatting and fields remain compatible. Shared has one
staging/publication implementation for copied and generated content. Current
build/test evidence and explicit skips are in [WORKING-STATE.md](../WORKING-STATE.md).
Audio recovery, CLI carving and merged TSV now use the later streamed paths above.

AWE `0f91361`, retaining Shared `2460226`, routes compatible composed rigid worlds
and explicitly verified Granny bind projections through the shared writer. Raw
native matrices/limitations, complete file influences, morphs, instances and
projection provenance remain intact. Its 314 affected tests and both Release builds
pass; receipts are in [the working state](../WORKING-STATE.md). This adds
application interpretation adapters, not another shared writer or consumer pin.

AWE `e9b7d09`, retaining Shared `2460226`, also prepares incomplete skin/morph
attributes for the shared writer without weakening native validation or mutating
sources. Complete available influences and original-index provenance survive
combined geometry recovery. All 295 affected tests and both Release builds pass.
Remaining specialized writer policies and rendered acceptance are still open.
Shared `fb24416` adds default-one emissive strength, finite/nonnegative validation,
GLB extension round-trip and material-copy retention. Shared `8832624` also renders
that strength through the native Lambert/PBR paths. Its 49 admission tests and
16 native pixel cases pass, with portable and native gallery Release builds.
The viewport remains SDR; consumer adoption, HDR output and game-specific lighting
parity remain separate. Exact source and evidence are in
[the working state](../WORKING-STATE.md).

AWE `177cf7b`, retaining Shared `2460226`, also uses the shared writer for eligible
retained-browser skin projections. The adapter retains palette-specific legacy
weights and rigid/skinned morph distinctions; native and file data remain complete.
All 286 affected tests and portable/Windows GUI Release builds pass; evidence is
in [the active-work record](../WORKING-STATE.md). Specialized writer retirement
remains unfinished.

AWE `aeada2b`, retaining Shared `2460226`, adapts supported recovered geometry and
duplicate animation labels to the shared GLB writer. Application adapters retain
triangle/vertex provenance and browser/CLI name policies; native files retain
full bindings and independent clip indices. All 277 affected consumer tests and
portable/Windows GUI Release builds pass. This added no Shared writer or API.
Incomplete attributes remained a gap at that checkpoint and are addressed above;
unadapted producers and specialized compatibility still retain application code.
Writer retirement is unfinished. Final build evidence is in
[the active-work record](../WORKING-STATE.md).

Shared `2460226` implements per-clip post-TRS affine bases, bounded pose evaluation,
layer composition and exact versioned GLB round-trip. AWE `7418641` adopts these
for GR2 root/model placement while retaining browser/CLI compatibility projection
and failure behavior. Static placement shear, sparse root records and matching
singular placements are supported; unsolvable corrections remain explicit gaps.
Core and Media focused checks pass (105 and 141). Final consumer verification is
tracked in [the active-work record](../WORKING-STATE.md). This extends the existing
scene pipeline and does not replace another application's pin or renderer.

AWE `28ce578`, retaining Shared `21a4de7`, moves Granny bone-bind approximation
out of canonical reader output. Native preparation/files now receive original
bone matrices and inverse binds through existing Shared contracts. Browser/CLI
compatibility remains an explicit application adapter with source provenance;
singular original binds remain explicitly unsupported natively. GR2 placement/root
animation was a gap at that checkpoint and is addressed above. The 240 affected
consumer checks passed. Reader-specific policies
remain application-owned; no parallel shared writer was introduced. Corpus and
rendered acceptance and remaining writer retirement are tracked in the
[application checklist](application-migration-workflows.md).

AWE `fac321b`, retaining Shared `21a4de7`, adopts the existing native rest-matrix
writer/importer for generated prepared files, including singular/sheared transforms,
complete skins and matrix animation. Its implicit export scene adapter also
restores legacy rigid source-order roots and skinned topological roots. The 168
affected consumer checks pass. Reader integration was still open at that
checkpoint; the current increment above preserves original bone binds.

Shared `21a4de7` supplies cancellable last-key ordering with owned read-only
indices. AWE `ab823a2` uses it for standard animation export, merging repeated
node/component tracks with its existing paired-prefix and final-authored-value
policies before strict Shared validation. Complete skin bindings, source arrays,
clip duration, quaternion values and matrix semantics remain intact. The 53
Shared and 144 affected consumer checks pass. Other writer compatibility policies
and broader acceptance remain open in the [application checklist](application-migration-workflows.md).

AWE `75d9e97` adopts Shared export for multiple source scenes through an
export-only ordered-union adapter. First-visit parent selection preserves legacy
placement/sky behavior, while exact source indices keep skins, matrix targets and
metadata stable. Original scene labels/root lists and changed child edges remain
in versioned metadata. Native source adaptation retains authored scenes. The
133 affected consumer checks pass, including complete ten-influence matrix skins
whose mesh and skeleton begin in separate scenes. Shared source remains `3820322`;
consumer evidence and remaining writer work are in the
[application checklist](application-migration-workflows.md).

AWE `17fe1d1` adopts complete skin bindings for generated GUI exports using the
existing Shared writer at `3820322`. Presentation material intent and browser
compatibility are separate choices; additive art and original GLB bytes remain
unchanged. Ordinary inputs reuse their cache, while extended bindings retain at
most one separate successful file representation. The existing operation handles
selected and deferred GUI requests. The 113 focused consumer checks pass, including
native reopening, independent deformation expectations and cache/cancellation
behavior. Remaining incompatible source combinations report failure rather than
silently discarding weights. Scene union remained local at that checkpoint;
other writer retirement work remains open in the [application checklist](application-migration-workflows.md).

Shared `3820322` adds explicit matrix-sidecar interchange using the existing
matrix writer. Standard bind geometry remains available without reading extras;
complete matrix playback uses the embedded versioned protocol. Strict interchange
and nonportable rest rejection remain unchanged. AWE `6f8835e` adopts it for
supported Granny document disk exports with legacy aliases and additive-artwork
preparation. Its disk path also retains all skin-influence sets, including sets
beyond the first two. Prepared GUI exports retained their byte policy at that
checkpoint. Shared's 98 and AWE's 130 focused checks
pass; consumer build and remaining compatibility details are in the
[application checklist](application-migration-workflows.md).

AWE `ce232bb`, retaining Shared `0958895`, routes supported Granny matrix
animation previews through the shared scene writer. Its compatibility metadata
adapter references the same binary accessors and explicit standard animation
indices; native reopening verifies both protocols and retains canonical source
clip order without duplicate tracks or key-buffer copies. Matrix-only clips
preceding mixed clips, next-knot/extrapolation behavior and contradictory aliases
have focused consumer coverage. The disk path remained local at that checkpoint;
unsupported rest matrices and other compatibility cases still prevent full writer retirement.

Shared `0958895` adds reusable additive-interchange preparation: it appends
brightness-as-alpha artwork, preserves authored mip levels and all other material
bindings, and leaves source and preview artwork unchanged. AWE `8de7319` uses
Shared for ASE/OMT/Granny sky, billboard and flipbook exports, including skinned
effects. Its small metadata adapter retains the older viewer's aliases; native
import rejects conflicting declarations and keeps canonical fields omitted by
partial aliases. This extends actual shared writer adoption without duplicating
geometry or animation encoding. At that checkpoint, matrix protocols, multiple
source scenes and the other compatibility cases retained the application writer. Focused
consumer acceptance is recorded in the [application checklist](application-migration-workflows.md).

Shared `0891fcf` owns AWE's position-grouped GLB normal smoothing, including its
quantization, duplicate-vertex weighting, opposing-normal threshold and accessor
bounds maintenance. AWE `3ad5f84` removes the application copy and uses the shared
scene writer for ordinary single-scene OMT and Granny geometry and standard
animation, in addition to ASE. Application admission retains the compatibility
writer at that checkpoint for effects, native matrices, extra skin-influence sets, multiple scenes,
repeated animation keys and damaged-triangle recovery. This is incremental
consumer adoption; complete legacy-writer retirement remains outstanding. The
owned smoothing extraction uses 0BSD with scoped provenance and retains
SharpGLTF's separate obligations. Consumer verification is recorded in the
[application checklist](application-migration-workflows.md).

Shared `8babd80` imports its own version-one node/material presentation,
rest-matrix, matrix-animation and presentation-clock metadata. This complements
standard glTF parsing inside Media, preserves original clip slots independently
of duplicate names, and supplies Core's existing exact scene contracts to the
native renderer. Allocation/collection budgets and cancellation cover the new
protocols; malformed references and unsupported policies remain explicit failures.
The 115 affected shared checks pass at production-equivalent `36362ca`; the final
commit only hoists test constants and builds without new diagnostics. AWE
`c3a8aa5` pins this implementation; consumer acceptance is recorded in the
[application checklist](application-migration-workflows.md).

AWE's earlier legacy GLB adapter at `d1c5a61` retained Shared pin `2cdca43`. Shared remains
the owner of standard GLB import, immutable scene contracts, pose evaluation and
native rendering. The application restores its older `sky`, `billboard`,
`flipbook`, additive `blend` and `aweMatrixAnimations` metadata after import.
Matrix keys retain complete affine values and original clip/node identities,
with a bounded 128 MiB additional decode budget. Original source bytes remain
unchanged for export. This is an application format adapter, not another renderer
or animation clock. The separate shared `multitool*` protocol import is now
implemented above; retirement of AWE's legacy writer remains outstanding. Consumer verification
is recorded in the [application checklist](application-migration-workflows.md).

AWE `ee340bd` adopts existing Shared `2cdca43` operation and I/O implementations
for legacy archive extraction: `SequentialOperation` retains source order,
`StagedStreamExport` stages bounded copies with explicit overwrite policy, and
`ReadOnlyFileRangeStream` serves OMT payloads without whole-container allocation.
Cabinet format parsing and its independently owned streaming DEFLATE-block adapter
remain in AWE. The same decoder supplies browser previews, thumbnails and shared
original-asset exports; callers that explicitly request a byte array delegate to
that decoder. This removes duplicated publication and buffering behavior without
adding another shared scheduling or export framework. Browser and legacy CLI
collision policies remain explicit and distinct. Consumer verification is recorded
in the [application checklist](application-migration-workflows.md).

## Use platform controls before adding custom behavior

The shared GUI composes and configures WinUI's existing controls. Shared ownership
does not require replacing the platform's implementations. Prefer the stock control,
then its public configuration and styling APIs, and add application behavior only
where a verified requirement remains unmet.

Native audio/video presentation uses `MediaPlayerElement` with
`AreTransportControlsEnabled` and `MediaTransportControls`. WinUI supplies transport,
seeking, volume, resizing behavior and system media integration. The shared layer
owns source/lease lifetime, decoder adapters and game-specific commands. Microsoft's
[media guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/media-playback)
and [customization guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/custom-transport-controls)
favor the built-in implementation for ordinary playback. Copying its template also
creates an obligation to maintain that copy when WinUI changes.

The initial custom `PlaybackTransport` extraction is preserved in Git history.
`NativeMediaPreview` composes the stock controls for AWT Audio/Archive/Scripts,
Bethesda asset/dialogue audio, NMT audio/video and OTV WAV. AWT and Bethesda audio use the shared `NativeMediaSession` for native
player, prepared-file and source-lease ownership. OTV's existing MCI sequencer uses
the narrowly named `ExternalPlaybackTransport` compatibility path. All four have
accepted consumer increments. Remaining application media callers and bounded
source decoding still require separate migration gates.

The same review applies to shell/navigation, command bars, flyouts, trees, galleries,
scrolling, settings, progress and diagnostics. Custom parsing, source ownership,
pixel inspection, scene rendering and game-domain resolution remain legitimate
shared responsibilities where platform controls do not implement those behaviors.

The same native requirement applies inside preview panes. Models, maps, characters,
inspection, scripts and dialogue must not use an embedded browser as the common
GUI implementation. The [native viewer migration](native-viewer-migration.md)
replaces the earlier AWT/NMT WebView consolidation target with shared native
rendering based on Bethesda's existing Direct3D 12 and Win2D machinery. Existing
browser renderers remain temporary application compatibility paths until their
native replacements preserve the supported behavior. Their pending extraction is
isolated and is not being adopted. Portable scene and processing contracts remain
independent of any Windows or GPU implementation.

## Source builds during migration

During migration, each application owns a Git submodule at `shared/Multitool.Shared`, pinned by its
gitlink. Its projects reference Core, Media and, for Windows targets, WinUI directly.
Portable builds must not acquire a WinUI or GPU dependency. No sibling checkout or
private shared-package feed is part of these migration builds.

All applications must converge on the latest canonical Shared implementation through
reviewed gitlink updates; consumer-specific backport lines are temporary migration
history. Once complete adoption is stable, versioned NuGet packages replace submodule
consumption. Package creation and publication remain separately authorized operations.

`build/Multitool.Dependencies.props` is the authority for common production package
versions and is imported by consumer central dependency files before restore.
Compiler/build-tool, analyzer, test-framework and game-library compatibility
versions remain explicitly application-owned. Consumer lock files remain tracked.
Source changes require a shared commit and a reviewed consumer gitlink update;
existing immutable NuGet packages remain historical artifacts.

Consumer project references explicitly set the shared project's target framework
and clear executable-only build properties through `AdditionalProperties`, as
well as removing inherited properties for ordinary project-reference builds.
Some Windows MSIX resource targets invoke raw project references without the
normal negotiated target-framework metadata. AWT therefore keeps its 26100
application target while its shared WinUI reference explicitly selects 19041;
Core and Media select portable `net10.0`. Runtime identifiers, self-contained
publishing and single-file publishing remain properties of the executable.
The AWT build with this boundary passed with no warnings or errors; clean
recursive build and publish gates remain separate acceptance requirements.

The shared remote is `https://github.com/slfx77/Multitool.Shared.git`, currently
private. An authenticated recursive BMT checkout has resolved the recorded pin
from that remote; anonymous access remains unavailable. AWT and OTV also have
committed pin checkpoints, with full clean-build/publish gates still pending.
See [verification](verification.md) and the [handoff reconciliation](handoff-reconciliation-2026-09-12.md)
for the distinction between committed pins and tested application working trees.

## Component acceptance ledger

The authored-mip increment is Shared `2cdca43` / AWE `096bf54` (portable
checks at `cb8875d`; the followup forwards the same token in Windows capture).
Granny Raw/S3TC levels now reach immutable shared scene images, native upload and
GLB DDS alternatives with exact PNG fallbacks. Partial authored chains stay partial;
color/data views share their authored pixels and one native resource. Existing
base PNG extraction and nonmipped atlas defaults remain. Preview, export and
capture cancellation reach embedded decoding; the thumbnail recipe invalidates
previous appearances. Core 32, Media 46 and native 34 focused checks pass. AWE
passes 25 checks with three existing explicit corpus-loader skips. Seven analytic
GPU cases pass with completed fences, normal process exit and zero retained leases.
Final Windows `AuthoredMipGuiBuild02` passes with 13 existing warnings and
zero errors. Actual `AuthoredMipModelsGui01` and screenshot inspection pass on
that payload: the authored purple mip is visible, exact request/selection/camera
survive Settings, and normal shutdown leaves zero graphics leases with no owner
cleanup failures. This is decoded
mip preservation with synthetic reflected-reader and GPU evidence; original block
compression and a verified private multi-mip Granny fixture remain outstanding.
The [current work record](../WORKING-STATE.md) identifies exact checkouts and files.

The completed specular-color increment is Shared `60772b5` / AWE `d1d489d`;
its verified Windows payload is `14a53cc` (the followup changes only a test
assertion). The existing normalized material, GLB import/export and native renderer
now retain authored RGB factors and independent color/strength textures, UV sets
and samplers. Core 58, Media 74, native 46 and AWE eight focused checks pass.
Fourteen analytic GPU cases and the Release builds pass. Actual
`SpecularColorModelsGui03` and visual inspection show the colored native surface,
retained selection/camera through Settings and clean retirement. The first two
captures were inconclusive because the synthetic surface matched the background;
a node rotation toward the light makes the same material visible. Game-specific
lighting policies, compressed DDS/block adapters and remaining AWE gates stay open. See the
[exact sources, fixes and acceptance scope](../WORKING-STATE.md).

The completed Scenes/Gen4 summary increment is AWE `892527e` / Shared `2c040e6`.
`DocumentSection` now carries immutable plain text lines under the existing
aggregate row budget. Native projection shares localization and renders lines
without fabricated property labels. AWE's portable scene/grid adapters preserve
missing-art limits, partial-read notes, map identity, collision facts and markers.
Twenty-two Core and sixteen AWE checks, Release builds and scoped actual
Scenes/Gen4 interaction/visual inspection pass. Existing picking, control identity,
zoom, language changes and source clearing are retained. The old application fact
builder is removed. The subsequent material-fidelity work is recorded above.
Broader migration/release gates remain open;
see the [exact checkpoints and fixture scope](../WORKING-STATE.md).

The preceding Textures detail increment is AWE `c8db7ce` / unchanged Shared `44751df`.
It reuses the existing structured view and document contracts; no Shared code
changes are needed. Eleven checks, both builds and actual loose alpha-TGA
interaction/visual inspection pass; OMT facts have portable coverage only.
Broader fidelity, operations and release gates
remain open; see the [files and exact acceptance scope](../WORKING-STATE.md).

The completed Audio details increment is AWE `6d4e5cb` / Shared `44751df`. Shared's
`DocumentSection` and native structured view retain named metadata groups within
the existing aggregate row budget. AWE's `AudioDetailsPresentation` replaces local
fact controls while retaining loops, cue labels, credits, notes and exact source
occurrences. Raw metadata remains invariant; display expressions localize without
replacing playback. Unknown duration is explicit while valid zero is retained.
The locked Core build and 19 checks pass. Final AWE portable build/tests at
`6d4e5cb` pass: 26 existing warnings, zero errors and 25 checks without skips.
That commit changes only a test array; the GUI payload remains `cb99206`, whose
build passes with 13 existing warnings and zero errors. Actual `AudioDetailsGui02`
and visual inspection verify sections, raw metadata, cue names, live pseudo
localization including later-realized content, retained source/selection/control
identities, playback through Details/Export and inspector collapse, and Settings
stop/reset. The helper receipt retains a failure from expecting zero rows after
refresh; manual review of saved UIA data verifies the retained empty-state title
and absence of old properties/sections. The application exits with code zero; all prepared files and
directories are removed. The subsequent Textures adoption is recorded above;
broader fidelity, operations and release gates stay open.

The completed bounded Audio increment is AWE `058e209` / Shared `30720e6`. AWE's registered
`AudioPreviewOperation` and `AudioPreviewSelection` retain exact prepared source
bytes and metadata; `AudioTab` reuses the original file across loop toggles.
`WaveLoopRenderer.WriteAsync` uses bounded reads and sequential output. Shared's
`PreparedMediaFile` producer enforces length/cancellation and cleanup, while file
leases retain selections through native playback and independent waveform reads.
The existing byte-returning loop API remains; this change targets Audio playback.

Shared's Release build and 40 focused checks pass at `30720e6`. The initial AWE
run at `cf80ce6` had 56 passes, six new test-fake failures and three explicit skips.
The test-only correction at `b2c94ac` leaves production unchanged; its portable
build passes with 26 existing warnings and zero errors, and 62 checks pass with
three existing explicit skips. `058e209` only removes two unnecessary GUI null
annotations; final `AudioBoundedGuiBuild02` passes with 13 existing warnings,
zero errors and no new diagnostics. `AudioPreviewGui03` passes on the final build:
original/306-second loop playback and seeking, unchanged original bytes through
loop toggles, derived-file retirement, Settings stop/reset with retained controls,
and source refresh to a distinct stereo sound. Exit is zero and all three observed
prepared files/directories are removed. This is scoped UIA/file-lifetime evidence;
waveform pixels were not reviewed. Next are remaining AWE details/localization,
fidelity and operations; broader migration and release gates remain open.

The preceding mip-filtering batch is AWE `b9a4401` / Shared `39ffb34`. Shared preserves
all four authored glTF mip minification modes and independent magnification.
Bounded, cancellable RGBA generation weights odd edges and filters sRGB color in
linear light, with linear data/alpha. Color/data uses share the CPU base but retain
separate lower chains within native budgets. Existing `Automatic`, `Nearest` and
`Linear` remain at mip 0, preserving AWE's atlas behavior. Original compressed DDS
mip adapters, colored specular and game extensions remain open.

Sixteen Core checks pass at `48ae646`; 82 Media and 39 native checks pass at
`b8f94d1`. Nine initial Media failures were malformed new PNG fixtures and pass
after encoder correction. At the built `b8f94d1` Gallery, `MaterialMipPixels01`
passes 18 GPU cases with distinct fractional-LOD colors, and
`MaterialMipUvRegression01` passes 19 previous UV cases. That build has five
existing warnings and two new warnings, fixed by the private type/static-helper
cleanup in `39ffb34`. Final AWE `MaterialMipGuiBuild01` passes at `b9a4401` /
`39ffb34` with 39 existing warnings and zero errors. The portable AWE build passes
with 26 existing warnings and zero errors; its five GLB preparation tests pass.
`MaterialMipModelsGui01` passes actual Models presentation, cached thumbnails,
mode/search and camera retention, Settings stop/reset and return, and preference
restoration. The inspected window shows the filtered surface and native controls.
Exit is zero, graphics leases return to zero and owner cleanup has no failures.
Broader rendering and release acceptance remain open.

The preceding material-coordinate batch is AWE `895b227` / Shared `9ede5ed`.
Shared preserves consecutive additional UV sets and each of the six material
bindings through GLB import/export and native rendering. Missing selected sets
are rejected; authored tangents remain intact without new tangent generation.
Twenty-five Core checks pass at `84b6694`; 63 Media and 39 native checks pass at
`9ede5ed`. The Gallery Release build and 19 GPU capture expectations pass,
including independent slot selection and mixed base-UV0/emissive-UV2 sampling,
with zero retained leases and exit zero. The first Media run's seven failures
were a malformed new PNG fixture, corrected using `PngExporter`. Native vertex
storage increases from 72 to 112 bytes per vertex in each pose bank within existing budgets.
The Gallery and actual AWE Windows Release builds pass with five and 39 existing
warnings respectively, zero errors and no changed-file diagnostic. The portable
AWE build passes with 26 existing warnings and zero errors, and its five GLB
preparation tests pass. `MaterialUvModelsGui02` passes actual Models presentation,
thumbnail generation, mode/search and camera retention, Settings stop/reset,
preference restoration and zero-exit shutdown with no graphics leases or cleanup
failures remaining. Its inspected capture shows the mixed-UV surface. GUI01's
default camera viewed the back of the single-sided fixture; GUI02 selects the
existing Back view on the same source and binary. Broader game adapters, rendering
and release acceptance remain open.

The preceding OMT metadata batch is AWE `6c41fc1` / Shared `9376195`.
Models discovery/container expansion and the `omt` CLI now reuse the existing
stream directory reader; the CLI reads only eight additional bytes for the
version. Ten focused checks pass without skips. Portable and GUI builds pass
with 26 and 13 existing warnings respectively, zero errors and no diagnostic in
the changed files. `OmtMetadataCli01` compares the actual built CLI with the
preceding `59d7bfa` build: all 100 retail Jimmy archives return zero with identical
stdout/stderr, retaining 2,155 shapes, 2,183 materials, 1,614 canvases and 875 waves.
`OmtMetadataGui02` passes actual Models interaction and exits zero: `doors.omt`
lists 15 shapes, expands and selects `door` / chunk 0 with the native viewport,
camera/capture controls and inspector identity available. The inspected capture
shows the textured door and readable controls; preferences are restored.
Remaining full-payload decoding, native-viewer fidelity and operations stay on
the AWE checklist; the single timing observation is not a benchmark.

The preceding dialogue-audio batch is AWE `59d7bfa` / Shared `9376195`.
Discovery uses a reused 64 KiB hash buffer. GUI and CLI share the registered
preparation/export operation and Shared's existing verified staged writer;
Scripts waveform cursors read the owned preview snapshot. Legacy `ReadAudio`
still materializes bytes but has no production callers.
Thirty-eight Shared checks pass at `97f6f4b`; 21 AWE checks pass at `41f9b3e` /
`9376195`, including unchanged 99-table LCP coverage/hashes and bounded 4 MiB
voice-discovery allocation. Later changes only rename a test type and adapt CLI
cleanup. Final `DialogueStreamGuiBuild01` passes with 13 existing warnings and
zero errors. `DialogueStreamingGui01/02` pass Scripts automation/lifecycle checks:
voice match, reported waveform readiness, seeking/native clock, Settings stop/reset,
retained preview/selection and refresh retirement; both exit zero.
`DialogueStreamCli01` exports the verified BM_Front row-1 voice (98,720 bytes,
original SHA-256), then refuses overwrite with exit 1 and unchanged output.
`DialogueStreamingGui05` passes the scoped lifecycle checks and exits zero on the
same build. Inspected GUI04/05 captures show native Settings, the matched mono
waveform, seek marker, timestamps and rounded transport below the waveform.
Ordinary mouse input restored captures after 1,181 seconds of desktop inactivity
against a 300-second display timeout; no application rendering patch was needed.
GUI04's remaining helper failure was an offscreen read-only status lookup; input
actions still require visible owned controls. The Scripts visual gap is closed
in GUI05's `visual-review.json`. Broader dialogue, scene fidelity, TB4, platform
and release gates remain open.

The preceding selector-caption batch is AWE `0ad2ed3` / Shared `90fbeca`.
Shared `ComboBoxCaption` and `LocalizationController.BindChoice` serve Settings,
scene map/camera choices and AWE's Levels story choices. They retain the original
caption element when native ComboBox moves it into the closed display.
Locked Windows Release build `NativeChoiceGuiBuild02` passes with 39 existing
warnings and zero errors. `NativeChoiceLevelsGui07` passes at those exact commits:
inspected map/scene screenshots show localized closed 2D/3D and Orbit captions,
popup choices are localized, and selection identities, map properties/scroll,
focus and source retirement remain correct. Exit is zero with no graphics leases
or window failures. The earlier GUI05 screenshot caught the real camera-caption
defect; other failed helper probes do not establish application failures.
Continue the existing AWE Levels/domain/operation checklist; broader rendering,
TB4 and release readiness remain open.

The preceding map-inspector increment is AWE `7cd6d83` / Shared `99ec7ec`.
`MapInspectionPanel` now uses one retained `StructuredDetailsView` with virtualized
property rows inside a fixed 160-DIP inspector. `MapPreviewControl` retains source
cancellation, activation and disposal; game providers and selection ownership are
unchanged. The portable adapter preserves exact target/domain identity and copied
raw properties. Caption refresh for the same occurrence retains native containers
and scrolling. Twenty-six focused `MapInspectionDetails`,
`ScenePlanMapPresentation` and `MapFocusCamera` checks pass at Shared `0372418`;
The final pin adds an empty-state guard and private collection-type cleanup.
Windows Release build `MapDetailsGuiBuild02` and actual Levels interaction
`MapDetailsLevelsGui03` pass at the final commits: localized properties retain
native rows and a 34-pixel scroll offset, 2D/3D selection/focus survive navigation,
and recomposition clears stale targets. The inspected window screenshot shows the
native untextured map, highlight and bounded rounded inspector. Clean shutdown
releases graphics/window owners and the original language is restored. Its screenshot
identified the closed 2D/3D caption defect addressed by the current selector batch.
Complete maps, rendering fidelity and TB4 remain open.

The preceding Models details increment is AWE `d2282be` / Shared `339bfeb`.
AWE adopts the native `StructuredDetailsView` through the portable
`ModelDetailsPresentation` adapter, retaining model facts, selected animation and
verified registration evidence. Animation and collision options remain beside the
workflow. Shared `CharacterLabel` supplies verified native-ID fallbacks without
invented names; tile labels and detail notes use live localization. Fourteen Shared
and 27 affected AWE checks pass. The final Windows Release build and actual Models
interaction pass at `d2282be`: the native inspector retains its instance, source
facts and raw actor identifier while captions switch to pseudo-localization.
Selection/camera survive mode, search and Settings navigation; leaving stops/resets
animation, and shutdown releases graphics/window owners. Original language, mode
and query are restored. `ModelDetailsGuiBuild02` reports 13 existing warnings,
zero errors; `ModelDetailsFinalGui01` passes at the final committed payload.
Broader character/equipment integration and full TB4 remain open; other consumer
pins have not advanced.

The preceding portrait increment is AWE `c361318` / Shared `c333181`. Verified
Jimmy/Cindy idle registrations and authored facial anatomy feed the existing native
thumbnail/cache implementation. The initial candidate passed interaction checks
but failed cached-pixel crop acceptance. The correction measures indexed geometry
in the camera orientation and frames the face/head and shoulders; long hair remains
rendered without determining the crop. Twenty-eight Shared and seven affected AWE
checks pass. The Windows build and actual Models interaction pass for both fixtures;
new 96x96 cache pixels show readable face/upper-body portraits. Source selection,
camera, original mode/query and clean shutdown are retained. Broader actor,
equipment and TB4 coverage remain open; other consumer pins have not advanced.
Exact checkpoints and the initial failure are recorded in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE increment: Shared `90c7028` prepares normalized scene normals while
preserving valid values and render-vertex seams; zero directions use incident
triangle areas, with invalid geometry/cancellation rejected before publication.
AWE `fc21418` adopts it and explicit Granny 1 clip binding in Models and the CLI,
using the existing shared evaluator, native presenter and capture backend.
Authored identity/hierarchy checks preserve model skins, absolute source tracks
and provenance. Twenty-one shared and 36 affected application checks pass; the
Windows build, actual Cindy playback/lifecycle and native Jimmy/Cindy posed
captures pass. Automatic portraits and proprietary runtime interpolation remain
unfinished. Exact portable/GUI source boundaries are in WORKING-STATE.md.

The previous increment, Shared `9a59461` / AWE `52e15df`, routes prepared model
textures through the same registered GUI/CLI operation and staged PNG publisher.
The GUI reuses the shared model job presenter; its separate texture-writing loop
is removed. Five PNG tests, 26 application operation/CLI checks and the four
affected tests after warning cleanup pass. The Windows build and actual native
GR2 texture export pass with retained source naming, selection/camera and clean
shutdown. This does not establish remaining actor or rendered-material fidelity.

The previous increment, Shared `a4c7099` / AWE `653d2e1`, connects selected/batch
model exports and existing CLI commands to the registered model operation and
the same atomic GLB publisher. The actual GUI uses Shared's job presenter,
preserves direct GLB bytes and passes selection/camera and shutdown checks.
Focused output, cancellation, partial-failure and CLI tests pass. Granny 1
self-contained animation now resolves explicit file-local object references;
the latest increment adds explicit separate-file binding, while TB4 portraits
remain unfinished. Exact source and
test boundaries are recorded in WORKING-STATE.md. These operation increments do
not complete the remaining material, animation and domain adapter work.

The preceding increment, Shared `bd40618` / AWE `aaeec55`, carries source-content
diagnostics through the existing scene/presenter and bounded thumbnail pipeline.
Native InfoBar and accessible tooltip messages retain live localization and
existing source ownership; an unsupported texture remains an explicit fidelity
gap. Fifteen shared and 19 application checks pass, one explicit corpus test is
skipped. The final pin pair, Shared `818743e` / AWE `639a893`, also fixes a touched
thumbnail cleanup wait and passes the Windows build and actual Granny warning,
existing cache metadata, selection/camera retention and Settings/shutdown checks.
See WORKING-STATE.md for files and current validation; this does not complete
window-pixel acceptance, texture decoding or TB4 portraits.

The [application migration workflows](application-migration-workflows.md) assign
consumer adoption and verification separately for all four applications. Their
checklists distinguish shared implementation, application adoption and integration
into the original working repository.

| Component | Current boundary | Required completion evidence |
| --- | --- | --- |
| Submodule source builds | Application workspaces retain source integration; BMT has authenticated recursive-checkout evidence on its migration branch, AWT/OTV have committed pin checkpoints, and NMT's older `cd274212` pin remains staged while its submodule worktree is at `276b1643` | Clean committed-source builds/publishes at each current pin; anonymous remote availability remains a separate publication operation |
| AWT-derived shell/styles | All four window sources instantiate ApplicationShell, stock TitleBar, SourceToolbar and common settings; gallery TitleBar and 31 revised-toolbar checks pass | Final shell/settings/source-operation checks in all applications |
| Explore route registration | Shared `e8ef7f1` owns retained pane/route registration; the native Gallery passes 10 cases / 69 assertions at `4a50477` ([registration evidence](explore-registration-native-20260914.md)) | AWE `2a6e81e` / `4a50477` passes [scoped route/source/preview/shutdown integration](awt-explore-registration-20260914.md). [Workflow status](workflow-status-ownership-20260914.md) is separately implemented and adopted; scoped actual AWE footer/routing acceptance passes, and other consumers remain separate |
| Workflow status and captured authority | Shared `64862fdd` owns bounded pane message slots, scoped native services and settled effective-presentation events; Core passes 673/6 and native registration passes 15/107 | AWE `3e54e624` commits all eight pane contexts and passes corrected GUI Build 2 with 20 emitted application warnings. Native footer/routing passes 786 observations / 43 exact readings and eight reviewed captures. Broader request races and visual gaps remain; this does not complete shared context or application migration |
| Localization | One shared binding/settings implementation; source-bound AWE window/picker/filter, Granny 1, Levels and panel checks pass. `4404803` / `bc7a71e` additionally passes localized Scenes splitter names and minimum-width count/actions ([application evidence](application-migration-workflows.md)) | Remaining application labels, Granny 2 options, long legacy camera commands, the older Scenes explanation and other consumer adoption |
| Collapsible native panels | Shared native composition, responsive selector and splitter names; [lifetime Probes 12/13](splitter-lifecycle-native-20260914.md) pass 15/164 twice at `4a50477`, retaining original assertions and unchanged production helper `fe610d3`. AWE Models/shutdown remains accepted at `b646235` / `fe610d3`; historical Scenes remains `4404803` / `bc7a71e` | Earlier failed probes and the native AV remain recorded. Other consumers, locale gaps and broader renderer/export fidelity remain open; AWE routing now has separate scoped acceptance at `2a6e81e` / `4a50477`, with scoped status adoption and consumer acceptance recorded separately |
| Browser/gallery/images | Shared `d2596c5` / AWE `a23bf59` adds native audio artwork through the common worker/cache: 44 Shared assertions and actual Audio/Files artwork, fallback, duration and independent check retention pass; final AWE Windows Release has zero warnings/errors ([scope](native-audio-artwork.md)). AWE `4dffcf0` / Shared `ad21933` adopts the common native `BrowserRowView` in seven templates across six panes; actual row interaction remains open. Shared image control adopted in AWT/NMT/OTV; AWT uses the shared thumbnail template/recycling plus scheduler/items, with 13 application checks; OTV has 31 image checks plus 15 responsive-pane checks and retained Windows/Linux evidence. Shared `91d4512` and AWT `12b4e87` additionally implement shared filtering and a compact native search/filter toolbar in the texture candidate ([texture boundary](completion-program-2026-09-12.md#shared-browser-filtering-candidate)). Shared `0aee567` / AWT `54175f2` add actual grouped Audio gallery/filter adoption and display timing ([audio boundary](completion-program-2026-09-12.md#shared-grouped-audio-browser-candidate)) | Execute the 45 prior filter cases, 41 new duration cases and actual consumer/native checks; finish tree/table/filter and other application adapters, Bethesda gallery/image adoption, discovery and cache/cancellation parity Shared `f280ba0` also owns NMT table sorting/sizing/copying and portable projection/comparison; NMT `2312cce8` adopts the video gallery/filter/check presentation. Their source reviews and 34 unrun cases are separate from native/build acceptance, with three inherited table limitations retained ([boundary](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate)). |
| Export check selection | Shared `AssetCheckSelection<TNode>` implements fixed-tree aggregation, exclusions and ordered snapshot-bound capture; AWT Archive is integrated at `3c6615d`, with six selection cases and four exact exports; Bethesda Assets at `1f420da` passes 34 UI checks and eight adapter tests; OTV at `31b6bf8` adds recursive selection, nullable display and 50 native checks; Shared `43d0789` adds dynamic `AssetSelectionCatalog` and `ThumbnailTile` check binding; AWE `f841c7c` integrates Audio/Textures with 48 Shared and 57 consumer cases plus a passing GUI build; Shared `d3e1a1a` extends that catalog for independent-input retirement and owns mixed thumbnail checks/custom-template commands; AWE `cceb71a` adopts Models recursive checks with 44 Shared and 67 consumer cases plus portable/Windows Release builds passing; [consumer evidence](application-migration-workflows.md) qualifies each adoption | Dynamic consumer checkbox interaction, other applicable callers and release acceptance remain open |
| Audio/video | Shared stock transport and prepared-media ownership; AWT Audio/Archive/dialogue, Bethesda asset/dialogue audio, OTV WAV/MCI and NMT's combined native audio/video increment accepted. Shared `30720e6` adds exact-length streaming producers and retained prepared-file leases | AWE `59d7bfa` / Shared `9376195` passes bounded dialogue and scoped Scripts waveform acceptance. AWE `058e209` / Shared `30720e6` additionally passes focused checks and actual selected-audio/loop UIA and file-lifetime acceptance; that run makes no waveform pixel claim. Remaining caller adoption, bounded sources and backend semantics; narrow MCI exception |
| Models/maps/inspection | Shared `0f3fd15` / AWE `0841265` adds conservative frustum culling: 45 portable checks and 21 GPU cases pass, with 2/26 submitted draws and byte-identical reference pixels; actual AWE Models rendering/picking passes. [Scope and remaining gaps](native-frustum-culling.md). Shared `33727ff` / AWE `35b5af6` now integrate renderer-aware raster picking with 122 portable checks, 13 native cases and a passing exact-pin GUI build; physical interaction, post-submit cancellation, terrain and broader fidelity remain open. Shared `ad21933` admits GLB strips/fans through bounded index expansion; AWE `4dffcf0` verifies native admission and original-byte export, with rendered parity still open. Shared indexed scenes retain complete skin influences, TRS/cubic tracks and full-matrix protocols; the portable [pose evaluator](scene-pose.md) executes complete position deformation; the [native host](native-viewport.md) is integrated in Bethesda with fresh recursive builds and exact donor pixels, source replacement and camera-input evidence. AWE `cd3e8f1` / Shared `7e436d3` integrates native ASE/Granny scenes, complete skin influences, explicit clips and shared camera/playback; real Granny 1/2 interaction passes. Shared `1337518` adds authored morph directions and complete deformed tangent bases with native pixel checks, adopted by AWE `d68fc84`. Shared `a1aa1cb` extracts the actual presenter/layout and source retirement; AWE `c0f80d3` adopts it for Models including OMT, with portable and actual GUI inspection/animation checks passing. AWE `5e8dcff` / Shared `7d254e0` also adopts the same presenter for eligible Levels, retaining cameras across layer changes and draining source tasks at shutdown; actual native Levels, full-scene fallback and existing animation checks pass. Shared `a1f1100` / AWE runtime `9545c53` further implements typed sky/billboard transforms, background drawing, corrected geometric picking and glTF metadata; focused checks and default-layer Level1 native interaction pass ([current scope](../WORKING-STATE.md)) | Finish richer native rendering and Win2D presentation; close unavailable texture decoding, inferred Granny 1 curve semantics and remaining skeletal/material parity, source-bound picking and 2D/3D continuity before retiring browser renderers |
| GLB import and native materials | Shared preserves complete GLB scene/animation identity, authored morph defaults and playback intervals; explicit native metallic-roughness, specular strength and emission pass scoped GPU checks. AWE Models/capture adopt the shared document directly. Shared `9ede5ed` adds independent authored UV sets with 19 GPU cases and actual Models surface acceptance at AWE `895b227`. Shared `39ffb34` / AWE `b9a4401` adds explicit glTF mip filtering; 18 mip and 19 previous UV GPU cases pass on the `b8f94d1` Gallery build, and the final AWE Windows build passes | Actual mipped Models interaction passes at `b9a4401`. Shared `60772b5` adds specular RGB factors/maps with 14 GPU cases and actual AWE Models visual acceptance on `14a53cc`. Earlier animated GLB visual acceptance remains open after its black WGC captures; later scoped surface/Scripts checks are separate. Shared `2cdca43` / AWE `096bf54` preserves authored Granny mip pixels through native upload and RGBA8 DDS GLB alternatives; seven focused GPU cases and actual `AuthoredMipModelsGui01` visual/lifecycle acceptance pass. Original compressed blocks, game extensions, other consumers and broader rendered/source-lifecycle parity remain open |
| Typed animation and scalar morph GLB (SA3–SA6) | Euler runtime **c2910b7**, verified **52aa148**, adds bounded XYZ quaternion conversion, windings and clock integration; **635 Models/SharpGLTF cases** pass. AWE **0dec9df** adopts **52aa148**; portable/Windows Release and **1,567 selected cases** pass (132 explicit corpus cases excluded). Earlier material/native/scalar slices remain included. [Euler scope](scene-euler-export.md), [native scope](native-animated-properties.md), [scalar export](scene-morph-target-export.md), [material export](scene-material-property-export.md) | Mixed discontinuous/continuous Euler policies, coupled material/property and Squad export; Blender integration; broader native source lighting/programs; Xbox 360 Squad; runtime premise/platform qualification and GPU/reader/GUI/corpus fidelity remain open. No complete milestone or release acceptance is claimed |
| Native numeric Blender animation | Canonical **9c2e84f** integrates numeric/matrix clocks, supported typed properties, PC/X360 Squad lowering, custom normals/readback, signed lanes, billboard phase 1 and display-space blending. Original property WIP is preserved in **c3ffc93** and completed at **add3684**. Shared/BMT takeover receipts retain their source scopes in [coordination](../INTER-SESSION.md). AWE **0c6adb7** adopts takeover plus narrow cleanup **f5db6e9**; portable Release and **256 focused model/CLI/PCM cases** pass. Windows GUI Release passes with zero warnings/errors (compiled, not launched); AWE main **c094698**. Cleanup build and **116 focused Shared cases** pass | Foundation takeover: signed-lane `e50a1d9` passes 104 focused cases; AWE `f928978` adopts it and passes portable Release, with consumer tests/GUI pending. Clock Part B `07d3622` and route-dependent PREMUL `314f125` are implemented but uncompiled/unrun at the current memory floor; PREMUL rendered error is explicitly unknown. D1 set B confirmation is merged at `604bea5`. Billboard phase 2, additional source-lighting fidelity, actual AWE reader/private-corpus, viewport, platform and publish acceptance remain open |
| Native level plan maps and focus | Shared `898808e` owns posed geometry projection, original domain/occurrence identity, native map composition and camera focus exchange; 27 focused Core checks pass at `318c759`. AWE `76a3146` pins Shared `74f0627`: Windows Release build and two coordinate tests pass. Actual Levels interaction preserves zoom, camera height/basis/lens and selected occurrence through 2D/3D/2D; source replacement clears old selection and shutdown releases graphics leases. Animation stops on map entry | Window visual acceptance, broader picking/history cases and other adapters remain open. The untextured overview distinguishes projected triangles from degenerate bounds; it does not claim texture alpha, 3D occlusion or terrain-derived elevation. WORKING-STATE.md records current source and evidence |
| Registered model input ownership | AWE **bf67a08**, main **10d531b**, unchanged Shared **f5db6e9**, uses retained Granny sibling streams and Shared temporary-file staging for known-length sequential OMT model inputs. Exact leaves, full-companion hashes, source occurrences and caller ownership are preserved. Portable Release passes (14 existing warnings; no changed-file diagnostic); Windows GUI Release passes with zero warnings/errors. Broader model run: 143 pass at d51ff35, two explicit cases excluded; final companion/source-reader run: 53 pass at bf67a08 | Broader application/corpus/native and release acceptance remain open. Unknown-length sequential OMT inputs are explicitly unsupported; unknown-length Granny companions keep their bounded compatibility fallback. Initial admission/fixture failures remain recorded in WORKING-STATE and AWE's streamed-model-textures document |
| Native model thumbnails and portrait framing | Shared `5cf5469` owns static native thumbnail production/cache reuse and explicit isometric face/region framing; 11 portable framing tests pass. AWE `2db1718` / Shared `5e770f7` adopts Models List/Thumbnail/search and preserves raw GLB exports. Shared `db6daf7` / AWE `6984afa` extends persistent identity to exact model/companion reads and retains direct-source texture lookup. Twenty-five shared fingerprint and five application invalidation checks pass; final Windows build and actual Granny gallery/cache/lifecycle interaction pass | AWE `c361318` / Shared `c333181` adds verified Jimmy/Cindy idle and facial adapters with camera-oriented crop fitting; both actual cached portraits and gallery lifecycle checks pass. Other models retain the explicit full-model rest fallback. AWE `d2282be` / Shared `339bfeb` adds verified native-ID `CharacterLabel` fallbacks and live-localized tiles; focused checks and the exact-commit Windows Release build pass, and actual details/pseudo-localization interaction passes. Broader equipment/appearance and character-label adapters remain open. Inspected Biologist cache pixels retain an existing unsupported proprietary Granny texture fallback, not texture fidelity. Complete source/companion identity does not implement missing decoders. AWE `c4c8e21` / unchanged Shared `d3e1a1a` subsequently adds the measured LCP Biologist's engine-default idle through exact executable/scene evidence and anatomy, reusing shared capture/cache/poses; portable/Windows builds and 195 focused/corpus cases pass, but actual new gallery interaction and other profiles remain open. Thumbnail evidence does not replace window or actor visual acceptance; TB4 remains incomplete |
| Native scene camera input | Merged to `main` at `cf2156f`. Historical `8a0f36d` passes 25 pointer cases, six rebinding checks and one natural-playing orbit check; the deferred-capture fix has a 9/9 fixed versus 0/4 control A/B for `RevokeSize` (`STATUS_STOWED_EXCEPTION`) | Refresh readiness for the fixed source and payload; broader source/capture lifecycle, keyboard/navigation modes and application adoption remain open |
| Inspection selection | Shared [portable selection](inspection-selection.md) owns exact source/domain/occurrence identity, query invalidation, ordered cycling and bounded back history; 39 new cases pass on Windows and Linux; native actual-frame integration is merged | Source-bound native payload validation, highlights and source navigation; portable tests alone do not establish application adoption |
| Posed-triangle inspection | Shared [geometric provider](scene-triangle-inspection.md) preserves posed positions and original identities; 35 new cases pass on Windows/Linux, and the unchanged scalar oracle now passes 40/40 retained native observations | Alpha/occlusion policy, collision/bounds providers and application adapters; the retained geometry check does not independently re-audit lifecycle authority |
| Native inspection bridge | Merged at `cf2156f`; four retained native runs report 29/29 outcomes each. The missing independent geometry check now passes 40/40 retained observations ([reconciliation](handoff-reconciliation-2026-09-12.md)) | Reconcile historical source/payload correspondence and refresh readiness; rendered visibility, highlighting, navigation and application adoption remain open |
| Map inspection properties | AWE `7cd6d83` / Shared `99ec7ec` replaces rebuilt map property controls with retained `StructuredDetailsView` rows in a fixed 160-DIP inspector. Existing source/selection ownership and game providers remain; the portable adapter retains exact identity and copied raw properties. Same-occurrence caption refresh retains containers/scroll. Twenty-six focused portable checks pass at `0372418`; the later commit adds the empty-state UI guard | Final Windows build, scoped Levels interaction and inspected window presentation pass. AWE `0ad2ed3` / Shared `90fbeca` also passes the selector-caption build and actual closed-caption/popup checks; broader maps, domain presentation and TB4 remain open |
| Raw text/hex contents | Shared `7685cab` owns retained source reading, bounded pages/search, explicit encodings and native `AssetContentView`; 24 focused cases and Core Release pass | AWE Archive adopts it at `872b0ee`, with 7 adapter/workspace cases and portable/Windows Release builds passing. Actual native interaction, other consumers, structured semantics and current platform/publish acceptance remain open; M3/M5 remain incomplete |
| Records/scripts/characters | Shared `StructuredDocument` and native `StructuredDetailsView` now own flat properties, references and selectable text; AWE Scripts supplies the catalog/occurrence adapter and existing dialogue slot. AWE `d2282be` / Shared `339bfeb` adopts the same view for Models through portable `ModelDetailsPresentation`, preserving animation/collision workflow controls, source facts and verified registration evidence. Fourteen Shared and 27 AWE checks and the exact-commit Windows Release build (`ModelDetailsGuiBuild02`) pass | Actual Models details/pseudo-localization interaction passes. Remaining record/property-tree/character presentation and broader raw-content adoption, other consumer adoption and full domain acceptance; schemas, grammar, resolution and navigation remain application-owned |
| Jobs/conversion | Selected shared exporters plus a committed original-asset handler in the existing typed operation registry; AWT's candidate Archive GUI and CLI share it through a cabinet adapter. [Source and acceptance limits](completion-program-2026-09-12.md#original-export-and-native-startup-candidates). AWE `29ce23c`, unchanged Shared `43d0789`, additionally adopts shared layouts, preparation/jobs and staged writers for independent native OMT Recovery. AWE retains OMT scanning/interpretation; GUI and CLI share its per-container scan/filter logic. Selected/all exports retain scanned handles, relative collision-safe destinations and per-item results. Portable/Windows Release and 50 affected checks pass | Actual Recovery interaction and one explicit corpus case remain open; complete other operations, jobs and bounded source decoding, preserving per-item failures/provenance |
| Reader layering | `multitool-dev layering` enforces an ordered per-repository layering on the inventory/graph substrate; `dependencies check` cannot express one. Shared `Core`/`Media` is clean at 497 judged dependencies, mutation-checked by reversing the declared order. BMT is measured at **2,209** classified files and **46,009** judged dependencies with **15** recorded crossings; its tree needed the taxonomy corrected from three tiers to five, not a file move. An earlier run reported 7 of 21,203 and was an undercount, caused by a resolver blind spot found and fixed afterwards ([reader-layering.md](reader-layering.md)) | Repair the 15 recorded BMT crossings under unchanged parser/export behavior; every consumer now has a policy (AWT 2 crossings, OTV 1, NMT 474 over 120 dispositioned pairs of which 14 are provably unrankable); extend the shared policy to `WinUI` and `WinUI.Direct3D12` once that project has tests. Only resolved first-party call and type-signature dependencies are judged, so a clean run is not a runtime claim |
| Immersive dialogue/Skyrim | Verified individual formats and staged clock work | Actual actor/audio/morph integration and fixture-backed GUI/CLI acceptance |
| Quality/licensing | Historical accepted checkpoints retained; [inspection selection review](reviews-inspection-selection.md) records 52 callable reviews and 21 manual automatic-accessor reviews; [triangle provider review](reviews-scene-triangle-inspection.md) adds 39 analyzer declarations and 14 manual getter reviews with source hashes and static graph limits | Current full-scope graphs/reviews/diagnostics, duplication reduction and preserved notices |

The AWE [catalog-race record](awt-direct-model-catalog-race-20260914.md) keeps
615 portable passes / 191 explicit skips at `1eccd0a` / `bc7a71e` and Models
integration/shutdown at `b646235` / `fe610d3`. The corrected French probe remains
14 cases / 143 assertions at `9322344`. The new [Shared lifecycle report](splitter-lifecycle-native-20260914.md)
closes its focused native gate at `4a50477` with two consecutive 15/164 passes,
while preserving all failed attempts and source-correspondence limits. AWE
`2a6e81e` consumes that pin and passes [scoped route adoption](awt-explore-registration-20260914.md),
with all three native segments, eight reviewed images and normal exit. Inactive-pane
global status was a gap at that checkpoint. The [status increment](workflow-status-ownership-20260914.md)
now has committed Shared/AWE implementation, passing shared checks, corrected AWE
Build 2 and scoped actual footer/routing acceptance.
Broader request races, pseudo-localized Audio inspector clipping and domain wording
remain open.

The [scene contract and exporter increment](neutral-scenes.md) is merged in Shared.
Windows execution for that increment passes 159 Core cases with one existing symbolic-link
privilege skip and all 77 Media cases; Linux passes all 160 Core and 77 Media cases.
Independent four-, eight- and ten-influence GLBs pass Khronos validation and raw
geometry/weight checks. Application adapters and renderer adoption remain open.
The gallery publish gate also exposed a missing `EnableMsixTooling` setting:
the SDK must include the application's PRI with its compiled XAML resources.
The corrected published gallery passes 11 native checks, including real audio,
image retention, stopping on pane departure and normal window closure.

The accepted compact-navigation checkpoint uses shared package version
`0.1.0-preview.20260909.10`. Shared source revisions `3215a57` and `794b1b2`
extract actual controls and correct live selected zoom captions. The later stock
control candidate passes 44 native gallery checks for real WAV playback, source
replacement, compact sizing, live application captions, retained controls and
stopping on pane departure. Twenty focused volume/navigation assertions verify
popup dismissal, stopped clocks and retained volume through UI Automation and
physical pointer navigation. Sixteen native lifecycle assertions verify the shared
visibility observer, including ancestor changes, unloading and remounting.
Audio-only strips reserve 72 pixels so the stock rounded panel is not clipped.
A narrow SDK template-part hook removes casting without copying the template.
The source toolbar passes 21 checks for native overflow, callback/state retention,
keyboard interaction and live localized overflow captions.
Native TitleBar mouse interaction, dynamic action visibility, caption dragging,
maximize and restore also pass. Core passes 98 tests with one Windows symlink
privilege skip after cancellation-callback cleanup; the previously verified Media
suite passes 44 tests. These receipts do not establish native application parity.
Broader shared quality coverage must be refreshed after extraction.

All four original application workspaces contain the accepted shared-source
increments listed below. Their integration receipts bind each application to its
accepted source snapshot and retain unrelated staged or working changes.

NMT's original workspace uses `cd27421` after accepting clean checkpoint
`341687f2` (`nmt-combined-v19`). Normal locked restores, Windows build and default
single-file publish pass with 164 unchanged existing warnings. Actual VID startup,
EOF replay and pointer seek/Play advance both the native clock and captured pixels.
Eight seek/lifetime cases, 13 WAV checks, 16 toolbar/layout checks, three compact
close regressions and a static textured model preview pass. The prior 90 portable
tests retain explicit final-input equivalence; this is not a fresh Linux execution
or animated-model fixture claim. `nmt-v19-native-acceptance.json` and
`nmt-v19-original-integration.json` record the exact source, limitations and initial
submodule rollout. The subsequent one-file `19c1099f` checkpoint corrects the
source-rig dialog's queued cancellation callback. Six actual chooser, cancellation
and window-close checks pass with a normal exit, alongside a normal build/publish
and the same 164 warnings. `nmt-rig-dialog-native-acceptance.json` and
`nmt-rig-dialog-final-integration.json` bind that increment; the shared pin,
original/primary indexes, READMEs and other captured primary bytes remain unchanged.
Its clean checkout's line-ending differences are explicitly recorded separately
from the one approved source change. This does not establish animated-model parity.

AWT's accepted audio increment uses shared revision `5561f70`. Audio and Archive both
instantiate the actual shared native preview and session owner; the separate
`PreparedArchiveWave` implementation is removed. A clean recursive Windows build
and default publish passed with normal analyzers and zero warnings/errors.
Forty-five native checks cover elapsed/total time, completed seeking, navigation,
retained volume, exact authored loop bytes, same-path replacement, native error
recovery and temporary-file cleanup. The Archive regression exports all four
original fixture records byte-for-byte. Scoped MIT license/notice files match
their copies in the published single-file bundle.

`TestOutput/pending-stock-controls/awt-media-owner556-acceptance.json` and
`awt-owner556-integration.json` bind the accepted source and original integration;
unrelated original staged entries and working source were preserved. The subsequent
Scripts dialogue increment also uses the shared native preview/session and removes
the last `AudioPlayer` caller and implementation. Its normal recursive build and
publish have zero warnings/errors; 27 native checks cover verified voice identity,
missing/ambiguous/unsupported bindings, prepared bytes, seeking, retained volume,
navigation, live binding captions, same-path refresh and normal closure. Six
portable resolver/CLI tests passed on Windows; the final GUI-only nullability
correction leaves all 331 authored compiled portable source paths unchanged. The
published Windows executable exports the exact voice and refuses overwrite with
the existing JSON and exit conventions. `awt-dialogue-v3-acceptance.json` records
this integrated checkpoint and the cases not forced by its fast fixtures.
Upstream whole-payload decoding remains unchanged. The new portable owner/file code passed the exact Shared412
Linux gate (Core 117, Media 44, DevTools 25), with unchanged portable paths verified
through the later WinUI-only failure-message fix. These results do not claim a
fresh complete AWT Linux/macOS or private-corpus run.

AWT's earlier `124f8f7` increment adopted the shared thumbnail gallery.
Its Textures pane removes the application tile template and phased recycling
handler and instantiates `ThumbnailGallery`; format filtering, decoding and
export remain adapters. The clean recursive `awtg2` Windows build and default
publish passed with zero warnings/errors. Thirteen application checks cover
alpha presentation, checkbox filter retention, repeated gallery scrolling,
source refresh, language/navigation retention, and malformed-selection clearing
with no stale export. Both owned processes exited normally. An independent
two-file source review passed, and the new Browsing MIT notices match their
published bundle and runtime copies. All 331 authored portable source paths from
the six-test dialogue gate remain unchanged; this GUI extraction adds no fresh
Linux/macOS claim. `awt-thumbnail-gallery-v2-acceptance.json` and
`awt-thumbnail-gallery-v2-integration.json` record the exact source, payload,
limits and preserved original HEAD/staged entries.

AWT's original and primary workspaces now use `3c6615d`. Archive replaces its
private checked set with the actual shared
[fixed-catalog controller](browser-selection.md), retaining the existing window
snapshot, native list, opaque cabinet record IDs, independent preview and export
source lease. Three application/lock files and the gitlink were integrated from
the accepted `abs3` checkpoint; the
[application workflow](application-migration-workflows.md#accepted-archive-check-selection)
lists their exact paths and local receipts. Both HEADs, READMEs, configs and all
other staged entries/working files were preserved.

Fourteen new cases cover the controller; Windows Core passes 173 with one existing
symlink-privilege skip and Linux passes all 174 on the exact captured source.
The [32-callable review](reviews-browser-selection.md) includes private helpers,
input/callback costs, collision bounds and invalidation. Its separate XML-only
test documentation update does not imply another binary test run. The accepted
normal Windows application build/publish has no errors or authored warnings and
17 existing imported SharpGLTF warnings. Five PDB/source checks and 25 bundle
notices pass. Actual Archive pointer/keyboard, hidden checks, Clear, source reset,
native audio and four exact exports pass with normal closure and restored settings.
The same published payload passes real ASE export and textured Cursor/Benny
animation sanity in the retained WebView renderer; native renderer migration is
still open. Forced delayed ItemClick/export replacement, full application Linux
coverage, Bethesda/OTV tree adoption and late archive discovery are not claimed.

Shared `WindowLifetime` coordinates asynchronous owner cleanup before native
window destruction. Seven native modes exercise ordinary, delayed, reentrant,
failing and direct closure; applications must still provide complete ordered
owner cleanup. The shared gallery separately passed six isolated and eight
combined checks for realization, bitmap release, source identity and retained
navigation. Shared media remount refresh passed 27 combined checks, preserving
the native player/source/volume while restoring correct stock captions after
unload and reload. These component receipts do not replace consumer gates.

OTV also received `73da470` with its shared workflow cards and column splitter.
The clean Windows build/publish passed with zero warnings/errors; its published
application passed 41 native WAV/MCI/timestamp checks and 15 styling, resizing and
theme checks. Published CLI help, capabilities and a 521-resource scan passed.
The accepted application C# remains unchanged from its previous checkpoint;
native playback changes come from the shared implementation. The exact boundary
and original-workspace update are recorded in
`TestOutput/pending-stock-controls/otv73-acceptance.json` and
`otv-media73-integration.json`. Earlier portable tests remain prior evidence;
this increment does not claim a fresh Linux or macOS run.

OTV adopted `cd27421` for shared image presentation and
coordinated window shutdown. The clean `otim2` normal Windows build/publish has
zero warnings/errors; all 184 Windows tests pass. Linux passes 177 tests, with
seven existing Windows sound-bank skips; published Linux conversion processes
421 assets without failure and explicit-bank MIDI rendering produces valid PCM.
Thirty-one native checks cover same-path source/palette replacement, resource
language identity, zoom, stale-image clearing, pending-decode supersession and
compact close while decoding. Exact private cursor and complete strip pixels
match their existing decoders. MIT image notices match the published bundle and
runtime extraction. `otv-image-acceptance.json` and
`otv-image-cd274-integration.json` bind the six source changes and preserve the
original HEAD and unrelated staged entries. Its subsequent `d49dbdb` increment
corrects the inherited right-edge clipping through shared two-pane width handling.
The clean `otrs2` normal build/default publish has no warnings/errors; 15 native
checks verify pointer/keyboard splitters, shrink/grow after dragging, full scroll
ranges, retained source/zoom/check state and separate pseudo-localized image
controls at 800 pixels. `otv-responsive-acceptance.json` and
`otv-responsive-d49-integration.json` bind this accepted two-page change.
Whole-image decoding and recursive tree/table extraction remain open.

Bethesda received `73da470` and its shared-style/compact-layout increment after a
clean recursive build/publish and 82 native checks across Assets, Actors and the
real animated NIF viewer. The checks preserve splitter input, source/settings,
rounded Help in both themes, complete actor side panels at 850 pixels, and the
native animation toolbar within its viewport. Model Tools retains a separate
minimum-width limitation: its entire pane is not claimed responsive at 850 pixels.
The Windows UI build explicitly used `SkipAnalyzers=true`, so this is not the full
quality gate. Source/PDB and integration evidence are
`TestOutput/pending-stock-controls/bmt73-acceptance.json` and
`bmt-media73-integration.json`; unrelated original staged changes remain intact.

Bethesda's later asset-audio increment uses `5561f70` and the same shared native
preview/session owner as AWT. The clean `bma6` build and default publish use normal
analyzers: no errors and 14 unchanged prior warnings. Forty-two loose-source and
40 BA2 checks pass, including exact WAV/OGG/VOC output, native failure recovery,
seek/time/volume, source replacement and release of prepared files and archive
handles. Two compact close regressions pass after moving owner teardown before
native window closure; the exact prior SDK throw site remains undetermined.
`bmt-audio-session-acceptance.json` and `bmt-media-owner556-final-integration.json`
bind accepted source, PDBs, bundled MIT notices and original integration.

Bethesda's original workspace subsequently adopted `1c5c463` for dialogue audio.
The shared native preview/session replaces the remaining `AssetAudioPlayer`
caller and implementation. Clean checkpoint `bmd7` builds and publishes normally
with no errors and nine unchanged prior warnings. Forty-nine native checks cover
explicit voice candidates, ambiguity/missing input, seeking, language/navigation
retention, preparation cleanup and closing with LIP inspection open. The close
callback wraps the projected dialog method in a managed lambda; paired tests of
the pinned runtime establish why the direct method-group delegate failed to
marshal. The final native checks contain no diagnostic callback instrumentation.
Fifteen previously executed resolver/LIP tests retain exact input-equivalence
evidence. `bmt-dialogue-native-acceptance.json` and
`bmt-dialogue-native-final-integration.json` bind source, PDBs, MIT notices and
original integration. Frame video, bounded voice extraction, synchronized actor
playback and the broader quality gate remain open.

The four implementation checkouts adopted the AWT panel-style foundation at
`551650b95be3bc05eb17931359a312499cf30681`. Its gallery passes 31 native style checks.
The Bethesda style candidate additionally builds and publishes from a clean
recursive checkout and passes 24 focused native checks for its seven domain
cards, Assets panels, resizing, inputs and dark/light Help. These application
changes precede the subsequently integrated `73da470` increment above. The revised
source toolbar additionally passes 31 native checks, and shared settings keyboard
focus retains field dimensions with complete outlines in both themes. Media
timestamps and controls below video are checked in the shared gallery; consumer
adoption and compact actor layout remain separate gates. The broader viewer and
processing migrations remain outstanding.

The gallery's SDK-owned transport caption remained `Pause` after requesting
`qps-ploc` within the active media pane, while application-owned captions refreshed
and playback continued in the same native controls. Assigning language metadata does not establish immediate
localization of SDK resources; that platform boundary remains explicit.

## Interaction requirements

Data, Maps and Assets remain in the left navigation under Explore. A single source
toolbar supplies the workspace. Category filters use expandable checkbox controls;
preview focus is independent of recursive export selection. Recovery inputs/jobs
remain independent. Theme and language update existing controls without replacing
views, source leases, selection, camera or playback state.

Leaving a media pane stops playback and resets its position, closes its volume
popup, and prevents an unfinished load from starting playback after departure.
Returning retains the selected source and volume preference but does not resume
automatically. This supersedes the earlier playback-position retention requirement
for navigation; changing language within the active pane still preserves playback.

AWT supplies the visual baseline. Existing specialized rendering behavior is
preserved behind shared presentation contracts. Inspection identities include the
source generation, document and placement/node identity; adapters may additionally
provide records, blocks and primitives. Picking preserves visibility, occlusion,
repeat-click cycling and explicit bounds fallbacks. Unsupported capabilities do not
create empty destinations, particularly OTV's absent 3D/map/character/video views.

The [shared visual styles](shared-visual-styles.md) provide AWT's section cards,
native rounded text fields and dialogs, and Toolkit resize handles. Application
adoption must retain the native default-style inheritance, input behavior and
existing pane contents; importing the dictionary alone does not complete adoption.

The original brainstorming obligations remain open until their actual integrations
and validation pass. Existing Git history and imported licenses remain intact.
CorpusTool assists fixtures; its redesign, OTV native game reconstruction and future
PS3 repacking remain outside this program.

## Scene-model reach per consumer pin (M2.1 precondition)

M2.1 requires neutral scene adapters that preserve full skin influences, hierarchy, instances,
morphs, and cubic and matrix animation. That is a claim about `Core/Models`, not about the
viewer surface, so it has its own pin dependency — separate from the `Core/Presentation`,
`Core/Inspection` and `WinUI.Direct3D12` bump the M3 viewer wave needs.

Measured from the checked-out submodules rather than assumed:

| Consumer | Pin | `Core/Models` scene files | Skin | Matrix/TRS tracks |
| --- | --- | ---: | :--: | :--: |
| BMT `BethesdaMultitool` | `1f420da` | 33 | yes | yes |
| AWT `AweMultitool` | `3c6615d` | 33 | yes | yes |
| OTV `OTWINRe` | `31b6bf8` | 33 | yes | yes |
| NMT `NeversoftMultitool` | `cd27421` | **22** | **no** | **no** |

**Three of four pins already carry the scene model as it stood when this was measured**, so M2.1
is not blocked behind the Phase 4 viewer pin bump, which had not previously been recorded.

**That conclusion has since been narrowed by this program's own work.** Adding `SceneTangents`
to close the NIF parity gap means BMT's `1f420da` no longer carries everything its adapters
need — a NIF adapter that preserves an authored tangent basis requires a pin that has the type.
So BMT needs a bump too, just a much smaller one than the viewer wave: `Core/Models` only, with
no `Core/Presentation`, `Core/Inspection` or `WinUI.Direct3D12` behind it. The distinction that
still holds is between *which* bump each milestone needs, not whether one is needed at all.

**NMT is the exception and it is a real constraint.** Its pin is missing eleven files:
`SceneSkin`, `SceneSkinInfluences`, `SceneSkinValidation`, `SceneMatrixCurve`,
`SceneMatrixInterpolation`, `SceneMatrixTrack`, `SceneTransformProperty`, `SceneTransformTrack`,
`SceneTrs`, `SceneAnimationValidation` and `SceneHierarchyIndex`. NMT does have skinned content —
`BlendBoneManifest.InverseBindMatrix`, `ModelSkeletonBindMode.FlatJointLocalIdentityInverseBind`
and `GltfModelExporter`'s joint palettes — so the gap is reachable, not theoretical.

Its existing `DdmNeutralSceneAdapter` is honest about this rather than lossy: it refuses any
document with skeletons, animations or cameras with *"Skin, animation and camera domains retain
the native exporter."* and constructs `SceneDocument` with no `skins:` argument at all. Nothing
is silently dropped, but the adapter is scoped to the unskinned static subset by construction.

So extending NMT past that subset needs a pin bump first, and by the program's own rule that
bump is its own recursive consumer checkpoint. Sequencing note: do BMT's adapters first — they
need no bump and are the larger share of M2.1 — and take NMT's bump as a separate increment.

## NIF-to-neutral parity ledger (M2.1)

M2.1's rule is that reusing the shared host "does not authorize changing the algorithm, reducing
influence sets, or dropping matrix and morph tracks". Before writing BMT's NIF adapter, its
current exporter and the shared model were compared field by field, because an adapter that
silently loses authored data would violate that rule while appearing to succeed.

BMT's NIF export path is `NifExportExtractor.Extract` — already documented as producing "a
basis-neutral scene for export" — feeding `GlbWriter`. Its `ExtractedScene` carries nodes, mesh
parts, named world transforms and `ExtractedSkinBinding` with bone indices, names, inverse bind
matrices and per-vertex influences.

| Aspect | BMT `GlbWriter` today | Shared `SceneDocument` | Direction |
| --- | --- | --- | --- |
| Tangent basis | authored when present, else derived from UVs | `ScenePrimitive.Tangents` | parity |
| Vertex colour sets | up to two (`VertexColor2Texture1`) | one `SceneVertex.Color` | **loss** |
| Skin influences per vertex | capped at four (`VertexJoints4`) | unbounded, no pruning or renormalization | **gain** |
| Joint palette and inverse binds | `GlbSkinBinding` | `SceneSkin` | parity |
| Morph targets and tracks | — | `SceneMorphTarget` / `SceneMorphTrack` | parity or gain |
| Matrix and cubic animation | — | `SceneMatrixTrack`, cubic `SceneInterpolation` | parity or gain |
| UV sets | one | UV0 plus consecutive authored additional sets, with per-map selection at `9ede5ed` | gain; BMT adapter adoption remains separate |

**The tangent gap was the blocking one, and it is now closed.** `SceneVertex` is
`(Position, Normal, Color, TexCoord)`, and before this work the only occurrences of "tangent"
anywhere in `Core` or `Media` were *animation* cubic tangents — the shared model and the glTF
builder had no vertex tangent concept at all. `NpcGlbTangentBuilder` prefers an authored
`submesh.Tangents` array and only falls back to deriving one from UVs, so for every NIF that
ships a tangent basis, routing through the neutral model would have dropped authored data and
regressed BMT's current export. Where a NIF ships none, nothing authored is lost — any consumer
can derive the same basis.

`SceneTangents` now carries it as a `ScenePrimitive` side channel, for the same reason
`SceneSkinInfluences` is one: most sources author no basis, so no existing construction site
changes and a tangent-free primitive keeps its exact former vertex stride. `SceneGltfBuilder`
appends the attribute after the texture coordinate and writes `TANGENT` only when a basis exists.
Validation mirrors the vertex-normal rule — one tangent per vertex, unit directions within the
same 0.0001 squared-length tolerance, no rescaling of authored data — and requires handedness to
be exactly +1 or -1 as glTF defines it, so an adapter must choose a sign rather than pass a zero
through. Thirty cases cover it (`SceneTangentValidationTests`, `SceneGltfTangentTests`).

**The skinning gap runs the other way and is worth naming.** `VertexJoints4` keeps at most four
influences per vertex whatever the NIF carries, while `SceneSkinInfluences` documents that "more
than four influences remain representable" with no implicit pruning. So the neutral path is
strictly better on exactly the axis M2.1 singles out.

Consequences for sequencing:

1. ~~Extending the model with a tangent is a prerequisite for the NIF, SpeedTree and Granny
   adapters.~~ **Done.** It landed as its own increment rather than inside an adapter, and as a
   side channel rather than a wider vertex, so it changed no existing call site.
2. A second vertex colour set is needed only by BMT's viewer path, not by its file export. It can
   be deferred and recorded, rather than blocking the adapter.
3. The NIF adapter can therefore accept normal-mapped content rather than refusing it. What it
   must still refuse explicitly, in the style of `DdmNeutralSceneAdapter`, is anything in
   `ShapeProperties` the neutral `SceneMaterial` cannot hold — blend modes, glossiness, specular
   and diffuse colours, environment mapping and the Starfield material states — either as
   `extrasJson` where that is honest or as an `unsupportedReason` where it is not.
