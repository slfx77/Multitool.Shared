# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Current committed consumer: NMT `47681b23` / exact Shared `a25fe2d7`.
The earlier PSS/workflow checkpoint `1e3f6c62` commits fourteen source/test paths;
`2fdf03c1` removes duplicate coordinator, DDS and GS16 bodies through Shared.
PVR `968a057a` removes encoded copies in selected-mip preview and portable exports;
`6ba23e58` closes selected-parent discovery and keeps cancellation retryable.
Both retain original input cleanup ownership. The current Bitmap scan adoption
uses the new Shared retained-completion route and removes its saved scan-task field.
Inherited source, staging, locks and root README remain preserved.
[PSS/workflow](docs/validation/nmt-pss-workflow-20261015.json),
[common adoption](docs/validation/nmt-common-processing-adoption-20261015.json),
[PVR input](docs/validation/nmt-pvr-streaming-20261015.json),
[selected-parent discovery](docs/validation/nmt-pvr-selected-discovery-20261015.json),
[Bitmap scan](docs/validation/nmt-bitmap-scan-retained-adoption-20261015.json).

PSS audio now uses a generated ADS snapshot, bounded channel windows and streamed
PCM output. It retains first-stream selection, interleave/predictor/end/padding,
output-limit and partial-output rules. Duration and real Audio/Video callers
preserve cancellation and retryable cleanup before original source retirement.
The earlier encoded PSS snapshot remains where required; no whole-file allocation
claim is made for unrelated source backends.

Video metadata now uses Shared Windows-first probing, latest-only scheduling and
retained workflow ownership; strict game probes remain. Only explicit unsupported
codecs admit fallback. Hash Reviewer's independent pickers and recursive Unpack
use existing shared admission/busy/drain instead of local task registries.
Source, checks, parsing, ranking, inputs, destinations and CLI conventions remain.

Full locked portable and Windows builds pass with 926/502 emitted warnings and
zero errors. All 135 affected cases pass, including all fourteen new PSS cases.
A test-only analyzer successor passes with 617 warnings and zero scoped findings;
production source and 48 assembly paths are reused unchanged. Six production
findings are on unchanged code. Post-build WinUI review is clear for this scope.
First missing-import and test-command failures remain recorded; no failed result
is relabeled as a pass. Native callbacks, failed cleanup/retry, installed codec
behavior, actual GUI interaction, corpus parity and release readiness remain open.

The Shared native-retirement runtime `47e147cb` / records `9aa7967d` is now adopted
by this NMT checkpoint. Its 35 plain-owner cases and Full Windows gallery receipt
remain their original evidence. Consumer compilation does not close native
Close/callback/Win2D-affinity failure acceptance.

Canonical Shared common processing is committed: coordinator `7f52c15f`,
Media `7edfc41c`. Full Core graph763warnings/0errors and Media test-only260/0;
all7coordinator and56DDS cases pass, including10newDDS cases. No changed C#
diagnostic; five existing ImageSharp advisories remain at the owner-selected pin.
The *.NOTICE.md copy repair delivers the existing upload-mapping provenance
byte-identically. Imported permissions remain unresolved.
[Shared receipt](docs/validation/shared-common-processing-20261015.json).

NMT `2fdf03c1` now consumes the actual common implementations at exact7edfc41c.
All70existingconsumerchecks pass, including all13selectedImgV2 cases and the
unchanged worldzone regression; none skip. Full portable1458/Windows502warnings,
zeroerrors and no scoped adapter findings. Eleven application/dependency hashes
and four provenance-copy hashes correspond to the built exact-pin payload.
The five moved coordinator cases are not counted twice. Other GS formats, block
selection/depth/alpha, DDS validation/mips/direct-output rules remain adapters.
Native/hardware/full-platform acceptance remains open.

