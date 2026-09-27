# Current implementation work

Updated September 27, 2026. The six-milestone completion program, original
requirement identifiers and TB1–TB6 remain active and incomplete. AWE is the
active Foundation consumer; migrate AWE → Neversoft → Bethesda → Oregon Trail.
Bethesda also has the owner's authorized parallel session. Shared implementation,
consumer integration and release acceptance remain separate states.

## Current source and active work

| Checkout | Runtime/adoption checkpoint and pin | Current work |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared` (`main`) | Runtime `96fd21c`; image channels in progress | Borrowed binary views preserve request cancellation. Adding normalized image-channel display to the existing shared native control. |
| `C:/dev/Multitool/AweMultitool` (`migration/foundation-pin`) | Runtime/tested `972825a`, Shared `96fd21c`; channel adoption in progress | OMT PNG encoding and shape parsing retain source cancellation. Archive/Files separate image byte limits from media admission. Portable Release and 189 focused cases pass. Textures/Archive are adopting shared channel inspection; registered Granny loose textures now also delegate alpha scanning/PNG encoding to Shared. |

Current component files: Shared `Images/ImagePreviewControl`, portable channel
conversion/types, localization and focused tests; AWE `TexturesTab`, `ArchiveTab`,
`GrannyModelSourceTextures`, focused tests and component records. No live build.
Other application pins remain untouched.

Verified files for the PNG-preparation component: Shared `Png/PngExporter`,
`ImageAlphaAnalyzer`, `ImageAlphaFacts` and focused tests; AWE `LooseImageFile`,
`ITextureSource`, `LooseTextureSource`, `TextureSourceCache`, `GameTextureLibrary`,
`GrannyTextureLibrary` and focused tests. Shared Release and all 23 scoped tests pass. All handles are terminal and file claims released.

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
| `ArchiveMediaOmtAweBuild02` / `ArchiveMediaOmtAweTests02` | AWE `972825a`, pin `96fd21c`: portable Release passes with 14 existing warnings and no changed-file diagnostic; all 189 selected cases pass. Windows compilation follows the image-channel increment. |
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

Finish shared channel inspection and actual AWE adoption, then compile the Windows
GUI and run affected pixel/texture/preview cases. The preceding 64 MiB media
admission repair preserves image limits and archive read limits; current native
playback above the former limit remains unverified. Continue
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
