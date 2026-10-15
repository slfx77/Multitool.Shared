# Current implementation work

Updated October 15, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

Current committed consumer: NMT `2fdf03c1` / exact Shared `7edfc41c`.
The earlier PSS/workflow checkpoint `1e3f6c62` commits fourteen source/test paths
and its exact pin. The latest checkpoint removes duplicate coordinator, DDS and
GS16 implementation through four adapters, one moved-test deletion and exact
Shared adoption. Inherited source, staging, locks and root README are preserved.
[PSS/workflow receipt](docs/validation/nmt-pss-workflow-20261015.json),
[current adoption](docs/validation/nmt-common-processing-adoption-20261015.json).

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

Next code is the separate unapplied PVR stream-input draft: direct borrowed reads
or bounded forward-only snapshots replace whole encoded arrays in selected
previews/exports. It includes narrow retained cleanup/cancellation propagation;
listing/thumbnail/backend buffering remains explicitly open. No build or passing
result is claimed for that draft. All Foundation heavy jobs are terminal.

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

All Foundation qualification chains are terminal; no Foundation GUI interaction.
BMT source/pin/maps/walker/layers/shutdown and desktop remain peer-owned.
Models preview capture/fallback remains an application phase adapter. Bitmap scan
ownership is still open: a direct scheduler replacement was rejected because it
changed which completed callback failures reached source reset.

Shared now owns coordinator admission, GS16 address arithmetic and common DDS
serialization. NMT adoption now passes its own70case/Windows gates. PVR remains a separate
unapplied candidate. Bitmap scan ownership stays open rather than weakening completed callback
fault reporting. Remaining routes, native/fidelity, clean recursive/platform
publishes, quality, licensing and full M1-M6/TB1-TB6 acceptance stay open. Named
hashes do not freeze every inherited dirty input.

## Recent checkpoints

- **Conversion ownership committed.** NMT `b3edc74b` pins exact Shared `c9cb01fb`.
  Audio/Video share tracked admission, stable status identities, reusable drains
  and source-last retry. Bitmap preserves its outer reporting/preflight boundary
  while Shared retains its exact input. Original failures are buffered before
  row/token normalization and projected together after action drain, avoiding
  duplicate raw resources through presentation aggregates. Failed projection
  retains the frozen graph before its source and is explicitly retryable.
  All 62 Shared/224 consumer checks pass, four/two new respectively in this
  correction/adoption; Full final Core187/test331/portable1455/Windows308 emitted
  warnings, zero errors and no final changed-file findings. Video and Bitmap now
  deliberately retain source through terminal reconciliation. Initial ownership
  defect, missing-import XAML cascade and four brace findings have corrected
  successors recorded in the receipt; portable results were not rerun for the
  Windows-only import/style repairs. Post-build WinUI review and deployed Core
  correspondence pass. Inherited staging/locks/README remain. Native acceptance,
  clean recursive/platform builds and broader quality remain open.
  [Receipt](docs/validation/nmt-conversion-ownership-20261015.json).


- **Shared tracked workflows and owned lease qualified.** Existing workflow owners
  now share exact-task admission, original fault/token propagation, action-local
  source capture, reusable cancellation/draining, one-shot completed-fault
  observation, source-last retries and final idle refresh. The narrow owned-lease
  factory wraps an original optional input without new source/session ownership.
  All58affected cases pass,31new, none skipped. Full initial locked build769warnings,
  finalCore187/test331warnings, zero errors and no final changed-file findings.
  Legacy workflow/reference-count tests remain unchanged and pass. Initial runner
  mismatch and new test-only analyzer/timing findings have passing successors.
  Final Core+tests reuse unchanged qualified Media and locked restore assets;
  this is not clean-recursive or consumer/native acceptance. Existing legacy
  test findings and broader diagnostic debt remain open.
  [API](docs/retained-workflow-operation.md),
  [receipt](docs/validation/shared-tracked-workflows-20261015.json).

