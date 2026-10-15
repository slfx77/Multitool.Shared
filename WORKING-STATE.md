# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Application migration has advanced from NMT's common-workflow checkpoint to
OTV's applicable controls. NMT source `36247aac`, handoff `91c4f5ee`, retains
exact Shared `d83bc643`. No application or complete milestone is accepted.

OTV source `c9dc4548d1f6ef63218893d0d0549fb777b59ff2`, handoff `66f1663`,
records exact clean Shared `d83bc64371760b9411c123eb77233412745c1b8c`.
Three App paths now execute Shared retained selected-preview preparation and
WindowLifetime cleanup-only retry. Exact resource-language identities and native
playback's independent lease remain. Locked restores, recursive Windows and
portable builds pass;95existing affected cases pass, no skips. One runner-options
failure executed no tests; a tests-only successor passed. One introduced
empty-catch finding has a Windows-only passing successor. Full recursive558
warnings remain debt; final incremental20warnings do not clear them. Five Release
producers and applicable distributed notices match actual consumer payloads.
[Receipt](docs/validation/otv-retained-preview-20261015.json) binds source,
Windows output and18scoped callable reviews. Owned terminal logs394,690bytes
were reduced to62,022bytes with verified lossless compression.

OTV Data source `ff53320f7ab882dff77f809db9ec0fe4cd9c6801`, handoff `b6be62c`,
retains that same pin. Two existing App partials now reuse Shared retained reader
scheduling and actual failed-reader cleanup retry. A proposed extra observer was
rejected before application. Windows20warnings/0errors and focused post-build
review pass; one dead assignment has a preserved21warning predecessor. Portable
app/tests and5DLL/PDB dependency pairs remain unchanged, so prior95cases are
reused. [Data receipt](docs/validation/otv-retained-data-20261015.json) records
10scoped callable reviews, native and non-input shutdown limits.

Shared native input cleanup retry is committed at
`3a5056bf9583f2ce8ebd8ba2775c006e94edc102`. Locked recursive WinUI builds
and20focused helper/owner cases pass,6new; Windows543/CoreTests331warnings
remain existing debt. Five Session diagnostics are confirmed unchanged complete
callables. [API receipt](docs/validation/native-media-cleanup-retry-20261015.json)
binds14scoped callable reviews. Native player/MediaSource/fault interaction remains
open; unsupported teardown still blocks. Owned terminal logs530,107bytes were
reduced to53,003bytes after lossless verification.

OTV native cleanup adoption is committed: source `59d458a4`, handoff
`a5b1763f`, exact clean Shared `3a5056bf`. Actual native retry and at-most-once
control cleanup now execute from the consumer. Locked restores, Windows557/0,
portable5/0 and tests6/0 pass;95affected cases pass/no skips. Two callable reviews
and five producer DLL/PDB pairs match the actual payload.
[Consumer receipt](docs/validation/otv-native-cleanup-retry-20261015.json) retains
native-fault/GUI gaps. Only its354,053byte terminal log was reduced to21,998bytes
by verified lossless compression. All preceding qualification jobs are terminal.

OTV DLS input parsing is committed: source `f0af9d8a`, handoff `b719033f`,
exact clean Shared `3a5056bf`. Both production callers parse borrowed streams;
ignored RIFF payloads are skipped and required leaves are independently owned.
All 33 affected cases pass, including 8 new cases. Portable application/test
builds have 5/6 warnings; Windows has 20 warnings, all with zero errors and no
introduced findings. No source correction or repeated build was needed.
[Receipt](docs/validation/otv-dls-input-stream-20261015.json) binds 26 callable
reviews and actual outputs. Existing locked assets and five Release DLL/PDB pairs
were reused unchanged. Samples, converted PCM, generated SF2 disk, MeltySynth
models and public byte-backed Load remain explicit costs.

