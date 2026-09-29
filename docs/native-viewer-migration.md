# Native viewer migration

The shared GUI uses native WinUI controls and native rendering. This requirement
supersedes the program's earlier instruction to consolidate AWT/NMT's WebView host
and HTML/JavaScript viewer as the common backend. AWT's look and feel remains the
visual baseline. Shared implementation reuse, separate application executables,
pinned submodules and portable processing remain required.

## Current boundary

**AWE adoption, September 29:** canonical AWE `9ec200a` pins Shared `7825bd3`
and includes the new Shaders project in its solution and dependency lock. Its
existing SceneRenderer now consumes the extracted compiler/pipeline/pass/recording,
retirement and descriptor implementation. Locked Windows Release has zero warnings;
138 affected portable cases pass. Actual ASE, OMT and idle-portrait captures pass,
and normal WinUI startup presents the scene and closes with zero remaining owners.
The new resource cache is available but is not adopted by a production world
streamer. Physical workflow interaction and broader game fidelity remain separate.
See [consumer evidence](application-migration-workflows.md) and AWE's
`docs/shared-programmable-rendering-adoption.md`; receipts `RenderingFoundationAwe*`.
The earlier Shared-only checkpoints below retain their original validation scope.

September 29: [declared native passes](shader-pass-execution.md) execute the
production opaque snapshot/mip path. Shared `d5cc13b` fixes the discovered MSAA
transmission edge by retaining original samples; the unchanged comparison now has
zero differing pixels. [Transmission evidence](native-surface-transmission.md)
records 128 checks/26 captures, alongside 73 focused cases and the existing
76-check/17-capture multisample suite. Consumer pins were unchanged at that checkpoint.

Shared `013e96e` adds the [public recording adapter](native-programmable-recording.md)
over its stock device/surface/fence owners; the existing SceneRenderer now uses it.
An external non-friend renderer supplies its own shaders and bindings and passes
53 GPU checks/four captures. The two production suites above also pass on this
source, with unchanged assertions. BMT already uses the public viewport with its
own provider. Resource/world residency and actual application adapter adoption
remain outstanding; the stock serialized owner does not replace BMT's frame slots
or HDR policy.

Shared `c960c25` adds [submission resource retirement](submission-resource-retirement.md),
using BMT's execution-boundary rules to release completed texture staging. The real
filtered-texture fixture sheds 131,072 aligned upload bytes and renders an identical
later frame. Portable ownership tests and native recording/multisample/transmission
checks pass; this does not complete world residency or consumer adoption.

Shared `6959576` adds [owned descriptor ranges](descriptor-residency.md), adopted
by the actual scene texture/material/sampler tables. Shared `d3e162c` adds
[exact-entry cache publication and retirement](resource-cache-publication.md), with
preallocation admission, retained retiring charges, pins and retryable release.
The external native sample exercises real resource replacement and passes 105
checks/six captures; 52 focused portable cases pass. This is a reusable ownership
implementation, not a claim of production world-streaming adoption. BMT's
ReferenceMeshCache12 adapter, texture completion identities, physical arena-block
budgets and actual game-world workloads remain open. Consumer pins were unchanged
at that extraction checkpoint; AWE's subsequent adoption is recorded above.

The shared shell, settings, source controls, image controls, thumbnail gallery and
ordinary audio/video presentation use native WinUI. `NativeMediaPreview` composes
`MediaPlayerElement` and stock transport controls. AWE Models, Levels and Files
use the shared native scene renderer for admitted content, with camera controls,
animation, inspection and offscreen capture. Unsupported fidelity still retains
the application browser backend; NMT's complete viewer adoption remains next in
the application sequence. Current consumer evidence is recorded in
[the application workflow](application-migration-workflows.md).

### Quantized GLB geometry