- **Raw VAB/KAT source adoption committed.** NMT `661496ed` retains exact
  Shared `64f53d28`. Raw VAB metadata/batch/sample and KAT metadata/sample routes
  use the existing bounded Shared snapshot; original cursors close before decoder
  or output admission. Existing KAT batch bodies, cues, sample identities, names,
  encodings and rates remain. Lazy metadata now retains marked cleanup before the
  original source lease even on cancellation/source replacement. Parent banks
  have no timeline and return before unnecessary input/output admission.
  All 124 affected cases pass, 35 new, none skipped. Full locked portable921,
  final tests-only614 and Windows308 warnings, zero errors/scoped findings.
  Initial123/124 source-literal failure has a stronger passing successor; earlier
  tests-style run lost its handle and is recorded interrupted, not passed.
  Post-build WinUI review clear. Exact pin, locks and inherited staging preserved.
  Per-sample PCM arrays, cue-byte paths, GUI/native playback, clean-recursive and
  platform/release acceptance remain open.
  [Receipt](docs/validation/nmt-raw-bank-sources-20261015.json).

- **Retained workflow and JAR ownership committed.** Shared `00bb2af7` with
  test successor `6218a86a`; NMT `ab5c560c` pins exact `6218a86a`. The Models
  action now delegates source leases, stable prerequisite receivers, action
  draining and retryable cleanup to Shared `RetainedWorkflowOperation`.
  Independent Archive JAR listing and extraction borrow the same retained input.
  CUT/NDS keep composite-only retirement; JAR's declared ZIP source-cause link
  preserves failed prerequisite cleanup ahead of source release.
  All 27 Shared/91 consumer cases pass, including nine/15 new cases. Final Full
  locked portable/Windows builds pass: 921/522 emitted warnings, zero errors,
  no introduced warning identities or scoped findings. Incremental dependency
  output does not clear existing diagnostic debt. Initial test-only analyzer
  findings and ZIP exception expectations have passing corrected successors;
  the cohort's actual marker-retention gap was fixed before adoption.
  Source, locks, inherited staging and root README are preserved. Scoped WinUI
  review passed; GUI acceptance, clean recursive release/platform builds and
  full M1-M6 acceptance remain open. All Foundation qualification jobs terminal.
  [Receipt](docs/validation/nmt-retained-workflows-20261014.json),
  [API](docs/retained-workflow-operation.md).

- **Counted PNG/GIF batches committed.** NMT `47659bab` retains exact Shared
  `6218a86a`. Checked Models/Levels routes use Shared `SequentialOperation` with
  portable `MeshRenderBatchOperation` receipts. Published files survive later
  view failures/cancellation, zero-frame GIF output is reported as skipped,
  native terminal counts do not depend on queued callbacks, and original
  worker/status/completion failures remain together. PNG cancellation is
  checked before preparation and between complete views; a current draw/GIF
  encode still finishes before cancellation settles.
  All 32 affected cases pass, including 11 new. Full locked final portable and
  Windows builds each emit 311 warnings, zero errors, no new warning identities
  or scoped findings. Incremental emission does not clear existing debt.
  Initial style/private-parameter findings have corrected successors. The
  Windows-only helper/token changes were excluded from portable compilation
  and qualified in the actual Windows build. Scoped WinUI review passed.
  Source, locks, inherited staging and root README are preserved. Native pixel,
  GUI and cancellation-latency acceptance remain open.
  [Receipt](docs/validation/nmt-render-batch-20261014.json).

- **Single-preview PNG/GIF renders committed.** NMT `68334cca` retains exact
  Shared `6218a86a`. Loaded-preview and rebuilt-entry renders use existing Shared
  sequencing, confirmed-output receipts and counted native completion. Original
  source/settings/captions stay intact; zero-frame GIFs report a skip and an unused
  PNG output-list allocation is removed. Full locked Windows: 311 existing warnings,
  zero errors, no introduced/scoped diagnostics. Post-build WinUI review is clear.
  Existing 32-case portable evidence is reused against unchanged operation/test
  source; no new portable run. Initial S3241 has a passing successor. Source,
  locks, inherited staging and root README are preserved. Native GUI/pixel,
  cancellation-latency, clean recursive/platform/publish acceptance remains open.
  [Receipt](docs/validation/nmt-single-render-20261014.json).