PVR `968a057a` passes all 71 affected cases, including 15 new, with no skips.
Full changed portable app/test builds emit 312/617 warnings and zero errors;
final Windows emits 288 warnings, zero errors and no scoped findings. Original
S4136/CA1068 findings and four corrupted legacy labels were corrected, not waived.
The final text/declaration/UI order successor reuses unchanged processing tests.
Eight exact-pin references and two previously locked restore assets were reused;
this is not a new clean recursive build. All its qualification jobs are terminal.

Selected-parent discovery `6ba23e58` is also committed: only
`App/Tabs/TextureTab.xaml.cs` and `App/Tabs/TextureTabTextureOperations.cs`
under `src/NeversoftMultitool` changed. It delegates the earlier whole-input child
lookup to the existing source decoder and admitted owner. Requested cancellation
leaves the cache unset for reselection; ordinary errors retain the empty-cache
policy. Exact parent/ordinal/name/dimensions and legacy expansion remain.
Final Full Windows build passes with 288 warnings, zero errors and no scoped
findings. Four initial cancellation-intent findings have a passing correction;
no suppression. Portable code/tests did not change, so the earlier 71 cases are
prerequisite evidence, not a new native pass. Seven callable reviews bind this
checkpoint; the preceding 43 reviews retain their historical source.

Shared API `a25fe2d7` is committed: the existing ExclusiveWorkflowOperation has
an explicit retained-completion route. All 64 affected workflow cases pass, eight
new, no skips. Full Core187/test331warnings, zero errors and no scoped findings.
Ordinary callers keep their current result lifetime; the new route retains
completed results for later source reset. Thirteen scoped callable reviews and
[the API receipt](docs/validation/exclusive-workflow-retained-completion-20261015.json)
retain exact source and qualification limits.

NMT `49f0a16f` commits only `App/Tabs/BitmapConverterTab.xaml.cs` under
`src/NeversoftMultitool` and exact Shared `a25fe2d7`. Its actual pinned Core and
Windows app build with 188/288 warnings, zero errors and no scoped findings;
deployed Core matches the pinned build. Seven unchanged dependency DLLs and
previous locked assets were reused. No portable implementation/test source
changed; 64 Shared cases are prerequisite evidence, not a new GUI pass.

One Shared scan owner is published before the scan action, remains visible to
reentrant reset through the combined scan/preview/thumbnail drain, and is cleared
only afterward. Completed original non-cancellation failures remain inside the
retirement aggregate; sole unhandled cancellation keeps its token but may surface
TaskCanceledException, as documented. ScanAsync and ResetExploreAsync stay
byte-identical. The earlier weaker replacement remains withdrawn. Post-build
WinUI review is clear for these two methods; native replacement/cancel/close and
completed-error interaction checks remain open.

Nested PKR `58ac4a3a` commits five source/test paths: the existing archive
base dispatcher, new `Core/Formats/ArchiveFs/PkrArchiveFileSystem.cs`, and three
`NestedPkrCapturedInput*` test/fixture files. Complete child capture and raw/zlib
member streams now use Shared bounded snapshots; the original cursor retires
before publication. Names, order, duplicate occurrences, full admission, range
limits and byte-array decoder remain. The initial DDX target was withdrawn before
edits because DDX is not nestable. [Receipt](docs/validation/nmt-nested-pkr-20261015.json).

All 82 affected cases pass, including 17 new, with no skips. Full portable/test/
Windows builds report 311/617/288 warnings, zero errors and no findings in changed
files. Eight previously qualified exact-pin dependencies and locked assets were
reused; deployed hashes correspond. Source, locks, inherited staging and root
README remain preserved. O(container bytes) temporary disk, catalog metadata,
requested-entry arrays and parent backend allocations remain explicit limits.

Native static Models PNG capture is committed in NMT `47681b23` (ten source/test
paths), with exact Shared `a25fe2d7` unchanged. An admitted displayed static model
now uses Shared's existing native capture and PNG exporter directly. Pre-picker
source ownership, projected long-edge framing, transparent output, view order,
asynchronous completion and partial-output receipts remain explicit. World,
animated, unsupported, rebuild and checked-batch routes keep their existing paths.
[Receipt](docs/validation/nmt-native-png-20261015.json).

