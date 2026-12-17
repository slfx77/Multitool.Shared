# AWE Files native model previews

This is an application adoption increment within Milestones 3/4. It does not
complete Files, all model readers or the six-milestone program.

## Explicit Files Granny animation sources

AWE `3083cb4` adds the Files animation-source adapter; `5d4bc82` moves metadata
search to the existing Shared latest-only worker and corrects ValueTask disposal.
The exact Shared runtime pin remains `8b0ff66`; no shared renderer or playback
implementation is copied or changed.

After the reader identifies `awt.grn` or `awt.gr2`, native controls offer bind
pose, this file's animations, or another explicitly selected source record. An
AutoSuggestBox searches original authored paths and displays occurrence indices
so identical names remain selectable. Search is metadata-only, generation-aware,
bounded to fifty displayed candidates, and cancels or rejects stale query/source
results. Filename matches are candidates, not a claim that their contents contain
valid compatible clips. A typed pathname alone never opens a new source.

`ArchiveModelAnimationOptions` maps the chosen original reference through the
existing borrowed `ArchiveModelAssetSource` projection. Immutable reader options
carry its exact occurrence and a source-root-relative `./` path, avoiding basename
fallback to a neighboring file. The existing Granny readers and portable preview
operation validate bytes and compose the model. No payload is read during search
or option capture, and the metadata projection never takes ownership of the
browser source.

The GUI passes those options through normal leased, cancellable preparation and
the existing Shared native presenter and animation transport. Same-model option
changes retain the camera; a different focused record or source generation resets
the choice. Existing preview retirement closes transient selectors and drains the
search job. Live localization binds retained controls and unopened options.
Checked original exports and cached model thumbnails do not inherit the focused
preview's animation choice.

`FilesAnimationAweBuild01` and `FilesAnimationAweTests01`, tied to `3083cb4`,
pass portable Release and **59/59** focused cases with no skips. Sixteen new cases
cover prepared-format admission, immutable options, exact root/duplicate identity,
original-order candidate filtering, loose-source mapping, source ownership,
metadata limits, unsafe/foreign/unreadable records and cancellation. Existing
preview, Granny and thumbnail cases remain in that focused run. The actual reader
checks retain Granny 1 matrix animation and distinguish a valid Granny 2 root
occurrence from malformed duplicate and neighboring records.

The portable build records 15 warnings: 14 in unchanged tests and one new CA2012
warning corrected in `5d4bc82`. `FilesAnimationAweGui01` at `5d4bc82` passes with
two new S108 warnings. AWE `60a9403` documents the canceled-owner catches and puts
source controls beside Preview; routine guidance moves to a live-bound accessible
tooltip, while errors/refinement remain inline. `FilesAnimationAweGui02` passes
locked Windows Release with **zero warnings and errors**.

Actual Gui01 checks the own one-second matrix clip and visible seeking, separates
root `idle.gr2 [2]` and `[4]` from `models/idle.gr2 [3]`, rejects malformed record 2,
and recovers through valid record 4 without changing the model or export checks.
The external `root-placement` clip lasts two seconds and visibly differs at zero,
one and two seconds; native slider values are normalized 0..1000. Gui02 checks the
compact header, accessible help and stable choice IDs, plus Tab/Up/Enter selection
of exact record 4. Data/Assets navigation retains that choice and returns stopped
at zero without automatic replay. Earlier findings are preserved in Gui01.

The 2,628-byte cabinet and manifest identify original occurrences, authored poses
and payload hashes. Each launch records seven actual build hashes. All receipts
are under `TestOutput/archive-waveform-20260914`. PID43936 is open for review;
PID55000 closed normally before the final rebuild. These synthetic interaction
checks do not establish private-game fidelity, numeric rendered-pose/camera parity,
in-flight replacement, live localization, narrow layout/DPI or release acceptance.

## Native Files model thumbnails

AWE `84817aa` adopts canonical Shared `8b0ff66`. Initial application work
`4e83aa6` / `b88c63a` adds Files artwork for admitted OMT, ASE, Granny and GLB
models through the existing Shared native thumbnail producer and the application's
512 MiB persistent cache. This reuses model preparation and native capability
admission; unsupported scenes retain explicit diagnostics. The generic artwork
frames the full model isometrically, sampling an authored layered timeline at
zero, otherwise the first available clip at zero or the rest pose. It does not
invent an actor identity, face anchor or idle animation.