- **Retained Audio/Video preparation committed.** NMT `20ea5c20` adopts exact
  Shared `64f53d28`. Existing `LatestOnlyJob` now owns serialized preparation,
  selection token lifetime, canceled queued inputs and explicit failed-owner
  retry; NativeMediaSession keeps independent playback ownership. The three
  NMT adapters remove predecessor CTS/task bookkeeping, preserve first drain
  failures and reject obsolete native clears.
  All 47 Shared cases pass, including 20 new, and all 78 focused consumer cases
  pass with none skipped. Full locked Windows/portable builds: 1,056/921 emitted
  warnings, zero errors, no scoped findings. Final tests-only Full successor:
  614 warnings, zero errors, no scoped findings. Incremental emission does not
  clear existing debt. Post-build WinUI review is clear. Initial 66/78 and 77/78
  source-contract runs have passing successors; corrections follow unchanged
  pre-adoption registry/presenter/scan code rather than weakening behavior.
  Named source, locks and inherited staging remain preserved. Native playback,
  GUI, clean recursive/platform/publish acceptance remains open.
  [Receipt](docs/validation/nmt-retained-preview-20261014.json),
  [API](docs/retained-preview-preparation.md).

- **Hash, texture and script preview lifetimes committed.** NMT `3827e6ba`
  retains exact Shared `64f53d28`. Existing retained latest-only jobs replace
  local preview CTS/predecessor and TCS/task-set registries. Original texture
  leases, script-reader ownership, current source/selection authority, palette/
  mip behavior and independent native/channel drains remain.
  Full locked Windows successor passes: 308 emitted warnings, zero errors,
  no changed-file diagnostics; exact-pin dependency outputs are reused.
  All 64 focused texture/mip/palette cases pass, none skipped. Prior 47 scheduler
  passes are reused against unchanged source/pin, not rerun. Post-build WinUI
  review clear; source/locks/inherited staging preserved. Earlier Hash-only
  attempt has no terminal receipt and is interrupted, not passed. Native GUI,
  held-channel fault injection, clean recursive/platform/publish acceptance and
  existing diagnostic debt remain open.
  [Receipt](docs/validation/nmt-preview-lifetimes-20261014.json).

- **Static DFF thumbnail route repaired and committed.** NMT `5f03da86`
  retains exact Shared `64f53d28`. The early potential-animation flag no longer
  blocks every DFF before its existing strict static adapter. Only source
  skeleton/clip-free and Shared skin/clip-free prepared scenes reach capture;
  no rest-skin-as-idle admission or second geometry/material copy. Original
  companion identity, cache recipe, source leases and native cleanup remain.
  Full locked application-only Windows: 308 emitted warnings, zero errors,
  no changed-file diagnostics. All 135 existing static/skinned/companion/topology
  cases pass, none skipped. Post-build WinUI review clear. Exact-pin dependency
  and portable test outputs are reused, not clean recursive qualification.
  Actual native/gallery pixels, replacement and actor-portrait integration remain
  open. Source/locks/inherited staging preserved.
  [Receipt](docs/validation/nmt-static-dff-thumbnails-20261014.json).

- **WORLD geometry extraction and NMT adoption committed:** Shared
  `bafe4090fc75224737a9260ec664d225900fbed3`; NMT
  `14a782a1f297f66686667b68ba51d8d3000f608f` pins that exact commit. Shared owns
  legacy 52-byte and explicit observed 3.7.0.2/64-byte headers, complete borrowed
  sector channels, both explicit triangle orders and iterative plane traversal.
  NMT retains count limits, normal normalization, UV0 projection, materials,
  collision handling, prefix salvage and owned outputs. All 82 Shared and 105
  executed consumer cases pass; 12 opt-in corpus cases remain unrun. Full locked
  portable/Windows builds pass with 1,456/522 warnings, 0 errors, no new warning
  identities or changed-file findings. Shared final Full Media: 461/0.
  Source, locks and inherited staging remain preserved; existing diagnostic and
  advisory debt remains. All Foundation build jobs are terminal. No GUI/GPU,
  clean-checkout, publish or expanded game/native admission claim.
  [API](docs/renderware-structural-readers.md),
  [receipt](docs/validation/renderware-world-20261014.json).
  BMT's modern reader is separately staged; actual adoption and strict admission
  remain peer-owned. Its raw material-window addition issue was relayed.

