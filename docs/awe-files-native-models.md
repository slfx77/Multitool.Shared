# AWE Files native GLB previews

This is an application adoption increment within Milestones 3/4. It does not
complete Files, all model readers or the six-milestone program.

## Implementation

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
AWE main checkout `8fa75ee` records runtime `f168087`; PID62504 remains open on
the second archive model with zero checks after refresh.

Receipts are under
`TestOutput/archive-waveform-20260914/ArchiveModelAweBuild01`,
`ArchiveModelAweTests01`, `ArchiveModelAweGui01` and `ArchiveModelAweGui02`.
Launch receipts hash the actual payload; interaction records distinguish the
initial and final builds. No portable rerun was required for GUI-only changes. The synthetic GUI fixture
`ArchiveModelFixtures` contains a 6,904-byte existing BC7 orange-primary GLB, an
independently authored IS5 cabinet with two same-name GLBs and malformed GLB input.
The fixture adds approximately 21 KiB, not a payload backup.

## Remaining boundaries

ASE/OMT companion-aware Files model preparation, model thumbnails, animated GLB
and live-language/mid-decode replacement GUI evidence, other consumers,
private-game visual parity, wider renderer fidelity, current callable reviews and
platform/release acceptance remain outstanding. Existing Models/Levels paths are
preserved. AWE's original archive exports and the GLB/Blender exporters are unchanged.

A related existing defect remains in Models: its source-record details also need
the Shared catalog selected when displaying `ModelInspectionSourcePresentation`.
Files now does this through `UseSharedCatalog`; no duplicate catalog was added.
