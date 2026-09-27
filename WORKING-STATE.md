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
| `C:/dev/Multitool/Multitool.Shared` (`main`) | Verified signed-lane checkpoint `e50a1d9`; clock integration `07d3622` | Signed-lane allowance passes Core 17, GLB 25 and Blender 62 focused cases. Clock Part B preserves public tuple APIs and enforces the 2^-11-second threshold even for slowly varying channels; compilation/tests await memory admission. |
| `C:/dev/Multitool/AweMultitool` (`migration/foundation-pin`) | Main `487acf7`, tested `f928978`, exact Shared `e50a1d9` | Adopts signed-lane reporting; portable Release passes with 14 existing warnings. Tests did not start because memory admission timed out; GUI compilation remains pending. Earlier `7575c69 / 35fd68f` passed portable/GUI Release and 217 image/preview cases; those results remain scoped to that source. |

Current component files: Core `SceneClockConversion`, `SceneClockPrecision`,
`SceneClockMap`, `SceneClockTimeTier`; Media `ModelGltfClockLowering` and property
conversion; Blender clock/matrix conversion and admission; focused clock tests.
AWE is clean and consumes an immutable submodule copy of `e50a1d9`. Its portable
build is terminal; tests were stopped before execution by the 4 GiB admission
floor (about 2.2 GiB free). All build/test handles are terminal. Other application pins are untouched.
Paused Bethesda worktrees retain their original dirty
source; the earlier claim that all were merged/safe to remove is superseded.

Signed-lane and clock source were carried forward verbatim before integration fixes.
The prepared PREMUL change uses CHANNEL_PACKED everywhere, contrary to the recorded
route-dependent ruling, so it will need correction rather than wholesale adoption.
Clock Part B integration fixes are implemented, including legacy API compatibility,
constant-output handling, threshold enforcement and writer regressions. Compilation
and focused tests are pending memory admission; no acceptance is claimed yet.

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

First compile and run the focused Core/Media/Blender clock checks at **07d3622**
when the maintained 4 GiB admission floor is available. Then finish AWE's pending
model-operation and GUI checks at its signed-lane pin, and deliberately adopt the
clock commit after Shared checks pass. Do not repeat passed signed-lane suites
unless related code changes. PREMUL requires the route-policy correction described
above; paused source remains intact. Billboards phase 2 remains outstanding.

The channel control is implemented and adopted in AWE Textures/Archive/Files.
Next native acceptance is actual channel selection, hidden RGB/alpha presentation,
replacement/clear, keyboard, localization, resizing and zoom/pan retention. No
desktop interaction was attempted for this increment. The 64 MiB media-admission
repair preserves image and archive read bounds; actual native playback above the
former limit remains unverified. Continue
AWE's remaining native/domain and processing integration. Native browser mode/focus,
collapse, source replacement, media lifecycle, localization and DPI interaction
remain open where no actual consumer evidence is recorded. Preserve richer
renderer fallbacks until matching material/animation/inspection parity passes.
Full ownership/complexity/analyzer coverage, clean recursive publish and platform
validation remain outstanding. Advance to the next application only after AWE's
applicable integration gates pass; do not equate this component with migration.

Bethesda retains billboard phase 2, clock Part B, signed-skin allowance and PREMUL
work. Read the current [coordination file](INTER-SESSION.md) before shared changes.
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