Cache identity includes the exact catalog occurrence, observed primary and
companion bytes, reader options, appearance recipes, selected scene and native
capture state. The portable preparation operation observes the same streams used
by the readers. Shared `a85fb25` and AWE `e3fde73` repair persistence for compressed
archives: bounded forward-only observations hash consumed bytes and logical
offsets using the captured extent, without copying the payload or querying an
unsupported stream position. Existing seekable transcript encoding is unchanged.
Read failures and invalid observed lengths prevent reuse; unread tails are not
represented as verified content. Shared `8b0ff66` contains the subsequent analyzer
cleanup, adopted by AWE `84817aa`.

Capture retains a source lease until retirement. Files drains thumbnail work
before disposing the native producer and releasing its browser lease. Preview
focus remains independent of export checks, and the existing List/Thumbnail modes
retain their owners. Current metadata includes pose and source diagnostics,
including when pixels come from the cache.

Portable Release and **52 Shared / 66 AWE** focused cases pass; the final analyzer
cleanup also passes its **16 changed Shared cases**. Shared's two newly introduced
analyzer warnings were fixed, leaving 104 existing warnings in its portable build.
The AWE portable build recorded 38 warnings, including the Shared warning fixed
by that cleanup, with none in changed AWE files. Earlier receipts remain tied to
their tested commits.

`FilesModelThumbnailAweGui01` passed locked Windows Release with zero warnings and
errors. Actual ASE/Granny artwork, distinct duplicate geometry, independent export
checks and List/Thumbnail continuity passed. Disk inspection then exposed the
forward-only persistence defect repaired above; that GUI run does not establish
cache acceptance. Final `FilesModelThumbnailAweGui02` locked Windows Release
passes with 23 existing warnings and no errors. Its actual gallery renders the
six ASE/Granny models and creates six separate 96x96 cache files. After normal
closure and reopening, those files remain byte-identical and no alternate cache
entries are created. This checks persistence, not GPU-work or latency metrics.
The same payload renders a loose GLB quad and a companion-textured OMT shape.
The first one-sided OMT fixture faces away from the default isometric camera;
collision-only content retains its explicit diagnostic fallback.
PID27256 subsequently closed normally before the animation-source build above;
the preceding three GUI processes also closed normally. Initial capture recovery
is recorded as a tool issue.
Build/test/interaction receipts and cache file hashes are under
`TestOutput/archive-waveform-20260914/FilesModelThumbnail*`.

## ASE and Granny companion integration

AWE runtime `ddc3400067d05ca8c166ef83476e1ab78ef30f51` adopts canonical Shared
`7a2ec8218804d43b78c82dc5c4a5486c4a97b1d7`. Shared adds a decoded `Preview`
read purpose; existing conversion and inspection values and conversion-unit
requirements remain unchanged. Files routes ASE, GRN and GR2 hints through the
registered model operation, which probes the original bytes before selecting a
reader. It reuses the existing native presenter, camera, animation and inspection.

`ArchiveModelAssetSource` is a borrowed metadata projection over the retained
catalog. Authored companion paths map to exact original records, including opaque
cabinet/disc keys and duplicate occurrences. Unsafe authored paths are excluded
with a diagnostic; changed seekable lengths are rejected before parsing. Original
JSON asset identity is retained in the prepared scene. Preparation closes its own
streams and metadata view, leaving the browser source owner intact. It does not
extract a folder or archive or open an artist-machine pathname.

ASE preparation uses the existing donor resolver and appearance builder. The
small `IAseTextureLibrary` seam keeps class, donor-class, loose bitmap and
shape-anchored OMT precedence. OMT binding lookup retains original names with
existing metadata budgets, so export-renamed duplicates cannot hide ambiguity.
Normal archive export naming is unchanged. Encoded loose companions are limited
to 128 MiB in aggregate, decoded frame storage to 512 MiB, with bounded metadata,
containers and requested images. Shared frame discovery admits the complete frame
set before existing image normalization/alpha analysis; first-frame metadata
inspection also supports valid APNG artwork.

Granny uses its maintained source readers and complete prepared geometry, skins,
materials and explicit animation options. Files starts at bind pose; Models keeps
its existing animation chooser. The portable operation supports explicit own or
external clip selection, including an exact duplicate occurrence. Physical units
remain unknown unless supplied rather than being invented for preview. Contents,
checked original exports and source-generation retirement keep their existing owners.