The importer now admits `KHR_mesh_quantization` through its existing vector
decoder. Signed/unsigned byte and short position/UV values retain their declared
normalization; node, inverse-bind and texture transforms remain separate. Normal
and tangent deltas keep their magnitudes. The admission helper enforces the
[Khronos attribute tables](https://raw.githubusercontent.com/KhronosGroup/glTF/main/extensions/2.0/Khronos/KHR_mesh_quantization/README.md),
required declarations and vertex alignment before the pinned schema reader runs.
Malformed encodings fail explicitly; UV morphs remain outside the scene contract.
Shared runtime `041b0a7` and test correction `3c89849` pass a locked portable
build and 37 focused importer/geometry cases. AWE `e781e13 / 041b0a7` passes
54 preparation, thumbnail, capture-admission and original-export cases; its final
`a216b18 / 3c89849` pin adds only the corrected Shared test fixtures. The first
runs repaired reflection-dependent test JSON and an invalid empty scene array;
production admission remained unchanged. Existing build warnings are 108 in
Shared and fourteen in AWE's final portable rebuild, with no changed-file findings.
Receipts: `QuantizedGlbSharedBuild01/02`, `QuantizedGlbSharedTests01/02`,
`QuantizedGlbAweBuild01/02`, `QuantizedGlbAweTests01/02`.
`QuantizedGlbAweGuiBuild01` verifies the final pin's locked Windows Release with
26 existing dependency warnings and zero errors. `QuantizedGlbAweNativeCapture01`
executes the actual application with `--renderer native`: the independent byte
POSITION / normalized byte NORMAL/TANGENT / normalized short UV fixture renders
as a visible green triangle at its node-scaled size. PID44592 exits zero and is
absent. The image was inspected; no interactive GUI pass or numeric GPU error
bound is claimed. This closes an imported-GLB browser fallback without adding a
decoder, renderer or game-format capability; private-game parity remains separate.

### Existing precision and capture evidence

Shared `efb7de1` / AWE `21a5200` also admit sixteen-bit PNG scene textures through
precision-preserving float GPU resources. The actual AWE GUI renders and inspects
the synthetic texture at normal window size; its native CLI captures the visible
side of the same single-sided fixture. See [precision and limits](native-png16-textures.md).

Shared `603b72a` / AWE `f15784a` extend the existing DDS authored-mip path to RGBA16
UNORM. Public GLB interchange retains authored levels and PNG fallbacks; actual
AWE model/thumbnail preparation preserves the exact words. Shared `78597ef` and
AWE `f918746` / pin `09c87a2` additionally support exact direct-DDS16-to-PNG16
conversion through the registered model writer. That PNG-only profile still
reports omitted lower mips, and RGBA8 material rewriting remains unsupported for
these inputs. Portable evidence is recorded in the same component document;
neither DDS increment adds a GPU parity claim.

Bethesda's specialized Direct3D 12 and Win2D adapters remain application-owned.
Neither normalized scene contracts nor a native window around a WebView alone
establishes shared native rendering or complete consumer parity.

AWE `1af373b` applies the actual GPU material admission before capture execution
for both direct Shared documents and ordinary assembled OMT levels. Only an
unsupported capability permits automatic fallback. Once native execution begins,
render, output and retirement failures remain failures. The existing command
defaults, copied scene state and source animation policies are unchanged.
Forty-three focused AWE cases and locked Windows Release pass; the latter has
zero warnings/errors. The rebuilt Windows CLI natively captures the existing
two-triangle OMT fixture and exits zero (`CaptureAdmissionNativeCli01`). This is
synthetic route evidence, not additional private-game material parity. Proposed
legacy multi-scene/lit admission changes were omitted after tracing showed no
eligible production input required them.

The camera input and inspection bridge are no longer isolated candidates: they are merged
at `cf2156f` with the native evidence recorded in
[the resize-crash report](native-camera-resize-crash.md) and
[the inspection gallery](native-scene-inspection-gallery.md). That report also documents
the fail-fast class this work uncovered — mutating native pointer capture while a platform
layout pass is on the stack terminates the process with `0xC000027B` and no managed record,
which is a constraint every later native control must respect.

The unaccepted `SharedWebViewHost` and `AwtWebViewHost` worktrees retain their source
and evidence. Their adoption is paused; no candidate WebView pin has been applied
to the accepted applications. Existing working browser viewers remain available
until each native replacement passes its application gate. They are temporary
compatibility implementations, not a second permanent shared GUI backend.

## Accepted scene foundation

The shared foundation contains the normalized scene contracts, portable
[pose evaluation](scene-pose.md), [normal preparation](scene-normals.md), camera
math and paired sampling, plus the optional Direct3D 12 scene resource and
pipeline implementation. These are reusable renderer inputs and a restricted
native drawing profile. They do not complete the application viewer migration.

| Accepted slice | Actual evidence | Boundary still open |
| --- | --- | --- |
| [GPU geometry buffers](native-scene-buffer-probe.md) | 24 internal assertions, 28 complete fenced GPU byte comparisons and seven harness checks; independent arithmetic checked 332,825 vertices / 3,993,900 Float32 lanes | Explicit packing/publication inputs; no animation evaluator or material draw claim |
| [Scene pipeline and textures](native-scene-pipeline-probe.md) | All 12 alpha/sidedness/winding PSOs, 52 fenced pixel readbacks and 101,879 compared pixels; 79 direct indexed draws and 53 Presents | Restricted profile plus one static gray-textured `SceneRenderer` entry path; broader animated rendering and sampler/material parity remain open |
| [Strict PNG preparation](native-png-admission.md) | 67 required actual Windows cases, including exact positive pixels and rejection of corrupt chunks, incomplete zlib data and invalid filtered lengths | Historical eight-bit evidence; sixteen-bit coverage is recorded below. Ancillary semantics, palette-index validity and nondefault APNG frames remain outside admission |
| [Sixteen-bit PNG textures and authored DDS levels](native-png16-textures.md) | Original renderer: 57 Media cases, 38 actual preparation cases, eight GPU captures/60 assertions, 18 AWE cases, Windows Release and native CLI/GUI rendering. Authored DDS: 234 Media and 22 AWE cases. Direct DDS16 conversion: 112 Media and 13 AWE cases | Synthetic GPU coverage on one adapter; DDS work has no new GPU pass. RGBA8 material rewriting of higher-precision images, PNG-only lower-mip omission, nondefault APNG frames and profile interpretation remain open |
| [Portable camera frames](camera-frame.md) | 12 camera cases in the Core suite: Windows 224 passed with one existing symlink-privilege skip; Linux 225 passed with no skips | Camera/projection/ray math only; no interaction, collision or source-bound picking implementation |
| [Posed bounds and framing](native-scene-framing.md) | Twelve new cases; its captured Core suite passes 236/237 on Windows with the existing symlink-privilege skip and 237/237 on Linux; 633 identical captured inputs and four assembly/PDB pairs on each platform | Explicit units, axes and viewport aspect; no native camera gestures, visibility extensions or application cutover |
| [Orbit, pan and dolly](camera-navigation.md) | Thirty new cases pass on both platforms; Core 266/267 on Windows with the existing skip, 267/267 on Linux; 644 identical source inputs and four assembly/PDB pairs per platform | Portable immutable camera math with explicit limits; native gestures, fly/walk/jump, collision and inspection remain open |
| [Atomic pose/normal samples](scene-samples.md) | Media 117/117 on both Windows and Linux, including 11 new cases and observed cancellation between inactive pose and normal publication | CPU pair publication; the separate atomic native gate below establishes its restricted GPU integration |
| [Atomic native renderer](native-scene-atomic-probe.md) | Eleven real target readbacks, nineteen complete GPU vertex readbacks and 71,834 frozen pixel checks; cancellation after inactive pose publication and before normal publication, followed by a successful sample; camera/aspect changes, surface remounting, mounted cleanup and normal exit | Restricted two-placement and large analytic sources; full control lifecycle, arbitrary materials, skin/morph/game rendering and application adoption remain open |
| [Native scene control](native-scene-view.md) | Three actual processes cover playback, source ownership and native callbacks; eighteen target and 36 complete vertex copies pass 109,458 frozen pixel comparisons; each process closes normally after mounted native retirement | Analytic sources; browser leases, camera/transport controls and application rendering parity remain open |
| [Public preparation failures](native-scene-view-preparation-probe.md) | Factory failure, PNG CRC rejection and held/failed source retirement pass 35 scenario and nine harness checks; five targets and ten complete vertex copies pass 28,785 pixel comparisons; normal mounted shutdown | The corrupt PNG fails shared admission, not native WIC execution; browser-source adapters and game fixtures remain open |
| [Animation transport foundation](native-scene-animation-transport.md) | Windows and Linux each pass 42 clock/interval and ownership cases, including 21 new cases; Windows backend compiles with no authored warnings or errors | Portable scope; actual UI coverage is recorded separately below |
| [Native animation controls](native-scene-animation-gallery.md#validation) | Normal composed build has zero warnings/errors; actual native controls pass 14 checks, physical gestures seven and pending-source close five; separate stock media and scene presentation regressions pass on the same payload | Held scrubbing, outside-slider release and held source/pane cancellation pass; no application adoption |
| Native camera input and source-bound inspection | Merged at `cf2156f`. The [inspection gallery](native-scene-inspection-gallery.md) profile passes four runs of all 29 required outcomes with zero failures, exactly 20 slot-A and 1 slot-B packets, normal mounted close, and all ten geometric hits matching `expectedSelectedNodes`. Camera navigation passes three invariant-case runs with 1,138/1,125/1,128 checks and zero failures | Analytic sources on one adapter; no application adoption. The pinned camera harness still describes commit `8a0f36d` and needs re-freezing |

The buffer and pipeline probes used an NVIDIA GeForce RTX 4080 and closed their owned windows
normally with zero retained device owners. The pixel oracle was frozen before
native output; its declared blend tolerance is not a guarantee for every driver.
Full sampler behavior, varying-normal interpolation, perspective/clipping edges,
MSAA, arbitrary transparent scene ordering and game rendering extensions remain outside that
pixel gate. Strict PNG admission retains the original permissive-codec evidence;
it does not relabel it as a successful integrity check. Native decoding retains
its owned stream through actual completion, with current-operation cancellation
latency and decoder working memory explicitly external.

The initial combined build at `c6876f3` passed with zero warnings and errors,
628 unchanged captured inputs and five verified assembly/PDB pairs. Its receipt
records 32 CRLF/LF-only differences between those built bytes and main; raw-byte
equality across those checkouts is not claimed. Correspondence with the earlier
614-input pipeline snapshot found only four documentation differences among its
inputs; camera and paired sampling have separate portable receipts. This combined
build is not a fresh native run and changes no application pin.

The later combined build at `eeb6167` adds the accepted atomic renderer, native
fixture and portable framing helpers. It passes with zero warnings/errors,
639 captured inputs, five verified assembly/PDB/runtime pairs, the PRI and 37
matching notices. Compared with its atomic native snapshot, differences are five
documentation changes and three CRLF/LF-only changes; the three new production
framing files have separate Windows/Linux acceptance. Its same-commit main
checkout has 609 raw-equal inputs and 30 explicit CRLF/LF-only differences. Neither
comparison is a fresh native execution or an application pin advance.

The combined native control and camera build at `dbe10dce` passes with zero
warnings/errors, 668 unchanged captured inputs, five assembly/PDB/runtime pairs,
the PRI and 37 matching notices. All 263 production inputs from the actual
three-mode public-control gate are byte-identical. Six additive Core files supply
the separately tested framing and navigation math. The receipt classifies the
remaining development routes/resources, documentation and CRLF/LF differences.
Actual Linux camera validation rechecks all 644 source inputs, six validation
helpers and eight compiled outputs on the Linux filesystem. This is combined
build/source verification, not a rerun of native interaction or an application
pin change.

Local acceptance records below are relative to
`TestOutput/pending-native-viewer/`. They are ignored evidence, not distributed
fixtures:

| Scope | Receipt |
| --- | --- |
| GPU buffers | `scene-buffer-probe-v1/acceptance-v1.json` |
| Pipeline pixels | `scene-pipeline-native-v1/acceptance-v1.json` and `root-acceptance-v1.json` in that directory |
| Strict PNG | `png-admission-v1/acceptance-v1.json`; original codec observations remain in `png-preparation-v1/acceptance-v1.json` |
| Camera math | `camera-frame-v1/root-acceptance-v1.json` |
| Posed bounds and framing | `scene-framing-v1/root-windows-acceptance-v2.json` and `scene-framing-v1/acceptance-v1.json` |
| Orbit, pan and dolly | `camera-navigation-v1/acceptance-v1.json`; independent numeric correction review in `camera-navigation-review-v1/addendum-v2.json` |
| Paired sampling | `scene-samples-v1/acceptance-final.json` |
| Atomic renderer | `scene-atomic-native-v1/acceptance-v1.json`; actual successful run in `native-v2/receipt.json` |
| Native scene control | `scene-view-native-v1/acceptance-v1.json` and `post-native-v3.json`; actual runs in `native-presentation-v1/`, `native-ownership-v1/` and `native-callbacks-v1/` |
| Public preparation failures | `scene-view-preparation-v1/acceptance-v1.json`; actual run in `native-v1/receipt.json` |
| Animation transport foundation | `scene-animation-transport-v1/acceptance-v1.json`; Linux receipt preserves evidence-helper failures separately from its passing build/tests |
| Native animation controls and gestures | `scene-animation-gallery-native-v1/acceptance-final-v1.json`; controls, physical gestures and pending-source close |
| Animation composed build and regressions | `scene-animation-combined-v1/build-readiness-v4.json`, `stock-native-acceptance-v4.json` and `scene-presentation-acceptance-v4.json` in that directory |
| Initial combined main build | `scene-foundation-integration-v1/root-build-acceptance-v1.json` |
| Atomic/framing combined build and main adoption | `scene-sampling-integration-v1/root-build-acceptance-v1.json` and `root-main-rollout-v1.json` in that directory |
| Control/navigation combined build | `scene-control-integration-v1/root-integration-v1.json` |

The paired renderer's complete revision is now checked through actual GPU staging
and publication. The prior complete GPU geometry and frame survive failed or
canceled CPU sampling. Its first native attempt lacked two required format fields
in capture metadata; that failed report and unchanged readbacks remain preserved.
The correction changed only dev metadata, and the second full native run passed
the unchanged pixel and attribute oracles. Both runs closed their exact owned
windows normally. This does not extend the earlier pipeline's format coverage.

Valid zero-scale animation must remain a per-draw normal diagnostic with later
recovery. `NativeSceneView` and its controller now pass the scoped actual
presentation, source-ownership and native-callback gate. It includes delayed
factory retirement, stale cancellation, the actual completion of a late source
error handler, retained failed owners, hide/remount and mounted GPU retirement.
Injected mount/detach exceptions survive the real WinRT callback boundary.
The additional public preparation gate covers factory failure and corrupt-PNG
admission, including held cleanup, retained failure causes and healthy replacement.
Browser leases and native WIC-operation failure remain additional integration
work. Native animation controls now pass their stated control/session, physical
gesture and pending-source shutdown scope. Camera interaction, inspection, maps and application
adapters remain separate work; the analytic control gate does not close those
application requirements.

## Implementation boundary

| Area | Native implementation target | Adapter responsibility |
| --- | --- | --- |
| Navigation, settings, tables, properties, text and hex | Shared WinUI controls, resources, keyboard behavior and automation peers | Schemas, grammars, values, reference resolution and supported commands |
| Audio, video and images | Existing shared native media/image controls, completed caller and bounded-source adoption | Decoding, source lifetime, loop/cue semantics and format options |
| Models and characters | Shared WinUI viewport with a Direct3D backend extracted from Bethesda; native camera, animation and inspection controls | Normalized scene construction, materials and explicit game rendering extensions |
| Maps and diagrams | Shared native 2D raster/vector/layer presentation and shared 3D viewport | World/cell coordinates, units, layer content, authored diagrams and source links |
| Export and processing | Portable Core/Media documents and executable operations, shared by GUI and CLI | Readers, source-specific policy and declared platform requirements |

Windows rendering belongs in the WinUI project family. Core must not reference
WinUI, Direct3D, WebView or application classes. Media conversion must remain
portable. Native previews should consume owned normalized scene data directly;
GLB serialization remains an export operation and must not become a mandatory,
potentially lossy intermediate for native presentation.

Microsoft documents `SwapChainPanel` as the XAML host for DirectX rendering and
Win2D's `CanvasControl` for native 2D drawing. These support the existing Bethesda
approach; they do not provide the game-specific scene renderer by themselves.
See [SwapChainPanel](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.swapchainpanel)
and the [Win2D quick start](https://learn.microsoft.com/en-us/windows/apps/develop/win2d/quick-start).

## Native donor boundary

Bethesda's `App/Controls/BethesdaSceneViewer/BethesdaSceneViewerControl` hosts a
real `SwapChainPanel`; its lifecycle owns frame recording, resolve/readback,
submission and presentation. `IBethesdaSceneViewerRenderSession12` supplies the
scene, animation time, readiness and synchronization boundary. The accepted
shared host extraction preserves this caller through its application adapter and
an explicitly supplied graphics owner. Game rendering and map extraction remain
separate from that host adoption.

Do not move the existing graphics classes unchanged into Shared.
`BethesdaSceneViewerGraphicsContext12` uses application singletons and caches
pipelines by `BethesdaGame`.
`GpuSwapChainSurface12` already includes HDR tonemapping and water/depth snapshot
behavior beyond surface ownership. Those passes and Bethesda scene types need an
application backend boundary. Preserve the current single-recorder and monotonic
fence rules when separating device ownership.

Deformation also requires explicit policy. Bethesda's native animation path can
automatically select dual-quaternion skinning, while the neutral glTF-style path
must preserve its linear weighted skinning behavior. Reusing the native host does
not authorize changing that algorithm, reducing influence sets or dropping matrix
and morph tracks. Its current pose evaluator decomposes rest matrices into TRS,
which cannot preserve every shared shear/singular/full-matrix case unchanged.
Camera raycasts in NMT currently support walking and ceilings;
object inspection is a new capability there and needs its own acceptance evidence.

Review the actual distributed dependencies when extracting these donors. In
particular, the pinned Win2D 1.4.0 NuGet package declares Microsoft's Win2D EULA;
its repository source license alone does not establish the package's terms. Keep
existing notices and obligations until the distribution review is complete.

## Extraction and adoption sequence

### Rendering donor clarification — September 28, 2026

The owner reiterated that Bethesda is the rendering reference, including its
partial Bring Your Own Shaders design for a programmable world explorer spanning
simple and demanding games. AWE remains the GUI reference and first application
migration. It must not define the upper limit of the shared renderer.

At Shared `40054cb` / runtime `a48c9a3`, `SceneShaderCompiler` loads one embedded
`Scene.hlsl`; `ScenePipelineResources` fixes vertex/resource bindings and pipeline
families. This is a useful default renderer, not an implemented application shader
extension API. BMT's current implementation checkout at `abc0c6ac` contains
per-game shader seams (`GameShaderPair`, water/grass profiles), shader compilation
and bytecode caching, background world preparation, residency and draw batching.
Those implementations are the donor; their existing Bethesda-specific dependencies
must remain behind application adapters. Neither source inspection nor Starfield
format support proves performance or visual fidelity for a complete Starfield world.

Before further AWE renderer migration:

Shared `67ca4fe` completes the next construction/ownership increment: the default
scene backend uses `ShaderPipelineResources` for its native root and PSOs, while
applications can supply complete graphics/compute descriptions and arbitrary
root layouts. Fourteen new native cases and the actual default-renderer GPU gate
pass; [the component record](shader-infrastructure.md) separates those checks
from BMT adoption. Pass scheduling, binding restoration and world residency below
remain unimplemented at this boundary. A custom shader/pipeline test is not a
completed BMT world-rendering migration.

1. Extract BMT's reusable device/resource, pipeline, pass and world-residency
   machinery into the existing Shared graphics family. Preserve the current
   native host, normalized documents, ownership and application checkpoints.
2. Establish application-supplied shader/pipeline and resource-binding contracts,
   including pass dependencies, geometry/deformation, depth and inspection
   outputs. Keep game interpretation and shader families in adapters; do not
   require a Core edit or a new branch in the default shader for each game.
3. Exercise an actual BMT rendering path through that shared implementation,
   preserving its output, picking and resource lifetime. Use representative
   world workloads for residency, cancellation, culling and frame-cost evidence.
   A shader-swapping sample alone does not close this boundary.
4. Adopt the extracted foundation in AWE, keeping the existing standard material
   path as a default and retaining richer AWE/NMT deformation semantics. Resume
   component retirement only after that consumer's parity checks pass.

This refines the rendering work within milestone 4, not the six-milestone scope
or AWE → NMT → BMT → OTV application order. Existing common UI/media work and
portable GLB/Blender exports remain in place. The detailed historical sequence
below describes completed increments; it does not authorize continuing a
fixed-shader feature chase in place of this programmable boundary.

1. Retain the completed native-host inventory and dependency/provenance boundaries.
   Continue the separate camera, picking and map inventory before extracting those
   implementations. Bethesda's renderer is not assumed to implement every AWT or
   NMT animation/material path.
2. Preserve the accepted native host and actual Bethesda adapter, including their
   resize, cancellation, pane and closure behavior. Device-failure evidence remains
   tied to its recorded gallery cases; a host gate does not establish scene parity.
3. Extend the accepted scene foundation into an atomic renderer and owned native
   scene control, then validate their actual integration. Preserve full
   skin influences, hierarchy, instances, morphs, cubic and matrix animation,
   texture behavior and source metadata. Port rendering extensions explicitly and
   compare rendered output and sampled poses with existing application fixtures.
4. Adopt AWT Models/Levels first, then NMT's applicable viewers, while extending
   Bethesda's shared native adoption. Preserve AWT matrix sampling and NMT native
   pose/effect behavior. Replace camera, animation and inspection UI with shared
   native controls as those behaviors pass parity.
5. Extract reusable 2D map/layer presentation, source-bound inspection, selection
   history and coordinate-aware 2D/3D focus. Preserve Bethesda's visibility,
   occlusion and repeated-click rules. Add native character/dialogue presentation
   through the same contracts. Oregon Trail only receives applicable controls.
6. Remove superseded browser hosts, viewer assets and runtime dependencies from
   each application after all their actual callers, including capture commands,
   are migrated. Inventory other callers before removing a dependency. Optional
   exported HTML remains a separate output format, not an embedded GUI substitute.

## Acceptance

Each application retains its own workflow in
[application-migration-workflows.md](application-migration-workflows.md). A native
surface, static scene or successful export alone does not complete viewer parity.
Record the actual rendering backend in receipts; native desktop input against a
browser-hosted scene must not be labeled native rendering.

Require geometry, animation and material comparisons; exact and bounds picking;
duplicate placements; hidden/occluded objects; source replacement during rendering;
nonaccumulating deformation; camera continuity; repeated open/close and GPU resource
cleanup. Native controls and rendered-object navigation need keyboard access,
automation identifiers, theme/DPI/resizing and immediate localization checks.

Windows viewport capture and interactive rendering report their platform and GPU
requirements accurately. Existing CLI names, options, defaults, exit codes, JSON
and file outputs remain compatible. AWT's existing Windows STA/offscreen PNG
capture also preserves absolute animation time, explicit poses and reframing after
sampling; it is separate from portable model export. Portable processing and applicable Linux/macOS
behavior must remain independently buildable and testable without a browser or
Windows rendering dependency. Unavailable fixtures and backend gaps remain open.