- **FRAME decoder and NMT adoption committed.** Shared
  `9d68e1ba008c659a05fd5711440399f8f34ffb21`; NMT
  `347684aef43bf01043a3e159240e7d10d8208f64` pins that exact commit. The shared
  bounded 56-byte decoder preserves matrices, parents and raw flags. NMT retains
  count limits, physical-prefix salvage, cursors, diagnostic priority and owned
  arrays. All 23 Shared and 163 executed consumer cases pass, including 18 new
  compatibility cases; two opt-in cases remain unrun. Full locked portable and
  Windows builds pass with 1,456/522 warnings, zero errors and no new warning
  identities or scoped findings. Shared Full Media: 693/0. Source, locks and
  inherited staging are preserved. Existing diagnostics/advisory debt and
  GUI/GPU, clean recursive release and platform acceptance remain open.
  [Receipt](docs/validation/renderware-frames-20261014.json).
  All Foundation build jobs are terminal. FRAME source claims released;
  BMT adapter/pin adoption remains peer-owned.

- **GEOMETRY prefix/morph and NMT adoption committed.** Shared
  `cc96c3359b4b115b2a75a3751202bbe7028e33ea`; NMT
  `45b9c9310ccf2ac79294b2972c0102c5343d6a31` pins that exact commit. Complete
  channel prefixes and first morph arrays execute Shared, while NMT retains
  raw-version/channel selection, physical salvage, truncated-array exceptions,
  later-target unchecked skips, owned outputs and diagnostic order. All 41
  Shared and 182 executed consumer cases pass, including 19 new compatibility
  cases; two opt-in cases remain unrun. Full locked portable/Windows builds:
  1,456/522 warnings, zero errors, no new warning identities or scoped findings.
  Shared Full Media: 693/0. Initial invalid filter ran no tests and has a passing
  corrected successor. Source, locks and inherited staging are preserved.
  All Foundation geometry jobs are terminal. No new renderer/animation/native
  admission, GUI/GPU, clean recursive release or broad diagnostic clearance.
  [Receipt](docs/validation/renderware-geometry-20261014.json).
  This pin includes peer-owned additive T1/L1 contracts; layer export/rendering
  acceptance remains separate. BMT adapter/pin adoption remains peer-owned.

- **PS2 upload mapping and NMT adoption committed.** Shared
  `8ba069e7327c998505b51c24199d23cb373dc9c3`; NMT
  `5f22297497a7387648aff7455cd79b4bf586372f` pins that exact commit. Three
  upload mapping implementations execute Shared; 585 source lines of superseded local
  kernels/tables were removed from NMT. Game eligibility, caches, upload-format
  precedence and pixel-copy behavior remain application policy. All 20 Shared
  cases and 118 executed existing consumer cases pass; 16 opt-in cases are
  unrun. Full locked portable/Windows builds report 1,456/522 warnings, zero
  errors, no new warning identities and no scoped findings. Shared Full Media:
  693/0. Source, locks and inherited staging are preserved; all own jobs terminal.
  Imported kernels retain THUG provenance and exclusion from root 0BSD; original
  permission terms remain unresolved. Facade/tests use 0BSD. PCSX2 Z/address code
  and BMT's independent BoS mapping are outside this extraction. No new engine,
  hardware, native GUI/GPU or clean recursive release acceptance is claimed.
  [API](docs/ps2-upload-mapping.md),
  [receipt](docs/validation/ps2-upload-mapping-20261014.json).
  Claims released. Next: remaining NMT common browser/operation composition from
  its destination checklist; general GS addressing requires its separate
  provenance boundary. No new source claim or build yet. BMT maps/walker/layers,
  source/pin and desktop remain peer-owned.

- **Shared RenderWare readers and NMT adoption are committed:** canonical
  `443d8b50`; NMT `29c59b66` pins that exact commit. DFF/BSP/TXD header reading
  and non-native DFF BinMesh structure now delegate to Shared. NMT retains EOF
  salvage, topology admission, diagnostics and independently owned arrays.
  All 34 Shared and 101 executed consumer cases pass; 12 explicit corpus cases
  remain unrun. Full portable/Windows builds pass with zero errors. Eight Shared
  and three NMT test-only findings were corrected in focused rebuilds; final
  changed-file findings and new Windows warning identities are zero. Existing
  warnings/advisory-service failures remain debt. No GUI or clean-release claim.
  [API](docs/renderware-structural-readers.md),
  [receipt](docs/validation/renderware-readers-20261013.json).
  All Foundation jobs are terminal; source claims released. Bethesda owns its
  adapter/pin adoption and layered-material T1/L1 work. Next extraction is
  version-aware world/clump/geometry layout; preserve winding/HAnim refusals.
  PS2 GS/THUG mappings need their own provenance disposition. The preceding
  [PSP helper adoption](docs/validation/psp-ge-layout-20261013.json) remains in
  this pin, with its real-image evidence unchanged.

