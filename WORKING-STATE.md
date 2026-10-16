# Current implementation work

Updated October 16, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

| Component | Implementation and integration | Acceptance / next action |
| --- | --- | --- |
| Shared waveform fallback | Committed `b8f7a5a0`; independent PCM analysis can use existing codec providers after clean unsupported Windows admission. Active native playback stays unchanged. | 95 distinct cases pass, 13 new; final test-only cleanup repeats 13. Native WinUI 111warnings/0errors, final CoreTests331/0; no introduced scoped findings. Native COM/installed-codec/GUI checks remain open. [Receipt](docs/validation/native-waveform-decoder-fallback-20261015.json). |
| OTV codec registration | Committed source `6bacdccc`, handoff `59b33263`, exact clean Shared `b8f7a5a0`; Windows-first, optional FFmpeg/default MIDI and explicit SF2/DLS policy execute Shared. |24cases pass,10new; portable app437/test6/Windows125warnings,0errors/no introduced scoped findings.10producer files match26deployments. Native GUI/installed-codec/real-bank/race/platform/release gates remain open. [Receipt](docs/validation/otv-media-codec-composition-20261015.json). |
| Structured properties | Shared `692e6ace` and NMT source `f77048e6` / handoff `13d2d5ec` committed; exact clean Shared692e6ace. Actual TRG arguments/tuples use the native shared tree; complete flat fallback stays. | Shared27distinct cases (10new), NMT15cases (3new) pass. NMT portable845/test617/Windows502warnings, zeroerrors/no scoped findings. Native keyboard/UIA/theme/focus and broader acceptance remain open. [Consumer receipt](docs/validation/nmt-structured-property-tree-20261015.json). |
| NMT nested PAK/PAB | Committed source `36247aac`, handoff `91c4f5ee`, exact Shared `d83bc643`; raw captures and compressed coordinate repair. |43distinct affected passes,22new; builds/payload checks pass. Wrapper arrays, native/corpus/fidelity/quality/licensing/platform/release gaps remain. [Receipt](docs/validation/nmt-nested-pak-staging-20261015.json). |
| Focused test builds | Committed `2305a61b`, exact mobile profile addition `2a0bd56d`; actual NMT project and normal pinned producers. | Script profile: 13.54-second Full build / 15 passes; mobile: 6.86 seconds / 25 passes. Maintained 37 helper cases pass; original nine boundary and four early-target cases retain their scope. Broader profiles/full-suite/platform/quality remain open. [Tool receipt](docs/validation/focused-test-build-20261016.json). |
| NMT nested mobile | Source `ba97dd2d`, handoff `d1db13e4`, unchanged exact Shared `692e6ace`; bounded captures for existing J2ME/Zodiac/DTRZ containers. | All 25 new cases pass. Portable311/native288 warnings, zero errors; actual PDB/source correspondence passes. Focused payload removed; native/corpus and broader acceptance remain open. [Receipt](docs/validation/nmt-nested-mobile-capture-20261016.json). |
| NMT nested Deflate PAK/PAB | Source `1c3274d0`, handoff `ca5c0ce6`, unchanged exact Shared `692e6ace`; original and decoded containers use bounded snapshots. | All21cases pass,17new. Full portable 311/native288 warnings,0errors/no changed-file findings; PDB/source/producer checks pass.171temporary files/72,408,377bytes removed. Physical Deflate is covered below; LZSS and wider acceptance remain open. [Receipt](docs/validation/nmt-nested-deflate-capture-20261016.json). |
| NMT physical Deflate PAK/PAB | Source `a8c571aa`, handoff `2751171b`, unchanged exact Shared `692e6ace`; bounded decoded preparation and retained original handles. |46distinct cases pass,21new; portable 311/native288warnings,0errors/no scoped findings.171temporary files/72,597,997bytes removed. LZSS and wider acceptance remain open. [Receipt](docs/validation/nmt-physical-deflate-capture-20261016.json). |
| Native camera-control activity | Shared `a8aced2f`, NMT `c740a110` at that exact pin; retained controls follow effective3Dactivity. | Full native and actual Windows consumer builds pass;4source hashes in each checkout and2deployment copies match. Native popup/rapid navigation/language acceptance remains open. [Receipt](docs/validation/native-camera-controls-activity-20261016.json). |
| NMT PSS playback | Source `9173d65f`, exact clean Shared `62b23058`; actual registry/preview route composes MPEG video and qualified private PCM under Shared. Engine framing correction and co-start are implemented; other profiles retain conversion. | 151 distinct NMT passes (53 new); final changed 29 repeat. Portable/Windows/tests 311/288/617 warnings, zero errors/no touched-file findings; 23 executable source bindings and nine deployed producers match. Native GUI, full-length timing, PSMF and other profiles remain open. The separate root-retirement repair qualifies its affected checks; consumer adoption and broader media acceptance remain open. [Receipt](docs/validation/nmt-pss-native-playback-20261016.json). |
| NMT bounded PSMF extraction | Source `b83a155f`, unchanged exact Shared `62b23058`; production probe/OMA conversion uses fixed per-track framing and a bounded PES buffer. | 73 affected passes, 20 new including exact real-file OMA; three opt-in corpus cases not run. Final portable 311/Windows 288 warnings,0 errors; 8 source/PDB bindings. Direct PSMF playback and full acceptance remain open. [Receipt](docs/validation/psmf-bounded-extraction-process-retirement-20261016.json). |
| Shared process retirement | Canonical runtime `32fe5bfb` requires actual root-process handle signal before releasing input; no consumer pin advanced. | 36 affected passes; final Full 472 warnings/0 errors/no introduced scoped findings. Complete descendant tracking is open; a disposal-snapshot candidate was withdrawn after observed conhost history. [Receipt](docs/validation/psmf-bounded-extraction-process-retirement-20261016.json). |