Shared staged publication is committed at `43fcf43e16a4e659da802e3398f8077d9366edec`.
Its explicit Move policy preserves OTV's overwrite behavior through the existing
staging implementation; existing signatures and defaults remain. All 29 affected
cases pass, including 8 new cases. Full Core/CoreTests builds have 187/331 warnings,
zero errors, and no introduced findings. Actual Core DLL/PDB correspondence and
9 scoped callable reviews are recorded in the
[API receipt](docs/validation/staged-stream-publication-20261015.json).

OTV original extraction is committed: source `2ed36f0f6c4b8bd89fecae5dbdfdc7e891d971dd`,
handoff `b9fbf44090601395451ae38988e07d69f339faab`, exact clean Shared `43fcf43e`.
Six production and two new test files replace local staging with Shared generated
publication while retaining EOF copying, Move overwrite and source-last cleanup.
GUI and CLI execute the same registered operation. All 21 affected cases pass,
including 5 new cases. Initial recursive Windows/portable/test builds have
558/6/6 warnings and zero errors. One reporter style finding has a two-app-target
successor with 20/5 warnings, zero errors and no introduced scoped findings;
unchanged operation/test bodies retain the original test execution evidence.
[Extraction receipt](docs/validation/otv-extraction-staging-20261015.json) binds
43 callable reviews and actual producer/deployed DLL/PDB correspondence. One owned
terminal log was reduced from 354,669 to 22,030 bytes by verified compression.
Native picker, canceled-job presentation, hosted fault and replacement checks
remain open. All extraction claims are released and build/test jobs are terminal.

OTV MIDI publication is committed: source `402a84b482bf87d55fe5f27039bbde3db3de8cdb`,
handoff `88f6f324953bbfdd37373598c4a56f0a5aba450f`, unchanged exact Shared `43fcf43e`.
One converter now delegates temporary output publication to Shared. MIDI parsing
and PCM-writing bodies are unchanged. All 23 affected cases pass, including
9 new cases, with no skips. Full Windows/portable/test builds have 20/5/6 warnings,
zero errors and no introduced scoped findings. No source correction or repeated
build followed the actual qualification. A premature launcher stopped before any
build or test; that failed attempt is retained separately. The post-run payload
check confirms all 10 dependency producer files and 26 deployments match; the
qualifier's narrower deployment-guard limitation is recorded explicitly.
[MIDI receipt](docs/validation/otv-midi-publication-20261015.json) binds actual
outputs and 16 scoped callable reviews. All owned logs are below 64 KiB.

NMT nested PAK/PAB is committed: source `36247aac82cf60e7d637f3937ca707780af7f271`,
handoff `91c4f5ee4b119135804e0db2ed52c8e4becd77a9`, exact clean Shared `d83bc643`.
Three ArchiveFs production files and two new test files reuse existing bounded
raw captures and fix compressed catalog/member/reload coordinates. Companion
precedence, exact occurrences and original failed-cleanup markers remain.
Wrapper whole arrays, selected member arrays, capture disk and synchronous
parser/codec loops remain explicit.

All43distinct affected cases pass across source-bound runs,22new. The coherent
43-case run passed41; a three-call test-only installed-cache-holder correction
passed its five-case class (three overlapping passes). Initial36/38 and41/43
failures are retained, not relabeled. Full portable/test/Windows builds have
311/617/288warnings,zeroerrors; only the test assembly was rebuilt for the final
fixture correction. No introduced scoped findings remain. Final5,820-input closure,
33scoped callable reviews and actual16producer files/36deployments pass.
[Receipt](docs/validation/nmt-nested-pak-staging-20261015.json) binds exact source,
actual DLL/PDB outputs, source-bound reuse and preserved inherited indexc523,
README7084,310status records, locks and assets. Seven owned terminal logs were
reduced from2,410,604 to80,974bytes by verified lossless compression.

**Current source claims:** none held; all Foundation build/test jobs are terminal.
Native GUI, real-corpus codec/rendering, remaining buffer and wider quality,
licensing/platform/release gates stay open. Next desktop batch remains coordinated
with BMT; no Foundation GUI has been launched. For future batches, run affected
portable cases before the Windows build so test feedback arrives sooner; reuse
unaffected application builds for fixture-only fixes.