- **OTV retained loose inputs and aggregate resource limits are committed:**
  `7783b215` / exact `d7080cce`. Scan metadata, Data extraction, image/media
  preparation, thumbnails and conversion reuse retained handles. Captured PE/NE
  payload arrays share a 16 MiB allowance with existing spill storage. All 229
  affected cases pass, 13 new. Full portable 6 / Windows 21 existing warnings,
  zero errors and no introduced warning identities or scoped WinUI findings.
  Source, locks and inherited staging remain intact. Initial Windows replacement
  fixture failures and one analyzer finding have a passing successor.
  [Implementation](../OTWINRe/docs/source-input-limits-20261013.md),
  [receipt](docs/validation/otv-source-input-limits-20261013.json).
  Existing assets/no-restore builds; native acceptance, non-atomic discovery,
  Unix in-place writes, other memory costs and release gates remain open.
  Foundation build jobs are terminal. BMT source/pin/shutdown/desktop remain
  peer-owned. The PSP helper extraction is recorded above; further console and
  RenderWare extraction remains separate.

- **OTV retained embedded resources are committed:** `63da126` / exact `d7080cce`.
  Scanner/catalog, Data extraction, embedded previews, conversions, thumbnails
  and sibling palettes reuse original compact captures under BrowserSession
  leases. Sealed inputs reject new paths; source retirement cancels/drains scans
  before retryable module cleanup. Full portable 6 / Windows 21 existing warnings,
  zero errors; all 180 affected tests pass, eight new. Three initial diagnostics
  have passing successors; final source, locks and inherited staging are intact.
  No introduced diagnostic identities or scoped WinUI review findings. These use
  existing restored assets, not fresh locked restore/publish or native acceptance.
  [Implementation](../OTWINRe/docs/retained-resource-inputs-20261013.md),
  [receipt](docs/validation/otv-retained-resources-20261013.json).
  The successor above closes loose input reopening and aggregate payload-memory
  gaps; discovery is not an atomic filesystem snapshot. NMT winding/HAnim still needs engine evidence;
  keep existing native refusals. BMT source/pin/shutdown/desktop remain peer-owned.

- **OTV selected-resource capture is committed:** `f1c5613` / exact `d7080cce`.
  Opening one resource captures only its resolved bytes through the existing
  immutable payload store and owning cursor. Full metadata validation, PE
  language identity, NE padding/duplicate behavior and whole-module APIs remain.
  All 54 focused tests pass, 22 new. Full portable 6 / Windows 21 warnings, zero
  errors and no introduced warning identities or changed-file findings; these
  use existing restored assets, not a fresh locked restore. Sparse fixtures
  confirm unrelated 64 MiB PE / 8 MiB NE payloads remain unread. Source, locks and
  inherited staging are intact. The later integration above closes scan-to-open
  mutation for admitted embedded resources; the successor also retains loose handles. Native acceptance remains open. [Implementation](../OTWINRe/docs/selected-resource-capture-20261013.md),
  [receipt](docs/validation/otv-selected-resource-20261013.json).
  Both current application batches are committed; all Foundation jobs are terminal.
  Next native work remains source-specific NMT effect/skin admission; preserve
  current fallbacks until the affected game semantics are implemented and checked.
  BMT source/pin/shutdown/desktop remain peer-owned.

- **NMT material payload reuse is committed:** `8f0d1e39` / exact `8e7fe705`.
  BSP/DFF share bounded material alpha/FIX decoding; DFF retains raw metadata
  without changing its existing texture/material alpha policy. All 219 executed
  cases pass, including 30 new and both real fixtures; thirteen existing explicit
  corpus cases are unrun. Full locked portable 921 / Windows 311 warnings, zero
  errors; no introduced warning identities or changed-file findings. Source,
  locks and inherited staging remain intact. Native plugin interpretation,
  real rendering and complete animated conversion stay open.
  [Implementation](../NeversoftMultitool/docs/neversoft-material-payload-20261013.md),
  [receipt](docs/validation/nmt-material-alpha-20261013.json).

