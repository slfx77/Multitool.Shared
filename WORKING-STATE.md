# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Current Neversoft checkout: `9a2cf9ef` (handoff), source `c3d2fe95`, exact clean
Shared `e525b355`. All Foundation heavy jobs are terminal; no Foundation GUI work.
BMT source, pin, maps, walker, layers, shutdown and desktop remain peer-owned.

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Complete process output | Shared `e525b355`: explicit complete binary stdout cap over the existing process/input owner; no diagnostic truncation used as structured data. | SFD probes adopt it in `0773a777`; JSON/game interpretation and public ten-second deadline remain. | 33 affected Shared cases pass, eight new. Actual pinned Processing builds. SFD encoding remains a separate local process loop. |
| Nested PRE family | One captured backend now serves PKR and PRE/PRX/PRD/PRF/PRG using Shared bounded snapshots; old PKR backend file removed. | NMT `c3d2fe95`; original gates, occurrences, PKR markers and raw/zlib/LZSS member lifetimes remain. | Combined NMT cohort143/143,33new,no skips; unchanged17case PKR cohort passes. GUI/corpus checks remain open. |
| Static Models PNG | NMT `47681b23` uses Shared native capture/PNG directly for already presented ordinary static Models; original dimensions, views and source ownership remain. | Committed in the current lineage; no new renderer change in this increment. | Earlier real controller capture proves one worker view and source retirement. Picker, five-view cancellation, real static DFF and broader native acceptance remain open. |

The combined NMT source passes Full portable, test and Windows builds with
311/617/288 warnings, zero errors and no changed-file findings. Post-build scoped
WinUI review is clear. Built source matches the final code commit; the two
independent increments were not separately built. Actual pinned Processing was
rebuilt (five existing warnings, zero errors); seven unchanged producer DLLs and
previously locked restore assets were reused. All eight deployed dependencies
match their qualified producers. This is not a clean recursive build or publish.

SFD metadata retains ordinary null failures, early stdin close and game-specific
interpretation while preserving marked retirement errors. Complete JSON is capped
at64MiB and fails explicitly on overflow. The internal infinite test seam uses the
longest supported post-trigger grace (about49.71days); public probes stay10seconds.
Nested captures use O(container bytes) temporary disk and catalog metadata;
requested array APIs and unrelated parent allocations remain explicit limits.

[Shared API receipt](docs/validation/shared-owned-process-capture-20261015.json),
[consumer receipt](docs/validation/nmt-probe-pre-adoption-20261015.json) and
[earlier native PNG proof](docs/validation/nmt-native-png-20261015.json) bind the
source and limits. Fifty-one scoped callable reviews and37 charged callbacks
cover this increment, not repository-wide coverage. All original source, locks,
inherited staging and root README remain preserved. Three terminal compiler logs
compress losslessly from955,565bytes to33,655bytes; no new payload copies.

Next implementation: remove the remaining SFD encoding process-lifetime duplication
if its progress/output/error contract fits the existing Shared owning runner.
Inspect that contract before editing. Native acceptance remains queued behind the
peer's desktop ownership. The original full program and independent fidelity
track remain active; no application or milestone is declared complete.

## Earlier checkpoints

Detailed progress is retained in the source-bound receipts below and Git
`bbcbfcd0:WORKING-STATE.md`. These are historical results with their original
acceptance limits; the active section and consumer table carry current state.

