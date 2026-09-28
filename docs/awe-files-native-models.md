# AWE Files native model previews

This is an application adoption increment within Milestones 3/4. It does not
complete Files, all model readers or the six-milestone program.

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
Source navigation shows localized OMT properties. PID29616 remains open on the
second shape; the first is checked for export. The first triangle is one-sided
and is visible from the Back named view. The existing derived-appearance warning
plus metadata/inspection leaves a cramped viewport; responsive layout improvement
remains open. Models' separate catalog fix compiled but was not exercised here.
Receipts: `ArchiveOmtModelAweBuild01`, `ArchiveOmtModelAweTests01/02` under the same
`TestOutput/archive-waveform-20260914` root; `ArchiveOmtModelAweGui01` contains the
Windows build, seven-assembly payload hashes and actual interaction record. The
synthetic fixture is 876 bytes. Shared runtime/pin remains `d2596c5`.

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

ASE/Granny companion-aware Files model preparation, model thumbnails, animated GLB
and live-language/mid-decode replacement GUI evidence, other consumers,
private-game visual parity, wider renderer fidelity, current callable reviews and
platform/release acceptance remain outstanding. Existing Models/Levels paths are
preserved. AWE's original archive exports and the GLB/Blender exporters are unchanged.

OMT container-local model preparation is implemented above; private-game visual
parity and broader source-replacement/native lifecycle evidence remain open.