- **NMT source topology and multi-part rest skins are committed:**
  `2e460acc` retains exact Shared `8e7fe705`. Bounded BinMesh list/strip
  mapping preserves source batch order and original oriented corners; multiple
  atomic occurrences retain every influence when their palettes match exactly.
  Full locked portable 921 / Windows 311 warnings, zero errors; 194 executed
  cases pass, including 42 new. One explicit corpus case is unrun. No introduced
  warning identities or changed-file diagnostics; source, locks and inherited
  staging are preserved. Initial test-helper UV mismatches have a passing
  production-normalized successor. The two real THPS3 SKNs still use compatibility:
  strip winding, game plugins, HAnim flags and parent extents remain unqualified.
  The material metadata successor above reuses BSP's existing alpha/FIX decoding;
  decoding those fields alone does not qualify the full effect.
  GUI/GPU, real-model and complete animated conversion acceptance stay open.
  [Implementation](../NeversoftMultitool/docs/binmesh-native-admission-20261013.md),
  [receipt](docs/validation/nmt-binmesh-native-admission-20261013.json).

- **Previous NMT checkpoint: native DFF rest adapter and bounded nested GOB.**
  `c75625f2` streams nested GOB admission through retained snapshots;
  `abcc0877` adapts explicitly admitted complete DFF rest skins to Shared.
  Exact Shared `8e7fe705` is unchanged. Final Full locked portable 921 and
  Windows 311 warnings, zero errors; all 210 executed tests pass, including
  33 new cases. No new warning identities or changed-file diagnostics. Seven
  explicit corpus cases were not run. Native skin admission is demonstrated
  with authored fixtures; both inspected real SKNs retain compatibility due
  to unqualified plugins. Animation and export paths remain unchanged.
  All jobs are terminal and inherited staging is preserved. BinMesh and
  multi-atomic admission are extended in the newer checkpoint above; MatFX needs
  separate qualification before those real fixtures can migrate. GUI acceptance remains
  open. BMT remains peer-owned.
  [Implementation](../NeversoftMultitool/docs/native-skin-and-nested-gob-20261013.md),
  [receipt](docs/validation/nmt-native-skin-nested-gob-20261013.json).

- **Two-factor written TRS refinement and AWE adoption are committed:** Shared
  `ba194480`, AWE `aa5b7f53` / exact `ba194480`. Full locked Core 764 / Media
  260 warnings, zero errors; 75 Core + 48 Media cases pass, six new, without
  scoped diagnostics. AWE portable 550 / Windows 254 warnings, zero errors;
  eight conversion tests pass and no warning identities were introduced.
  The original Reporter window still declines at `0.0005242160844955159`, above
  `0.0005`. The reduction of `4.983e-14` is negligible; this is not a Reporter
  fix. All jobs are terminal; no full conversion was rerun. Next fidelity work
  needs evidence for the remaining complete-point uncertainty before another
  algorithm change; common consumer work remains independent.
  [Shared proof](docs/written-two-factor-point-evidence-20261013.md),
  [AWE adoption](docs/validation/awe-two-factor-point-adoption-20261013.json),
  [Reporter outcome](docs/validation/reporter-two-factor-point-20261013.json).

- **Previous single-factor TRS checkpoint:** canonical
  `c5e1f037`, AWE `ec686b7` / exact `c5e1f037`. Fixed retained operands preserve
  matrix/scale rounding and independent native clocks. Shared 69 Core + 48 Media
  tests and eight AWE cases pass; Full locked Shared 764/260 and AWE portable
  550/Windows 254 warnings, zero final errors and no introduced scoped findings.
  The original reduced Reporter window remains BITWISE UNCHANGED at
  `0.0005242160845453473`, above `0.0005`; no full conversion was rerun. The
  diagnostic proves all six visited edges have two animated, enriched factors,
  but that comparison admitted only one. The qualified two-factor implementation
  above makes the evidence applicable; its actual Reporter effect is negligible. [Attribution](docs/validation/reporter-written-point-attribution-20261013.json).
  [Shared receipt](docs/validation/written-trs-point-evidence-20261013.json),
  [AWE receipt](docs/validation/awe-written-trs-point-adoption-20261013.json),
  [Reporter outcome](docs/validation/reporter-written-trs-point-20261013.json).