Locked portable Release and **180/180** focused cases pass, with 14 existing
warnings and none in changed files. Checks cover prepared pixels/geometry, both
Granny versions, explicit clips, source and stream ownership, duplicate models and
companions, unsafe paths, source growth, ASE donor/texture precedence, complete
frame budgets, OMT inspection/conversion and existing model/level preparation.
Initial interface omission, original-name lookup defect and two test-fixture
setup issues were repaired; failed receipts remain. Build receipts use
`FilesCompanionAweBuild01`–`04`; tests use `FilesCompanionAweTests01`–`03` under
`TestOutput/archive-waveform-20260914`.

`FilesCompanionAweGui01` locked Windows Release passes with **zero warnings and
errors**. Its actual GUI opens the 4,943-byte synthetic InstallShield cabinet and
renders green companion-textured ASE, blue companion-textured Granny 2 and the
white one-bone Granny 1 fixture. ASE seeking to 0:00.814 changes the displayed pose
and clock. Native triangle picking identifies Granny record `records/00000004`
and distinct same-name ASE records `records/00000007` and `records/00000008`.
The first duplicate stays checked for export while the second is previewed and
picked. **Open source** shows the second original identity; collapsing Properties
retains its pick and highlight. PID58268 remains open on that state for review.
Seven assembly hashes, `interaction.json` and fixture provenance accompany the
receipt. Initial blank/capture-error recovery is recorded as a tool limitation;
the recovered actual window passed the checks above.

## Compact native presentation checkpoint

AWE `902fc7cb8799096e0d03215651407c878f898a58` adopts Shared
`47aac1fbde7f2a704e8092337f21980e098d4630`. Native warnings retain their severity,
summary and count in the InfoBar; the native **Details** button opens the complete
selectable, scrollable text in a flyout instead of reserving viewport height.
The flyout closes when its pane leaves view, its source is replaced or canceled,
or its control is disposed. Live language changes update the retained controls
without rebuilding or resampling the scene.

Files properties use a retained native Expander. Assets starts collapsed and Data
starts expanded, with separate choices retained for the current application
session. Explicit **Open source** expands the relevant properties. Toggling the
panel preserves the source, selection, camera and playback owners.

`CompactSceneAweGui02` locked Windows Release passes with 23 existing warnings
and no errors. Actual GUI checks confirm that Data starts expanded and fills the
available height, while Assets starts collapsed. Complete warning text wraps
without clipping. Mouse and Enter open Details; Escape dismisses it. The stock
flyout consumes the first outside click for light-dismiss; the next click
navigates to Data, where no warning remains. Returning to Assets preserves its
collapsed properties and the same OMT occurrence.

Rasterized picking selects `records/00000001`; **Open source** expands its
properties. Collapsing the header retains the exact pick identity and highlight
while restoring viewport space. The header was clicked by coordinates because
the UIA Expander target landed inside its content. PID56976 remains open in
Assets with properties collapsed and the second shape picked. These changes are
UI-only, so portable tests were not rerun.

Receipts are `CompactSceneAweGui01` and `CompactSceneAweGui02` under
`TestOutput/archive-waveform-20260914`. Initial centered Data properties and
clipped flyout text remain recorded in the interaction evidence; the final
stretch and flyout-width fixes pass the checks above. Narrow-window/DPI, long
localized text and source-retirement dismissal still need dedicated GUI checks.
Earlier rendering and inspection evidence below remains tied to its original
checkpoints.

## OMT companion integration

AWE `1511ba7` adds Files preview of exact OMT shape occurrences using the existing
`OmtModelAppearanceBuilder`. `ArchiveModelPreviewOperation` is registered for
portable execution; the GUI supplies its current browser lease and cancellation.
`OmSceneSource.Borrow` retains the catalog's descriptor instances and reads shape,
material and canvas ranges through that same `OmtAssetSource`. No isolated shape
file or path-based companion search is used. Prepared geometry/images are owned;
the native presenter independently retains the source snapshot while displayed.

Duplicate shape names/IDs preserve directory occurrence identity. Ambiguous
material/canvas links remain explicit failures. Existing collision visibility,
geometry preparation, wrapping and alpha behavior are unchanged. Native capability
admission still decides whether the prepared scene can be displayed. Contents and
original export remain separate. Models source-detail presentation also selects
the Shared string catalog, restoring the application catalog for its own records.