The Reporter operand diagnostic now runs and reproduces exactly
0.0005242160844955159, still above 0.0005, on its existing aa5/ba built payload.
Actual first factors are identity, so the proposed joint-quaternion optimization
is withdrawn. [Fresh reduced evidence](docs/validation/reporter-factor-operands-20261015.json)
uses explicit historical Git source bindings; it is not a current build or
acceptance claim. No new export or fidelity source change resulted.

BMT remains peer-owned. Its14:45mailbox reports canonical `f79c0b64` map-shape
cache and `1d2b9f18` texture staging packing merged; BoS52/54per console is
scoped evidence, with LAB_1/LAB_2B budget limits still open. S0a's1.4x deviation
is not owner-accepted here. No Foundation GUI, WSL, backup, clone, payload copy,
public push or release. Canonical unrelated dirty locks/licenses/handoff and all
consumer staging/local notes remain preserved.

| Component | Implementation / integration | Acceptance |
| --- | --- | --- |
| NMT common routes | Primary source/handoff above instantiate Shared controls and operation owners. | Scoped builds/checks pass; native, codec/rendering fidelity, remaining buffers, quality/licensing/platform/release remain open. |
| NMT model companions | `e06a3ac3` streams known companions with full original v1 identity. |78Windows-applicable passes/1unchanged Linux-only skip,14new pass; source-bound [receipt](docs/validation/nmt-thumbnail-companion-stream-20261015.json). |
| NMT nested PAK/PAB | `36247aac` / exact `d83bc643` streams raw containers and repairs compressed decoded coordinates. |43distinct affected passes across recorded runs,22new; builds/payload review pass. Wrapper whole arrays and native/corpus/release gates remain open. |
| OTV selected preview | `c9dc454` records `d83bc643`; retained preparation and input-only window cleanup execute Shared. |95portable cases and actual consumer builds pass; real GUI/race/native-failure checks remain open. |
| OTV Data reader | `ff53320` / handoff `b6be62c` uses actual Shared retained preparation and existing failed-reader retry. | Windows build/review pass;95portable compatibility cases reused on unchanged inputs. Native/race/fault acceptance remains open. |
| OTV original extraction | `2ed36f0f` / exact `43fcf43e` executes Shared staging and ordered failed-input retirement. | 21 cases pass; final app builds/review pass after reporter-only style successor. Native/hosted fault acceptance remains open. |
| OTV MIDI publication | `402a84b4` / exact `43fcf43e` uses the same Shared stage; parsers/PCM remain unchanged. | 23 cases pass, 9 new; actual builds/payload review pass with no introduced findings. Native/bank/platform gates remain open. |

All original M1–M6/TB1–TB6 obligations, AWE/Shared fidelity work and other
application acceptance remain. Historical receipts retain their actual sources;
this current matrix does not refresh them as current acceptance.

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
| Neversoft | `89292adda487a8b48494b6ee91e28a54c2da1c9e` handoff, source `e06a3ac31914ad71eddfebad92baeca84b61939d` / exact `d83bc64371760b9411c123eb77233412745c1b8c`; common-workflow source is committed. | Native workflow acceptance, remaining source/codec/rendering fidelity and buffers, quality/licensing/platform/release readiness. |
| Oregon Trail | `88f6f324953bbfdd37373598c4a56f0a5aba450f` handoff, source `402a84b482bf87d55fe5f27039bbde3db3de8cdb` / exact `43fcf43e16a4e659da802e3398f8077d9366edec`; retained preview/Data/native retry, DLS streams, original extraction and MIDI publication execute Shared. | Native playback/race/fault acceptance, remaining sample/bank allocations, MIDI boundaries, quality/licensing/platform/release readiness. |
| Bethesda | Peer reports cycle17/A2building at canonical `1d2b9f18`; earlier committed cycle16 source/pin remains historical evidence. S0c and texture staging packing are merged. | Peer-owned source/pin/native checks; LAB_1/LAB_2B budget limits; S0a1.4x deviation remains owner-unaccepted. Other domain/program gates remain open. |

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