- **NMT export/status localization is committed:** `2aa65e87`, exact Shared
  `8e7fe705`. Models/Levels export, map-layer and render-size messages now retain
  live resource bindings. Full locked portable 921 and Windows 311 warnings,
  zero errors; 24/24 focused tests pass and 15 new resource formats are valid.
  No introduced diagnostic identities; inherited staging preserved. Native
  language-switch acceptance remains open.
  [Receipt](docs/validation/nmt-export-status-localization-20261013.json).

- **NMT retained CUT/NDS cancellation is committed:** `b216617b`, exact
  Shared `8e7fe705`. Request cancellation reaches bounded snapshot capture;
  already admitted jobs keep independent lifetime. All 63 focused cases pass,
  including six new; final Full test-only 614 and Windows 311 existing warnings,
  zero errors and no introduced diagnostic identities. Initial portable 923/0
  includes two corrected test-only findings. Inherited staging is preserved.
  [Receipt](docs/validation/nmt-retained-snapshot-cancellation-20261013.json).

- **Recursive NMT Unpack is committed:** `ecc70b16`, exact Shared `8e7fe705`.
  Owned CUT/NDS/SDAT capture now observes cancellation. The pane and CLI command
  retain failed cleanup for retry and stop new admission; completed outputs and
  ordinary partial success remain. Full locked portable 921 / Windows 311
  warnings, zero errors and no introduced diagnostic identities. All 111
  executed cases pass, including nine new; one explicit SDAT corpus case was
  not run. Source/index/pin preserved. GUI replacement/cancel/close acceptance
  remains open. [Receipt](docs/validation/nmt-recursive-unpack-retirement-20261013.json).

- **NMT catalog disposal and live scan captions are committed:** disposal
  `029d7725`, localization `7d5dd3ba`, exact Shared `8e7fe705`. The
  two synchronous rig/script catalogs reuse Shared ordered retirement and permit
  retry after a child fails, without closing its parent early. Models/Levels now
  retain resource keys for scan status and empty guidance through existing live
  bindings. Full locked portable 921 and Windows 311 existing warnings, zero
  errors; zero scoped diagnostics or new whole-log identities. All 87 executed
  cases pass, including eight new disposal cases; one private-corpus case is not
  run. Callers must retain failing catalogs for explicit cleanup retry. Native
  language/navigation checks remain. [Combined receipt](docs/validation/nmt-catalog-disposal-and-scan-localization-20261013.json).

- **OTV staging retirement is committed:** `1c26f06a`, exact Shared `d7080cce`.
  Original execution failures and installed outputs survive cleanup failure;
  the existing job owner retains failed staging before its source lease,
  including cooperative cancellation. All 35 focused cases pass, five new,
  without skips. Full isolated portable 6 and Windows 21 existing warnings,
  zero errors; no scoped or new predecessor diagnostic identities. These were
  no-restore builds, not a fresh locked restore. Native retry/close acceptance
  remains pending. [Receipt](docs/validation/otv-staging-retirement-20261013.json).
- **NMT catalog retirement is committed:** `1d76b6d6`, exact Shared `8e7fe705`.
  Failed nested admission now retires before returned children and parents,
  closing the preceding checkpoint's catalog ownership deferral. All 64 focused
  cases pass, including 13 new; one explicit private-corpus case is not run.
  Full locked portable/test 921 and Windows 311 warnings, zero errors, with no
  scoped diagnostics or new whole-log identities. Seven source/test/doc paths
  committed; inherited staging preserved. CUT/NDS/SDAT preparation retains its
  documented limitations; successful synchronous disposal retry is superseded
  by `029d7725` above.
  [Receipt](docs/validation/nmt-catalog-retirement-20261013.json).
- **NMT nested-capture cancellation is committed:** `1ee5ac27`, exact Shared
  `8e7fe705`. Request/source cancellation reaches bounded JAR preparation; nine
  ordinary callers forward their tokens. All 105 affected cases pass, no skips.
  Final Full locked portable and Windows builds each report 311 warnings and zero
  errors; unchanged tests retain their Full 614/0 compilation evidence. Complete
  warning comparison finds no new identities. CUT/NDS/SDAT retain legacy
  admission. The three catalogs' failed-admission ownership deferral, including
  its existing I/O-failure path, is superseded by `1d76b6d6`. Only Mobile's token hunk was
  committed; inherited working changes and staging remain preserved.
  [Receipt](docs/validation/nmt-nested-cancellation-20261013.json).
