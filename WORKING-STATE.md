# Current implementation work

Updated September 27, 2026. The six-milestone completion program, original
requirement identifiers and TB1–TB6 remain active and incomplete. AWE is the
active Foundation consumer; migrate AWE → Neversoft → Bethesda → Oregon Trail.
Bethesda's session is paused; the owner authorized Foundation to take its pending
Shared work on September 27. Shared implementation,
consumer integration and release acceptance remain separate states.

## Current source and active work

| Checkout | Runtime/adoption checkpoint and pin | Current work |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared` (`main`) | Runtime `91cf768`, GPU harness `f9b94be`; preceding billboard contracts `5ff50b5` | Typed native billboard presentation, reflected-face culling and inspection integrated. Core 229, native 109 and actual GPU 16-case checks pass. Extended Blender lowering and game-fixture parity remain open. |
| `C:/dev/Multitool/AweMultitool` (`migration/foundation-pin`) | Main `4ad3966`, tested adoption `761a9a0`, exact Shared `f9b94be92a80929cf5485977395a794198784a3a` | Portable Release, all 227 selected model/CLI cases and Windows GUI Release pass. GUI compiled, not launched. Exact current adoption is in `docs/shared-animation-adoption.md` in AWE. |

Current component: Core `ScenePresentationWorkspace`, `SceneBillboardEvaluator`,
pose/source validation and orthogonal corrections; native `SceneRenderer`,
`SceneWindingPolicy`, material admission, preparation, inspection/collision setup;
and focused Core/native/GPU fixtures. All runtime edits are committed in canonical
Shared; the consumer contains only an exact pin and adoption record.

Typed facing executes after animation and inherited parent presentation. Native
rendering and picking share the correction and preserve source culling versus final
geometric Front/Back semantics. Conservative preview bounds include nested pivots,
anchor offsets and unfaced fallback states. Source pose buffers remain unchanged.
See [implementation and evidence](docs/native-typed-billboard-presentation.md).
Camera-affected skins, sampled shear/singular axes, authored-front skinned culling,
Blender extended constraints and source-specific adapter/engine parity remain open.

Clock Part B retains public tuple APIs, preserves perceptible steps, and reports the
2^-11-second tier separately from value and key-placement error. The first Blender
check exposed four redundant proof-boundary intervals around a continuous ramp.
`7cb72eb` compacts exactly matching affine continuations before key emission without
loosening admission, error bounds or the failing test. Authored knots and real loop
jumps remain. New linear/cubic and segmented/ordinary API cases cover this repair.

PREMUL selection is per portable base-texture use. Actual render-state equations,
alpha tests, explicit source layers, data/non-base and opaque inputs retain packed
channels. Mixed uses share one payload extraction and own separate image datablocks.
The 28 C# routing cases and 90 importer test methods pass; importer tests mock Blender
surfaces and do not establish rendered texel/filtering fidelity. PREMUL fidelity rows
remain Degraded with a 1/255 allowance and unknown observed error.

All Shared/AWE checks are terminal. Source is released and AWE is clean. Default
4 GiB admission, isolated compilation and one node remain; no override was used.
Original Bethesda worktrees, its application checkout/pin and peer dirty paths are
preserved. No backup generations, payload copies, new worktrees or public pushes.

Verified files for the PNG-preparation component: Shared `Png/PngExporter`,
`ImageAlphaAnalyzer`, `ImageAlphaFacts` and focused tests; AWE `LooseImageFile`,
`ITextureSource`, `LooseTextureSource`, `TextureSourceCache`, `GameTextureLibrary`,
`GrannyTextureLibrary` and focused tests. Shared Release and all 23 scoped tests pass. Those earlier component checks remain source-scoped.

Verified runtime files for the preceding decoder component:

- Shared: `Media/Images/ImageFrameDecoder.cs`, `ImageThumbnailDecoder.cs`.
- AWE: `LooseImageFile`, `ITextureSource`, `LooseTextureSource`,
  `TextureSourceCache`, `TexturesTab`, `SceneArtLibrary`,
  `GrannyModelSourceTextures`, `ArchivePreviewOperation`, `TextureExportOperation`.
- Regression details: AWE `docs/bounded-image-thumbnails.md`.

Framework source is edited only in canonical Shared. Consumer submodules adopt
exact committed source; other application pins are not moved implicitly.

## Latest verification

Receipts are under canonical Shared `TestOutput/archive-waveform-20260914/`.

| Receipt | Scope and result |
| --- | --- |
| `TypedBillboardAweBuild01/Tests01/Gui01` | Tested `761a9a0`, exact Shared `f9b94be`: portable Release (37 existing warnings), all **227** model/CLI/Granny cases, Windows GUI Release (zero warnings/errors) pass. Pinned native renderer compiled/copied by the GUI build; AWE not launched. |
| `TypedBillboardCoreBuild02/Tests02` | `91cf768`: Release, 45 existing warnings; all **229** selected pose/presentation/inspection cases pass. Initial two compatibility failures were repaired without changing their tests. |
| `TypedBillboardNativeBuild01/Tests01` | `f9b94be`: Release, 25 existing warnings; all **109** selected native admission/presentation/inspection cases pass. |
| `TypedBillboardGalleryBuild01/Gpu01` | `f9b94be`: Windows Release passes; five existing code warnings and two NU1900 warnings. Actual matching GPU payload passes **15 raster cases + one mounted lifecycle case**, 27 query batches, 227 final assertions; sources and graphics leases released, normal closure, no failures. No physical click/drag acceptance. |
| `FacingFoundationAweBuild01/Tests01/Gui01` | Tested AWE `257bd4b`, main `74f00b7`, exact Shared `1ce2229`: portable Release passes with 37 existing warnings; all 227 selected model/CLI/Granny cases pass; Windows GUI Release passes with zero warnings/errors. Compiled, not launched. |
| `FacingFoundationCoreBuild02/Tests02` | Runtime `7cb72eb`: Release passes with 45 existing warnings; all 140 selected clock, billboard, reflected-face and source-node cases pass. Later `1ce2229` changes only a private Blender collection parameter. |
| `FacingFoundationMediaBuild02/Tests03` | `1ce2229`: GLB/Media Release and all 301 selected clock/property/carrier cases pass. Tests01 had an invalid runner filter and executed no cases; corrected Tests02 passed before the clock continuation repair. |
| `FacingFoundationBlenderBuild03/Tests02`, `Build04/Tests03` | `7cb72eb`: all 194 selected clock/matrix/property/package/billboard/PREMUL cases pass. Final `1ce2229` build passes with two existing warnings and all 28 affected PREMUL cases pass; no changed-file diagnostics. Initial Tests01 had one real clock failure, retained with diagnostic evidence and repaired in `7cb72eb`. |
| `FacingFoundationPythonTests01` | Importer source `5ff50b5`, unchanged through `1ce2229`: all 90 Python methods pass, including per-use alpha ownership, schema admission, numeric animation, bind projection, display blending and transmission. Mocked Blender surfaces; no rendered comparison. |
| `SignedAllowanceAweBuild02` | AWE `f928978`, Shared `e50a1d9`: portable Release passes with 14 existing warnings. `SignedAllowanceAweTests01` timed out before executing tests at the 4 GiB admission floor; GUI check did not start. Build01 was interrupted without a terminal receipt; its partial output is preserved. |
| `SignedAllowanceCoreBuild02/Tests02` | Shared `e50a1d9`: Release passes with 45 existing warnings, no changed-file diagnostic; all 17 focused cases pass. |
| `SignedAllowanceMediaBuild01/Tests01` | Shared runtime `b4f83c8`: Release passes with 81 recorded warnings, no changed-file diagnostic; all 25 signed-lane cases pass. Later `e50a1d9` changes only Core/Blender test code. |
| `SignedAllowanceBlenderBuild02/Tests02` | Shared `e50a1d9`: Release passes with two existing warnings, no changed-file diagnostic; all 62 signed-lane, layer, bind and skin cases pass. |
| `ImageChannelsAweBuild02` / `ImageChannelsAweTests01` | AWE `7575c69`, pin `35fd68f`: portable Release passes with 14 existing warnings and no changed-file diagnostic; all 217 selected cases pass. Windows GUI Release also passes with zero warnings/errors (`ImageChannelsAweGui01`), compiled not launched. |
| `ImageChannelsSharedBuild01` / `ImageChannelsSharedTests01` | Shared `35fd68f`: Release passes with 102 existing warnings and no changed-file diagnostic; all 31 channel/pixel cases pass. |
| `ArchiveMediaOmtAweBuild02` / `ArchiveMediaOmtAweTests02` | AWE `972825a`, pin `96fd21c`: portable Release passes with 14 existing warnings and no changed-file diagnostic; all 189 selected cases pass. Later Windows GUI compilation passes at `7575c69` below. |
| `OmtEncodingCoreBuild01` / `OmtEncodingCoreTests01` | Shared `96fd21c`: Release passes with 45 recorded warnings and no changed-file diagnostic; all 13 binary-reader cases pass. |
| `TexturePngSharedBuild01` / `TexturePngSharedTests01` | Shared `df41387`: Release passes with 102 existing warnings and no changed-file diagnostic; all 23 PNG/alpha cases pass. |
| `TexturePngAweBuild01` / `TexturePngAweTests01` | AWE `82fa52f`: portable Release passes, 37 existing warnings and no changed-file diagnostic; 170 selected cases pass, seven explicit corpus cases excluded. |
| `TexturePngAweGui01` | AWE `82fa52f`, pin `df41387`: Windows GUI Release passes, zero warnings/errors; compiled, not launched. |
| `ImageFrameSharedBuild01` / `ImageFrameSharedTests01` | Shared `d78cacb`: Release passes, 102 existing warnings and no changed-file diagnostic; all 29 decoder tests pass. |
| `ImageFrameAweBuild02` / `ImageFrameAweTests02` | AWE `88bae11`, runtime `caaf214`: portable Release passes, 14 existing warnings and no changed-file diagnostic; all 222 selected image, thumbnail, export, scene-map and Granny reader/builder cases pass. |
| `ImageFrameAweGui01` | AWE `88bae11`: Windows GUI Release passes with zero warnings/errors; compiled, not launched. |
| `FirstFrameAweGui01` | Earlier AWE `23cab48` / Shared `b2ccb51`: Windows GUI Release passes, zero warnings/errors. Ordinary GUI startup subsequently succeeded; folder-picker interaction was stopped with Escape. This is not acceptance of the new source. |

Builds use default 4 GiB admission, isolated compilation, one node and existing
restore assets. No clean restore, publish, Linux/macOS or broad corpus result is
inferred from these checks. No desktop interaction is running.

## Next acceptance and remaining scope

AWE `761a9a0 / f9b94be` passes portable/Windows GUI Release and 227 focused model/CLI cases. Continue actual AWE native/GUI acceptance and remaining workflow implementation. Existing AWE
operations already delegate packaging and result formatting to Shared; no version
assumptions or retired blend reason-code dependencies required an application repair.
Typed billboard native scheduling, rigid rendering and reflected-culling integration
now pass focused Core/native/GPU checks. Billboards phase 2 still needs camera-affected
skins, Blender constraints/culling, reader adapters and engine/fixture parity.
The preserved research includes later corrections to the revision-4 proposal; its
numerical emulations do not substitute for real Blender or engine evidence.

The channel control is implemented and adopted in AWE Textures/Archive/Files.
Next native acceptance is actual channel selection, hidden RGB/alpha presentation,
replacement/clear, keyboard, localization, resizing and zoom/pan retention. No
channel-control desktop interaction was attempted for that earlier increment. The 64 MiB media-admission
repair preserves image and archive read bounds; actual native playback above the
former limit remains unverified. Continue
AWE's remaining native/domain and processing integration. Native browser mode/focus,
collapse, source replacement, media lifecycle, localization and DPI interaction
remain open where no actual consumer evidence is recorded. Preserve richer
renderer fallbacks until matching material/animation/inspection parity passes.
Full ownership/complexity/analyzer coverage, clean recursive publish and platform
validation remain outstanding. Advance to the next application only after AWE's
applicable integration gates pass; do not equate this component with migration.

Foundation has taken over the pending Shared work while Bethesda is paused. BMT
application work/pins remain preserved. Read the current [coordination file](INTER-SESSION.md) before shared changes.
D1 additive set B is owner-confirmed. Independent GLB/Blender outputs, reported
loss bounds, no dropped clips, retained writer rules and no feature flags remain
requirements. Higher-degree Granny scale/shear and broader corpus/engine fidelity
retain their recorded evidence gaps.

## Plan and historical evidence

- [Completion program](docs/completion-program-2026-09-12.md)
- [Serial migration and accepted revisions](docs/serial-application-migration.md)
- [Application workflows](docs/application-migration-workflows.md)
- [Shared component ledger](docs/shared-foundation.md)
- [Thumbnail and waveform additions](docs/browser-thumbnail-waveform-scope.md)
- [Model-export design and ownership](docs/model-export-coordination.md)
- [Consolidated handoff and original source documents](docs/foundation-handoff-2026-09-22.md)
- [Historical checkpoints and source-scoped receipts](WORKING-HISTORY.md)

Keep this file focused on current source, active files, latest results and the next
action. Update those sections in place. Preserve meaningful superseded evidence
in the history or component record without treating old measurements as new checks.

## Operating constraints

Use ordinary Git checkpoints; routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Do not edit a
repository during its live build/test. Preserve peer-owned mailbox/handoff work
and the preexisting `WinUI.Direct3D12/LICENSE.BMT.txt` deletion. No public pushes,
hosting changes, packages or releases are part of ordinary implementation.
