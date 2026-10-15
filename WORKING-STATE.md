# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Shared STR prerequisite is committed at `d83bc643`: a required-input conversion
entry starts grace after stdin production or parent exit, excluding stderr EOF.
All44 affected Shared cases pass, five new, no skips. Full Processing/tests
builds report3/260 existing warnings,zeroerrors/no changed-file findings.
[API receipt](docs/validation/shared-after-input-conversion-20261015.json) and
13scoped callable reviews retain the exact source and limits. All four API claims
are released and qualification is terminal. NMT has not adopted this new API;
its source/pin below remain tested and unchanged. STR application and CLI adapter
work is next; a reusable CLI extraction is being prepared as an unapplied draft.

Current Neversoft checkpoint: `698a125e` (handoff), source
`100da11b2d4a42edae52906f318cc7e9ba1d72dd`, exact clean Shared `b19cb787f48776f7569315c90bcd0b8244287ba5`.
SFD encoding now uses Shared's existing process owner; the local process/pipe/
kill loop is removed. Live progress is fixed-memory. Pending encoder resources
retain prepared audio/output and exact sources until retirement. GUI and CLI
share processing; CLI error normalization now retains unfinished owners and
retries them before another input. All SFD qualification jobs are terminal.
No Foundation GUI interaction; Bethesda owns its source, pin and desktop.

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| SFD encoding | Shared `b19cb787` owns optional binary stdin, sequential stderr/EOF callbacks, child lifetime and source-last retirement. | NMT `100da11b`: literal arguments, fixed progress parser, original output/options, ordered stage retirement and CLI retry. | Shared39/39, six new; NMT85/85 conversion cases,21new, overlapping48 corrected-class cases and14/14 CLI cases,sevennew.99 distinct NMT cases across runs,28new; no single99-case run. |
| Complete probe output / nested PRE | Earlier complete bounded stdout and one captured PKR/PRE-family backend remain adopted. | Existing `0773a777` / `c3d2fe95` behavior is preserved in this lineage. | Their143-case evidence keeps its recorded source; no repeated corpus or GUI claim. |
| Static Models PNG | Shared native capture/PNG for already presented ordinary static Models remains adopted. | Existing `47681b23` source/framing and receipts remain. | Earlier controller worker proof; picker, five-view cancellation, real static DFF and wider native acceptance stay open. |

Final Full portable/test/Windows builds pass with311/617/288 existing warnings,
zero errors and no changed-file findings. The initial ten test-only findings have
passing corrected successors. Post-build review's CLI cleanup finding is fixed
and its final successor is clear. Committed source equals the qualified payload;
eight deployed dependency DLLs match qualified producers. Actual pinned Processing
was rebuilt; seven unchanged producers and locked assets were reused. This is
not a clean recursive restore/build, GUI, codec fidelity or publish pass.

[Current receipt](docs/validation/nmt-sfd-process-ownership-20261015.json) binds
source, tests, build/review successors and limits.73 scoped callable reviews and
89 charged callbacks cover this increment, not repository-wide coverage.
Locks, inherited staging, root README and peer changes remain preserved.
Named terminal logs compress losslessly from2,595,783bytes
to88,713bytes; no payload copies or routine backups.

Next implementation: STR's remaining local encoder ownership. Preserve its
60-second completion grace after frame delivery, frame-based progress,
substituted-frame counts, last-line errors and existing direct-output cleanup.
Native interaction, broader codecs/fidelity, diagnostic debt, licensing,
platform/release readiness and the full M1-M6/TB1-TB6 program remain open.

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
| Neversoft | `698a125e2431f86ab434c715b8662aeface649ac` (handoff), source `100da11b2d4a42edae52906f318cc7e9ba1d72dd` / exact `b19cb787f48776f7569315c90bcd0b8244287ba5`; SFD encoding/progress/process and CLI failure ownership committed.99 distinct affected consumer cases across runs,28new; final portable/tests/Windows311/617/288warnings,0errors/no scoped findings. | Native interaction, remaining STR ownership/common buffering, codec/game fidelity, quality/licensing and platform readiness. |
| Oregon Trail | `fdf9b25595ec87e22700c5499e969dd0a424b24e` / `d7080cceff754bc0c04a9a83447a235b52aa6022`; earlier source/browser/media/document/job adoption plus shared extraction admission/drain. | Native cleanup retry/close, remaining DLS/decoded-bank allocations, MIDI boundaries, quality/platform readiness. |
| Bethesda | `143314d531c32efc4a61ee278c74a22f2939e042` records `5ccfb85258fa583d776e5022d52cf0df5fe64938`; cycle16 committed. Peer reports map sampling merged at `b1f91b18`; map geometry cache and scene texture packing remain its claims. | Peer-owned source/pin/native checks, remaining shared/domain adoption and program gates. Shared map sampling has a recorded unresolved1.4x deviation; no acceptance claim here. |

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