- **Centered projected defect and AWE adoption are committed:** Shared `da83f258`,
  AWE adoption `9c4f7a2`, outcome `908407a`. All 54 Shared and eight consumer tests
  pass; Full locked Shared 764 / AWE portable 550 / Windows 254 warnings, zero
  errors and no changed-runtime findings. Existing warning debt remains.
  [Shared receipt](docs/validation/native-centered-point-20261013.json),
  [consumer receipt](docs/validation/awe-centered-point-adoption-20261013.json).
- **NMT nested JAR admission is committed:** `6da042ac`, exact Shared `8e7fe705`.
  Existing Shared snapshot ownership replaces its complete managed package array;
  original identity, size/depth validation, independent child reads and cleanup
  retries remain. All 56 affected tests pass (14 new), no skips. Full locked
  portable/test 921 and Windows 311 warnings, zero errors and no changed-file
  findings. The initial test-helper recursion and two analyzer findings have a
  passing successor. Inherited staging is preserved; native acceptance remains
  open. [Receipt](docs/validation/nmt-nested-jar-20261013.json).
- **NMT STR fallback is committed:** runtime `e7b0ce62`, separate inherited GBC
  fixture-path checkpoint `fbebabf7`, exact Shared `8e7fe705`. Fixed cross-sector
  groups replace complete encoded/PCM buffers; existing valid XA behavior remains.
  All 39 affected tests pass (nine new), no skips. Full locked portable/test 921
  and Windows 311 warnings, zero errors; no changed-file findings. Unrelated index
  preserved. [Receipt](docs/validation/nmt-str-raw-streaming-20261013.json).
- **Reporter improves but remains declined:** the original 116-time reduced
  window decreases from `0.0005443616238551727` to `0.0005242160845453473` (3.70%),
  still above `0.0005`, at node 42 / primitive 0 / vertex 137. This is current
  committed-consumer evidence; no full conversion retry or tolerance change.
  Initial helper compilation included older generated artifacts; its corrected
  exclusion ran successfully on the same payload. Further fidelity work must
  target the remaining bound, independently of application migration. Next is
  a coupled written/native rotation proof or separately tighter written-factor
  point image. The bounded diagnostic now reproduces cuts 2/6 bitwise: the upper-arm
  center defect dominates (up to 7.39e-5); point and parent remainders are at most
  1.99e-11 and 1.69e-10. Current owners do not establish a written/native operand
  relationship. No further native-only refinement or complete retry is justified.
  The [attribution receipt](docs/validation/reporter-centered-attribution-20261013.json)
  records the optional-proof fallback correction and one diagnostic snapshot alias;
  the independent pre-centered field remains available in the same result.
  [Current result](docs/validation/reporter-centered-point-20261013.json).
- **Shared projection implementation is committed:** `031417f7` keeps quaternion
  correlation through parent projection; all rounding, fallback, source owners,
  tolerances and work limits remain. Full locked build 764 warnings/zero errors;
  54 affected tests pass, seven new, no changed-file findings.
  [Receipt](docs/validation/native-projected-point-20261013.json),
  [callable review](docs/complexity/projected-native-point.json).
- **Bethesda remains peer-owned:** application source/pin, cycle14, comparable
  three-job shutdown observation and desktop. Read the live [mailbox](INTER-SESSION.md).
  No Foundation BMT edits or desktop interaction are active.

## Consumer checkpoints

October 15 local source/pin observations; these do not refresh each consumer's acceptance.

| Consumer | Implementation checkpoint and exact Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `aa5b7f53b1d904ff60a8e04e8e5347893dbeb71b` / `ba1944809b0c989d2366c680bd1f48ac44eca81c`; nine destinations have applicable common adoption; two-factor refinement is qualified but Reporter still declines. | Deferred native interaction, verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `2fdf03c175f81f4cc6d17ee3d949f7398c6a1485` / `7edfc41c33b9e375cb78991fe5b44e146783720c`; PSS/workflow adoption plus common coordinator/GS16/DDS implementation. Both builds and70existingtexture/CLI cases pass; prior135PSS/workflow passes retained. | Native interaction, remaining buffering/codec and game-rendering semantics; licensing, quality and platform readiness. |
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