All 134 affected cases pass, including 21 new, with no skips. Final Full tests /
Windows builds report 617 / 288 warnings, zero errors and no changed-file
findings. Initial portable 317 / 0 had six brace findings; those and a test type
ambiguity are corrected, with original logs preserved. Behavior-equivalent
portable code and eight qualified exact-pin references were reused.

An actual-consumer windowless capture of the retained archive's 1,478-triangle
controller passes after browsing retires: its source stays retained until the
worker finishes, then releases without cleanup errors. Native and CPU outputs
both measure 453 by 512; native PNG is 139,488 bytes. The temporary 493,940-byte
comparison GLB passes Khronos with zero errors/warnings and is removed.
[Native image](TestOutput/nmt-native-png-20261015/visual-probe/results/native-controller.png) /
[CPU comparison](TestOutput/nmt-native-png-20261015/visual-probe/results/cpu-controller.png).
Native lighting/AA differ; this is one real worker view, not GUI/picker or broad
rendering acceptance. Five-view cancellation and real static DFF remain open.
Post-build WinUI review is clear; 46 scoped callables plus 22 callbacks have current
complexity hashes. Source, locks, staging and root README remain preserved.

All Foundation heavy jobs are terminal; no GUI was opened. BMT source/pin/maps/
walker/layers/shutdown/large-level budget and desktop remain peer-owned.
Remaining common buffering/integration, native/fidelity, broader diagnostics,
licensing, clean recursive/platform/publish and full M1-M6/TB1-TB6 gates stay open.

Earlier committed checkpoints remain applicable:

- Audio `dee2c791`: independent parent-file/bank checks and bounded PSS encoded
  capture; internal ADS/PCM buffers remain. All 106 affected checks pass; one
  explicit real-conversion case is unrun. Native interaction remains open.
  [Receipt](docs/validation/nmt-audio-checks-pss-20261015.json).
- GAX/DSP `7778d939` and Texture/Script `9cff4f9d` use the same exact pin.
  [Audio source receipt](docs/validation/nmt-gax-probe-dsp-source-20261015.json),
  [Texture/Script receipt](docs/validation/nmt-texture-script-ownership-20261015.json).
- OTV `fdf9b255` / exact `d7080cce` uses Shared extraction admission/draining.
  Full Windows build passes with 21 warnings and zero errors; native acceptance
  remains open. [Receipt](docs/validation/otv-extraction-admission-20261015.json).

Earlier checkpoint qualification jobs are terminal; no Foundation GUI interaction.
BMT source/pin/maps/walker/layers/shutdown and desktop remain peer-owned.
Models preview capture/fallback remains an application phase adapter. Bitmap scan ownership now uses the qualified Shared retained-completion route;
the earlier direct replacement stays withdrawn because it lost completed faults.

Shared now owns coordinator admission, GS16 address arithmetic and common DDS
serialization. NMT adoption now passes its own70case/Windows gates. PVR source preview/export and selected-parent discovery are committed with scoped
build/test evidence; native interaction remains open. Bitmap scan ownership is now adopted with completed-fault reporting retained;
native interaction still requires acceptance. Remaining routes, native/fidelity, clean recursive/platform
publishes, quality, licensing and full M1-M6/TB1-TB6 acceptance stay open. Named
hashes do not freeze every inherited dirty input.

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
| Neversoft | `58ac4a3ac27e27302e1421ff529f0ae81f03bb79` / `a25fe2d7b376c5acd10383848690e9cbe118a9a8`; nested PKR uses bounded Shared snapshots,82/82cases including17new; Full portable311/tests617/Windows288 warnings0errors/no scoped findings. Earlier Bitmap/PVR/common/PSS cohorts remain separate, overlapping historical scopes. | Native interaction, remaining common integration/buffering/codec/game rendering, quality/licensing and platform readiness. |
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