**Current checkpoint:** Primary NMT source `b83a155f` retains exact clean Shared
`62b23058`. Bounded PSMF probing and OMA conversion are integrated in the existing
callers; the real shaba soundtrack remains 81,856 bytes with the frozen original
hash. All 73 affected checks pass, 20 new; three opt-in corpus checks were not run.
Final portable/Windows builds pass with 311/288 warnings and zero errors. The
incremental test deployment reports 4 warnings; initial full test analysis 617
remains debt. Three PDB groups match eight source bindings.

Canonical Shared runtime `32fe5bfb` separately waits for the exact decoder root's
native process signal before input release. All 36 affected checks pass; final
Full build 472 warnings/0 errors, no introduced scoped findings. This is not yet
adopted by applications. The unqualified descendant snapshot candidate is
withdrawn and preserved as a small experiment: console initialization creates
real conhost members that may exit before cleanup can capture them. Complete
child-handle tracking remains open; baseline descendant checks were preserved,
and two root callbacks now additionally require the actual root signal.

**Shared seek checkpoint:** Canonical runtime `5ee33b3c` reports the actual PCM
sample boundary and advances video to that anchor. All43affected cases pass,
7new, including real independently decoded components under Shared composition.
Full build700warnings/0errors, no introduced scoped findings; three source/PDB
bindings and the actual Media test deployment match. Native interaction and
consumer acceptance remain open. [Receipt](docs/validation/actual-ffmpeg-seek-position-20261016.json).

**In progress:** NMT is deliberately checked out at exact Shared5ee33b3c; its
coherent consumer build waits for the bounded LZSS PAK/PAB implementation. The
active source paths are `Core/BinaryIO/{LzssDecoder,LzssDecodeState}.cs`,
`Core/Formats/Archives/{PakLzssSnapshot,PakArchivePreparation}.cs` and
`Core/Formats/ArchiveFs/{FileArchiveFileSystem,CapturedArchiveFileSystem}.cs`.
Existing parser/history, Shared snapshots and captured-source ownership are
reused. Private PSMF priming remains an independent fidelity gap.

**Next action:** qualify the complete LZSS physical/nested/companion routes on
NMT's deliberate exact Shared5ee33b3c adoption. Continue PSMF private audio
timing/preparation and its production provider independently. Original audio AU0 PTS 85820
precedes video/header 90000; OMA loses those timestamps. PSS co-start cannot be
reused, and presentation-window/priming and actual-seek behavior need integration.
The earlier PSS framing correction remains: FF-A0-00-00, existing A0+3 extraction.

The [current receipt](docs/validation/psmf-bounded-extraction-process-retirement-20261016.json)
retains failed candidates, the corrected test-runner minimum, exact sources,
builds and acceptance gaps. Terminal logs were losslessly reduced from 2,521,814
to 111,528 bytes. No private payload copies, new backup generations, WSL, GUI or
public operation occurred. Existing NMT staging/README and unrelated dirty source
remain preserved. BMT source, maps and pin remain peer-owned. Wider M1-M6/TB1-TB6
fidelity, quality, licensing, platform and release obligations stay active.