- Conversion ownership committed: [receipt](docs/validation/nmt-conversion-ownership-20261015.json).
- Shared tracked workflows and owned lease qualified: [receipt](docs/validation/shared-tracked-workflows-20261015.json).
- Raw VAB/KAT source adoption committed: [receipt](docs/validation/nmt-raw-bank-sources-20261015.json).
- Retained workflow and JAR ownership committed: [receipt](docs/validation/nmt-retained-workflows-20261014.json).
- Counted PNG/GIF batches committed: [receipt](docs/validation/nmt-render-batch-20261014.json).
- Single-preview PNG/GIF renders committed: [receipt](docs/validation/nmt-single-render-20261014.json).
- Retained Audio/Video preparation committed: [receipt](docs/validation/nmt-retained-preview-20261014.json).
- Hash, texture and script preview lifetimes committed: [receipt](docs/validation/nmt-preview-lifetimes-20261014.json).
- Static DFF thumbnail route repaired and committed: [receipt](docs/validation/nmt-static-dff-thumbnails-20261014.json).
- WORLD geometry extraction and NMT adoption committed:: [receipt](docs/validation/renderware-world-20261014.json).
- FRAME decoder and NMT adoption committed: [receipt](docs/validation/renderware-frames-20261014.json).
- GEOMETRY prefix/morph and NMT adoption committed: [receipt](docs/validation/renderware-geometry-20261014.json).
- PS2 upload mapping and NMT adoption committed: [receipt](docs/validation/ps2-upload-mapping-20261014.json).
- Shared RenderWare readers and NMT adoption are committed:: [receipt 1](docs/validation/renderware-readers-20261013.json), [receipt 2](docs/validation/psp-ge-layout-20261013.json).
- OTV retained loose inputs and aggregate resource limits are committed:: [receipt](docs/validation/otv-source-input-limits-20261013.json).
- OTV retained embedded resources are committed:: [receipt](docs/validation/otv-retained-resources-20261013.json).
- OTV selected-resource capture is committed:: [receipt](docs/validation/otv-selected-resource-20261013.json).
- NMT material payload reuse is committed:: [receipt](docs/validation/nmt-material-alpha-20261013.json).
- NMT source topology and multi-part rest skins are committed:: [receipt](docs/validation/nmt-binmesh-native-admission-20261013.json).
- Previous NMT checkpoint: native DFF rest adapter and bounded nested GOB: [receipt](docs/validation/nmt-native-skin-nested-gob-20261013.json).
- Two-factor written TRS refinement and AWE adoption are committed:: [receipt 1](docs/validation/awe-two-factor-point-adoption-20261013.json), [receipt 2](docs/validation/reporter-two-factor-point-20261013.json).
- Previous single-factor TRS checkpoint:: [receipt 1](docs/validation/reporter-written-point-attribution-20261013.json), [receipt 2](docs/validation/written-trs-point-evidence-20261013.json), [receipt 3](docs/validation/awe-written-trs-point-adoption-20261013.json), [receipt 4](docs/validation/reporter-written-trs-point-20261013.json).
- NMT export/status localization is committed:: [receipt](docs/validation/nmt-export-status-localization-20261013.json).
- NMT retained CUT/NDS cancellation is committed:: [receipt](docs/validation/nmt-retained-snapshot-cancellation-20261013.json).
- Recursive NMT Unpack is committed:: [receipt](docs/validation/nmt-recursive-unpack-retirement-20261013.json).
- NMT catalog disposal and live scan captions are committed:: [receipt](docs/validation/nmt-catalog-disposal-and-scan-localization-20261013.json).
- OTV staging retirement is committed:: [receipt](docs/validation/otv-staging-retirement-20261013.json).
- NMT catalog retirement is committed:: [receipt](docs/validation/nmt-catalog-retirement-20261013.json).
- NMT nested-capture cancellation is committed:: [receipt](docs/validation/nmt-nested-cancellation-20261013.json).
- Centered projected defect and AWE adoption are committed:: [receipt 1](docs/validation/native-centered-point-20261013.json), [receipt 2](docs/validation/awe-centered-point-adoption-20261013.json).
- NMT nested JAR admission is committed:: [receipt](docs/validation/nmt-nested-jar-20261013.json).
- NMT STR fallback is committed:: [receipt](docs/validation/nmt-str-raw-streaming-20261013.json).
- Reporter improves but remains declined:: [receipt 1](docs/validation/reporter-centered-attribution-20261013.json), [receipt 2](docs/validation/reporter-centered-point-20261013.json).
- Shared projection implementation is committed:: [receipt](docs/validation/native-projected-point-20261013.json).

## Consumer checkpoints

October 15 local source/pin observations; these do not refresh each consumer's acceptance.

| Consumer | Implementation checkpoint and exact Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `aa5b7f53b1d904ff60a8e04e8e5347893dbeb71b` / `ba1944809b0c989d2366c680bd1f48ac44eca81c`; nine destinations have applicable common adoption; two-factor refinement is qualified but Reporter still declines. | Deferred native interaction, verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `9a2cf9ef699ac9a7cc40ad479833e515b697c93c` (handoff), source `c3d2fe9591b347d0e75af4b24f9cff2aa9b32853` / exact `e525b355b2671b92986e5509534fdc9013ed5ab8`; shared SFD probing and bounded nested PRE/PKR:143 affected cases,33new pass, portable/tests/Windows311/617/288warnings0errors/no scoped findings. Earlier native PNG proof retains its own source scope. | Native interaction, remaining SFD encoding/common buffering, codec/game rendering, quality/licensing and platform readiness. |
| Oregon Trail | `fdf9b25595ec87e22700c5499e969dd0a424b24e` / `d7080cceff754bc0c04a9a83447a235b52aa6022`; earlier source/browser/media/document/job adoption plus shared extraction admission/drain. | Native cleanup retry/close, remaining DLS/decoded-bank allocations, MIDI boundaries, quality/platform readiness. |
| Bethesda | `748731f44f85da52ab98425f1b1bd71e91845ea4` records `81a19e968e4cfad2d42aaa89cb7e30a056f447ff`; working pin `5ccfb852`. Peer owns cycle16 qualification/adoption; busy-close runB completed. | Peer-owned source/pin/native checks, remaining shared/domain adoption and program gates. Working pin is not a committed adoption. |