Locked portable Release passes with 14 existing warnings, none in changed files.
All **56/56** focused cases pass, including exact duplicate geometry, material and
canvas pixels, collision options, ambiguous links, canceled/stale sources, borrowed
cursor retirement, owning-file parity and operation reporting. The first test
invocation rejected an invalid wildcard filter before running tests; corrected
explicit class filters pass. Windows Release passes with zero warnings/errors.
Actual Files rendering and rasterized picking pass for both same-name/same-ID
shapes, with distinct original record identities and retained export checks.
Source navigation shows localized OMT properties. That check left PID29616 on
the second shape with the first checked for export; it subsequently closed
normally. The first triangle is one-sided and is visible from the Back named
view. The warning and metadata produced a cramped viewport at this checkpoint;
the compact presentation above repairs that observed layout. Models' separate
catalog fix compiled but was not exercised here.
Receipts: `ArchiveOmtModelAweBuild01`, `ArchiveOmtModelAweTests01/02` under the same
`TestOutput/archive-waveform-20260914` root; `ArchiveOmtModelAweGui01` contains the
Windows build, seven-assembly payload hashes and actual interaction record. The
synthetic fixture is 876 bytes. Shared runtime/pin at this checkpoint was `d2596c5`.

## GLB implementation checkpoint

AWE runtime `f168087` (initial implementation `5627cc4`) uses the existing pinned Shared `d2596c5` native viewer and
GLB importer. No Shared runtime fork or new renderer is introduced.

- `ArchivePreviewOperation` detects GLB bytes before image/media admission and
  calls the existing `ModelPreviewPreparation.FromGlb`. Encoded bytes are limited
  before allocation; Shared's existing structure, image and decoded-data budgets
  still apply. Known oversized loose GLBs are rejected before materialization.
- `ArchivePreviewRequest` carries the original label and serialized full asset
  reference. Duplicate archive filenames retain separate occurrence identities;
  the existing presenter retains the browser snapshot and rejects stale work.
- `ArchiveTab.Models` mounts Shared's native scene, camera, animation and
  inspection controls. Source-record navigation uses the existing details view.
  Unsupported imported/rendered features receive an explicit model diagnostic.
- Contents and original export stay independent. Preview replacement clears the
  scene; pane departure stops animation. Window shutdown drains native owners
  before releasing its graphics device. There is no fabricated capture command
  pointing at a temporary file or an unsupported archive replay route.

## Validation

Portable Release and all **53/53** selected preview cases pass at `5627cc4`,
including 15 new model cases. Its 14 warnings are in unchanged files. The first
Windows Release has zero warnings/errors. Actual loose GLB rendering, rasterized
triangle inspection, original source navigation and malformed cabinet GLB reporting
pass. That interaction exposed cramped viewport sizing and untranslated source
labels, fixed by `f168087`; the final Windows Release also has zero warnings/errors. Actual final cabinet
rendering, occurrence-specific rasterized picks, localized source details, export
check independence, Preview/Contents replacement and source refresh/reopen pass.
AWE checkpoint `8fa75ee` records runtime `f168087`. Its PID62504 subsequently
closed normally before the OMT build above.

Receipts are under
`TestOutput/archive-waveform-20260914/ArchiveModelAweBuild01`,
`ArchiveModelAweTests01`, `ArchiveModelAweGui01` and `ArchiveModelAweGui02`.
Launch receipts hash the actual payload; interaction records distinguish the
initial and final builds. No portable rerun was required for GUI-only changes. The synthetic GUI fixture
`ArchiveModelFixtures` contains a 6,904-byte existing BC7 orange-primary GLB, an
independently authored IS5 cabinet with two same-name GLBs and malformed GLB input.
The fixture adds approximately 21 KiB, not a payload backup.

## Remaining boundaries

A Files-specific Granny source chooser is implemented above; its GUI acceptance
is in progress. Animated GLB and live-language/mid-decode replacement GUI evidence, other consumers,
private-game visual parity, wider renderer fidelity, current callable reviews and
platform/release acceptance remain outstanding. Existing Models/Levels paths are
preserved. AWE's original archive exports and the GLB/Blender exporters are unchanged.

OMT container-local model preparation is implemented above; private-game visual
parity and broader source-replacement/native lifecycle evidence remain open.