No further Foundation GUI input until the owner explicitly reopens access.
The earlier inspector interaction remains unverified after physical Escape.
The earlier mobile receipt retains its portable log-capture limitation. The
Deflate receipt retains its separate fixture/formatting corrections. All broader quality, fidelity,
licensing, platform/publish and application acceptance remains open.

The Reporter reduced bound remains0.0005242160844955159 against0.0005 on its
recorded aa5/ba payload. First factors are identity; the joint-quaternion proposal
is withdrawn. No export/tolerance change or acceptance resulted.
[Reduced evidence](docs/validation/reporter-factor-operands-20261015.json).

BMT remains peer-owned at reported source `b3936f3f`, exact pin `1d2b9f18`.
The October 16,00:40 mailbox releases the desktop and cancels the03:07–10:00
reservation. Foundation released its00:45–01:15 slot immediately after the owner stopped
Computer Use with Escape. The peer will announce its separate S0b probe before use.
The October16,01:55 peer addendum reports S0b Full build/new map tests passing
(Core maps134, WinUI tile28), with12own-line warnings and a probe counter reset
being repaired before merge. Its three added sampling/probe/README paths do not
overlap Foundation work. The peer reports owner acceptance of the1.4x
HighQualityCubic deviation (28.92/255 versus24); the earlier unaccepted status is
superseded, not a fresh Foundation measurement. LAB_1/LAB_2B limits remain open.
No Foundation WSL, backups, clones, payload copies,
public push or release. Unrelated dirty files, consumer staging, README and local
notes remain preserved.

Previous component receipts retain their exact source, failures and acceptance
limits. They are historical evidence, not current application completion:

- [otv-retained-preview-20261015](docs/validation/otv-retained-preview-20261015.json).
- [otv-retained-data-20261015](docs/validation/otv-retained-data-20261015.json).
- [native-media-cleanup-retry-20261015](docs/validation/native-media-cleanup-retry-20261015.json).
- [otv-native-cleanup-retry-20261015](docs/validation/otv-native-cleanup-retry-20261015.json).
- [otv-dls-input-stream-20261015](docs/validation/otv-dls-input-stream-20261015.json).
- [staged-stream-publication-20261015](docs/validation/staged-stream-publication-20261015.json).
- [otv-extraction-staging-20261015](docs/validation/otv-extraction-staging-20261015.json).
- [otv-midi-publication-20261015](docs/validation/otv-midi-publication-20261015.json).
- [nmt-nested-pak-staging-20261015](docs/validation/nmt-nested-pak-staging-20261015.json).
- [reporter-factor-operands-20261015](docs/validation/reporter-factor-operands-20261015.json).
- [nmt-thumbnail-companion-stream-20261015](docs/validation/nmt-thumbnail-companion-stream-20261015.json).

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

Source/pin observations through October16 for NMT; other rows retain their recorded dates. These do not refresh consumer acceptance.

| Consumer | Implementation checkpoint and exact Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `aa5b7f53b1d904ff60a8e04e8e5347893dbeb71b` / `ba1944809b0c989d2366c680bd1f48ac44eca81c`; nine destinations have applicable common adoption; two-factor refinement is qualified but Reporter still declines. | Deferred native interaction, verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | Source `9173d65f86cff46823ff91e6ccca975ecc93aed6` / exact `62b230588b0c64514b7e8f5cd20f03dcfd47ca37`; qualified PSS private-PCM processing joins existing common routes, structured properties, bounded archives and native camera lifecycle. | Native workflow/media acceptance, unresolved Shared file-release checks, PSMF and broader PSS profiles, rendering fidelity, remaining buffers, quality/licensing/platform/release readiness. |
| Oregon Trail | `59b33263917d790deb8e124567e7b34728347782` handoff, source `6bacdccc8685ddbf554cd9046eba0891188c3403` / exact `b8f7a5a0f072ff29696b7bb492ec488582b8c850`; shared browsing, inspection, retained lifetimes, DLS streams, staged exports and optional audio codecs committed. | Native playback/race/fault acceptance, installed codecs, real banks, quality/licensing/platform/release readiness. |
| Bethesda | Peer reports source `b3936f3f`, exact `1d2b9f18`, cycles17/18 committed; S0b map tile streaming is claimed and unmerged. | Peer-owned source/pin/native checks and October16 desktop reservation; LAB_1/LAB_2B limits; S0a1.4x deviation and other domain/program gates remain open. |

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