## Earlier implementation evidence

Earlier source-bound receipts remain valid for their recorded sources: NMT
[direct XA](docs/validation/nmt-xa-playback-20261013.json),
[waveform identity](docs/validation/nmt-codec-waveform-identity-20261013.json),
[fixed decoder scratch and mobile checkpoint](docs/validation/nmt-xa-kernel-allocation-20261013.json);
OTV [SF2 streaming](docs/validation/otv-sf2-streaming-20261013.json) and
[DLS cancellation/publication](docs/validation/otv-dls-cancellation-20261013.json).
The [OTV handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md)
retains its remaining native batch and processing limitations.

The preceding AWE/Shared and NMT/OTV qualification jobs are terminal. Recursive NMT Unpack, Shared two-factor qualification and AWE adoption are committed; all Foundation jobs are terminal. Reporter acceptance remains open.
Closed logs are compressed, except the
small portable log required by the current Reporter provenance chain. No payload
copies, GUI, WSL or publication occurred. ImageSharp remains 3.1.12 under the
owner's no-upgrade decision; existing diagnostics remain quality debt.

## Remaining program work

| Milestone | Main remaining work |
| --- | --- |
| M1 preservation/traceability | Reconcile remaining inherited source and stale ledger states; retain original notes, exact pins and historical evidence. |
| M2 builds/shell | Consumer interaction acceptance, locked recursive restores/builds, Windows publishes and applicable portable-platform checks. |
| M3 browsing/media/jobs | Remaining source/codec buffering and lifecycle gaps; actual GUI acceptance and independent recovery integration. |
| M4 scenes/maps/portraits | Material/animation/game-shader fidelity, world rendering, capture/picking/focus parity and remaining consumer adapters. |
| M5 domain features | Remaining records/characters/dialogue adoption, synchronized FO3/FNV playback, Skyrim adapters/sidecars and other verified bindings. |
| M6 quality/rollout | Repository-wide diagnostics, callable reviews, graphs, documentation, duplication, performance, ownership/distribution audit and final release gates. |

The original ledger has36 requirement IDs plusTB1-TB6:42 unequal-scope buckets.
Their prose and commit counts are not a defensible completed-item percentage or
ETA. Complete output/readback and native evidence remain required wherever the
plan specifies them. Do not treat discovery, metadata or a placeholder as fidelity.

## Authoritative references and working rules

- [Execution model](docs/serial-application-migration.md), [component matrix](docs/application-migration-workflows.md),
  [six-milestone program](docs/completion-program-2026-09-12.md),
  [requirements ledger](docs/shared-foundation.md) and [thumbnail additions](docs/browser-thumbnail-waveform-scope.md).
- [AWE handoff](docs/awe-common-implementation-handoff-20261007.md),
  [NMT handoff](../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md),
  [OTV handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md),
  [export coordination](docs/model-export-coordination.md) and [live mailbox](INTER-SESSION.md).
- Original [application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and
  [thumbnail notes](../Feedback/npc_thumbs.txt). Accepted corrections take precedence.

Use canonical checkouts and explicit-path commits; preserve unrelated dirt,
staging, deletions, private corpora and peer ownership. No routine backups,
clones/worktrees, payload copies, implicit WSL or publication. Source must stay
fixed during its build/test. Batch native checks only with desktop availability.
Never access tcrf.net or any subdomain. Public pushes/releases remain separate.

Historical results retain their own source and receipts in the component matrix.
The preceding expanded record is preserved in Git:
`git show 0dbe34e6:WORKING-STATE.md`. Older history remains in
[WORKING-HISTORY.md](WORKING-HISTORY.md). Keep this file concise and current.
