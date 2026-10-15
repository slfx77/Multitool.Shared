# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Latest NMT component is committed: live Audio/Video preview details and bounded
ADX metadata, source `9f457e11`, handoff `a2527b52`, exact clean
Shared `d83bc643`. Six source/test/resource claims are released; all jobs
are terminal and no GUI is active. Existing Shared bindings refresh captured
presentation data; raw replacements clear bindings without a new language or
playback owner. Seekable ADX metadata reads an18-byte header and captured extent;
forward-only preparation and byte-only source allocations remain explicit limits.

All34affected ADX cases pass,14new. Full portable/tests/Windows builds have
311/617/288existing warnings,zeroerrors,no changed-file findings. The initial
Windows import failure has a passing import-only successor; all32 reviewed
callable bodies are unchanged, so portable output/tests were reused. Actual
committed source and eight deployed pinned producers match; locks/staging/README
are preserved. Actual live-language/playback/clipping and wider gates remain open.
[Current receipt](docs/validation/nmt-media-details-20261015.json).

Next implementation candidate: an unapplied model-thumbnail companion-stream
draft, six source paths/two test paths,14authored but unrun cases. It preserves
full-companion v1 identity and existing owners; no primary runtime claim or edit
yet. BMT's source/pin/maps/texture packing and desktop remain peer-owned. No
Foundation heavy job, GUI, WSL, backup, payload copy or publication is active.

Prior SDAT checkpoint: source `08388e37`, handoff `f7147bb1`, exact clean Shared
`d83bc643`. Prior STR/SDAT jobs are terminal and their claims released.

The existing captured PKR/PRE backend now handles already-supported SDAT banks;
parent.ReadEntry no longer creates a whole-bank managed array. Original grammar,
names/FAT order/occurrences, cancellation and retirement remain. Independent
member cursors survive parent retirement; requested arrays and O(container/member
bytes) temporary disk remain explicit costs.

All89affected checks pass,8new and1existing real-cart catalog/header check.
Full portable/tests/Windows311/617/288warnings,0errors/no changed-file findings.
The initial test-only missing namespace import has a passing successor; no
production rebuild was repeated. Post-build review is clear, committed source
matches qualified payload, all8deployed dependencies match unchanged producers.
No API/pin/lock change, fresh restore, codec/GUI or release acceptance claim.
Ten changed/new callable reviews cover3runtime/7test/helper methods,13callbacks.
[Current SDAT receipt](docs/validation/nmt-nested-sdat-20261015.json) and its
[cost review](docs/complexity/nmt-nested-sdat-20261015.json) retain exact evidence.
Only owned terminal logs were compressed losslessly:955,563bytes to33,133bytes.

STR source `bc56fac0` remains in this lineage. Bethesda retains its source, pin,
map/texture packing and desktop. No public push or release.

STR delegates encoder ownership to Shared and preserves the60second grace after
frame delivery or parent exit. SFD/STR share one CLI cleanup boundary; pending
resources retire before original sources or another input admission. A strict
cleanup retry preserves replacement outputs. The original frame decoder,
substitution counts, audio preparation, options and direct-output policy remain.

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Live media / ADX metadata | Existing Shared live bindings/source owners reused; seekable probe reads header+extent. | NMT `9f457e11`, exact unchanged `d83bc643`; raw/empty text retires bindings. | ADX34/34,14new; actual portable/test/Windows builds pass. Live language/session continuity and clipping remain native acceptance gaps. |
| Nested SDAT | Reuses existing captured archive backend and bounded Shared snapshots. | NMT `08388e37` removes managed whole-bank admission without changing the parser or pin. | 89/89checks,8new plus1real-cart; actual portable/test/Windows builds pass. GUI/full decoding/platform readiness remain open. |
| STR encoding / video CLI | Shared `d83bc643` supplies the existing after-input process owner; one app-owned CLI boundary replaces duplicate handling. | NMT `bc56fac0` removes STR's local process/event/kill loop and retains process→generated files→original stream→source ordering. | Initial78/78checks pass,21new; parser style successor12/12 overlaps that cohort. Final portable/Windows311/288warnings,0errors/no changed-file findings. Initial test build617warnings; unchanged-test incremental successor4package warnings does not clear that debt. |
| SFD encoding | Existing owning binary stdin, fixed-memory progress and ordered retirement remain adopted. | Source `100da11b` remains in this lineage; its CLI helper now delegates to the shared app boundary. | Earlier99distinct NMT cases across source-bound runs,28new; current14SFDCLI cases are included in the78-case STR cohort. |
| Probe output / nested PRE | Complete bounded stdout and captured PKR/PRE backend remain adopted. | Existing `0773a777` / `c3d2fe95` behavior preserved. | Their143-case evidence keeps its recorded source; no repeated corpus or GUI claim. |
| Static Models PNG | Shared native capture/PNG remains adopted. | Existing `47681b23` framing/source behavior preserved. | Earlier controller worker proof; picker, five-view cancellation, real static DFF and wider native acceptance stay open. |

[Current STR receipt](docs/validation/nmt-str-process-ownership-20261015.json)
binds committed source, all eight deployed dependency hashes, builds and review.
The only style successor changes one parser body; the other52 reviewed callable
bodies remain unchanged.53scoped callable reviews are recorded; no global
coverage or diagnostic-cleanliness claim. Exact-pin Core/Processing/WinUI were
rebuilt (188/5/109warnings,0errors); five map findings are inherited unchanged-line
debt. Five unchanged producers and locked assets were reused. Source, locks,
inherited staging, root README and peer changes are preserved. Terminal owned
logs compress losslessly from1,619,315bytes to66,124bytes.

Reconciliation result: earlier NMT production migration is already committed
(checkpoint `d938af3e`), and current application source/project/pin changes are
committed. The remaining312inherited paths are tests/goldens, research tooling,
documentation and root/hook files; the four staged SampleGenerator deletions
retain their original index hash. Do not sweep these into an application commit.

Next: finish NMT's consolidated route disposition and schedule its remaining
native workflow checks when the desktop is available. Missing GUI acceptance
remains separate from already committed common runtime implementation. Preserve
peer desktop ownership and continue portable work that does not depend on it.

Native interaction, wider codecs/fidelity, remaining buffering/adoption,
diagnostic debt, licensing and clean recursive/platform/release readiness remain
open. This checkpoint does not complete an application or the M1-M6/TB1-TB6 program.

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
| Neversoft | `f7147bb17e5cb6285072ae63f342d51e07abf088` (handoff), source `08388e37f4fd2ad9daee1f62845e04b77b25da69` / exact `d83bc64371760b9411c123eb77233412745c1b8c`; nested SDAT admission committed after STR source `bc56fac0`.89affected checks/8new/1real-cart pass; Full portable/tests/Windows311/617/288warnings,0errors/no scoped findings. | Native workflow acceptance, remaining common route disposition/buffering, codec/game fidelity, quality/licensing and platform readiness. |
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
