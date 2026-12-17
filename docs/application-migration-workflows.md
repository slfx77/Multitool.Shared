# Application migration workflows

October 17 NMT source checkpoint: `94e6a06e` retains exact clean Shared
`9dc5490d`. SWAV, STRM and HWAS GUI batch/audition, deferred duration and
disambiguated CLI output now reach the existing bounded source/header paths.
All 142 affected cases pass, including 38 new cases; final Full tests/Windows
builds have 625/293 warnings, zero errors and no introduced scoped findings.
Fourteen actual source/PE/PDB occurrences and test deployment match; all 16
windowless checks of the actual public Windows conversion callers pass. The
warmed CLI caller allocates 172,840 managed bytes for 1 MiB encoded input and
4 MiB PCM. This does not establish complete GUI, listening or archive/platform
acceptance. The 83 bounded cost-review records keep their census gaps explicit.
Original staging/312 records/26 protected files remain, with no pin change.
The heavy window is released to Bethesda. [Receipt](validation/nmt-nds-source-routing-20261017.json).


OTV `f9fbe859` / exact clean Shared `5fe04772` now has an actual framework-dependent `net10.0`/`win-x64` portable CLI publish and ten saved-output smoke commands on Windows. Source/PDB and patched Release SharpGLTF deployment match; independent PNG pixels and exact WAVE/extraction bytes qualify the synthetic outputs. Generated publish/synthetic files were inventoried and retired. This does not close Windows GUI publish/startup, Linux/macOS execution, clean-machine or release gates. [Receipt](validation/otv-published-cli-20261017.json).

OTV `f9fbe859` removes complete encoded BMP heap buffering from gallery requests through the existing Shared copier, cache, snapshot and stream decoder; exact clean `5fe04772` remains. All20 affected cases pass,12new; a fresh32MiB warm request allocates116,184 managed bytes on its executing thread without rewind. Full normal-reference Windows/portable+tests21/6warnings,0errors/no changed-source findings;4source/PDB bindings and test deployment match. Cold misses reread into at most64MiB temporary disk. GUI, corpus/platform and wider quality/release acceptance remain open. [Receipt](validation/otv-loose-thumbnail-streaming-20261017.json).

NMT `0da3123b` removes the required AMR encoded-array route from GUI conversion/audition and content discovery through existing Shared staging/retirement. The exact clean `b26448c2` pin remains. All 68 affected cases qualify across 64 retained passes and 4 corrected fixture passes. Full portable/tests/Windows builds: 934/625/293 warnings, 0 errors, no scoped findings. Fifteen source/PDB bindings match. Native GUI, real-codec and broader release acceptance remain open. [Receipt](validation/nmt-amr-streaming-20261017.json).

Shared `5b82434c` adds exact per-primitive source-normal consumption to application shader routes without rewriting unlit materials. The existing bounded normal owner supports ordinary and camera-affected poses.53 affected tests and four synthetic native cases pass; this establishes the mechanism and sample integration, not a game lighting equation or consumer adoption. [API](native-scene-draw-routes.md), [receipt](validation/shared-source-normal-routes-20261017.json).

October17 NMT `ad248753` enables the existing Shared Scene/Map composition for
already-admitted ordinary native DDM, DFF, PSXv6 and GBA presentations. The
source/scene-specific X/Z preview frame is numeric and unscaled; explicit foreign
basis metadata is refused even when marked normalized. All26 focus/identity/
retention cases pass; actual Windows consumer builds and five PDB source bindings
match. Raster art/placed worlds remain separate. Native interaction and game
appearance remain open. [Receipt](validation/nmt-native-model-map-20261017.json).

Shared `f378210c` (API `9b859d72`) now implements application shader routes inside the existing native scene host. Exact source attributes are staged once per primitive, and presentation/input factories reach playback and capture. All 17 portable cases and four synthetic windowless GPU cases pass, including mixed custom/stock draws, original picks at two translated poses, cancellation recovery and marker-failure cleanup order. This external sample qualifies the seam; it does not adopt a game adapter, admit either known PSX asset, or establish richer shader/material parity. No consumer pin changes. Full renderer/sample/tests have 110/14/55 warnings, zero errors/no new scoped findings; existing debt remains. The source-admission prerequisite `2cb9d09b` retains its separate 12-case evidence. [API and boundaries](native-scene-draw-routes.md). [Current receipt](validation/shared-native-scene-draw-routes-20261017.json).

Shared `b2d44340` supplies Bethesda's requested regional-producer extension: caller-defined tile dimensions, map placement/density, declared alpha and empty-region retirement. The original NMT API is preserved; 17 affected cases and Full Core/tests builds pass with no new diagnostics. Application pins remain unchanged. Bethesda owns Arena adoption, lazy preparation, original-input retention and native acceptance. [Receipt](validation/shared-regional-map-levels-20261017.json).

October 17 source-bound GBA checkpoint: NMT source `9a7380a8`, handoff `71ec02de`,
exact recorded/clean Shared `7bd758a7`. THPS2 GBA art uses requested regions through
the same pooled native map producer as GBC. All 14 cases pass, including original
Hangar. Full portable/tests/Windows builds: 313/625/290 warnings, zero errors/no new
findings; ten source bindings and 18 deployments match. Original 310 status records,
staging and 26 protected files remain. Other GBA families/layers, native interaction
and independent engine fidelity remain open.
[Receipt](validation/nmt-gba-map-regions-20261017.json).

GBC source `e4d11748`, handoff `2f22b712`, retains its 28-case evidence, including
three saved-golden game comparisons. Those checks were not repeated for GBA.
[Receipt](validation/nmt-gbc-map-tiles-20261017.json). Shared `7bd758a7` separately
qualifies seven producer ownership/cancellation cases.
[Receipt](validation/shared-regional-map-tiles-20261017.json).

The two known PSX assets retain their actual parser-based dispositions:
`control.PSX` is v6 but skinned and dynamically lit; `items.PSX` is v4 with packet
colors, pulses, texture animation and blending. Neither qualifies for the static
source-unlit native profile. NMT `86b82eac` now extends that profile to resolved
opaque textures and explicit texture-alpha cutouts at exact clean Shared
`9dc5490d`, reusing its application shader and Shared raw texture/sampler owners.
The actual preview producer and gallery factory retain geometry, identities,
source ownership and unsupported compatibility paths. All117affected cases pass,
35new; actual Windows source/PDB correspondence and a synthetic native capture
check display modulation, repeat/bilinear sampling, cutout depth/picking and
retirement. Real-game appearance, native GUI and broader PSX fidelity remain open.
[Current texture receipt](validation/nmt-psx-v6-textured-static-20261017.json).
Earlier `11397c9b` untextured and `011d0ede` thumbnail receipts retain their original
narrow scope; no historical result is promoted to the expanded profile.
[Thumbnail receipt](validation/nmt-psx-static-thumbnails-20261017.json).
[Original admission receipt](validation/nmt-psx-native-admission-20261017.json).
The active-work record owns current commits, pins and next actions. Earlier GBA
morph captures, encoded-bank, XA, VAB/KAT, SMAF/MIDI and GAX receipts retain their
separately recorded sources and limits.

The `d14adee7` 40-file native map integration is adopted by NMT through
`7bd758a7`; deliberate Bethesda adoption and fresh native interaction remain open.
Historical 12-case merged-source and private managed/native evidence stay at their
recorded sources. [Integration receipt](validation/shared-s0b-integration-20261017.json).

Previous October 17 checkpoint: NMT source `d785ebcb` retains exact clean Shared
`9ab17410`. Its Xbox texture CLI now executes the registered family adapter with
unchanged filename/fallback/companion/output/error policy. All 61 synthetic cases
pass (18 new); Full portable/test/Windows builds have 313/625/290 warnings, zero
errors and no changed-file findings. Eighteen source/PDB bindings, two catalogs
and 24 deployments match. [Receipt](validation/nmt-xbox-texture-operation-20261017.json).

Canonical Shared source `10a768a0` adds exact bounded PCM16 block output through
the existing WAVE exporter. All 23 cases pass (16 new); Full Media/test builds
have 206/331 warnings, zero errors/no changed-file findings; five source/PDB
bindings and four deployments match. [Receipt](validation/pcm16-wave-blocks-20261017.json).
NMT adoption of this API and the qualified D2 pin delta is recorded in the current
GAX checkpoint above. Broader native, platform, domain, fidelity, quality,
licensing and release gates remain open.

Previous October 16 NMT operation successor: source `18f3ac45`, handoff `59185470`, exact
clean Shared `9ab17410`. PAK/Disc/NextGen requests now use existing typed executable
registrations with truthful invariant dependencies and source-specific captions.
GBC single-layer PNG encoding uses its transaction stage without two application
encoded buffers; batch planning is unchanged. All52selected cases pass/13new in
10s232ms; Full313/625/290warnings, zero errors/no changed-file findings;13PDB
bindings,2catalogs and24deployments match. [Receipt](validation/nmt-conditional-operations-20261016.json).
The Xbox texture CLI reader-family successor is qualified above. These earlier
checks retain their original scope; broader acceptance remains separate.

October 16 NMT successor: PNG source `217dd813`, handoff `94c683f1`, unchanged
exact clean Shared `9ab17410`. All31direct encodes in21Core/CLI files now borrow
complete images through Shared. All45affected cases pass; Full portable/tests/
Windows313/625/290warnings, zero errors/no introduced finding;64source/PDB
bindings and24deployments match. [Source-bound receipt](validation/nmt-shared-png-20261016.json).
The thirteen-minute cartridge cohort is not a routine repeat gate for unrelated
changes. The later operation/staging checkpoint above completes that candidate and
single-layer buffer removal. The latest Xbox CLI receipt above closes that
reader-policy extraction; broader/native/release acceptance remains open.

The [active-work record](../WORKING-STATE.md) holds current commits, pins and next
actions. The following receipts describe earlier source-bound increments.

October 16 PNG successor: OTV `2b898b2` adopts exact Shared `5fe04772`; all twelve
image writes delegate the existing Shared PNG exporter while keeping complete
native images, metadata/frames and original interpretation. All 52 affected cases
pass, including existing NE icon/cursor smoke checks; Full portable/test/Windows
builds pass with437/6/125warnings and zeroerrors/no introducedscopedfindings.
The [OTV common handoff](otv-common-implementation-handoff-20261016.md) separates
actual Data/Assets/Settings adoption from native, localization/quality and release
gates. See [consumer evidence](validation/otv-shared-png-20261016.json) and
[Shared API evidence](validation/shared-png-borrowed-image-20261016.json).

October 16 CLI successor: OTV `f4728479` retains exact Shared `5ee33b3c` and uses
source-owned captures through commands, serialization and source-last cleanup.
All 61 affected cases pass, 11 new; Full portable/test/Windows builds pass with
5/6/20 warnings, zero errors and no changed-file findings. [Source-bound receipt](validation/otv-cli-retained-source-20261016.json).
Current Data/Assets/Settings owners are integrated. Remaining direct PNG encoding
is a common extraction; resource interpretation and MIDI rules remain adapters.
Native acceptance, broader localization, quality/licensing and release gates remain open.

October 16 OTV successor: source `e6de70a8` deliberately adopts exact Shared
`5ee33b3c`. Prepared MIDI uses bounded encoded reads and buffered parsing; native
list rows reuse the existing live thumbnail metadata. All 56 affected cases pass,
six new; final portable application/test/Windows builds pass with 5/5/20 warnings,
zero errors and no changed-file findings. Four source/PDB bindings and 16 deployed
files match. Native interaction, platform publishes and broader acceptance remain
open. This follows existing common adoption; it does not create a second playback,
browsing or localization owner. See the [current receipt](validation/otv-midi-list-metadata-20261016.json).

Earlier October 13 successor: AWE `60da120` adopts exact `af51f8d6`; affected
Full portable/Windows builds and eight conversion tests pass. The actual original
Reporter reduced window remains declined at 0.0005443616238551727 against 0.0005.
See [active work](../WORKING-STATE.md) and
[source-bound result](validation/reporter-signed-prefix-20261013.json).
NMT `65a36ba1` adopts exact Shared `8e7fe705`, adding persistent waveform identity
for XA/STR and qualified VID1 audio through existing cache/playback ownership.
Full portable/Windows builds pass; 121 executed affected tests pass, one explicit
corpus case is not run. All 16 new cases pass again after test-only analyzer fixes.
Native interaction and corpus acceptance remain open. See
[the current receipt](validation/nmt-codec-waveform-identity-20261013.json).
Earlier direct XA playback remains recorded in
[its receipt](validation/nmt-xa-playback-20261013.json).
NMT runtime `b62a86a1` then removes per-group XA decoder scratch allocations with
exact predecessor PCM/history preserved; `88c2d655` checkpoints the inherited mobile
tests and repairs complete expected-output checks. All191 affected cases pass,
Full portable/Windows and final test-only builds pass. Existing diagnostics and
historical mobile-corpus parity remain open. The Shared pin remains `8e7fe705`.
See [source-bound allocation and test checkpoint](validation/nmt-xa-kernel-allocation-20261013.json).

Each application has an independent migration workflow, source checkpoint and
acceptance record. Common components have one implementation owner in Shared;
application work adopts that implementation through adapters. A successful gallery
check does not complete an application's migration.

The [component ledger](shared-foundation.md) records shared implementation coverage.
This document records the consumer work and handoffs. It is a work checklist, not
a claim that four complete automated migration pipelines already exist.

Current checkpoints and next actions are maintained in [WORKING-STATE.md](../WORKING-STATE.md).
The detailed entries below retain their historical source and acceptance scope.

| Earlier October 13 increment (historical source state) | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| NMT XA discovery and preview | `10611c6b`: bounded metadata/selected-channel preparation through existing owners and decoder | Actual GUI callers compiled; exact Shared `2d7a0304` retained | 73 tests pass (21 new), one explicit corpus case not run; portable/Windows builds pass. Native interaction and direct decoded-sample XA playback remain open. [Receipt](validation/nmt-xa-preview-20261013.json) |
| Signed native hierarchy defects | Canonical `af51f8d6`: signed final-axis prefix/cut combination with independent rounding and original fallback | Not yet adopted by AWE; other consumer pins unchanged | 68 focused tests pass (two new), Full build passes. Fresh actual-consumer reduced Reporter check is next; no animated export acceptance. [Receipt](validation/native-signed-prefix-20261013.json) |

**Neversoft Bink metadata checkpoint (October 10):** `2fef7ca2`
captures seven runtime/test/GUI paths. Strict DEE/SMO metadata uses existing source
ownership, bounded header/index reads and one final-byte check instead of whole
payload buffering. Span admission and decoding are unchanged; packet interiors
are skipped deliberately. Forward inputs retain O(payload) snapshot disk/time.
Full Windows 338/0 and the final combined test-only build 620/0 qualify these bytes;
53 metadata cases pass (38 new/15 original), alongside 23 helper cases. Five explicit
CorpusFacts remain unrun/reported skipped. Portable runtime bytes match the earlier
Full producer, while its warning total does not qualify final helper sources.
Exact clean Shared `56ebdd27` is unchanged. No GUI, corpus/codec fidelity, broader
platform, performance, clean recursive or release acceptance is claimed; the full
six-milestone program and TB1-TB6 remain active. Scoped findings and source/payload
hashes are recorded separately for both commits.

**NMT fixture-helper checkpoint (October 10):** `9c19da46` captures
64 helper/adoption paths. Catalog identity retains precedence; explicit legacy
directories apply only without a mapping, and GBC lookup keeps case-insensitive
unique-ROM semantics. The final combined test-only Full build has 620 warnings/0 errors;
23 helper cases pass within the same 76-pass run. Initial portable 940/0 is
historical for helper bytes; intermediate 630/0 predates the final ten S8969 repairs.
Original assertions, four staged deletions and exact clean Shared `56ebdd27` remain.
Synthetic lookup success does not validate every original corpus artifact.
[Metadata receipt](validation/nmt-bink-metadata-20261010.md) and
[fixture helper receipt](validation/nmt-fixture-helpers-20261010.md).

**Previous Neversoft nested PKR streams — October 9:** `6f901ecb` extends the existing
bounded PKR snapshot to compressed nested/in-memory OpenRead, borrowing retained
stored bytes instead of allocating another stored-entry/decoded array. Parent
container/index memory, weak-cache reloads, byte APIs and other codec routes remain.
Clean exact pin `56ebdd27` is unchanged. Full portable 939/0,
Windows 338/0 and 63 focused passes qualify only this scope;
0 skipped/0 explicitly not run remain recorded. GUI, game-fidelity,
other buffering, platform, quality/licensing and release acceptance remain open.
[Current source/evidence](../WORKING-STATE.md).

**Previous Neversoft TRG/PKR streaming — October 9:** `f1097a6b` adopts existing
Shared bounded staging at unchanged clean pin `56ebdd27`. Forward-only TRG encoded
input and disk-backed compressed PKR decoded input avoid entry-sized staging arrays;
parsers, original byte paths, source owners, occurrence, eager size admission,
padding and MemoryStream seek semantics remain. Full portable 314/0,
Windows 338/0 and 73 focused passes qualify this scoped checkpoint;
0 skipped/0 explicitly not run remain recorded. Other buffered paths,
loaded GUI, platform/fidelity/quality/licensing/release work remain open.
[Current source/evidence](../WORKING-STATE.md).

**Previous Neversoft Hash Reviewer search — October 9:** `97845879` adopts existing
Shared native candidate search at unchanged clean pin `56ebdd27`, retaining ranked
references, ten-row paging and original actions. Full Windows 338/0
passes without scoped findings; no portable build/tests are counted. Loaded GUI
acceptance remains open. Compressed-PKR OpenRead through a bounded Shared snapshot
is the next ignored implementation draft, not claimed or applied.
[Current source/evidence](../WORKING-STATE.md).

**Previous Neversoft Unpack search — October 9:** `459335f0` adopts Shared native
search/table projection at unchanged pin `56ebdd27`, retaining the full original
recursive inputs/counts/progress. Full Windows and 14 existing CLI/Unpack contracts
pass; recursive GUI filtering and cancellation remain open. Hash Reviewer candidate
search is next. [Current source/evidence](../WORKING-STATE.md).

**Neversoft search — October 9:** `04ca0437` adopts existing Shared native
search in Scripts and Archives at unchanged pin `56ebdd27`. Full Windows and 47
existing portable contract checks pass; GUI search/focus acceptance remains open.
Original export/extraction membership is retained. Unpack search is the next
common implementation gap. [Current source and evidence](../WORKING-STATE.md).

The [September 30 cross-application adoption map](architecture/cross-application-adoption-map-20260930.md)
maps the implemented foundation onto current Neversoft, Bethesda and Oregon Trail
source. It separates existing adoption, adapter work and unfinished prerequisites,
and identifies recorded-pin/working-checkout differences before the next consumer
pass. This is source planning evidence, not a new build or GUI acceptance result.

**AWE archive conversion - October 7:** AWE `88f9b28` retains Shared
`f5432ca8`; receipt `b7a1ea0`. Files checked models and explicit CLI `--archive`
use the same Shared conversion implementation. Exact outer/inner identities,
companions, bounded staging, partial success and source retirement are preserved.
96 focused cases, final Full portable/Windows builds and an actual CLI duplicate-
shape smoke pass. No GUI launch or interaction; new flyout/source-replacement
acceptance remains open until desktop availability. [Current evidence](../WORKING-STATE.md)
separates this implementation from unfinished animation, real-game visuals,
Blender/runtime, platform and release gates.

**AWE folder conversion and source retirement - October 7:** AWE `68193a8`
and `3458208` retain Shared `f5432ca8`; receipt `cb67a3f`.
Recursive `mesh convert` now executes the existing Shared operation, preserving
exact OMT ordinals, relative paths, source-root companions and partial failures.
Package/JSON jobs retain their source through repeated cleanup failure and explicit
retry. 86 focused cases, final affected Full portable/Windows builds and an actual
portable CLI partial-success smoke pass. No GUI was launched or controlled.
[Current evidence](../WORKING-STATE.md) distinguishes this adoption from remaining
archive, folder Blender, animation, platform and release acceptance.

**AWE checked model conversion - October 7:** AWE `339ea0f` pins Shared
`f5432ca8`; receipt `fc77957`. Per-input reader options and output mappings
preserve exact OMT occurrences, relative paths, partial successes and original
sources. All sibling ASE folders are indexed; failed cleanup remains retryable.
83 Core and 55 AWE tests pass; final affected Full incremental portable/Windows
builds are 0/0 with existing Shared diagnostic debt still outstanding. Seven actual
synthetic GUI checks and reviewed native captures pass; this is not broader
rendering, animation, batch Blender or release acceptance.
[The active work record](../WORKING-STATE.md) links exact evidence and limits.

**Desktop boundary:** The owner reported GUI automation disrupting a game.
Do not launch or manipulate interactive windows on the active desktop without
explicit availability. Continue portable checks and proven windowless rendering;
full GUI interaction requires an isolated session/VM if separately authorized.

**AWE native curve/pose storage and visible palette — October 7:** AWE `9349962`
pins Shared `465bc4e8`; 87 focused cases and Full portable/Windows builds pass.
The real Reporter window still declines at 0.000554290 versus 0.0005; whole
animated-export acceptance remains open. A genuine visible palette screenshot
and six interaction passes identify the preceding 9b6818c/dd246885 payload.
See [the active work record](../WORKING-STATE.md) for exact evidence and limits.

**AWE native animation storage bounds — October 7:** AWE `9b6818c` pins Shared
`dd246885`. Proven PC24 stores retain original admission without duplicate error.
75 focused cases and Full portable/Windows builds pass. The current real Reporter
window still declines at 0.000554823 versus the unchanged 0.0005 limit; no full
animated-export or new visual acceptance. Current producer differences and earlier
runner failures remain in [the active work record](../WORKING-STATE.md).

**AWE source palettes — October 7:** AWE `5e900c9` adopts Shared `c97f903f`.
Textures supplies original OMT color-table bytes and interpretation through existing
ScenePalette; Shared owns the virtualized native inspector, keyboard metadata,
live language updates and source retirement. Decoded/exported pixels are unchanged.
55 focused tests, six final actual GUI checks and Full builds pass; existing analyzer
debt and black screenshot/layout acceptance remain open. [Current source and local
evidence](../WORKING-STATE.md) retain failures and the full unfinished program.

**AWE Recovery and native capture — October 7:** AWE `800b570` adopts Shared's
List/Thumbnail gallery, search, bounded cache and worker retirement for independent
OMT Recovery; `28193e1` retains placed verified idles in fresh native level captures.
Shared pin `d6afb7d9` is unchanged. 55 distinct focused/corpus tests and final Full
portable/Windows builds pass; six actual GUI checks and exact exported pixels pass.
Native Negatron capture is reviewed; black GUI screenshots leave visual acceptance
open. [Current source, logs and remaining work](../WORKING-STATE.md) distinguish
these implemented workflows from the unfinished application and release gates.

**AWE native animated export — October 5:** AWE `cf08630` retains accepted Shared
`cee50839`: Full portable/Windows builds, nine static checks and both unchanged
animated export/readback/seek fixtures pass. Real native Models export remains
incomplete. Candidate `64652885` passes the earlier retail allocation point but
exhausts source work and regresses the sparse fixture; it is not adopted.
[Current work](../WORKING-STATE.md) and [the retained failure receipt](validation/granny2-native-refinement-keys-20261005.json)
separate this candidate from the accepted pin.

The `granny` CLI already invokes `ModelExportOperation`, but supplies its legacy
document overload. Its successful GLB is therefore a retained interchange result,
not a successful certified native Models export. Remaining CLI integration should
reuse the same `Gr2PreparedModel` for native preparation and the existing CLI census,
then pass the prepared request overload. Preserve GR1 behavior, GR2 animation
preflight, texture-observer order, byte sniffing, output layout and per-file errors;
do not substitute a source request that parses both model and animation again.
Close native writer support before changing the behavior of previously successful
CLI conversions. [Actual source/CLI renders](awe-visual-review-20260930.html#reporter-roundtrip)
are labeled with this distinction.

**AWE Files frame recovery — October 4:** source `886c49f5` / Shared pin
`535f8b87` passes Windows Release with zero warnings/errors. Actual native Files
interaction retains usable pixels and restores the selector after a corrupt
second frame, then recovers to a valid second frame. Consecutive selections and
same-folder Refresh pass; normal window closure releases the fixture files.
The process exit code was unavailable. In-flight overlap, different-folder
replacement and Textures failure restoration remain open. The existing
[component record](image-frame-selection.md) and
[visual review](awe-visual-review-20260930.html#image-recovery) retain exact scope.

**AWE static Granny 2 adoption - October 1:** runtime `ec771637` / Shared pin
`0478fea3` completes the eligible static writer's application route. Original clip
inventory and selected/unselected coverage are explicit; bounded source warnings
survive terminal outcomes. Reflection-disabled metadata serialization is repaired.
Core 46 and AWE 130 focused cases pass; portable/Windows compilation, real CLI
export and native offscreen capture pass. Animated conversion, placement binding,
rigid attachments and interactive GUI/release acceptance remain open.
[Current evidence](validation/awe-static-granny2-adoption-20261001.json) ·
[Actual render](awe-visual-review-20260930.html#static-granny2).

**AWE original Granny skin and capability fallback - October 1:** source
`91b37f8` adopts original byte slots/normals at Shared `5260952a`; runtime
`2f3b926` restores compatibility preparation for explicitly unsupported native
composition without relaxing native admission. All 95 focused cases pass at
`840d184e`, with the same pin and retained application build. Shared separately
adds checked stored-pose position export evidence at `6a00900f`; this is not
writer adoption or new GUI acceptance. Native binding, raw direction conversion,
complete exports and current rendered checks remain open.
[Current implementation and next step](../WORKING-STATE.md),
[application scope](../../AweMultitool/docs/shared-granny2-preview-capability-fallback.md).

**AWE imported model counts - September 30:** runtime `9e3bfc2a` reuses
Shared's existing traversal instead of counting stored mesh definitions. Repeated
placements count separately; unused meshes are retained but excluded from the
placed total, with shared roots deduplicated across declared scenes. Four new
cases retain original bytes/identity and both output-cache orders. Portable Full
application compilation passes with zero warnings/errors. After memory recovered,
all 19 focused cases pass at test cleanup `38609b6`, Windows Release has zero
warnings/errors, and actual native GUI inspection distinguishes repeated placements
while displaying 96 triangles. History and normal disposal pass on the synthetic
fixture. [Application scope and exact status](../../AweMultitool/docs/shared-model-instance-counts.md).
[Actual screenshots](awe-visual-review-20260930.html#model-instances) are tied to
that source and pin `527ee4ad`, not the later text-streaming adoption.

**AWE fingerprinted text input - September 30:** `9f12960` adopts source-identical
Shared pin `8ecc8b7c` from canonical `5c9ac390`/`2c36dde5`. Ordinary ASE model and
donor text now decode/hash fixed-size raw chunks without a second full encoded
copy. All 129 Shared input/fingerprint cases pass; one 4 MiB + 1 input comparison
reduces managed allocation about 19.1% with exact text and raw fingerprints.
Consumer Full builds pass, all 132 affected ASE cases pass, and Windows Release
has zero warnings/errors. The synthetic ASE native capture is pixel-identical
to its retained baseline; wider GUI/private-game/release gates remain open.
[Implementation and evidence](shared-bounded-input.md#fingerprinted-text-streaming).

**AWE bounded encoded input - September 30:** runtime `e7d78c0` adopts canonical
Shared `07ebd04a` through exact scoped pin `527ee4ad`. ASE and existing Granny
callers share bounded input reads instead of a local growing buffer. Full portable
component builds pass, as do 55 Shared and 121 existing/affected AWE cases.
Two new fixture cases exceeded the existing ASE field-size limit; test-only
`0f63985` corrects their data; the affected cases and Windows refresh subsequently
pass in the model-instance checks above. Measured 4 MiB + 1 byte inputs allocate
about 80% fewer bytes when seekable and 60% fewer when forward-only, with exact
output hashes and borrowed ownership preserved. [Scope, receipts and limitations](shared-bounded-input.md)
separate implementation/adoption from those unfinished checks. No new GUI layout
or visual-fidelity claim is made by this extraction.

**AWE native command reflow - September 30:** runtime `e0de00df` adopts exact
Shared pin `177aea09`, source-identical to canonical layout `c534cd43`.
Camera/source/render command groups use the shared retained native panel. The
locked Full incremental Release build passes with existing 104 WinUI / 104 native
warnings, zero application warnings and zero errors. Actual English/pseudo/restored
checks pass: one/two/one rows, retained Fly/wireframe, functioning View menu,
unchanged source/camera and normal zero-leak closure. [Fresh actual captures](awe-visual-review-20260930.html#native-commands)
and [component limits](native-command-layout.md) distinguish this from release
and game-fidelity acceptance. Earlier popup/bounds harness failures are retained.

Core `06c044c7` additionally tightens stored-palette dot rounding, preserving the
original finite proof and independent operand error. Test correction `5d140d7b`
passes all 85 focused cases. Trace14 reduces the last bound to 0.0005157255245918199,
still above unchanged 0.0005; no additional interval is admitted. Separate remaining
term attribution, complete clips and writer adoption remain open. These numerical
changes stay outside AWE's usable pin; [details](granny-numeric-curves.md).

**AWE responsive browser — September 30:** runtime `b0784f13` adopts exact
Shared pin `efdd5ec3`, source-identical toolbar through canonical `ef7acdab`.
Search gains a full row when needed; retained native commands reflow after live
caption changes. Locked Full incremental Windows Release passes (104 existing
WinUI warnings, zero application warnings/errors). Actual Models search/query,
list/thumbnail, checkbox filters and English/pseudo/restored bounds pass;
[actual screenshots](awe-visual-review-20260930.html#browser-toolbar) and
[remaining interaction gaps](browser-filter-toolbar-v1.md) stay explicit.
Normal closure releases all graphics leases. The separate native viewer overflow
observed at this historical checkpoint is repaired by the later increment above.

Media `a59fb6f5` adds exact first-refused skin point context; 18 focused tests pass.
Core `00711ba3` preserves bind-space comparison cancellation for exact unit
influences; 56 focused tests pass and a previously refused interval now admits
under unchanged 0.0005. Full clips/readback and writer adoption remain open;
[numeric evidence](granny-numeric-curves.md) records the next refused vertex.
These Shared writer changes remain outside the current AWE GUI pin.

**AWE authored native cameras — September 30:** runtime `d07cd98` adopts scoped
Shared pin `91d6b0c6`, source-identical camera paths from canonical `04324be6`.
The native View menu selects original scene camera placements through the existing
animation clock and retains the free camera. Locked Full Windows Release passes;
156 focused Core and 93 native policy cases pass. Actual GUI checks cover animated
perspective, signed orthographic projection, explicit invalid-camera refusal,
free-camera restoration and rasterized click inspection. Three native CLI captures
replay version-three camera state. Screenshots are in the
[existing visual review](awe-visual-review-20260930.html#authored-cameras), with
[scope, failures and remaining checks](native-authored-cameras.md).
Polish adoption `2b5a8970` / pin `6bd2d2fe` adds context-aware guidance and fixes
its long-string clipping. Actual language/source retention, folder replacement,
invalid animated-basis recovery and copied-command native replay now pass;
[fresh screenshots](awe-visual-review-20260930.html#camera-polish) show the result.
Physical keyboard remains unverified because Windows refused foreground focus.
Separately, Core `782a6ac2` tightens exact unit-weight skin bounds; 52 focused cases
pass and bounded Reporter Trace10 moves the previous refusal below its unchanged
limit. Complete clips and writer adoption remain open; see
[numeric evidence](granny-numeric-curves.md). Broader AWE migration and all six
milestones/TB1–TB6 remain unfinished.

**Visual review and portrait clarification (September 30):**
[AWE visual review](awe-visual-review-20260930.html) keeps actual native renders
separate from application screenshots and identifies their source checkpoints.
The owner's Garry's Mod reference establishes two presets: right-facing,
shallow three-quarter character portraits with supported eyes aimed at the
viewer; and true-isometric props with their front toward the lower-left.
Shared camera presets are implemented; eye posing requires verified rig adapters
and remains outstanding. An unknown model uses an explicit full-model fallback,
without inventing anatomy. These additions remain within TB1–TB6 and do not
replace the unfinished six-milestone program.

**Rendering prerequisite:** extract BMT's reusable programmable renderer before
continuing AWE renderer adoption. AWE remains the GUI reference and first consumer;
the current shared fixed shader is a default backend, not completed BYOS. See
[rendering donor clarification](native-viewer-migration.md#extraction-and-adoption-sequence).

**Frame recorder adoption:** Shared `3fb93288` supplies BMT's two-slot command
recording and exact completion ownership to the stock renderer. BMT `f317eae1`
adopts pin `9e8aff2c`; portable/Windows builds and 36 focused cases pass. The
component and records are mirrored into main with independent edits and staging
preserved. AWE `e54e771` adopts pin `3fb93288`; its full portable build and 53
affected cases pass. AWE runtime `4c7a4c1` additionally admits Granny 1 quadratic
scale/shear through the existing Shared evaluator; corrected test source
`b846d9fe` passes all 35 focused cases, including local runtime fixtures. The
combined Windows build passes with 210 warnings and zero errors; five actual
native CLI captures pass six comparisons, matching independent static poses
exactly. Physical GUI and private-model parity remain separate. See the
[frame recorder record](native-frame-recording.md) and current
[work state](../WORKING-STATE.md). Full application migration remains open.

**BMT terrain ownership integrated:** runtime `1e4e745c`, test correction/Windows
source `40a7464e`, records `3f38003d`, exact Shared pin `cb597c13`. Terrain native
buffers use Shared ownership, while the cell cache retains failed uploads,
publication, eviction and release. Deferred admission preserves CPU cells and LRU
survivors; an older upload fence cannot free a later-evicted range. Locked portable
and Windows Release pass; 116 affected cases plus eight corrected cache cases pass
without skips. Component paths and records are mirrored into main BMT with staging
preserved. See [terrain evidence and limits](native-terrain-ownership.md). This is
the rendering prerequisite for AWE; wider migration and release gates remain open.

**Animated transmission integrated — Shared runtime `7c30743`, verified
pin `31605bc`; AWE adoption `3de7d42`, tested `da60d70`, records `73a8445`.**
Static transmission and exact texture occurrences now survive source summaries,
composition, GLB/Blender export and native UV animation. Blender uses package 11
for source transmission; factor animation remains explicitly unsupported.

Affected checks cover 22 Core, 74 Media, 28 native, 67 Blender, 96 Python and
53 AWE cases without unresolved failures/skips. Actual Blender saved-file readback
has zero UV error over 24 samples. The native GPU probe passes 166 checks and
34 captures with zero differences from static controls and completed retirement.
AWE's actual native capture passes five commands/seven pixel checks. Locked
portable and Windows Release pass; final AWE warnings are 14 existing and zero.
Earlier test-only corrections remain recorded in `AnimatedTransmission*` receipts.

See [component evidence](animated-transmission-materials.md) and AWE
`docs/native-animated-transmission.md`. Canonical source is committed, checks are
terminal and this component claim is released. Other pins and peer changes remain
untouched. No backups, new checkouts or publication. Full GUI/private-corpus,
portrait, lifecycle/quality/platform/release gates remain open; continue AWE before
NMT with all six milestones and TB1-TB6 active.

**BMT mesh residency verified:** runtime `618ece87`, corrected tests
`77d3473b`, exact Shared pin `a8617ef`. Shared now owns the real mesh reservation,
publication, exact draw pins and completed-release accounting. Upload rollback
captures partial native acquisitions; retirement callbacks hand off cleanup so
retained batch pins cannot stop frame advancement. Locked portable Release and
191 affected cases pass without skips; Windows Release also passes, with no
changed-file diagnostics. BMT `docs/shared-mesh-residency-adoption.md` records
the exact builds, payloads and remaining limits.
All 28 source/test paths are synchronized into canonical BMT with staging intact.
See `docs/resource-cache-publication.md` and the `BmtMeshResidency*` receipts.
Physical arena-block admission, retail-world and GUI/fidelity checks remain open.

**BMT mesh cleanup verified:** runtime `89a14105`, records `000f5f61`, unchanged
Shared pin `d455164`. World and standalone materialization retain geometry and
every acquired texture reference through Shared cleanup before publication.
Failed mesh/texture transfers remain retryable; texture slots follow resource
release, and the Oblivion hair-layer reference leak is fixed. Locked portable and
Windows Release pass; 73 focused cases pass without skips, including actual WARP
range-reuse and descriptor-retirement cases. Sixteen source/test paths are in
canonical BMT with its staging preserved. Receipts `BmtMeshCleanup*` and BMT
`docs/shared-mesh-resource-retirement.md` record the source and payloads. This is
the cleanup prerequisite, not the residency-entry/batch/skinner/recording-pin
integration; that follows using the verified prepared-entry APIs. AWE and all
six milestones/TB1-TB6 retain their remaining acceptance work.

**BMT native ownership verified:** runtime `aefaade4`, docs `2c5d2847`, exact
Shared pin `d455164`. Recorder/heap/deferred cleanup use Shared owners; old water
CPU allocator removed. Locked portable/Windows Release and 130 focused cases
pass, with no skips or changed-file diagnostics. Canonical source/staging are
preserved. Separately, prepared residency pins/synchronous publication pass Core
Release and 36 cases at `3b78a36`; no consumer pin bump yet. Actual mesh residency,
physical retirement, draw pins and broader GUI/world gates remain next. See BMT
component records and Shared `docs/resource-cache-publication.md`; all six
milestones/TB1-TB6 remain active.

**BMT fixed reference ownership adopted:** `bfd5c059`, unchanged Shared pin
`d455164`. Mandatory, optional and lazy native states use existing Shared families
and keyed caches; game recipes, aliases and shader admission remain BMT-owned.
Atomic optional publication, grass replacement and retained runtime disposal
are integrated. All 135 affected cases and locked portable/Windows Release
pass. Canonical ten-file component synchronized with staging preserved. See BMT
`docs/shared-fixed-reference-pipeline-adoption.md` and receipts
`BmtFixedPipeline*`. World descriptor/submission/residency, broader lifecycle and
remaining GUI/fidelity gates remain open.

**BMT dynamic reference ownership adopted:** runtime `5f7fb657`, corrected tests
`197ae5bb`, exact Shared pin `d455164`. Three shader routes use the reusable
Shared cache with separate depth-writing families, raw keys and existing game
recipes. Retained disposal and packet transfer preserve retry ownership. All
124 consumer and 36 Shared focused cases pass, including native raster output;
locked portable/Windows Release pass. Canonical component/pin synchronized with
staging preserved. See BMT `docs/shared-reference-pipeline-cache-adoption.md` and
receipts `BmtDynamicPipeline*` / `SharedDynamicPipeline*`. Fixed/optional reference
families, world descriptor/submission/residency and remaining GUI/fidelity gates
remain open.

**BMT water ownership adopted:** source `8d47e6d0`, unchanged Shared pin `20a96ce`.
Eighteen base and six optional modern states use independent dependent-root
families. Independent descriptions repair inherited FO76/Skyrim blend leakage;
game shaders and frame policy remain application-owned. All 120 affected cases,
six native raster captures and three compute readbacks pass; locked portable and
Windows Release pass. Canonical component synchronized with staging preserved.
See BMT `docs/shared-water-pipeline-adoption.md` and receipts `BmtWaterPipeline*`.
Dynamic reference/world descriptor/submission/residency adoption and remaining
GUI, fidelity, lifecycle and release gates stay open.

**BMT sky ownership adopted:** source `c716ac2a`, unchanged Shared pin `20a96ce`.
Three geometry and two billboard states use independent dependent-root families;
the actual portable application factory retains all game shaders/render policy.
All 35 focused cases and seven native captures pass; locked portable/Windows
Release pass. Canonical component files are synchronized with staging preserved.
See BMT `docs/shared-sky-pipeline-adoption.md` and receipts `BmtSkyPipeline*` for
analyzer memory limits and remaining lifetime/GUI evidence. Water, dynamic reference,
descriptor/submission/residency adoption and all six milestones remain open.

**BMT world-root/terrain ownership adopted:** runtime `d75222f8`, corrected test source
`d8cc0f4a`, Shared pin `20a96ce`. Production root and ten terrain pipeline slots
use the shared dependent owner without changing the game ABI or render policy.
All 19 Shared native and 15 BMT cases pass, including twelve production
raster/depth captures. Locked portable/Windows Release pass; canonical component
source and pin are synchronized with staging preserved. See BMT
`docs/shared-world-root-terrain-adoption.md`, receipts `SharedWorldRoot*` /
`BmtWorldRoot*`, and the shared-root lifetime contract. Other world families,
dynamic ownership, descriptor/submission/residency adoption and legacy cleanup
limits remain open.

**BMT sprite ownership adopted:** runtime `228c0d16`, diagnostic correction
`8b38b351`, unchanged Shared pin `9a32aa7`.
Production sprite pipelines/submissions use Shared; NIF async callers preserve one
native owner thread and CPU parallelism. All 61 focused cases and locked
portable/Windows Release builds pass. Canonical sources are synchronized with
staging preserved. See BMT `docs/shared-sprite-pipeline-adoption.md` and receipts
`BmtSpritePipeline*`. World ownership/cache adoption and constructor/outer-owner
failure-retry gaps remain open.

**BMT HDR pipeline ownership adopted:** runtime `9be44d0f`, tested `73bf2b6f`,
unchanged pin `9a32aa7`. The production display pass uses Shared for its root and
ten pipelines. All 153 focused cases and 192 before/after native frame comparisons
pass; portable/Windows Release pass. Canonical component files are synchronized.
Portable ILLink analysis and the remaining world ownership work stay open.
See [implementation and acceptance limits](shader-infrastructure.md#bmt-adoption-boundary)
and BMT `docs/shared-hdr-pipeline-adoption.md`.

**BMT rendering prerequisite, September 29:** compiler and bytecode-pack adoption
now execute Shared in production. Runtime `a02bde1f`, test correction/Windows build
`ed27673b`, unchanged pin `9a32aa7`: 184 focused cases pass, locked portable/Windows
builds pass, and fresh compilation of all 124 shader permutations preserves the
previous pack byte-for-byte. Read-only memory reaches cache and pipeline callers
without a duplicate payload. Canonical BMT has the same component changes with
unrelated staging preserved. Portable ILLink analyzer memory failure remains
open; see receipts `BmtSharedPack*` and BMT's component record. Pipeline/resource/
world adoption and actual world fidelity remain open. AWE remains the active GUI
application in the established migration order.

Shared `77e1f8a` contains the first compiler/include and bytecode-pack extraction,
its locks and repaired test fixtures. The portable Release build and all 33 focused
compiler/pack cases pass, including actual Windows shader compilation. The Windows
default-renderer build now passes, along with 76 assertions and 17 GPU captures
through the extracted compiler, with complete resource retirement. BMT can begin
its adapter/pin adoption and real shader-inventory checks. Consumer pins were
unchanged at that extraction checkpoint. [Adoption notes](shader-infrastructure.md).
Shared `67ca4fe` additionally provides caller-defined root layouts and complete
graphics/compute pipeline ownership, used by the default renderer. All 55 focused
cases pass, including actual custom compute readback, and the Windows default
backend passes 76 GPU/lifecycle checks and 17 captures. BMT construction adapters
can adopt that exact pin while retaining game layouts, shader routes and fence
ownership. Pass scheduling/binding restoration, compilation caching and world
streaming remain subsequent extraction work. No consumer pin was changed;
WORKING-STATE records exact files and attempts.

SA-K3 is also ready at this checkpoint: 346 focused Media cases pass for animated
exclusive-layer selection and affected export paths. BMT owns its Shadowkey
reader switch and corpus/pin checks; Blender retains the complete source clips.
See [selection behavior and evidence](glb-exclusive-morph-selection.md).

**Current AWE build `9ec200a`, exact Shared pin `7825bd3`:** the canonical AWE
checkout adopts the extracted compiler, caller-defined pipelines, declared passes,
recording adapter, submission retirement and descriptor ownership through the
existing Shared SceneRenderer. The solution includes the optional Shaders project;
the regenerated application lock adds project edges without changing third-party
versions. No application shader or renderer copy was added. Locked portable and
Windows Release builds pass (40 existing portable warnings; zero Windows warnings),
and all 138 affected writer/timeline/native-preparation cases pass without skips.
The actual native CLI captures ASE placements, a textured OMT door and the Reporter
idle portrait; the portrait is byte-identical to its previous verified capture.
Normal WinUI startup presents the exact normalized ASE document, then closes with
zero graphics leases, owner failures or dropped trace events. The new shader and
lifetime notices match the pinned source in the built payload. Receipts
`RenderingFoundationAwe*` retain source/pin and payload hashes. This verifies
consumer integration, not production world-streaming cache adoption or physical
keyboard/camera/source-replacement interaction. AWE's component record is
`docs/shared-programmable-rendering-adoption.md`. Other consumers retain their pins;
AWE remains the active application before NMT, with full parity and release gates open.

**Previous AWE runtime `c6fe736` (documentation `6fd53e5`), Shared pin `a48c9a3`:**
Models invalidates replaced folder catalogs/previews while hidden or on archive
publication, preserving independent direct-file inputs and accepted exports.
Models/Levels no longer start browser compatibility after native execution
failure; fallback requires explicit capability refusal. Locked Windows Release
passes with zero warnings/errors (`PreviewRetirementAweGuiBuild01`). The focused
source-replacement GUI attempt timed out before launch at the unchanged memory
admission gate; interaction and legacy failure-injection coverage remain open.
See AWE `docs/model-viewer-retention-v1.md`. This is lifecycle cleanup, not full
native parity or application acceptance.

**Previous AWE runtime `eb8c116` (documentation `0c036cb`), exact Shared pin `a48c9a3`:**
Native preview and capture adopt the common four-sample renderer, derivative
cutout coverage, bounded targets and gamma-correct resolve. No AWE shader copy
or new rendering owner is introduced. Shared's actual GPU probe passes 75
assertions and 17 captures; 52 portable budget/cache/pixel checks pass, no skips.
Locked AWE Windows Release passes with 26 existing warnings and zero errors.
The actual native CLI captures the resolved Reporter idle portrait; PID32356 exits
zero and is absent. No new interactive AWE workflow acceptance is claimed. Other
consumers retain their pins. Remaining browser retirement, actor coverage and
lifecycle/quality/release gates stay open. See
[component evidence](native-scene-multisampling.md) and AWE
`docs/shared-native-antialiasing.md`; receipts `Multisample*`.

**Previous AWE runtime `f34af8f` (documentation `1c963ee`), exact Shared pin `b42af50`:**
NewsReporter uses the shared native portrait pipeline with explicit paired mouth
landmarks and its measured 42-joint rig. AWE extends existing anatomy/idle
adapters, preserving Biologist, explicit clips, retained-source evidence and
cache invalidation. Shared 64 and AWE 171 affected cases pass with no skips,
including private-corpus role/pose parity and source-change/missing/ambiguous
evidence. Locked Windows Release has zero warnings/errors; portable Release
retains 40 existing warnings, with no changed-file diagnostics. The exact Windows
CLI captures the face-centered isometric Reporter idle with hair and headset;
PID28208 exits zero and is absent. Interactive gallery acceptance, other actors,
remaining native fidelity/browser retirement and lifecycle/quality/release gates
stay open. Claims released and checks terminal; other consumer pins untouched.
See AWE `docs/granny-portrait-bindings.md`, `docs/granny2-idle-evidence.md` and
`PortraitMouthCore*` / `ReporterPortraitAwe*` / `ReporterNativePortraitCapture01`.

**Previous AWE runtime `23fd510`, unchanged Shared pin `3c89849`:** Granny texture
layout and joint-name metadata no longer require implicit JSON reflection. All
71 affected inspection/dump cases pass with the actual portable application's
reflection-disabled runtime configuration; the NewsReporter corpus dump exits
zero. Models also deactivates the retained browser during native adoption and
restores only a current visible fallback. Locked portable/Windows Release builds
pass with fourteen/zero existing warnings and no errors. No new GUI interaction
or portrait-profile acceptance is claimed. Receipts `GrannyMetadataAwe*` and
`ReporterPortraitInspection01`; details are in AWE `docs/model-dump-workflow.md`
and `docs/model-viewer-retention-v1.md`. Next: measured actor anatomy/idle coverage,
remaining browser retirement and the existing lifecycle/quality/release gates.

**Previous AWE runtime `a216b18`, exact Shared pin `3c89849`:** quantized GLBs use
the existing native preparation path with strict attribute/declaration checks.
Shared's 37 focused cases and AWE's 54 affected cases pass; the latter tested
`e781e13 / 041b0a7` before a Shared-test-only pin update. Final locked Windows
Release passes with 26 existing dependency warnings and zero errors. The actual
forced-native CLI renders the quantized fixture and exits normally. No new
interactive GUI or private-game parity claim. See [scope and receipts](native-viewer-migration.md#quantized-glb-geometry).
Claims are released and checks terminal; remaining AWE game/portrait adoption,
browser retirement and workflow/lifecycle/quality/release gates stay open before NMT.

**Previous AWE runtime `f918746`, exact Shared pin `09c87a2`:** direct DDS16-to-PNG16
model conversion retains exact channel words through the actual registered ASE
reader, GUI conversion job and CLI. Shared 112 and AWE thirteen focused cases pass;
locked Windows Release passes with zero warnings/errors. The first AWE run corrected
a new test's report terminology without changing production behavior. PNG-only
lower-mip omission remains reported; higher-precision RGBA8 material rewriting
remains unsupported. Previous authored DDS-level evidence at `f15784a / 603b72a`
is retained in [the component record](native-png16-textures.md).
No new GUI/GPU run is claimed for DDS16 conversion; the subsequent quantized-GLB
increment above replaces an additional imported-content browser fallback.
[Completion at a glance](../WORKING-STATE.md) separates remaining implementation
from interaction and release gates. AWE continues before NMT.

**Previous AWE runtime `21a5200`, exact Shared pin `efb7de1`:** native sixteen-bit
PNG textures preserve channel precision through decoding, color/data mip preparation
and float GPU upload. Media 57/AWE 18 focused cases, 38 actual preparation cases,
eight GPU captures and 60 native assertions pass. Locked Windows Release has zero
warnings/errors; actual native CLI capture and normal-size GUI rendering/inspection
pass. PID18280 closes normally. Initial capture errors recovered without resizing;
their cause remains unproved. [Current work](../WORKING-STATE.md) and
[precision, memory and acceptance limits](native-png16-textures.md).

Remaining AWE implementation centers on native fidelity/browser retirement and
broader portraits; workflow/lifecycle, quality and platform/publish acceptance
remain. Historical entries below are evidence at their stated source, not additional
current blockers. AWE continues before NMT; all six milestones and TB1-TB6 remain.

**Previous AWE `1af373b`, exact Shared pin `b8178f5`:** source inspection now displays
authored camera lenses and scoped metadata; capture checks GPU capabilities for
assembled OMT as well as direct Shared inputs before execution. Core 43/AWE 43
focused cases, locked Windows Release, actual OMT native CLI capture and GUI camera
inspection pass. Initial capture/normal-size startup remains unresolved. Claims
released, checks terminal, PID61952 closed normally. See [current work](../WORKING-STATE.md),
[camera inspection](authored-scene-cameras.md#source-inspector-integration) and
[capture admission](native-viewer-migration.md#current-boundary). Full migration
and quality/platform gates remain open; AWE continues before NMT.

**Previous authored camera integration: AWE runtime `c302a11`, exact Shared pin `b428bad`.**
Indexed cameras, node bindings and precise lenses now survive Shared import,
composition, GLB/Blender output and AWE preparation. Otherwise supported camera-bearing
GLBs use the native viewer. Interactive viewing still uses the user's camera.

Focused checks pass: Core 25, Media 55 (plus 12 affected cases after analyzer cleanup),
Blender 12 including actual Blender 5.1 saved-file readback, Python three and AWE 49.
The locked Windows Release has zero warnings/errors. Actual AWE renders the synthetic
camera-bearing triangle and returns its exact rasterized inspection identity.
PID36784 closed normally and is absent. Receipts `AuthoredCameras*`; initial capture
showed underlying content, then black content until maximization. Normal-size startup
presentation remains an explicit gap; no cause is inferred.

All source is committed in canonical checkouts; file claims are released and checks
are terminal. No running application or other consumer pin change. Next: remaining
native fidelity/capture coverage and broader portraits, followed by consolidated
workflow, quality and publish/platform acceptance. AWE continues before NMT.
[Component scope and evidence](authored-scene-cameras.md). No backups or publication.

**Previous canonical AWE `fcd0ed0`, built runtime `092c29c`, exact Shared pin `2efa1a6`.**
Files/Archive export and independent destination actions now use the existing
Shared operation owner; its local picker-state enum is removed. Models source
checks use a separate shared owner, draining before result controls retire.
Captured-source export policy, selection cancellation and per-item output remain.
Failures survive processing and cleanup; native playback stops before picker drains.

Final locked Windows Release: zero warnings/errors. Actual GUI source inspection
completes (exit zero, 45 summary entries) and restores commands. Files exports one
checked ASE with all 442 bytes unchanged, retains selection/destination and restores
commands. PID34296 closes normally and is absent. Receipts `RemainingOwners*`; AWE
`docs/shared-files-and-model-check-ownership.md` retains the initial two analyzer
findings, their fix and the startup capture recovery after maximizing.

Source/docs are committed, claims released and checks terminal. No running AWE,
Shared runtime change, other-consumer pin change, backup or publication. Pending
picker/replacement/shutdown and long-job interaction remain explicit gaps. Next:
preserve authored GLB cameras in Shared documents/import/composition/export before
admitting these files to the existing native viewer; current camera rejection
forces browser fallback. Wider portraits, other retained browser/capture paths and
full AWE fidelity/quality/publish/platform gates remain. AWE continues before NMT.

**Previous asset export checkpoint: AWE `0c8772b`, built runtime `8e2d434`, exact Shared pin `2efa1a6`.**
Models/Audio/Textures now adopt existing Shared complete-action owners for export
and independent destination browsing. Captured inputs and each pane's replacement
policy remain; shutdown drains actions before presenters. Textures cache ownership
transfers once. Final locked Windows Release has zero warnings/errors.

Actual GUI checks at `60ef66f` confirm Models' triangle and prepared-viewer basis,
exact WAVE bytes, exact RGBA texture pixels, command recovery and normal closure.
The final one-line disposal-wrapper analyzer fix is built without a second GUI
pass. Initial capture recovery and the corrected CLI-oracle mismatch are retained.
[Current files, evidence and limitations](../WORKING-STATE.md); AWE
`docs/shared-asset-export-ownership.md`; receipts `AssetOwners*`.

Claims are released, builds terminal and no AWE process remains. Next extraction
is Files/Archive's local export picker/admission controller; Models source-check
admission remains local too. Pending-picker/long-job interaction, native/browser
capture retirement, broader portraits and full application/quality/release gates
stay open. AWE remains active before NMT. Historical entries below retain their
original source and acceptance limits.

**Files verified-idle portraits — AWE runtime `e5656f3`, main `b35f909`, unchanged Shared pin `ac42ed0`.**
Files now reuses Models’ exact Negatron membership and measured LCP idle evidence
through retained source-relative reads. Executable/scene evidence, model, clip and
consumed textures share a fingerprint; recipe v3 retains role/revision and fallback
identity. Explicit selections win. Duplicate or unavailable automatic clips retain
rest with the existing localized notice; unrelated installations cannot supply
evidence. Matching policy is shared by physical and catalog adapters.

The 123-case focused run passes with no skips, including actual corpus idle-vertex
parity and ambiguous-clip fallback. Diagnostic cleanup passes 43 affected cases.
Final portable Release: 14 existing warnings; Windows Release: zero warnings/errors.
No changed-file diagnostics. Receipts `FilesIdleAwe*`; AWE
`docs/granny-portrait-bindings.md`. No launch: actual Files portrait pixels, other
actor profiles, broader lifecycle and release gates remain open. All claims released
and checks terminal. Other consumers/peer files unchanged; no backups or publication.
AWE remains active before NMT. Native transmission still blocks a class of imported
GLB previews and must be implemented/validated before that browser fallback retires.

**AWE shared waveform adoption and Files portraits — runtime `1d941ed`, main `bbe4621`, Shared pin `ac42ed0`.**
Audio, Scripts and Files remove eager PCM preparation and hard-coded waveform
cache overrides, using Shared’s existing deferred selected-track analysis. Files
uses Models’ verified Granny face framing; recipe v2 invalidates prior full-body
artwork while preserving source-default pose/timeline. The obsolete application
PCM factory is deleted; golden prepared-byte/sample checks remain.

Locked portable Release passes with 14 existing warnings; Windows Release has
zero warnings/errors. Focused tests pass 130 cases, with seven explicit corpus
portrait cases not run. Actual Audio PCM playback passes all 17 cache/clock/
navigation/source/window-retirement checks; PID45576 exits zero. Receipts:
`DeferredPcmPortraitAwe*`; details in AWE `docs/media-jobs-and-loose-thumbnails.md`
and `docs/granny-portrait-bindings.md`. Scripts/Files playback interaction, other
PCM formats and visual Files portraits remain open. No active claims or checks;
other consumer pins and peer source unchanged. All six milestones/TB1–TB6 remain
active; AWE continues before NMT. No backups, checkouts, payload copies or pushes.

**Shared export destinations — AWE `ead4c9c`, Shared `ac42ed0`:** all eight
asset export panes now instantiate `OutputFolderControl`, whose typed capture
and optional picker handling replace Scenes' local controller. Source/job policy
and portable/CLI operations are unchanged. Locked Windows Release passes (26
existing warnings, zero errors, no changed-file diagnostics); actual Textures
export, exact pixel readback, inline validation and live localization/retention
pass. Scripts' field is also observed; other-pane exports and picker lifecycle
interaction remain open. PID47928 closed normally. Receipts:
`ExportDestinationsAweGui01`; AWE `docs/shared-scene-grid-export.md`.

**Texture retirement / Audio group checks — AWE `5cb0625`, Shared `50e62f2`:**
Textures adopts per-input shared loader ownership through `OwnedPreparation`,
removing UI-thread thumbnail drains. Earlier retired and failed-adoption workers
hold subsequent preparation until cleanup settles. Audio uses Shared aggregate
check callbacks; its local feedback-event subscriptions and guard are removed.
Eight focused composition/check cases pass (no skips); locked Core / Windows
Release builds pass with 46 / 26 existing warnings, zero errors and no changed-file
diagnostics (`TextureOwners*`). No active source claims or running checks remain.
No new GUI acceptance is claimed. See AWE `docs/shared-workflow-thumbnail-ownership.md`;
source/recovery/close interaction and broader migration gates remain open.

**Workflow and thumbnail ownership — AWE `e950db2`, Shared pin `72c68a2`:**
Game Setup and Recovery adopt `ExclusiveWorkflowOperation` for admission and
complete callback draining, retaining their existing cancellation owners and
status policy. Models, Files and Audio adopt the shared loader's optional
decoder/input ownership; final disposal orders worker → decoder → source lease,
retains failed ownership without retry and removes AWE's local
`ModelThumbnailSession`. Both workflow shutdowns preserve simultaneous failures.
Core's 33 focused cases and AWE's 61 focused cases pass, no skips; Shared's
test-only `92ad81b` cleanup passes 11 affected ownership cases. Portable builds
pass with 46 Core / 40 AWE warnings (26 upstream + 14 tests), zero errors and no
observed changed-file warnings. `WorkflowOwnersAweGui01` passes locked Windows
Release with zero warnings/errors; the app was not launched for this increment.
Other consumer pins are unchanged.
See AWE `docs/shared-workflow-thumbnail-ownership.md` and `WorkflowOwners*`
receipts. Native retirement, source/window lifecycle, private-corpus and broader
application/platform/release gates remain open.

**Editable export destination — AWE `854bb96`, Shared pin `81fd7f9`:** Scenes uses
the actual shared native output-folder control, introduced in `294f34d` / AWE
`a1ae2fc`. Typed absolute paths use the existing operation without a picker;
Browse remains optional. The actual GUI passed relative-path rejection, exact
two-image scene-grid publication/default skipping, retained pane state and live
pseudo-localization. It exposed a raw status key, repaired in the current pin.
Thirteen focused caption/operation cases pass; test-only cleanup `0211138` passes
four affected cases. Final Windows Release passes with 26 existing warnings and
zero errors; the caption repair is built/tested but not visually relaunched.
PID29484 closed normally after the sole announced launch. See AWE
`docs/shared-scene-grid-export.md` and `OutputFolderAweGui*` / `ExportStatusCore*`
receipts. Other workflows/consumers and broader migration gates remain open.

**Retained ASE textures — AWE runtime `f46be31`, verified `24efa31`, Shared pin
`1fac23d`:** AWE uses Shared's bounded temporary snapshots for exact loose-image
hashes and forward-only OMT access. Whole non-PNG input arrays are removed; PNG
bytes, admission limits and source precedence remain. Locked builds and 28 Shared /
89 AWE focused cases pass, plus 11 affected cases after test cleanup. Windows
Release has zero warnings/errors; actual archive/native ASE textured preview
passes. PID31420 later closed normally. See [implementation and remaining scope](retained-ase-texture-streaming.md).
Scene-grid GUI publication is now checked through the newer editable-destination
workflow above. Other consumers and all broader acceptance gates remain.

**Previous authored scene-grid exports — AWE `0502ac3` (main `9e6c6be`), unchanged Shared
pin `069452b`:** Scenes and `scene --grid` use one registered operation. Shared
publishes PNGs and owns the existing browser job; AWE supplies parsing/colors.
Relative paths, default skips, tile-map overwrite order and partial outputs remain.
Portable Release/49 focused cases pass, plus nine after cleanup; Windows Release
passes with zero warnings/errors. Actual startup and the new native selector pass;
GUI batch publication then awaited the separate Windows folder picker. See AWE
`docs/shared-scene-grid-export.md` and `SceneGridAwe*` receipts. No other consumer
or Shared runtime changed; broader migration acceptance remains open.

**Streamed loose model textures — AWE `69c114a` (main `a4f6a9d`), Shared
pin `069452b`:** the consumer removes its complete non-PNG source copy while
retaining PNG byte/fingerprint compatibility, all frames and alpha rules. Shared
owns normalization and bounded exact copying. Focused cases pass 60 Shared / 81
AWE; locked Windows Release and actual archive/native-preview startup pass.
Other consumers remain pinned. Retained-source ASE buffering is addressed by the
newer increment above; full acceptance remains open.
[Implementation and evidence](streamed-texture-normalization.md).

**Previous scene/grid catalog tables — AWE `f699fee` (main `8145729`), unchanged Shared
pin `33f64e8`:** Scenes and Gen4 now use the existing shared native table for one
filter/sort projection, resizing and copying. Application duplicate projections
are removed; original occurrences, preview focus and complete export order remain.
Three locked Windows Release builds pass with zero warnings/errors. Actual
sorting, hidden-preview retention, chapter navigation and horizontal scrolling
pass. The final build repairs popup localization and verifies complete tooltip
metadata/live language changes while retaining source, map zoom and sorted order.
PID55280 stays open with System default language restored. Keyboard/copy/resize,
DPI/large-catalog/source-replacement and complete migration gates remain open.
See AWE `docs/shared-scene-catalog-tables.md` and `CatalogTablesAweGui*` receipts.
No Shared runtime or other consumer changes; portable suites were not repeated.

**Previous source-scale follow-up — Shared `33f64e8` / AWE `ea371ac` (main `3c99644`):**
Core preserves occurrence-specific signed billboard rest-world scales, with common
export fidelity and native admission. GLB/Blender retain metadata and clips;
negative/zero behavior and missing sampled-scale separation stay explicit. Locked
builds and 64 Core/47 Media/87 Blender/82 AWE cases pass. Windows Release has zero
warnings/errors; actual archive/native-preview startup passes. PID32520 is open.
BMT's reader must adopt the optional field; its source/pin remain untouched.
Engine behavior, richer AWE migration and full acceptance remain open.
[Scope, schema and evidence](billboard-source-scale.md).

**Previous reflection/evidence follow-up — Shared `a1103ec` / AWE `71040de`
(main `133a784`):** Core now supplies the common all-time transform proof. Blender
removes reflection-only normal losses for proven positive rigid instances; GLB
deduplicates long billboard evidence through a documented version-two table.
Locked builds and 46 Media/12 Core/91 Blender/82 AWE cases pass. Windows Release
has zero warnings/errors; actual archive/native-preview startup passes. PID43552
is open. Other consumers and BMT's pin remain untouched. Negative/zero billboard
scale reporting and broader fidelity/release gates remain open.
[Scope, schema and evidence](reflection-and-billboard-evidence.md).

**GLB reflected faces — Shared `6d0b57a` / AWE `d105ecc` (main `3c24aa5`):**
The existing writer now lowers declared fixed-sign DrawnWinding per placement,
preserving complete vertex/deformation payloads and original identities. Dynamic
signs, singular transforms, facing and skinned AuthoredFront retain explicit losses;
lit reflected shading has its own qualification. Shared 45 cases and the final
22-case affected run pass. AWE locked portable Release/82 cases and Windows
Release (zero warnings/errors) pass; actual archive/native-preview startup passes.
PID11596 is open, all handles terminal. No BMT source/pin changes or publication.
See [implementation, evidence and remaining limits](glb-reflected-face-lowering.md).
This is scoped Shared implementation plus AWE integration, not full scene parity.

**Granny CLI preparation — AWE b39d65a / Shared 8b0ff66:** CLI model and
animation preparation now uses registered operations over the same loader as
interactive preparation. Existing options, source identity, preflight, output
ordering and partial failures remain. The 82-case focused corpus run passes at
`4afb2d2`; nine cleanup cases pass at `b39d65a`. Final locked Windows Release
has zero warnings/errors and actual archive/native-Granny startup passes. Main
checkout `4794821` records the tested runtime. Portable Release retains 14 existing
test warnings, no errors; all build/test handles are terminal.
The additional export repair preserves unlit geometry with nonfinite normals
using explicit placeholders and original-bit provenance; lit/native admission
remains strict. This is an AWE Milestone 3 increment, not full migration.

**Files native models — AWE 1511ba7 / Shared d2596c5:** self-contained GLBs and
OMT shape occurrences now use the existing Shared native viewer. OMT preparation
reuses Models' appearance builder over source-bound shape/material/canvas streams.
Portable Release/56 focused cases and Windows Release (zero warnings/errors) pass.
Actual OMT rendering, distinct same-name/same-ID rasterized picks, localized source
details and independent checks pass. Earlier GLB Contents/refresh evidence remains.
Follow-up AWE `902fc7c` / Shared `47aac1f` compacts warnings into a native Details
flyout and adds session-retained Files properties expansion. Locked Windows
Release and actual wrapping, keyboard, navigation, source expansion and retained
picking checks pass. AWE `ddc3400` / Shared `7a2ec82` adds ASE/Granny companion-aware
Files preparation, retaining exact archive identities and source ownership. All
180 focused cases and locked Windows Release pass; actual archive rendering,
ASE seeking, duplicate triangle picks, source navigation and independent export
checks pass. AWE `84817aa` / Shared `8b0ff66` adds Files native model thumbnails
through the existing producer and 512 MiB application cache, including exact
forward-only source/companion fingerprints. Generic full-model isometric artwork
uses the authored timeline/first clip at zero or rest pose. Shared 52 / AWE 66
focused cases and the final 16-case Shared cleanup check pass. The initial Windows
run passed ASE/Granny artwork, duplicate geometry and check/mode continuity but
exposed archive persistence. Final locked Windows Release and actual rendering,
six persisted model entries and restart continuity pass after the repair. GLB
and companion-textured OMT artwork also render; one-sided default-view behavior
is recorded in the component evidence. AWE `3083cb4` / `5d4bc82` adds explicit Files
Granny animation-source selection through the same operation and native transport;
59 focused cases pass. Actual Gui01 checks distinguish malformed/valid duplicate
clips, recover from the malformed choice and seek both own and external animation.
`60a9403` compacts the controls into the preview toolbar and fixes two new analyzer
warnings; final locked Windows Release has zero warnings/errors. Compact layout,
accessible help and Tab/Up/Enter exact-clip selection pass. Data/Assets navigation
retains that choice and returns stopped at zero. Narrow layouts/DPI, long
localized warnings, private games and remaining migration/release evidence stay open.
[Component record](awe-files-native-models.md).

**Native audio artwork — AWE a23bf59 / Shared d2596c5:** Audio and Files use
the common native artwork reader, worker and cache. Shared's 44 focused checks
pass; final AWE Windows Release has zero warnings/errors. Actual MP3/WAV artwork,
music-note fallbacks, durations and independent export-check retention pass.
Archive/private-game artwork and broader lifecycle/release gates remain open.
See [implementation, adoption and evidence](native-audio-artwork.md).

**Native frustum adoption — AWE 0841265 / Shared 0f3fd15:** existing Models/Levels
consume shared cached-pose culling without an application renderer copy. Locked
Windows Release and actual Models rendering/picking pass. Shared's 26-placement
GPU fixture submits two draws with identical reference pixels and original pick
identity; 45 focused portable cases pass. Private level performance and wider
acceptance remain open. See [scope and evidence](native-frustum-culling.md).

**Textures frame adoption — AWE da84538 / Shared 0a5dd2d:** the dedicated texture
browser uses Shared's bounded frame decoder and selector through its existing
latest-only job and source lease. Frame/mip changes retain zoom/channels and
first-frame/full-resolution exports. Portable Release/60 cases and Windows
Release/startup pass; actual frame changes, details and navigation retention pass.
The GUI exposed APNG metadata misclassification, repaired in `7366156`; tested
source `e49de8a` passes portable Release and 19 metadata cases. Final Windows
Release/startup pass with zero warnings/errors (`TextureFramesMetadataAweGui01`).
See [frame adoption](image-frame-selection.md)
and the current [working state](../WORKING-STATE.md); wider acceptance remains open.

**Previous GUI follow-up — AWE cb07310 / tested 97b1554:** locked Windows Release
and normal startup pass; the Files Preview/Contents captions and APNG thumbnail
scheduling are repaired. 31/31 selected consumer cases pass. The preceding fixture
session verified BC7 mip selection, GIF/APNG frame choices, live localization and
native compressed-GLB rendering/picking. Exact payloads and remaining gaps are in
the [interaction record](awt-image-native-gui-20260928.md). Shared pin stays 0a5dd2d.

**Compressed DDS native preparation — Shared 0a5dd2d / AWE c291db0:** the existing
GLB importer now normalizes all authored BC1–BC5 UNORM / typed BC7 mip levels
through shared decoders. Actual Models/thumbnail entry points and retained original
exports pass consumer checks. Shared Release/72 and AWE locked portable Release/54
cases pass, no skips. AWE 45bd444 now also passes locked Windows Release and
actual startup, synthetic BC7 rendering and triangle picking. See the
[current GUI follow-up](awt-image-native-gui-20260928.md) and
[component record](dds-scene-import.md); private model parity remains open.

**AWE BC7 DDS — db8983c / Shared 7a236d0:** actual Archive/Files, loose textures,
thumbnails and PNG preparation adopt the shared typed98/99 block decoder.
Packed-mask compatibility and source ownership remain. Shared locked Release/162
and AWE locked portable Release/114 cases pass, no skips. The current Windows
GUI follow-up confirms authored BC7 mip selection; private BC7 fixtures remain
a separate gate. See [component record](dds-bc7-adoption.md).

**AWE image-frame selection — 9d9e8b9 / Shared 69850e5:** Archive/Files adopts
the shared native selector and bounded stored-frame decoder. One existing job and
retained input handle both frame and mip choices, preserving first-frame fallback,
source-generation checks, viewport, checks and original exports. Shared Release
and 76 focused cases plus AWE Release/117 cases pass. Current Windows startup,
GIF/APNG frame choice, keyboard selection and localization/frame retention now
pass. Failure restoration and source/window retirement coverage remain open. See [component record](image-frame-selection.md) and AWE's
`docs/shared-image-frame-selection.md`.

**AWE Recovery table — main 77d3220 / runtime ff65939 / Shared be912d0:** the
independent recovery pane adopts the same native table for sortable metadata,
numeric offsets/lengths, resizing and cell copy. Original occurrence identity,
failed sources, search/selection and complete original-order Export All remain.
The extra filter projection is removed; portable processing and CLI are unchanged.
Windows Release passes with zero warnings/errors, compiled not launched. See
AWE `docs/shared-recovery-results-table.md` for the remaining interaction gates.

**AWE Scripts table — main ef83bf7 / runtime fdd85bc / Shared be912d0:** the
central item browser now uses Shared native sorting, filtering, resizing and
cell-copy behavior. Source-specific columns retain numeric indices/counts, exact
text, authored/resolved definition values and localized syntax classifications.
Logical selection and dialogue survive projection changes; indexed reference
navigation and original export order remain intact. Shared Release/35 table cases,
AWE Release/46 selected cases and the six-case analyzer-cleanup recheck pass.
Windows Release passes with zero warnings/errors, compiled not launched. See
AWE `docs/shared-script-item-table.md`; actual interaction and current callable
reviews remain open. Recovery adoption follows at the checkpoint above.

**AWE finite PCM loops — runtime 0745764 / Shared d45e72f:** `WaveLoopRenderer`
is now a thin adapter to the existing shared WAVE exporter. Its actual splicing,
header and stream-copy implementation has been removed. First-loop selection,
repeat policy, inclusive endpoints, sample bytes and caller ownership remain.
Portable Release and all 51 selected audio cases pass, with no skipped corpus
checks. Shared passes Release and 22 exporter cases. Windows GUI Release passes with zero warnings/errors, compiled not launched;
AWE main 1138860 records the adoption. Actual loop playback and broader media/
release acceptance remain open.
See AWE's `docs/shared-pcm-loop-export.md` and [WORKING-STATE](../WORKING-STATE.md).

**AWE preview/camera increment — main d7a62a5 / runtime b3b39f9 / Shared 38addc6:** Archive, Audio,
Gen4, Models, Scenes and Textures use Shared's extracted latest-result scheduler.
The application duplicate and its copied test suite are removed. Textures admits
one decode at a time and retains its exact source lease through worker cleanup;
shutdown awaits all admitted work. Models retains camera/mode across animation,
collision and explicit-clip changes for the same model/source, while new selections
frame normally. Shared Release/22 cases and AWE portable Release/35 image/source
cases pass at aee1f07. Windows GUI Release at b3b39f9 passes with zero warnings/
errors, compiled not launched. Exact receipts and remaining interaction are in
[WORKING-STATE](../WORKING-STATE.md); AWE's component document is
`docs/shared-preview-scheduling-and-camera.md`. The existing native/viewer fidelity
boundaries and all other application gates remain in place.

**AWE native/browser increment — Shared b0bb283 / runtime 4f40ced / main db436ab:**
Two-sided AuthoredFront skins now pass the existing native material gate while
single-sided skin culling remains explicit. The actual renderer passes lighting
and picking from both sides; see [native evidence](native-two-sided-skins.md).
Models adds the shared format-checkbox dropdown with full-catalog counts and
independent preview/export selection. Archive/Files adds authored DDS mip
selection through the existing shared image control, retaining its input through
serialized decode and cancellation drainage. Malformed lower chains keep mip 0
with a diagnostic. Portable Release and all 111 focused consumer cases pass at
8c322a1; Windows GUI Release at 4f40ced has zero warnings/errors. Compiled, not
launched for this increment. [WORKING-STATE](../WORKING-STATE.md) records exact
receipts and the remaining interaction gate. No complete application or release acceptance follows from these checks.

**AWE streamed raw export — Shared d30f97b / adoption f357737:** deferred raw-GLB
exports use the existing Shared staged stream publisher with a fixed 64 KiB copy
buffer. Same-path replacement, header-only validation, exact bytes, zero triangle
count and per-item failures remain intact. Shared Release/38 cases and AWE
Release/76 cases pass. Windows GUI Release passes with zero warnings/errors;
compiled, not launched for this component. See
[scope and evidence](bounded-glb-preparation.md#streamed-deferred-raw-exports).

**AWE GLB preparation increment — Shared 3b7bfa0 / adoption 150c111:** native
previews, thumbnails and native capture check their existing input budget before
file allocation and share cancellable bounded reads. Shared no longer clones the
complete input before import. Raw exports and explicit feature fallback retain
original bytes. Shared Release and 120 selected cases pass; AWE Release and 106
selected cases pass. Windows GUI Release passes with zero warnings/errors;
compiled, not launched for this component. See [scope and evidence](bounded-glb-preparation.md).

**Current native facing-joint checkpoint — AWE b5b55ba (tested a4e34c0) / Shared 397bfca:**
Shared owns bounded joint-presented skin positions, normals/tangents, native GPU
staging, inspection, selection and bounds. Core 82, Media 56 and portable native 51
selected cases pass; the matching Windows GPU payload passes 16 raster cases plus
mounted retirement (31 query batches, 256 assertions). AWE now uses the same pose
validation contract, retaining strict lazy writer admission. Its portable Release
and all 161 selected consumer cases pass; Windows GUI Release passes with zero
warnings/errors (compiled, not launched for this component).
These are contract fixtures, not AWE game-reader or engine visual parity. Sky
joints, mesh-level skin facing and AuthoredFront skin culling remain open. See
[implementation scope](native-facing-joint-skins.md) and [current evidence](../WORKING-STATE.md).

**Previous AWE DDS mip checkpoint — 93e61f6 / Shared 9598265:** Textures uses
the shared native selector and bounded authored-level extents while preserving
AWE's pixel interpretation and full-resolution exports. Shared portable checks,
343 selected AWE cases and Windows GUI Release pass; the actual app starts.
Native mip interaction remains pending because desktop capture did not match the
selected AWE window. See [mip behavior and limits](dds-mip-preview.md) and
[active work / exact receipts](../WORKING-STATE.md). The earlier image checkpoints
below retain their historical source scopes.

**Current media policy (September 25):** installed Windows codecs first, optional
Shared FFmpeg second, then application codecs, for audio and video. Shared owns
native playback, provider selection, alternate-track controls, independent
waveforms and decoded posters. Implementation, adoption and acceptance remain
separate. See the [BYOC contract](architecture/shared-workflow-design.md#custom-decoded-media-input-and-native-bridge).

**Completed AWE Files/textures checkpoint:** **a498a4c / dacc231**.
Files/Scripts portable Release and **171/171** selected cases pass at **eb5e551**.
OMT-backed model textures now use bounded metadata/canvas reads and consumed-byte
fingerprints, with source/entry-specific cache identities. Its portable build
passes with 24 existing warnings at **74b8c65**; 65 focused cases and three selected
real-corpus cases pass. Windows GUI Release at **92822ef** passes with zero warnings
and errors, including Scripts shutdown cancellation. See AWE
`docs/streamed-model-textures.md` for exact evidence and exclusions. Actual GUI
interaction and release gates remain open.

**Integrated takeover runtime — 9c2e84f:** Bethesda's coordinated takeover integrated
property/Squad animation, clock exactness and handle fixes, custom normals and
Blender readback, signed skin lanes, billboard phase 1 and display-space blending.
The original property WIP is preserved in **c3ffc93**; it is no longer uncommitted.
See the [coordination briefing](../INTER-SESSION.md) for source-scoped Shared/BMT
receipts, remaining billboard/clock work and pending owner decisions.

**Current AWE image and media checkpoint — main 18f4536, runtime 2c1c41c, tested 7575c69, Shared 35fd68f:**
Textures and Archive/Files now supply straight-RGBA images to the shared native
control, with RGBA/RGB/red/green/blue/alpha inspection. The selector preserves
original export pixels, channel preference, zoom and pan. Conversion is latest-only,
cancelable and drained at pane shutdown. Bitmap-only consumers remain compatible.
See [image-channel behavior and acceptance](image-channel-inspection.md).

OMT PNG encoding, shape reads and registered Granny companion preparation forward
source cancellation. Shared owns ordinary-image decoding, PNG encoding and alpha
analysis; AWE retains DDS/OmCv interpretation, texture precedence and exact source
identities. Archive/Files media admission no longer applies the 64 MiB image limit
to readable audio/video; archive reader and decoded-image bounds remain.

Shared Release and 31 focused channel/pixel cases pass. AWE portable Release passes
with 14 existing warnings and no changed-file diagnostic; all 217 selected cases
pass, including prepared companion pixels/metadata and larger-media admission.
Windows GUI Release passes with zero warnings/errors (compiled, not launched). Native channel interaction and playback above
the former byte limit remain unverified; no clean publish or platform claim follows.
See [current work](../WORKING-STATE.md) for exact receipts. Earlier PNG/alpha and
first-frame checkpoints retain their own evidence in AWE's component records.

**Previous AWE thumbnail and cabinet checkpoint — f56d000 (tested 23cab48), Shared b2ccb51:**
Both loose and archive thumbnails use Shared first-frame decoding, with bounded
source/output dimensions in cached and uncached paths. AWE owns DDS/OmCv adapters.
Shared's 35 decoder/fitter checks pass; all selected AWE thumbnail checks pass at
the unchanged runtime **2293dc3**. Actual cabinet GLB/package tests pass at **23cab48**,
including valid/corrupt/valid duplicate records, decoded output geometry/artwork and
retained source access. Portable Release passes (14 existing warnings); Windows GUI
Release passes (zero warnings/errors), compiled not launched. AWE's documentation
retains initial fixture and memory-admission failures; [current work](../WORKING-STATE.md)
records exact source-scoped receipts. All handles are terminal. Native interaction,
clean restore/publish, wider corpus/platforms and remaining workflow gates stay open.

**Previous AWE implementation — bf67a08, main checkout 10d531b, pin f5db6e9:**
registered Granny companions reuse one retained sibling stream/catalog; selected
canvas reads preserve v1 full-source hashes and original occurrences. Registered
OMT readers now stage known-length sequential input using existing Shared file
ownership, fixing the actual InstallShield stream incompatibility while retaining
caller ownership, shape selection, encoded texture identity and complete coverage.
The final portable Release build passes with 14 existing warnings and no changed-
file diagnostic; Windows GUI Release passes with zero warnings/errors (compiled,
not launched). At **d51ff35**, **143 broader model cases pass**, two explicit cases
excluded; after the final hash-wait/retirement correction, **53 affected companion
and source-reader cases pass** at **bf67a08**. Actual Shared inspection over duplicate
compressed/uncompressed cabinet records is included. All handles are terminal.
Unknown-length sequential OMT inputs remain explicitly unsupported; Granny's
unknown-length companion fallback stays bounded. Initial admission/fixture
failures remain documented in AWE `docs/streamed-model-textures.md`; broader
workflow/corpus/native and release acceptance remain separate.

**Previous verified AWE adoption — 0c6adb7, pin f5db6e9:** the main checkout consumes takeover
**9c2e84f** plus three narrow diagnostic/cancellation repairs at exact Shared
**f5db6e9d75b6d3c8c3f5187ef424847e47c8998f**. Portable Release passes (37 recorded
warnings, zero errors); **256 focused model/export/CLI/Granny/PCM-file cases pass**.
Windows GUI Release passes with zero warnings/errors (compiled, not launched).
AWE main is **c094698**; all build/test handles are terminal. AWE **6d3f5fe** removes its unused byte-array
waveform admission implementation; the distinctive loop-order regression now
exercises the production file factory and Shared PCM decoder. Shared's cleanup
passes its Release build and **116 focused cases**. Receipts and remaining checks
are in [WORKING-STATE](../WORKING-STATE.md).

AWE contains neither retired Blender reason code nor a fixed package-version/
manifest construction assumption. Actual ASE/OMT/Granny readers retain their
existing contracts; display-space recipes are produced by the shared writer.
No new AWE reader, corpus, rendering or release parity is inferred from this pin.

**Ownership:** Foundation owns AWE adoption and current-state documentation.
The owner authorized Foundation to take Bethesda's pending Shared work while its
session is paused. Signed-lane allowance (2^-11 of visible rest extent) is verified
at `e50a1d9`; clock Part B (tau 2^-11 s) is implemented at `07d3622` with compilation
and focused checks pending memory admission. Route-dependent PREMUL is implemented at `314f125`; compilation, runtime tests and
rendered fidelity remain unverified. BMT pins and paused worktrees remain preserved; billboard phase 2
is outstanding. D1 additive set B is owner-confirmed (September 27), and its wording
commit `4c657da` is integrated with ancestry at `604bea5`. Independent
GLB/Blender outputs, reported loss bounds, no clip dropping, display-space
approximation, derived playback windows, near-unit weights and no feature flags
remain requirements. All six milestones and TB1–TB6 remain active.

**Preceding AWE Scenes implementation:** main **2c9ec3d**, runtime **fa19b8b**,
Shared pin **b288b59**. Actual compositor alpha feeds Shared raster inspection.
Masks share a bounded 16 MiB budget; transparent holes, occlusion, source coordinates
and original occurrence identities are preserved. Portable Release passes with 24
existing warnings; **1,450 selected tests pass**, 132 explicit corpus cases excluded.
All eight new actual-TGA adapter cases passed. Windows GUI Release passes with
zero warnings and errors. See AWE `docs/scene-map-raster-inspection.md`.
Native interaction, clean restore/publish and excluded corpus/platform acceptance
remain open. [WORKING-STATE](../WORKING-STATE.md) distinguishes current work from
historical checkpoint notices.

**Preceding AWE source:** main **8c55afd**, runtime **d17a7e4**, exact Shared pin
**dacc2315fb48d97e8894c2b38f62da0c73b751e0**, committed in the main checkout.
Scripts now exposes original Contents through Shared's native `AssetContentView`
and retained source leases. Page/search state survives same-file item changes,
visibility filters, navigation and localization; source replacement retires reads.
Details continues to display parsed scripts, and hiding it stops dialogue.
See AWE `docs/scripts-export-workflow.md` for ownership and source-edit limits.

Portable Release passes with 24 existing warnings, zero errors and no changed-file
diagnostic at **d17a7e4**. `ScriptContentsAweTests01` timed out at the default
4 GiB admission gate **before test execution**; the ten new cases and selected
Scripts regressions remain unrun. Windows GUI compilation remains pending too.
No native interaction was attempted. Exact receipts and next steps are in
[WORKING-STATE](../WORKING-STATE.md); all handles are terminal and AWE is clean.

The preceding disc Explore checkpoint **237288e**, runtime **0c2c5a6**, adopted
ISO/BIN/IMG/CUE sources into the existing archive browser, previews and exports.
Shared owns bounded ISO directory/sector/entry reads; AWE retains CUE/command
policy, occurrence identities and logical-sector metadata. CorpusTool informed
the extraction and remains untouched. Portable Release (24 warnings, zero errors),
**85/85** focused cases and Windows GUI Release (zero warnings/errors) pass at
that checkpoint (`DiscExploreAweBuild02/Tests02/Gui01`). Actual disc interaction,
private corpus and broader optical/platform/release gates remain open. These
results do not establish the new Scripts panel's acceptance.

**Previous verified AWE consumer checkpoint:** main **b47d20e**, runtime **c41f468**,
unchanged Shared pin **c35bceb**, completes the scoped composed-Levels export and
native timeline readback implementation. GUI scene preservation defaults on; CLI
`mesh --preserve-scene` is opt-in and excludes `--split`. Source ownership, actor
clips/rigs/full influences and timeline indices survive export. Native Models and
capture restore the explicit selections, intervals and weights. Indexed matrix
aliases distinguish repeated labels while older indexless checks stay strict.
Legacy output retains rest-pose skins and OMT morphs; its unmeasured clip count is
no longer displayed as zero.

Portable Release passes at **ad52814** (25 existing warnings); Windows GUI Release
passes at **c41f468** (13 existing warnings). Both have zero errors. **114 unique
selected cases** have passing evidence across corrective focused runs, including
actual Level 3c actor/joint/influence readback; this is not one 114-case run at the
final documentation commit. Five native CLI captures at **b4322b7** pass six
pixel/control checks against independent static poses for selected-loop and
explicit-empty timelines. The final GUI-only note refactor does not alter that
rendering path. Initial failed fixture assumptions and exact receipts remain in
AWE `docs/level-export-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).

No check is live. Actual native GUI interaction, localization/resizing/source
replacement, complete material/engine fidelity and application/platform/release
gates remain open. The retained browser still refuses duplicate matrix labels.
This evidence advances the component; it does not complete AWE migration.

**Verified AWE playback checkpoint:** documentation **79b58df**, runtime
**c27a6ff**, pins exact Shared **c35bceb** (playback runtime **98a23ec**).
The adopted repair drains accepted decoded sample requests before detaching the
source and closing the player, then releases decoder/input owners. Windows-first
profile admission and selected-track fallback retain geometry, language identity,
paused position and independent waveforms. One window codec registration supplies
Audio, Scripts dialogue, Archive and posters; pane-local chains are gone.

Shared `TrackFallbackGalleryBuild11` passes, and `TrackFallbackNative13` and
`Native14` each pass the same **56** checks on that payload. Windows opening and
FFmpeg decoding are real; selected-track codec failure is explicitly injected.
AWE `TrackFallbackAweGuiBuild01` passes Release GUI; `TrackFallbackAweWaveform01`
passes **17** Audio checks and `TrackFallbackAweArchive01` passes **8** Archive
poster/metadata and retirement checks. Both application runs exit normally.

The **443fb32** candidate's video-disable failures and retirement/Position stalls
(`Native01`–`Native06`) remain historical evidence, superseded for this adoption
slice by the verified repair. Exact source boundaries and receipts are in
[WORKING-STATE](../WORKING-STATE.md) and AWE `docs/media-jobs-and-loose-thumbnails.md`.
The Archive checks do not measure interactive playback or rendered A/V
synchronization. Broader codec/corpus and native/engine fidelity, renderer/G13,
full migration, quality and release gates remain open.

**Previous AWE implementation:** main **abecd14** (runtime **7cc86d0**,
implementation **492dcc2**)
retains Shared **2acb03a**. The application-owned prepared GLB graph writer is
retired: rigid and skinned output both use Shared after existing adapters apply
explicit compatibility policies. Custom rigid callers preserve world placement,
ignored unused data, morph clocks and raw presentation tags; native/source
admission stays strict. Portable Release and **386 cases** pass; three corpus
sweeps were initially excluded. The affected final **21/21** run includes the
254-file ASE corpus with independent source geometry/animation expectations
(overlapping counts). Windows GUI Release passes at the final source with no new diagnostics.
Main AWE is clean, files are released and no foundation build/test remains live. Exact evidence is in AWE
`docs/neutral-scenes.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **5ed2dce** (tested source **8636fa3**,
runtime **776c741**) keeps Shared **2acb03a**. Empty prepared PNGs now retain
untextured compatibility appearance through the Shared GLB writer, with explicit
source-indexed fallback provenance. Valid textures/mips, material policy, complete
skin influences and supported animation survive. Native/original-source admission
stays strict. Portable/Windows GUI Release and **113/113** selected cases pass;
a test-only correction's **15/15** rerun also passes (overlapping counts). No new
final diagnostics, no other consumer pin change. Full legacy-writer retirement,
actual native interaction, G13 and migration/release gates remain open. See AWE
`docs/neutral-scenes.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **a152e3e** (runtime **0a78e71**, extraction
**698a9cd**) pins canonical Shared **2acb03a**
and adopts `ImageThumbnailFitter` in Textures and the loose/archive/OMT thumbnail
producers. AWE's pixel-processing loops are removed; the canvas adapter preserves
source depth, no-resize identity and existing cache recipes. Shared owns integer
enlargement, alpha-weighted reduction, checked output size and cancellation inside
pixel processing. Core **17/17**, Media **50 pass / 1 platform skip** and AWE
**86/86** affected cases pass. The corrected Core rerun passes **8/8** overlapping
cases; portable and Windows GUI Release pass at the final AWE runtime, with no
new diagnostics. Exact receipts are in [WORKING-STATE](../WORKING-STATE.md);
broader interaction and migration gates remain open.

**Previous AWE compatibility checkpoint:** main **d1deb8c** (runtime **5313673**)
pins canonical Shared **66bf702** for bounded B-spline GLB conversion. Portable
and Windows GUI Release and 69 selected tests pass (six explicit corpus skips);
exact evidence is in [WORKING-STATE](../WORKING-STATE.md).
Shared owns analytic spans, precision
bounds, conversion and expansion limits. AWE's source readers do not yet produce
these new spline forms, so this is compatibility adoption, not reader parity.
Remaining G13 contracts, clocks, Blender animation and native/corpus gates stay open.

**Previous AWE compatibility checkpoint:** runtime **8f05ae0** pins canonical
Shared **328608f**. Shared adds Hermite/component TBC source preservation,
pose/layer sampling and GLB derivative conversion; AWE's existing ASE/native/GLB/
Granny paths retain compatibility. Portable Release and **69** selected cases
pass; six explicit corpus cases remain skipped. Windows GUI Release passes at
the same runtime/pin; see [WORKING-STATE](../WORKING-STATE.md). This pin does not implement new
source-form producers. Engine endpoint/Squad evidence, remaining curves and
writer/native/corpus parity remain outstanding.

**Previous AWE compatibility checkpoint:** runtime **e5e92bb** (main **bb14b51**)
pins Shared **3e74cb8** for source states/B-splines and GLB constant lowering.
Portable/Windows GUI Release and 69 selected cases pass (six explicit corpus
skips); its readers do not yet produce those source forms.

**Previous AWE implementation:** main **32a1727** (source **5f659ba**, initial
**1747cdd**) pins
Shared **8286114**. The strict ASE model reader now passes authored FPS and
provenance only when the source census identifies the exact scene declaration.
Absent tags stay unknown; existing key timing and native/legacy appearance remain
unchanged. Shared supplies the model contracts, sampling, composition, exact dump
and indexed GLB metadata. Portable Release and 74 affected cases pass, with 31
reader cases repeated after final formatting/analyzer corrections. Windows GUI Release passes at that final source. Exact
receipts and wider acceptance are recorded in [WORKING-STATE](../WORKING-STATE.md).
This is partial M4/G13 adoption. The later Shared channel/curve increment above
still needs reader adoption, remaining curve types and full writer conversion; see AWE `docs/ase-shared-model-workflow.md`.

**Previous AWE implementation:** main **2c9ffe3** (implementation/native source
**872b0ee**) pins canonical Shared **7685cab**. Archive Assets adopts shared native
`AssetContentView` and `AssetContentReader` for explicit text/hex Contents, using
exact original references and existing BrowserSession leases. Shared owns bounded
paging/search/formatting, cancellation and retained presentation; AWE owns archive
admission. Export checks stay independent. Shared Core Release/24 focused cases,
AWE portable Release/7 archive-workspace cases and Windows GUI Release pass.
No new final source diagnostic remains. Actual native interaction and broader
platform/corpus/publish acceptance remain open; this is partial M3/M5 adoption,
not completion of AWE or the domain-presentation milestone. See AWE
`docs/formats/archive-explore.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **9060c14** (native source `14d14cd`, implementation `6cd0e6e`)
retains Shared **55308b7** and opens direct OMT 2 in the existing native archive
workspace. Original occurrence identities, signed IDs and raw names survive the
shared gallery/filter/check/details presentation and GUI/CLI original-export
jobs. Existing canvas decoding supplies bounded previews and cached artwork;
OMT source reads use independent bounded streams. Portable Release and 115/115
focused cases pass at `851de79`; Windows GUI Release passes at `14d14cd`, with
no new final diagnostics. Actual native interaction,
private OMT corpus acceptance and wider platform/publish gates remain open.
See AWE `docs/formats/archive-explore.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **6375b2a** (native source **24c89f4**)
pins Shared runtime **55308b7**. Shared owns continuous visual wall sweeps and
sliding; AWE Models/Levels opt in. Native Scripts adds text/JSON, streamed merged
TSV and uniquely matched voice export through Shared jobs, with captured-source
leases and cancellation. GUI/CLI share the TSV operation without retaining all
CLI tables. Shared Core Release/46 cases, AWE portable Release/54 cases and
Windows GUI Release pass at their recorded sources, with no new final diagnostics.
Actual native interaction and game-physics fidelity remain open. See
[native walk collision](native-walk-collision.md), AWE `docs/scripts-export-workflow.md`
and [WORKING-STATE](../WORKING-STATE.md). Shared **cdc57e3** independently repairs
the canonical mailbox; 71 Python checks pass and its watcher is restarted.

**Previous AWE implementation:** main **14d3809** (native source **b5614ee**,
implementation **f3d0018**) retains Shared **81161a7** and adds native Levels
GLB export. GUI and merged `mesh` CLI execute one captured-source application
assembly operation through Shared jobs/publication. Source leases, exact prop
occurrences, captured options, explicit GUI replacement, warnings and cancellation
are retained. Portable Release and 48 affected cases pass at **aa6070d**; final
Windows GUI Release passes at **b5614ee**, with no new final diagnostics.
Actual native interaction and game scenario/effect fidelity remain open. See AWE
`docs/level-export-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **f3c43b7** (adoption `fcef81c`) pins
Shared **81161a7**. Shared owns native translation-only billboard admission and
current-pivot presentation; AWE's actual adapter admits constant/moving NextKey
sprite fixtures without rewriting their geometry or animation. Basis-changing
and other unsupported transforms retain fallback. Shared's 66 focused cases,
AWE's 45 adapter cases, and portable/Windows Release builds pass. No new final
source diagnostics. Actual rendered/game-fixture acceptance remains open; this
does not complete native migration. See [the scoped behavior](native-billboard-translation.md)
and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **e802a86** (docs after native source
**c19c72f**, implementation **fa58e03**), unchanged Shared **9aefa5d**, adds an
independent native Game setup pane for `fix`. Shared layouts/jobs/localization
and structured results present one registered application operation used by GUI
and CLI. Preview/apply/restore, explicit local components, step/force choices,
protected backups and partial outcomes retain existing behavior. Cancellation now
stops between file actions; earlier support-file outcomes survive later failure.
All 36 affected cases pass at `fa58e03`, and 14 new cases pass after test cleanup
at `6b66823`; portable Release passes there, and Windows GUI Release passes at
`c19c72f`. No new final diagnostics. Actual native interaction and broader gates
remain open. See AWE `docs/game-setup-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **ba79003** (docs after native source
**ca2493e**, implementation **8a0f2a8**), exact Shared **9aefa5d**, adds native
Models > Source checks. Shared owns complete bounded metadata pages and native
presentation; AWE invokes the existing inspection/validation/fidelity operation
with original source ownership, exact OMT ordinal and explicit reader options.
Source replacement cancels old checks, results cannot publish after retirement,
and cleanup drains before another run. Writer limitations remain visible even
when the source read succeeds. Export selection and previews remain independent.
Shared Release/25 cases, AWE portable Release/32 cases and Windows GUI Release
pass at their recorded source boundaries, with no new final source diagnostics.
Actual GUI interaction and wider gates remain open. See AWE
`docs/model-source-checks.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **7926531** (docs after verified source
**4132bbd**, feature **2c9934a**), unchanged Shared **d3e1a1a**, exposes native
Blender package preparation in Models > Export. The existing Shared operation
and job retain focused source identity/lease, exact OMT ordinal, units, scale,
replacement and explicit animation choices through the picker and cleanup.
Localized status and the invariant report distinguish publication, skips,
cancellation and cleanup failures. No Blender discovery or process is required.
Portable Release, 38 focused package/job/adjacent CLI cases and Windows GUI
Release pass at **4132bbd / d3e1a1a**, with no new source diagnostics. Native
interaction, Blender import/rendering and the wider gates remain open. See AWE
`docs/model-package-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **fc91c58** (docs after runtime **c4c8e21**),
unchanged Shared **d3e1a1a**, adds a verified default-idle portrait for the LCP
Biologist. Local executable revision, unique NPCX/ANIM scene evidence and the
measured rig authorize the initial `idle1`; filenames alone do not. The existing
Shared capture/cache/pose pipeline is reused, with exact evidence in the fingerprint.
Missing or incompatible optional clips retain rest artwork; explicit choices remain.
Portable Release, 195 focused/corpus cases (zero skips/failures) and Windows GUI
Release pass at **c4c8e21 / d3e1a1a** with no new source diagnostic. Actual gallery
interaction, other GR2 actor profiles and full TB4 acceptance remain open.
See AWE `docs/granny2-idle-evidence.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **9e16f07** (docs after runtime **cceb71a**),
exact Shared **d3e1a1a**. Models uses Shared recursive check rules, mixed gallery
state and independent-catalog retirement. Unopened OMT descendants participate;
original directory ordinals distinguish duplicates. Checks survive filtering and
collapse without changing preview focus. Captured jobs retain requests/folder
leases and reserve all embedded/loose output names together. Existing Export all
scope, selected-preview options and CLI behavior remain.

Shared Core Release and 44 selection cases pass at **2aa25da**. AWE portable
Release, 67 focused cases and Windows GUI Release pass at **cceb71a / d3e1a1a**,
with no new source diagnostics. Actual GUI selection/keyboard/localization and
source-replacement/export interaction, corpus fidelity and broader gates remain
open. See AWE `docs/model-export-checks.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **a40d4ee** (docs after runtime **29ce23c**), unchanged Shared **43d0789**,
adds native Recovery > OMT carving with independent file/folder input, options,
destination and jobs. Wave, Canvas and Shape findings retain provenance,
duplicate/silence counts and per-source errors. Scans retain file handles for
selected/all exports and preserve relative paths with collision-safe destinations.
The pane uses Shared layouts, filters, details, preparation/job ownership and
writers; OMT interpretation remains in AWE. The CLI reuses the per-container
scan/filter implementation while preserving its existing conventions.

Portable Release and 50 focused checks pass at **c2b724c**; one explicit corpus
case was not run. Current **29ce23c** changes native presentation only and passes
Windows GUI Release with 13 existing warnings and zero errors. Default 4 GiB
admission remains. No Recovery GUI interaction or release claim is made; actual
source-replacement/cancellation, keyboard/localization and job interaction remain
open. See AWE `docs/omt-recovery-workflow.md` and [WORKING-STATE](../WORKING-STATE.md).
All remaining M1–M6 and TB1–TB6 gates stay open.

**Previous AWE implementation:** main **f78bab6** (docs after GUI repair
**f841c7c**, runtime **5c534c4**), Shared **43d0789**. Shared now owns dynamic
catalog membership/capture and reusable thumbnail check binding. AWE Audio is a
thin adapter, and Textures exposes independent source/leaf checks, visible-only
bulk checking, complete clearing and deduplicated checked exports. Source refresh
retires handles; selection rules survive rediscovery. Preview focus, visibility
filters, original exports/CLI and source/job ownership remain.

Shared selection passes 48/48 at **e00bd7a**. AWE portable Release and 57/57 affected
cases pass at **5c534c4 / 43d0789**; current Windows Release passes at
**f841c7c / 43d0789** with 13 existing warnings and zero errors. Actual checkbox,
keyboard/localization/filter/source-replacement interaction remains unverified.
The prior media/cache cleanup is also verified at **d449bf8 / 4dd6281**: portable
Release (25 warnings), 18/18 affected tests and Windows Release (13 warnings),
all with zero errors. Wider migration/release gates remain open.
See [WORKING-STATE](../WORKING-STATE.md), AWE `docs/texture-export-checks.md` and
`docs/media-jobs-and-loose-thumbnails.md` for source boundaries and receipts.

**Previous AWE implementation:** main **5439fca** (docs after runtime **f9e925c**),
exact Shared **4dd6281**, adopts chapter indexes in the existing native Scenes
browser. Shared search/category filters and structured details preserve authored
reference order, duplicate rows and start markers. Unique resolved links open the
original scene; missing/ambiguous/invalid references stay explicit. Selected/all
exports reuse the CLI chapter serializer and recoverable jobs, retaining relative
`.loc.txt` paths, per-item failures and source leases through cancellation/drain.
The scene PNG/text/JSON option and existing CLI paths/bytes remain unchanged.
At **50d7b47**, 76/76 focused cases pass, including all 38 chapters / 501 references
in Movie and LightsCameraPants (416 resolved, 85 missing). At **f9e925c**, portable
Release passes (25 baseline warnings), 30/30 changed cases pass, and Windows GUI
Release passes (13 baseline warnings); both builds have zero errors. Interactive
chapter navigation, keyboard/localization/source-replacement checks and broader
M1–M6/TB1–TB6 release gates remain open. Exact files and receipts are in
[WORKING-STATE](../WORKING-STATE.md) and AWE `docs/scene-entity-record-export.md`.

**Previous AWE implementation:** main **8867c11** (docs after runtime **311ab4e**),
unchanged Shared **4dd6281**,
adopts generation-4 definitions and scripts in the existing native Scripts
browser. It reuses shared search/type filters, structured details, localization
and recoverable jobs. Authored duplicate properties and resolved values remain
separate; script rows retain raw text/tokens and exact occurrence identity.
Selected/all exports delegate to the CLI entity serializers with relative paths
and distinct `.def.txt`/`.script.txt` names. Captured parsed inputs remain usable
after source retirement; stale browser rows are cleared. Windows GUI Release
passes with 13 baseline warnings and zero errors. Runtime **779d47b** passes
69/69 affected cases, including the existing Nighty Nightmare census. Current
portable Release passes with 25 baseline warnings and zero errors; six affected
presentation cases pass after diagnostic cleanup. Interactive acceptance,
chapter-index GUI adoption and the remaining release gates stay open.

**Previous AWE implementation:** main **4d4c5fc**, Shared **4dd6281**, adds native
PNG/Text/JSON selection to Scenes and Generation 4. Both reuse the CLI metadata
serializers and the shared owned job/presenter, with captured source/format,
retained leases and per-item recoverable failure reporting. Metadata needs neither
scene art nor a marked grid. Core Release/9 cases pass; AWE passes 62 affected
cases at runtime **a451b8d**, then 25 affected cases after test-only cleanup at
current main. Current portable Release (25 baseline warnings) and Windows GUI
Release (13 baseline warnings) pass with zero errors. Interactive controls,
localization/source-replacement GUI acceptance, chapter/definition/script GUI
exports and release gates remain open. See AWE `docs/scene-entity-record-export.md`
and [WORKING-STATE](../WORKING-STATE.md) for exact receipts and files.

**Previous AWE implementation:** main **5bede86**, Shared **c3f2134**, removes
whole-file intermediate buffering from generation-4 definition/script CLI reads.
Shared owns cancellable LF-byte enumeration; AWE retains encoding and grammar,
computes script classification once and carries cancellation into text discovery.
Core Release/15 cases pass. The runtime **9b1ac80** passes **50/50** affected
cases, including all 529 Nighty Nightmare text inputs and unchanged export bytes.
Current **5bede86** changes only test runner tokens and passes portable Release
(25 baseline warnings, zero errors) plus the 25 affected tests. GUI metadata-export
adoption and broader processing remain open. Last Windows GUI evidence remains
**4f4796e / a86ee74**; this reader/CLI-only increment makes no new GUI claim.
See AWE `docs/scene-entity-record-export.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **4f4796e**, Shared **a86ee74**, connects
native Models/Levels Open Source to the retained shared property inspector.
Shared resolves exact original-node/placement identity and builds bounded source
facts; AWE retains the existing source lifetime and viewport. It does not infer
file paths. Core Release and 38/38 focused cases pass at canonical **d37a8e4**
(runtime unchanged from **a86ee74**). AWE portable Release and 47/47 affected
cases pass at **00fb7ae**; current **4f4796e** only corrects a Windows diagnostic
and passes GUI Release with 13 baseline warnings and zero errors. Interactive
source navigation, keyboard/focus, localization and broader M4/M5 acceptance
remain open. See AWE `docs/native-source-inspection.md` and
[WORKING-STATE](../WORKING-STATE.md) for exact receipts and diagnostic counts.

**Previous AWE implementation:** main **9fe4709**, exact Shared **e0379b3**,
streams scene/chapter and entity metadata through portable executable adapters and
Shared staged publication. The existing CLI formats, relative destinations,
ordering and overwrite behavior are retained. Scene grid conversion and PNG
publication receive cancellation. Capability reporting adds the two metadata
operations. Portable Release `SceneEntityRecordBuild02` passes (25 baseline
warnings, zero errors); `SceneEntityRecordTests02` passes **59/59**, no skips,
covering original CLI behavior, exact output bytes, borrowed ownership and
interrupted publication. `SceneEntityRecordGuiBuild01` passes Windows GUI Release
at the same clean source/pin (13 baseline warnings, zero errors).
Definition/script input buffering and GUI metadata-export adoption remain open;
this is one M3 slice, not the complete processing gate. See AWE
`docs/scene-entity-record-export.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **a0b44a2**, exact Shared **e0379b3**,
adds verified registered Granny 1 idles to placed actors in composed Levels.
The original model retains its geometry, art and rig; complete external clip
channels and provenance join the existing shared simultaneous timeline. Missing
registration keeps rest without guessing; unusable verified clips keep rest with
an explicit warning. Cancellation and model failures still propagate. Ground
placement and the public legacy assembly/export behavior remain unchanged.
The obsolete legacy-to-shared template adapter is removed. Portable Release passes
with 25 baseline warnings and zero errors; **26/26** targeted cases pass, including
real level3c pose advancement and unchanged legacy population. Windows GUI Release
`LevelsGrannyIdleGuiBuild01` passes at the same clean source and pin (13 baseline
warnings, zero errors). Actual interactive/rendered level gates
remain open. See AWE `docs/levels-granny-idle.md` and [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE implementation:** main **11b0132**, exact Shared **e0379b3**,
prepares composed ASE and sprite Levels directly with Shared scene types. The
ASE cache distinguishes PNG fallback and class opacity while sharing equal
recipes case-insensitively. Sprite preparation retains recipe/image identity,
axial billboards and complete authored flipbook groups; Granny reads are bounded
and cancellable. **ddc3106** and **0116271** propagate source cancellation through
catalog/scenario and companion discovery and both CLI callers. Resolution
precedence, uncanceled I/O fallback, original APIs, CLI options and the public
legacy route are preserved. Individual synchronous enumeration steps remain
noninterruptible. `LevelsDirectBuild04` passes portable Release (25 warnings,
zero errors); `LevelsDirectTests02` passes **69/69**, no failures or skips,
including the eight ASE, four sprite and ten lookup/scenario cases. Both checks
used clean **11b0132 / e0379b3** source and the default 4 GiB admission gate.
**1276c4d** fixes fixture compilation/diagnostics; **11b0132** repairs a malformed
synthetic ASE fixture and explicitly checks its UVs, retaining runtime wrap
behavior. The earlier admission, compiler and single-test failures remain in
historical receipts. `LevelsDirectGuiBuild01` also passes current Windows GUI
Release at the same source and pin (13 warnings, zero errors, 74.10 seconds).
`Granny2NativePortrait03` completes all three rest/idle captures (480×320,
2,452 triangles each, exit zero). Reviewed PNGs show textures and changing poses,
but the view retains much of the body, so portrait appearance acceptance remains
open. The measured face tilt explains the steep world view: the specified
face-relative isometric camera is used once, without a silent fallback.
`Granny1NativePortrait01` also completes three textured rest/idle captures on the
same payload. No peak-working-set measurement was captured.
Actual GUI interaction and publish acceptance remain outstanding. The native
computer-use pipe is unavailable; capture cannot replace GUI interaction. See AWE `docs/levels-ase-appearance.md`,
`docs/levels-sprite-appearance.md` and [WORKING-STATE](../WORKING-STATE.md).

**Current Shared geometry repair:** **1c2f5b7** extends the disclosed unused-slot
policy to finite zero tangents with authored +/-1 handedness and no index
references. Original vertices/indices/morphs remain; referenced zero tangents
and invalid values stay unsupported. Release passes (95 existing warnings, zero
errors), and **74/74** focused cases pass, including actual GLB readback. Receipts:
`UnusedTangentMediaBuild01` and `UnusedTangentMediaTests01`. BMT owns its adoption
and `go.nif` corpus rerun; AWE remains at **5bede86 / c3f2134**. This repair does not
complete an application migration or release gate.

**Previous Shared geometry validation:** canonical **0fe3212**, containing tangent and
unused-normal repairs **20ef6db / 8eaefd4**, passes Release (95 warnings, zero
errors) and **117/117** affected cases: 88 geometry/export cases plus 29 disjoint
native normal-policy cases, no failures or skips. Receipts are
`TangentUnusedNormalMediaBuild02`, `TangentUnusedNormalMediaTests01` and
`TangentUnusedNormalNativePolicyTests01`. The memory blocker has cleared without
an override. These checks preserve existing accepted tangents and source data,
explicitly report degraded repairs, and retain native policy; they do not complete
BMT corpus acceptance, consumer pin adoption or publishing. AWE's pin is unchanged.

**Previous verified AWE implementation:** **58f91c7 / e0379b3** adds
Models > Export > Source JSON through the same Shared-backed dump as `mesh dump`.
Source/shape/animation and options are captured before the picker, source ownership
survives navigation, and staging prevents failed generation from replacing output.
Optional units and native detail stay separate from writer format/scale. The new
job includes source/companion collision protection and ten focused cases.
Portable and Windows Release builds pass at **58f91c7 / e0379b3**, with all
**136/136** affected tests passing and no skips. Source JSON GUI interaction and
actual portrait crops remain pending; `Granny2NativePortrait02` timed out before
execution at the unchanged 4 GiB gate. See AWE
`docs/model-source-json.md` and [WORKING-STATE](../WORKING-STATE.md).

**Current portrait integration:** AWE main **b78472a** (implementation **0f9545e**)
pins Shared **e0379b3**. Shared owns posed landmark measurement; AWE supplies
Granny 1 anatomy and the measured GR2 Biologist/Winthorp profile. Gallery artwork
and `capture --portrait` share native framing, with unsupported-profile fallbacks
kept explicit. Shared Core Release and **51/51** portrait cases pass. AWE portable
Release and **134/134** affected tests pass, including staged Granny corpus cases.
The first AWE test run exposed an incorrect global-forward assumption, corrected
against independently measured source landmarks. Windows GUI Release passes at
b78472a (19 warnings, zero errors); actual portrait captures timed out before
execution at the default memory gate and remain pending. Full TB4 acceptance, interactive gallery coverage
and general GR2 actor support remain open. Exact sources and receipts are in
[WORKING-STATE](../WORKING-STATE.md).

**Previous dump integration:** AWE **a10ccab** (adoption **7cbeecd**) pins Shared **3969790** and adds
`mesh dump [--native]` over Shared's exact JSON writer and retained inspection
operation. Optional units and existing OMT/Granny/source-root choices are preserved.
Shared Release, 25 Core and one reflection-disabled Media case pass. AWE portable
Release and 31 dump/package cases pass at **7cbeecd**; **a10ccab** only fixes a
test-array analyzer warning. Windows GUI Release and three textured native Biologist
captures (rest, idle at zero and 0.5 seconds) pass at **a10ccab / 3969790**.
Gallery interaction, face framing and broader rendering parity remain open. The first dump
test run exposed missing generated serializer options; **3969790** fixes them.
See [WORKING-STATE](../WORKING-STATE.md).

**Previous package increment:** AWE **283d98e** (feature **5508909**) pins Shared
**2aa1358** and adds `mesh package` through Shared's owning operation. Explicit
units, source-root/OMT/Granny choices, no-overwrite behavior and terminal accounting
are preserved. Package preflight never discovers or launches Blender. Shared
Release and 75 affected cases pass at documentation commit **e7e2eaf**. AWE portable
Release passes at **5508909**; **283d98e** fixes four new analyzer warnings. The
16 AWE package cases now pass with the 15 dump cases at **7cbeecd / 3969790**.
The current GUI build and scoped native captures also pass; broader rendering
and release acceptance remain separate.
See [WORKING-STATE](../WORKING-STATE.md) for exact current receipts.

**Previous verified AWE implementation:** **8c0751e** (thumbnail change **a877395**), exact Shared **f01a27d**, implements
managed Granny 2 Bink texture decoding in the existing preparation/export paths.
Both entropy revisions match all 1,453 staged texture mips byte for byte against
the local native reference. Portable Release and 122 focused cases pass, no skips.
At a877395, portable Release and 37 additional focused cases pass with no skips:
raw/scaled-RGB variants, all 1,480 supported texture exports, companion precedence,
and selected-animation thumbnail preparation. Recipe v12 renders the first selected
clip at zero and reports its identity; it preserves registered-idle semantics and
invalidates older texture artwork. Windows GUI Release passes at 3d33291; 8c0751e
fixes the new catalog-type warning but its final rebuild timed out at admission.
The first GUI attempt also timed out before compilation at the unchanged 4 GiB gate.
The current Biologist captures above close the scoped native texture/pose check.
Granny 2 face framing and broader Models/Levels parity remain outstanding;
texture-byte equality and one actor's captures do not close them.

The previous **973a16a / f01a27d** unresolved-material requirements remain for
unimplemented revisions/missing images. External/codec/embedded precedence and
pixel-free inspection are preserved. Shared **086b327** includes Bethesda's
trimmed-host formatter fix. No other application's pin moved. Exact current
files, receipts and remaining acceptance are in [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE source:** main **182cb95**, exact clean Shared **575891b**, adds
Granny 2 no-pixel inspection alongside Granny 1. Geometry, placements, rigs and
explicit animation share the conversion producer. External candidates and every
embedded image/mip constituent retain separate source identities and original
bytes. Missing/unsupported content and unresolved materials remain explicit;
inspection does not choose a successful decoder or infer alpha. Retention limits
cover encoded bytes, constituent counts and aggregate metadata. Thirty-eight added
cases cover source preparation and the actual Shared inspection operation; they
are unrun. Source checks pass and the main tree is clean. Free RAM was 2.03 then
1.09 GiB; no build admission or override occurred. Current-source builds, focused
checks and GUI/corpus acceptance remain pending. No other application's pin moved.

**Previous AWE source:** main **38a0350**, exact clean Shared **575891b**, adds
Granny 1 no-pixel inspection through the existing geometry/rig/animation producer.
Embedded records and ordered external candidates remain encoded, including malformed
bodies; textured materials explicitly require preparation. The source adapter reuses
existing catalog precedence, occurrence ambiguity checks and bounded reads. No
decoder-success texture choice or opacity is inferred. Twenty-eight added cases
include the actual Shared inspection operation; they are unrun. Source checks pass,
but current build/GUI/corpus acceptance is pending below the default 4 GiB gate.
Granny 2 inspection is still unsupported. The application main checkout is clean;
no other application's pin changed.

**Previous AWE source:** **a171fab**, original conversion **8c9362f**, unchanged Shared **5927e81**, committed in
the main checkout. Original Granny 1/2 conversion is registered and connected to
Models and CLI through the same Shared operation. Explicit animation selection,
source occurrences, hashes, bounded reads and existing texture precedence survive.
`3e9b7fe` adds explicit `--source-root` ownership to info/convert, sharing the GUI's
source-relative mapping while preserving named output paths and the containing-folder
default. New ownership/parser cases are unrun; no admission retry occurred while
RAM remained below 4 GiB. This is committed source, not a passed consumer gate.
`a171fab` indexes the ordered loose-art catalog by stem and scopes explicit clip
queries to their parent folder. Existing precedence, occurrence identity, fallback
and budgets remain. Six additional behavioral cases are unrun; source checks pass,
with no build retry below the gate. No measured runtime gain is claimed.
Metadata-only inspection remains unsupported; typed appearance interpretation and
synchronous parser limits are explicit. Portable Release passes at **6b3bef2**;
83 focused tests there pass 75 and fail eight. **b9f8a42** fixes source-unit validation,
malformed CLI options and the synthetic GR2 layout, but its rebuild timed out before
4 GiB admission. Current tests and Windows GUI compilation remain unverified; do not
substitute the older payload. All foundation jobs are terminal, with no override.

Canonical Shared **20475bf** passes the actual mounted timeline probe: **81 checks**
and clean window/device/source retirement. This verifies Shared timing and lifecycle;
it does not complete AWE integration, corpus or rendered-pixel parity. Its opt-in
automatic mode is **da5c6c9**; the initial temporary-token assertion is corrected.
Exact current receipts and next acceptance are in [WORKING-STATE](../WORKING-STATE.md).

**Previous AWE source:** **a55f2af**, exact Shared pin **5927e81**, clean in the
main checkout. Production code is unchanged from **17ae076**; the last commit
only propagates test cancellation. Granny inputs and catalog inspection use
bounded, cancellable Shared reads. Unknown-duration timelines have absolute-time
entry through the existing controller. Production Levels and layered capture
retain the **0a1f96c** integration. Corrected `TimelineBoundedGuiBuild02` passes
x64 Release at **17ae076 / 5927e81** (13 warnings, zero errors). Portable Release
at **a55f2af / 5927e81** passes; 14 Granny cancellation/capture admission checks
pass, with three corpus checks explicitly excluded. Canonical Shared **bfe9683**
passes 93 source-read/color/writer checks and 127 playback/timeline/capture checks,
including G4 finite color handling at **0c09488**. G4 remains unadopted in AWE's
pin. Actual native interaction/replay, the real presentation probe **7e403c0**,
NIF/rendered color parity and full migration remain open. The earlier malformed
platform-property run remains qualified, not counted as x64 evidence. Exact files,
receipts, warnings and next checks are in [WORKING-STATE](../WORKING-STATE.md).

**Earlier GAM/Granny build/test source:** **6f2d9db**, exact Shared **71ad042**.
The GAM parser now shares bounded span/stream logic across Levels, Scripts and
CLI; source cancellation reaches story-gate discovery and entity reads. Existing
entity visibility and raw-floor queries remain single application implementations.
Portable Release passes, as do 31 parser/floor/GAM-script corpus checks and 19
Granny 2 appearance/metadata/corpus checks. `LevelsPropTests01` also passed 65
related portable checks before the scoped warning cleanup. Windows Release
`GamLevelsGuiBuild01` passes with 23 warnings and zero errors; GUI/capture were
not launched interactively. Later offscreen biologist captures show idle motion
and normal retirement but retain the known unsupported encoding-3 white texture
fallback. This does not establish textured fidelity. Exact receipts and source
files are in WORKING-STATE.

**Shared whole-level prerequisite:** canonical composer **ac2bda3** is verified
by the 90-check Core pass at **bc36a03**. Shared media repair **872deb4** passes
116 focused GLB/image/draw checks; Blender **4ea7634** passes 102 focused C# checks,
with eight Python projection checks on unchanged importer source. These results
do not complete actual Blender rendering or AWE consumer adoption. AWE's direct
whole-level composition, sky/entities and simultaneous template animation are now
implemented through one EntityPlacer; actual native integration and richer Granny 2
capture fidelity remain open.
The other consumers' pins and Bethesda-owned work remain untouched.

**Current AWE Levels prop integration:** main-folder source `89d28a9`,
over `ba2abd6`, exact Shared pin `71ad042` unchanged. Catalog rows now retain full
OMT directory ordinals, distinguishing duplicate IDs/names after sorting. Levels
props reuse direct `OmtModelAppearanceBuilder` preparation and shared native
presentation, source leases, camera retention and exact capture commands. Full
level/sky entity assembly remains on its existing path. Source tests were added;
**no build, test or GUI acceptance has run for this checkpoint**. RAM fell to
0.95 GiB against the unchanged 4 GiB floor; no heavy job or repeated admission
wait was started. WORKING-STATE names the combined current-source checks that
also complete the pending Granny 2 acceptance. Other application pins and BMT
work remain untouched; no completed migration is claimed.

**Pending AWE direct Granny 2 appearance acceptance:** main-folder implementation
`49d00a0`, corrections `8b24b6f`, Granny 2 checkpoint `ba2abd6`, exact Shared pin
`71ad042` unchanged.
`Gr2PreparedModel` owns common multi-rig/instance, placement, geometry, material
and animation preparation. `Gr2ModelAppearanceBuilder` composes Shared scenes
directly for the production loader, Models, thumbnails and capture; admitted
preparations have no initial legacy document. The lazy browser projection uses
independent compatibility copies and a separate cache from full Shared exports.
Granny versions reuse `GrannyPreparationCopy`; direct and legacy adaptation reuse
geometry/material mapping, rig conversion, image registration and wrap behavior.
Exact binds/shear, four stored skin lanes, sparse and quadratic animation,
external-first art, proprietary-codec fallback and explicit unsupported diagnostics
remain intact. Original encoded model/selected-animation sections, parsed fields
and ordered relocation/marshalling tables are retained separately; unparsed file
headers and gaps are not reconstructed. Geometry, image and animation preparation
each have an independent 512 MiB allowance; retained source state has 64 MiB/row,
128 MiB aggregate raw/UTF-16 metadata and 65,536-row limits. These are neither a
total-peak measurement nor bounds on parser/resolver allocations.
`Gr2AppearanceBuild01` passes with 29 warnings; `Gr2AppearanceTests01` passes
330 portable checks with nine explicit exclusions, zero failures. The first
corpus run passes one case and fails one incorrect track-count assertion: Shared
has 54 separate tracks (27 translation, 27 rotation) across 28 bones. Corrected
assertions retain both counts; the failed run is not acceptance. At `8b24b6f`,
`Gr2AppearanceBuild02` passes with 26 warnings and zero errors after removing three
diagnostics and updating the loop. `ba2abd6` corrects the remaining S3267 count projection and has
not been rebuilt. `Gr2AppearanceFinalTests01` timed out at memory admission with
no tests executed; the corrected corpus assertion remains unverified. Free
RAM was 1.81 GiB during the wait and 1.33 GiB afterward against the unchanged 4 GiB floor, with no override; all jobs are
terminal. Next are portable Build03, FinalTests02, Windows GuiBuild01 and the
Granny2Idle native capture against that exact source. Original Granny 1/2 source
reader/writer registration, full-format exports, Levels/entities, broader direct
adoption, interactive GUI and remaining fidelity/release gates stay open.
WORKING-STATE records the exact receipts and pending steps; the earlier Granny 1
checkpoint remains the latest completed native-payload evidence.

**Earlier AWE direct Granny 1 appearance checkpoint:** main-folder source `4908ed8`,
initial implementation `34b9d88`, runtime corrections `170d4f5` and test corrections
`fdafcde`; exact Shared pin `71ad042` unchanged. `GrnPreparedModel` supplies common
parsing/material/geometry/rig/animation preparation to legacy callers and direct
Shared composition. Models, cached thumbnails and capture retain full Shared
scenes without an initial legacy document. A lazy browser projection has a
separate cache from full Shared file exports. Complete influences, bind shear,
matrix animation, embedded-first art, external identities and authored portrait
anatomy retain their existing behavior. Exact parsed source records are copied
separately under 64 MiB/record and 128 MiB aggregate metadata limits; geometry,
images and complete influences have independent 512 MiB allowances. Units remain
unknown; unsupported native curve profiles retain explicit fallback.
At `fdafcde`, portable/Windows Release pass with 26/23 warnings and zero errors;
310 portable checks pass with nine explicit cases excluded. All 13 targeted
Jimmy/Cindy idle, external-animation and portrait corpus checks pass without
skips. `4908ed8` resolves the remaining S3267 record-length projection warning;
final portable/Windows builds pass with 25/22 warnings and zero errors, and all
13 focused appearance/export-cache checks pass without skips. Two inspected native
offscreen captures from that exact Windows payload render textured Jimmy at
0 and 0.5 seconds of the explicitly selected idle clip, with normal process exits.
These samples establish neither reference-image fidelity nor interactive GUI
acceptance. Receipts retain source/payload hashes; process peak memory is unknown.
Original Granny 1 source-reader/operation registration, full format export coverage,
direct Granny 2/Levels adoption, richer fidelity, full GUI and release/platform
gates remain open. Next implementation: document-free Granny 2 preparation that
retains multiple rigs/placements, bind provenance, external-first art and matrix
animation before Shared composition. WORKING-STATE lists files, exact receipts
and remaining acceptance steps. No milestone is declared complete.

**Earlier AWE direct OMT appearance checkpoint:** main-folder source `fa7200f`,
integration `25a152d` and corrections `d3e51b4`, exact Shared pin `71ad042` unchanged. Models preview,
cached thumbnails and selected OMT shape capture prepare Shared `ModelDocument`
directly. Legacy and direct OMT paths reuse polygon/material preparation; ASE and
OMT share bounded prepared-image registration and wrap application. Original
parsed shape/material packets remain separate from normalized appearance. Selected
node order, hidden shapes, alpha/UV/pixels and explicit collision fallback survive;
ambiguous referenced material/canvas IDs fail explicitly.
`OmtDirectoryOrdinal` preserves exact occurrences through preview, cache identity,
prepared/source export naming and capture commands. Capture adds `--shape-ordinal`;
omitting a preview ordinal retains first-ID lookup, while stale ordinals reject.
Deferred exports and thumbnail results own their content after bounded source reads
retire. At `d3e51b4`, portable/Windows Release pass with 25/23 warnings and zero errors;
170 affected checks pass without skips, including registered GLB readback and
source/cancellation/cache identity checks. `fa7200f` fixes Windows-only S6618
in capture identity formatting; `OmtAppearanceGuiBuild02` passes with 22 warnings
and zero errors. Portable/test receipts stay attached to `d3e51b4`.
Actual native offscreen capture at `fa7200f` renders the ASE placement fixture and
Jimmy Neutron's textured DoorPP1 by exact ordinal, with inspected PNGs and normal
process retirement (`PreparedAppearanceNativeCapture01`). These two smoke samples
do not establish reference-image or broad corpus parity; interactive Models
selection/conversion/retirement remains open. Original-source reader fidelity, Levels/entity adoption,
direct Granny preparation, richer rendering and release/platform gates remain open.
WORKING-STATE records exact files, limits and `OmtAppearanceBuild02/Tests02/GuiBuild02`
receipts. No milestone is declared complete.

**Earlier AWE direct ASE appearance checkpoint:** main-folder source `a317935`, exact
Shared `71ad042`; initial implementation `5e7fbdf`. ASE Models, thumbnails and
capture prepare Shared `ModelDocument` directly, reusing existing surface/material
and wrap rules. Copied geometry keeps original frame packets separate from welded
appearance; lazy Shared GLB and retained-image PNG exports use existing jobs.
The original-source reader/conversion stays independent. Prepared GLBs gain
explicit derivation metadata; reopened geometry/material checks replace their old
byte-identity assertion, while legacy and direct-GLB byte checks remain.
Portable/Windows Release pass with existing 26/23 warnings and no new scoped
diagnostic. All 126 affected checks pass, without skips. Native GUI/capture visual
acceptance for this payload remains open, as do richer fidelity and broader
OMT/Granny direct presentation. The earlier `65a31ce` GUI attempt was blocked by
native monitor capture (`0x80070057`); it cannot establish this source's parity.
WORKING-STATE names current files, limits, initial failures and exact receipts.

**Earlier AWE model checkpoint:** main-folder branch `migration/foundation-pin`
at `65a31ce`, exact Shared `71ad042`. Original OMT shape selection, link resolution,
geometry/material retention and bounded canvas derivation are registered alongside
ASE in the actual shared inspection/conversion operations. GUI and CLI capture the
original all-entry directory ordinal. Shared owns the new coordinated clockwise
GLB conversion, preserving source data and authored channels. Shared Release and
55 affected checks pass; AWE portable Release and 97 affected checks pass, including
actual GLB geometry, coordinate, pixel/alpha and existing-output readback. No new
scoped diagnostics remain. Windows Release GUI compilation also passes at
`65a31ce`, with 23 existing warnings and zero errors.
Actual GUI conversion/retirement, native rendered fidelity, broader material and
animation behavior, Blender and private-corpus/platform/release checks remain open.
WORKING-STATE names current source, receipts and the initial integration failures.
No milestone is declared complete.

**Earlier AWE strict-reader checkpoint:** main-folder branch `migration/foundation-pin`
at `68c1478`, exact Shared submodule `763e299`. Opt-in OMT source readers now retain
the original directory census/occurrences, shape geometry and declarations, exact
material values and links, under bounded borrowed-source reads. Source conversion
in Models is enabled from an ASE selection independently of successful preview
preparation. Portable Release passes with no changed-file diagnostic. The corrected
run passes 161 affected checks; six private-corpus carving checks skip. The initial
84-check run's truncated-shape failure is fixed without weakening its assertion.
Windows Release also passes at `68c1478`, with the unchanged 4 GiB admission floor.
The earlier GUI startup check did not complete a source conversion. OMT is not yet
registered in `ModelWorkflow`; exact selection/link resolution, canvas derivations,
native/rendered fidelity and consumer/release acceptance remain open. WORKING-STATE
names the files and receipts. No milestone is declared complete.

**Earlier AWE model checkpoint:** main-folder branch `migration/foundation-pin`
at `bc128fd`, exact Shared submodule `763e299`. Native shared conversion options
are wired into Models and use the same source operation as `mesh convert`, under
its existing export owner and retained source lease. The ASE reader now resolves
bounded donor suggestions with exact provenance while preserving original geometry.
GLB retains compact billboard and normal-provenance metadata; seven original-data
omissions in the earlier smoke are required exclusions under the approved design.
Shared Media Release/30 focused checks and AWE portable Release/69 checks pass.
Windows Release passes at `bc128fd`; actual GUI interaction remains the next
acceptance step. Existing prepared
exports stay until parity passes. Derived donor reconstruction, OMT registration,
game-wide textures, richer fidelity and platform/release checks remain outstanding.
Units still require an explicit caller assumption. WORKING-STATE names exact files,
receipts and the earlier built CLI smoke; no milestone is declared complete.

**Earlier main-folder checkpoint:** Shared `90a83f0` and AWE `e33e63a` with that
exact submodule pin. Shared retains original texture payloads, polygon faces, point
identities and typed attribute streams, with strict rejection before unsupported
legacy consumption. The root ModelDocument rename is adopted in AWE; its separate
2D SceneDocument remains intact. Core/Media and the actual AWE Release GUI compile;
217 source/model/image checks and 74 legacy geometry checks pass. The actual AWE
Archive probe passes all eight poster, metadata, no-autoplay, replacement and
retirement checks against the current payload. All jobs are terminal and AWE is
clean. Remaining source/writer contracts and material/rendering fidelity remain
open; this checkpoint does not complete AWE migration. See WORKING-STATE.md for
exact commits, evidence and next work.

**Earlier verified audio increment:** Shared runtime `bd305f5` and AWE main-folder
checkpoint `d5fc955` provide bounded compressed waveform persistence through the
existing Windows-first native player. Actual decoder identity, selected occurrence,
content and timing invalidate envelopes; incomplete identity leaves generation
uncached. Archive, Audio and dialogue use the shared configuration. Windows-only
fixes cover uninitialized WAVE formats, compressed WAVE admission and verified
loader relocation during DLL fingerprinting. Existing initialized source behavior
and decoder restrictions remain.

All 35 affected Core and 75 Media checks pass at `56c04a8`, including real FFmpeg.
AWE `d5fc955` / exact Shared `bd305f5` Release passes with 44 warnings and zero
errors. All 17 actual Audio workflow checks pass: cold generation, exact warm-cache
reuse through a new prepared filename, native playback, pane-departure stop/reset,
source replacement and ordered cleanup. Both AWE and its submodule are clean.
See WORKING-STATE.md for current files, exact evidence, failed-attempt corrections
and unsupported cache paths. Actual Archive/dialogue interactions, waveform-provider
fallback, decoded posters, broader codec/corpus fidelity and release checks remain.
The previous `77647ef` / AWE `56cdde8` checkpoint retains its 45 portable and 29
native multitrack checks; these were not rerun as part of the Audio cache increment.

Framework edits belong in the canonical Shared main checkout; AWE implementation
belongs in its main folder. Consumer submodules adopt exact committed source deliberately; current development
source and its completed build/acceptance checks are recorded separately.
Current files, source boundaries and next work are listed in
[WORKING-STATE.md](../WORKING-STATE.md).

**Previous verified increment:** Shared runtime fallback and alternate-track
decoding pass 94 focused portable and 71 native checks. NativeMediaSession now owns late
unsupported-codec replacement, retaining the exact input and rejecting stale
restoration. FFmpeg verifies alternative occurrences and coordinated selection;
recognized unknown codecs can reach game providers. AWE main at that checkpoint was c0d6ceb / Shared `95ded32`, preserving original local source in
787d466 and retaining its newer licensing/external-corpus documentation.
Shared main `95ded32` integrates the accumulated implementation branch. Main folders
are the active implementation/review locations; isolated work must be integrated
promptly after each completed checkpoint. The exact-pin main AWE Release build
passes with 44 warnings and zero errors; prior checks retain their original source
boundaries. The current increment supersedes its track-selection gap; consumer
Archive interaction, independent compressed-audio waveforms and release readiness
remain outstanding.

Previous AWE `bf2df55` pins Shared `5b9fa7e`; runtime/build evidence is at `cbc33ab`. Archive now prepares an actual
Windows-first input once and passes its verified metadata to the existing preview
operation. The native player retains the same prepared bytes and source lease;
FFmpeg is discovered only after Windows reports unsupported admission. Existing
image/WAVE behavior and independent WAVE waveforms remain. The exact-pin Release
GUI build passes; `bf2df55` only removes its redundant null annotation and was not
rebuilt. Actual Archive interaction remains an acceptance gap.
Shared has 145 passing focused portable checks (including real FFmpeg variable-frame
and PCM replay, input contracts and native track policy) and 52 actual native checks at `5b9fa7e`, including Windows-first
provider isolation and real FFmpeg-to-native-bridge opening. See WORKING-STATE.md
for exact source boundaries and remaining track/lifecycle coverage.

Previous AWE `efd33d8` pins Shared `70b51b2`. Archive adopts shared native-file
metadata and posters, typed gallery duration/track facts, prepared-file reuse and
native audio/video preview beside existing image/WAVE paths. All 56 focused AWE
checks pass at implementation `3e7cd3d`; final Release GUI at `efd33d8` passes with
18 existing warnings and zero errors after label cleanup.
Shared has 55 passing focused portable checks (one Windows skip) and 31 actual
native fixture checks. At that checkpoint, automatic fallback, mixed unsupported tracks and actual
Archive interaction remained open; the current increment above supersedes only
its implemented and verified portions. Exact source
and payload boundaries are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `299c2bf` pins Shared `bf2127d` and preserves quadratic Granny 2
scale/shear through the shared matrix sampler, explicit source-duration metadata,
normalized export/import and native poses. Existing policies/clip clocks remain.
All 281 focused portable cases, the retained-viewer mixer check and four
actual AWE native captures pass; the exact-pin Release GUI build passes. Independent
baked geometry matches both sampled poses exactly. Private GR2 corpus, live GUI/DPI,
GR1 higher-degree behavior and broader release gates remain open. Exact boundaries
are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `bf92854` pins Shared `775d1cc` and consumes additive
material IOR through its existing native GLB adapter. Shared owns strict import,
normalized export, material-copy retention, PBR shading and thumbnail revision v3.
All 211 focused portable cases, 10 native pixel cases and three actual AWE
native CLI captures pass; the exact-pin Release GUI build passes. Original source
bytes, maps and animation remain. Transmission, broad corpus/GUI and release gates
remain open; NuGet vulnerability data was unavailable. Exact source and failure/fix
boundaries are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `a0ae6e8` pins Shared `a5df5d2` and replaces its scene-layer rows,
checkbox template, bulk controls, counts and localization handlers with Shared
`LayerSelectionControl` / `LayerSelection`. Shared MapPreview uses the same
implementation for visibility choices. AWE retains authored body-offset composition,
its independent background choice and export snapshots. All 12 portable state checks
and 23 native component assertions pass; the exact-pin AWE Release GUI build passes.
Actual consumer layer/export/map interaction and release acceptance remain open.
Shared `09be412` adds only an unbuilt static-modifier cleanup in the test fixture;
runtime and passing source boundaries are recorded in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `94b36a849e9eea8d3f1893d948e3773e2b3f5f5b` pins Shared
`e4f55f4223e57c233c3960a6b3c2f3195ee46c5c`. Models thumbnails admit the authored default
through the same explicit-scene gates used by native preview; all source scenes,
original GLB bytes and unsupported-content diagnostics remain. Capture and cache
identity retain that ordinal. Shared owns common capture-state/renderer invalidation;
AWE's recipe v11 retains source, companion and custom portrait semantics.

Shared's 58 focused checks and AWE's 41 consumer checks pass; one explicit corpus
idle case was excluded. Both portable builds and the exact-pin Release GUI build
pass, with no changed-file diagnostics. Actual multi-scene thumbnail artwork,
broader portrait/equipment and GUI/release acceptance remain open. Files, receipts,
warning counts and exact evidence boundaries are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `35b5af6cce6d755e0ada032eef6031d252a2e36e` pins Shared
`33727ff166afe4901a7b0e73e16e85081205af9c`. Its existing native Models/Levels
presenter now uses Shared renderer-aware inspection without an application
picker copy. Picks retain actual cutout, sampler/mip/UV, sidedness and wireframe
coverage, original node/primitive/triangle identities and repeated-click
selection behind other references. The query preserves the displayed sample,
camera, source lifetime and selection/history; terrain occlusion remains an
adapter policy. Raster evidence is distinct from geometric and bounds results.

Both source checkouts are clean. All 122 selected portable checks pass at the
implementation commit; a reserved HLSL name found by the first native run was
fixed in the final pin. The final 13 native cases, 18 GPU queries and 158 assertions
including cleanup pass, as does AWE's exact-pin Release GUI build (44 existing
warnings, zero errors). No changed-file warning remains. All jobs are terminal.
Physical click/drag and DPI, cancellation after GPU submission, terrain-specific
policy, broader animated/corpus fidelity and release gates remain open. Native
fixture checks do not complete consumer GUI acceptance or the migration.
[WORKING-STATE.md](../WORKING-STATE.md) records files and exact receipts.

Previous AWE `0b708e3be3e57cad02d6ae98ba77c8de6d60d0a3` pins Shared
`7c6ce2173e78406a3957d6b8760b8940431c104d`. GLB preparation now admits supported
`KHR_texture_transform` content through Shared, retaining per-map offset/scale/
rotation, UV overrides, original geometry/UVs and original export bytes. Existing
unsupported-feature fallback remains explicit. No importer or renderer copy was
added to AWE. Shared normalized export also preserves source sampler aliases and
distinct equal-valued indices; normalized output may contain fewer duplicate
samplers, while direct AWE GLB export remains byte-identical.

The final portable build and 25 focused consumer tests pass, as does the exact-pin
Release GUI build. Three actual AWE native CLI captures verify transformed pixels
against independently baked and unchanged-coordinate controls: transformed and
baked PNGs match exactly, and 6,050 surface pixels differ from the negative.
Shared additionally passed 218 focused portable checks. Its ten native GPU cases,
31 fenced readbacks, 62 frames and 95 assertions passed at implementation commit
`aa9a8b2`; the final Shared change clears private-helper diagnostics only.
No changed-file warning remains in the final builds. All jobs closed normally
under default admission. Actual GUI/DPI, broader corpus/rendering fidelity,
texture-alpha-aware picking and release/platform gates remain open. Exact source
boundaries and receipts are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `55a2f581fc241a284151f1a25bdcbcad681b3876` pins Shared
`dccf8b4b90c95fb715dd46b82d5660263cbe3f18`. Scripts instantiates `BrowserWorkspace`
for Files, Items and Details/Export. Shared owns the three collapsible panels,
splitters, session widths and flexible-column reassignment. The five existing
content slots retain their controls, bindings, selection, source/job ownership
and automation identities. The application keeps its inspector-collapse callback:
hidden details retire dialogue, and returning to a selected line prepares it
paused. Filters, exports and the native audio owner are unchanged.

`ScriptsWorkspaceGalleryBuild02` passes from the exact clean Shared pin with
39 existing warnings and zero errors. `ScriptsWorkspaceNative02` passes all 19
cases / 270 assertions, including 47 hierarchical-layout and 22 collapsible-center
checks plus the existing default and absent-inspector compositions. All cases
close normally, retain source/payload hashes and use the default 4 GiB gate.
The clean exact-pin AWE Release GUI build `ScriptsWorkspaceAweGuiBuild01` passes
with 44 warnings and zero errors; none names `ScriptsTab` or `BrowserWorkspace`.
Existing diagnostics and vulnerability-feed availability warnings remain.
Actual AWE Scripts collapse/selection, keyboard/focus, localization and DPI
interaction remain open;
native gallery checks do not establish that consumer acceptance or complete the
migration. [WORKING-STATE.md](../WORKING-STATE.md) holds files and receipts.

The first native run passed 18 of 19 completed cases; its hierarchical case failed
an incorrect probe namescope lookup after content reparenting. Runtime source is
`9181456`; final `dccf8b4` fixes only the probe lookup, retaining its identity
assertions. No portable tests were rerun for this UI-only extraction. The earlier
OMT processing evidence below remains attached to its original source.

Previous AWE `4f22fc1` pins Shared `5353c55`. Models, level props, assembled
levels, mesh export and capture prepare OMT scenes through retained sources and
bounded directory/leaf reads. Shared observes exact decoder reads for cache
fingerprints; AWE keeps one conversion path, original materials/collision policy,
companion caches, cancellation and explicit ownership. Model thumbnail recipe v10
separates the new transcript. Shared's 36 and AWE's 49 focused tests pass, including
complete synthetic scene/texture parity and partial export preservation. A padded
2 MiB input uses 113,952 managed allocation bytes during preparation. The final
Release GUI build also passes; entity/sky corpus parity, GUI interaction and
release gates remain open. Files and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `9ec2f44` pins Shared `abac4ff8`, including native flat-normal
GLB preparation and unchanged original exports. All 84 selected portable tests,
nine native pixel cases, six actual AWE native CLI captures and the Release GUI
build pass. The native captures retain deformation, repeatability and resource
retirement evidence; GUI interaction, broader fidelity and release gates remain
open. Exact files, source boundaries and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Shared `b03b516` integrates the optional glTF validator from Bethesda's
`95913d4` and `f8fa5c7`, preserving both histories. C# uses the existing process
runner/cache location; applications retain validation policy. All 44 offline
Python tests pass on the merged source. The subsequent source-owner checkpoint
at `a1001b5` passes all 132 merged C# validation tests, including installed-tool
cases; peer Linux evidence retains its original commits.
The production dependency ledger records the unresolved payload-notice hold;
no validator executable was copied or distributed. At that checkpoint AWE remained on `159a233`,
and other consumers retained their pins. See [WORKING-STATE.md](../WORKING-STATE.md)
for exact source and outstanding checks.

Previous AWE `be7e534` pins Shared `159a233`. `BrowserWorkspace` now supports
an absent inspector and native `GridLength` defaults. Levels and Archive adopt
the shared two-column composition, preserving their content, automation identities,
preview/source ownership and Archive's equal-star initial widths. Model thumbnails
retain existing import, pose and material rejection reasons plus source diagnostics
through diagnostic-only `ThumbnailContent`; native admission, cancellation and the
capture/cache/lease pipeline remain unchanged. `OptionalWorkspaceGallery01`
timed out at the default 4 GiB admission check before compilation; the native
probe and exact-pin AWE GUI build remain pending. Source and pin are clean; all
foundation jobs are terminal. Actual consumer interaction and broader acceptance
remain open. Exact files and the admission receipt are recorded in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `8404d39` pins Shared `5ca2570`. Audio, Textures, Models,
Scenes and Gen4 instantiate the shared native `BrowserWorkspace`; their copied
columns, cards, splitters and per-pane panel/clamp lifetime are removed. Shared
owns five retained slots, existing collapse behavior, live title bindings and
nested-host width clamping. Application content, selectors, initial dimensions,
identities, sources, preview ownership and jobs remain. The final shared Release
gallery build and all 16 native cases / 182 assertions pass. AWE's exact-pin
Release GUI build passes with 44 warnings outside the changed layout code. Actual consumer interaction and broader acceptance
remain open. Scripts' different allocation remains separate work; Levels/Archive
composition was still separate at that checkpoint. Exact files, failed intermediate probes and final receipts
are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `42a6bc2` pins Shared `d11e45e`. Shared's new
`CapabilityReportWriter` streams only executable registry entries as invariant
versioned JSON, preserving caller stream ownership and cancellation. AWE adds
`capabilities` without changing prior commands, registers its existing map,
script, image and audio export handlers, and forwards Scene/Gen4 export tokens
into Shared PNG encoding/publication. Shared's 15 checks and AWE's 19 checks
pass; the built portable CLI reports all 14 operations without a banner. The
Release GUI build passes with 18 warnings outside changed files. Existing
output policies and preview ownership remain; broader migration/release gates
remain open. Exact source and receipts
are in [WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `4dffcf0` pins Shared `ad21933`. Shared `BrowserRowView` replaces
seven copied row templates across Scripts (files/items), Textures, Models, Levels,
Scenes and Gen4, retaining application identities, checks, tooltips and live
summaries. The GLB importer expands indexed/nonindexed triangle strips and fans
under the existing decoded budget, preserving winding, degenerates and every
vertex attribute. AWE admits eligible results to its native viewer and preserves
original GLB export bytes. Shared's 53 focused checks and AWE's 13 checks pass;
the exact-pin Release GUI build passes with 18 warnings outside changed files.
Actual row interaction, rendered model parity and broader migration remain open. Exact files and receipts are in
[WORKING-STATE.md](../WORKING-STATE.md).

Previous AWE `0d7ae799576e872f588ea9acc6f8052835fb9fab` pins Shared
`19890d427fca721d9763d6989cea0de3ca891964`. Archive adopts the existing
`StructuredDetailsView` through `ArchiveDetailsPresentation`, preserving original
facts, collision details, full gallery tooltips and exact source/occurrence identity.
Shared exposes the inspector through an automation peer. Scripts' right
Details/Export panel uses shared collapse behavior and session widths; hiding it
cancels dialogue work, and return prepares dialogue paused. The portable build,
28 focused checks and exact-pin Release GUI build pass (`ArchiveInspectorAwe*`),
with no changed-file warnings. Source/pin are clean and all jobs are terminal.
Computer Use's native pipe is unavailable; actual GUI interaction remains open.

Previous AWE `cefcc5415a8c6746390fa5fb2c2c4a07d19a2799` pins Shared
`3c39ad8e86c88529f25b45c5c935345f4af5f16a` for retained scene-source parsing.
`SceneComposition` now opens `SceneFile.OpenFile` without buffering the complete
scene file. Its `SceneDocument` owns Shared's `RetainedReadOnlySource`; record
metadata and names use bounded reads, while explicit `Data`/`TrailingData`
requests materialize only the requested range. Independent data/trailer cursors
retain the opened file through pathname replacement. Document retirement rejects
new cursors and asynchronous disposal waits for admitted readers. The byte-array
`Parse` route remains a borrowed-memory compatibility API.

Scenes preview preparation and retirement, scene exports and CLI parsing adopt
that document lifetime. CLI classification and parsing transfer the same opened
source rather than reopening its pathname. Chapter indexes use borrowed stream
parsing with restored positions and a fixed entry buffer. Dynamic record counts,
the bounded block fallback, LCP owner chains, raw trailers and existing decoded
body/grid/tile-map behavior remain application format rules.

The exact-source portable build `SceneSourceAweBuild02` passes with 27 warnings.
`SceneSourceAweTests03` passes 128/128 focused tests with no skips in 2.116 seconds;
the 4,198,742-byte virtual camera allocates 22,704 bytes for metadata and names.
`SceneSourceAweCorpus01` passes 1/1 across five builds: 837 scenes, 22,589 records,
13,079,907 raw bytes, 2,920 bodies, 788 grids and 11 tile maps agree between the
retained-file and byte-backed compatibility paths. These paths share the metadata
algorithm; unchanged parser regressions provide separate behavior coverage.
`SceneSourceAweTests02` ran zero tests because the runner omitted `on` after
`--show-live-output`; that receipt remains, and Tests03 corrects the invocation.
The exact-pin Release GUI build `SceneSourceAweGui01` passes with 18 warnings
outside changed files; the final portable build also has no changed-file warnings.
All foundation jobs are terminal and source/pin are clean. This increment adds
no rendered-scene or actual GUI interaction evidence; broader migration gates
remain open. [WORKING-STATE.md](../WORKING-STATE.md) holds the validation record.

Earlier AWE `8765539` pins Shared `7bc6903`: Archive uses the shared typed
export presenter over the same cabinet item operation as the CLI. It retains
source leases, successful outputs and ordered per-file failures while removing
its separate cancellation/progress loop. The shared native probe passes 8/8;
1,024 results produce four progress-caption updates. Final Shared and exact-pin
AWE Release GUI builds pass with no changed-file warnings. Actual Archive
picker/export/source-switch interaction and broader acceptance remain open.
Files, diagnostics and receipt boundaries are in
[WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `87bada6` pins Shared `55c7fa0`: Scripts uses the shared
`NativeDialoguePreview` for heading/status/path, native session, live captions
and ordered retirement. AWE retains verified voice resolution, preparation
operations and source leases. The 12 native checks pass at runtime feature
commit `586c6af`; final `55c7fa0` only fixes a probe warning and builds cleanly
apart from existing diagnostics. The exact-pin AWE Release GUI build passes.
Actual AWE Scripts interaction and synchronized actor playback remain open.
[WORKING-STATE.md](../WORKING-STATE.md) records files, provenance and receipts.

Earlier AWE `137d7d0` / Shared `4062988` closes packed-pixel reuse and streamed
DDS previews with focused, private-corpus and Release build evidence recorded
in the active-work history. Those successful decoder tests were not repeated
for the native dialogue presentation change.

Earlier AWE `39325db` adopts Shared `932eccd` and removes its local S3TC pixel
decoder. Shared owns bounded BC1/BC2/BC3 decoding; AWE retains Granny mapping,
mip admission and model construction. The 34 Shared and 21 unchanged AWE tests,
two private-corpus checks and exact-pin Release GUI build pass. Scoped owned-code
0BSD provenance is recorded; imported Bink/Oodle code is excluded. Current GUI
interaction and broader fidelity remain open. See
[WORKING-STATE.md](../WORKING-STATE.md) for exact files and receipts.

Earlier AWE `b561e26` streamed ordinary image reads and DDS metadata; its
58 affected tests passed. The current GUI build includes that change.

Earlier AWE checkpoint `3767f8a` keeps Shared `908add8` and routes Archive preview
preparation through a portable executable operation. WAVE metadata validation
uses streaming reads, preserving native format tolerance and caller-owned input
lifetimes. The 19 affected operation/metadata checks pass; exact build results
and remaining interaction checks are in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE checkpoint `0797f8c` keeps Shared `908add8` and uses its common type
filters in Scenes and Gen4, including complete counts and retained decisions.
Scene layer/accessibility text and scene/script export captions now bind through
the shared language owner. The 18 affected existing tests and final Release GUI
build pass; actual interaction remains open. Exact source/receipt boundaries and
the subsequent Archive buffering change are in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE checkpoint `1af9f75` keeps Shared `908add8` and includes `19d9cbf`'s
ModelDocument scene-selector/capture integration. It preserves authored indices
and legacy automatic capture/export union behavior. The 42 affected tests and
Release GUI build pass; the test-only follow-up clears two new analyzer warnings.
Current game readers emit one scene, so additional game-format parity and actual
selector interaction remain open. [WORKING-STATE.md](../WORKING-STATE.md) holds
the exact files and receipt boundaries.

Earlier, Shared `908add8` adds retained native scene selection, and AWE `6c2bcbe` pins it
for imported GLB previews. The selected roots drive admission, material checks,
bounds, camera framing, capture and inspection. Legacy ModelDocument multi-scene
and union-capture rules are unchanged. Seven native checks and 36 AWE checks pass;
final `SceneSelectionAweGui02` passes with 18 existing warnings and no new scene warnings. Shared `2e0896f` only fixes a probe-label
allocation warning and passes the final gallery build. AWE interaction, rendered
parity and native adoption-failure injection remain open. This pin also includes
`ef4f8d6`'s ancestor-visibility and image-accessibility repairs (10 native checks).
Exact source boundaries and receipts are in [WORKING-STATE.md](../WORKING-STATE.md).

Earlier AWE `8a560a4` adopts Shared `9d32ace` and replaces Levels and Scripts category
checkboxes with Shared control/state, retaining catalog counts, domain labels,
source-change decisions and explicit reference reveal. The portable build and
33 affected catalog/search/export checks pass. Follow-up `ab536c6` removes one
S3267 projection warning; its exact-pin Release GUI build passes with 18 existing
warnings and none added in the migrated files. Actual workflow interaction remains
open. Receipts: `TypeFilterDomainAweTestsBuild01`, `TypeFilterDomainAweTests01`
and `TypeFilterDomainAweGui01` under `TestOutput/archive-waveform-20260914/`.

Earlier AWE `05c40fc` pins Shared `7668c82` for the new shared asset-type checkbox
filter in Archive. Implementation and application wiring are committed; Core's
41 affected checks pass. At that exact pin, the native probe passes 11/11 checks,
AWE passes 19/19 affected cabinet/filter/export tests, and the Release GUI build
passes. Actual AWE workflow interaction remains open. The earlier memory-admission
timeout is retained with the subsequent successful receipts in
[WORKING-STATE.md](../WORKING-STATE.md).

Bethesda's Shared scaling commit `6f35ffc` is integrated in foundation merge
`8be814f`, including decoder-retirement and departure-lifecycle repairs. Its Core
and WinUI builds and 58 affected tests pass. Follow-up `9d32ace` fixes documentation
and probe serialization warnings; its final gallery/WinUI build and 8/8 native
scaling/lifecycle checks pass with exit 0, one decoder and no calls after disposal
(`DecodedPresentationGalleryBuild02` / `DecodedPresentationNative02`). AWE adopts
that pin above. The earlier memory-admission timeout remains historical evidence;
noninteger-DPI pixel correspondence, game-codec parity and detachment failure
injection remain open. This adoption does not advance BMT's pin.

Earlier AWE `ce12973` pins Shared `a143c44`: Textures, Models and Archive use the
shared native thumbnail-cache action in `BrowserFilterToolbar.Actions`.
Textures' application-owned clear handler is removed; all three drain the shared
control before window services retire. Core's 39 affected checks and the final
12-assertion native fixture pass. The exact-pin Release GUI build and one real
startup/normal-close check pass. Full workflow interaction and remaining TB3
consumer/platform gates stay open; [WORKING-STATE.md](../WORKING-STATE.md) preserves
the earlier fixture failures and exact receipt names.

AWE's earlier scene increment is `a6c8611` / Shared `1d68be3`: mixed static and
animated primitive domains now use Shared's target completion, preserving explicit
timing and authored vertex identity. The 39 Core and 87 AWE cases pass; consumer
build and remaining interaction/fidelity gates are in
[WORKING-STATE.md](../WORKING-STATE.md). Other native/export declines remain open.

AWE's earlier retained-input increment is `419ff55` / Shared `f4fc384`: texture
and audio sources delegate common ownership to Shared, and Scenes exports retain
their initiating source and reject stale picker admission. Focused Windows/Linux,
canvas corpus and consumer build results are recorded in
[WORKING-STATE.md](../WORKING-STATE.md). Interactive and wider migration gates remain
open; this advances AWE's M3 operation adoption without completing its full pass.

The September 14 [architecture review and serial migration sequence](serial-application-migration.md)
now governs execution: the initial static review of all four applications is
complete; migrate AWE, Neversoft, Bethesda and Oregon Trail one at a time.
All existing milestones, requirements, accepted additions and checkpoints remain.

On September 20 the owner authorized a separate BMT session while Shared/AWE
continues. Follow [the BMT handoff](bethesda-session-handoff.md) and the canonical
[inter-session file](../INTER-SESSION.md) for checkout ownership and shared API
coordination. This is an execution exception; it does not declare AWE complete,
automatically advance any consumer pin or reduce the remaining application gates.

The GUI target is native WinUI, including a shared native rendering surface for
models, maps and characters. The [native viewer migration](native-viewer-migration.md)
supersedes the earlier shared WebView rollout. Existing AWT/NMT browser renderers
remain in their accepted applications until native replacements pass parity;
consolidating their browser hosts no longer completes the viewer milestone.

Bethesda's native renderer is the behavioral reference for shared rendering,
including materials, animation, cameras and inspection. AWE remains the visual
reference for the WinUI shell. Extract existing Bethesda mechanisms where reusable;
keep engine-specific lighting and world interpretation in adapters. Shared also
serves future applications: reusable behavior may come from any tool, even with
one current consumer. CorpusTool and DocumentMultitool may contribute components
without expanding this program into their broader redesign or migration.

The accepted [thumbnail and waveform scope](browser-thumbnail-waveform-scope.md)
extends the existing program's milestones 3–6. List/Thumbnail modes, shared search,
metadata tooltips, persistent cached actor portraits and interactive audio
waveforms are additions to these workflows. The current checkpoints and unfinished
camera, inspection, maps, domain, recovery and quality work remain active. The scope
document records requirements and defaults; it does not mark them implemented.

The [route/component map](architecture/shared-workflow-design.md) contains the
all-application registration census, concrete ownership boundaries and ordered
consumer checklists. Panel widths/collapse state are session-only; view-mode
preferences remain persistent. Custom codecs feed the existing native player
through one shared decoded-media bridge.

## Work assignment

The all-consumer architecture survey, shared layout/interface map and ordered
workflow checklists are complete within their recorded static scope.
Finish AWE common implementation with applicable builds and focused portable
checks, then begin Neversoft background migration. Advanced fidelity and unavailable
desktop acceptance remain explicit parallel tracks and do not block unrelated
Neversoft work. Other consumers retain their coordinated pinned checkpoints; no
application is declared fully migrated or release-ready merely by advancing work.
The primary agent owns integration and application handoffs. Each tool's workflow
and evidence remain with its repository when a worker changes tasks. Completing a
shared component or mounting a shell alone does not complete an application pass.
Builds use the [shared checkout exclusion and two-slot pool](build-coordination.md),
and native interaction runs have one desktop owner at a time.

Following the owner's September 14 feedback on verification cost, implementation
now advances in complete workflow slices. Run focused regressions and consumer
build/interaction checks at meaningful integration boundaries. Do not repeat full
builds, PDB/source inventories, GUI probes or detailed evidence reports for every
small edit. Full analyzer, callable-review, cross-platform and release checks
remain application gates; this changes cadence, not acceptance requirements.
Routine batches use a short working-state entry and workflow update, without new
review JSON or validation documents. Use ordinary Git checkpoints; routine backup
generations, clones, worktrees and payload copies remain suspended. Keep exact
submodule pins now; validate optional package readiness after AWE's integration
gates, with public publication separate.

AWE `155d596` adopts Shared `341057c` and adds Gen4 shared search/category
filtering, retained logical preview focus, bounded stream parsing in browser/CLI/
export, and source ownership through export retirement. The common gallery check
repair passes 21 native assertions. BMT's submitted decoded end-of-stream fix is
merged into Shared and passes the existing native playback lifecycle probe; the
later scaling integration is tracked above with acceptance pending. Gen4 passes 64 focused/corpus checks and
34 final fixture/CLI checks; current consumer GUI validation is recorded in
[WORKING-STATE.md](../WORKING-STATE.md). Interactive acceptance and the broader
application gates remain open.

AWE `d91d829` retains Shared `95852ac3` and adopts shared search/filter controls
for Scenes and both Scripts lists. Visibility preserves logical preview focus,
map/layer state and dialogue; reference navigation reveals hidden targets and
exports retain the complete catalog. Portable Scripts discovery, CLI and dialogue
resolution now share bounded table decoding with same-pass original-byte hashing.
Six Scenes and 30 Scripts checks pass; both Windows GUI builds retain the existing
13 warnings. Interactive acceptance remains open. [WORKING-STATE.md](../WORKING-STATE.md)
records exact source and receipts; Gen4 subsequently advances in the checkpoint above.

AWE `a80be03` pins Shared `95852ac3` for Levels search and checkbox category
filters. The shared toolbar now supports lists without a thumbnail selector;
AWE retains logical preview selection independently of filtered rows and moves
catalog discovery into its portable adapter. Six focused tests and both locked
portable/Windows GUI builds pass. Interactive acceptance remains open; exact
source, diagnostics and next Scenes adoption are in [WORKING-STATE.md](../WORKING-STATE.md).

AWE `a2e23d8` pins Shared `45a2483` for cached hierarchical Models filtering.
Shared owns search/ancestor/expansion projection; the local row-to-tile collection
mirror is removed and container expansion retains preview focus. AWE canvas export
also uses bounded source ranges and common cancellable PNG publication. Focused
checks pass 44 Shared / 21 AWE; the final Windows GUI build restores the existing
13-warning baseline. Native interaction and broader gates remain open. See
[WORKING-STATE.md](../WORKING-STATE.md) for exact commits and acceptance boundaries.

AWE `2abca4c` pins Shared `2362b49` for native standalone billboard/flipbook
previews and thumbnails. Shared adds conservative selected effect bounds while
preserving ordinary-world framing; all flipbook frames contribute and sky stays
excluded. Preview cache identity changes. Focused checks pass 41 Shared / 95 AWE;
the final Windows GUI build and five native consumer CLI captures pass. Existing
CLI camera composition stays intact. Interactive preview/thumbnail lifecycle and
wider fidelity gates remain open; [WORKING-STATE.md](../WORKING-STATE.md) records
exact source boundaries, initial fixture corrections and retained receipts.

AWE `9526033` pins Shared `c691930` for persistent per-channel waveforms in
Audio, Archive and dialogue previews. Shared reuses one bounded storage engine
for thumbnails and waveform envelopes, preserving the existing thumbnail format.
Content/decoder/options identity is resolved after native playback admission;
hits avoid PCM decoding and only successfully retired scans become persistent.
Shared passes 154 affected cases (four filesystem-link privilege skips); AWE
passes all 75 affected cases. Portable and exact Windows GUI builds pass (13 existing GUI warnings). Native interaction and other consumer/platform gates remain open.
See [WORKING-STATE.md](../WORKING-STATE.md) for the source and acceptance boundary.

AWE `f2e6f05` pins Shared `a99f403` for optional native bank checks and independent
Audio checked export. Live, recovered and hidden rows retain recursive bank rules,
exact exclusions and deduplicated captures independently of playback focus.
Existing selected/container/all actions remain. Shared/AWE checks pass 24/25 and
the final exact-pin Windows build passes with the prior 13 warnings. Native
click/keyboard/localization/playback acceptance remains pending while the desktop
runtime is unavailable. See [WORKING-STATE.md](../WORKING-STATE.md); this closes an
implementation gap without declaring the Audio or application migration complete.

AWE `22c8418` pins Shared `c2bb244` for native normal maps without authored
tangents. Shared implements guarded derivative bases with independent normal UVs;
authored skin/morph bases and original exports remain intact. The focused native
suite passes 65 checks, the mounted GPU probe passes 23 captures, and AWE's locked
Windows build plus actual native CLI captures pass. Fourteen consumer checks pass
at `ff921ff`; final test-only cleanup at `22c8418` passes its four affected
cases and restores the prior 24-warning portable build baseline. This closes one native material admission gap, not AWE's complete
renderer migration. Manual GUI, broader corpus/platform fidelity and remaining
M1–M6/TB1–TB6 gates remain. Exact source and payload boundaries are in
[WORKING-STATE.md](../WORKING-STATE.md).

Shared `fd4fc9a` supplies the owning custom decoded-media session and native bridge.
Portable checks pass 51/84 at their recorded checkpoints; the current gallery build
and two native runs pass 11 checks each, including seek/replay, Pause, pane departure,
replacement and shutdown. This is shared implementation acceptance within the
synthetic probe's scope. At that checkpoint AWE stayed `b14436e` / `bdb9cd8`; its newer pin is recorded
above. NMT/BMT game decoders and their pins remain unchanged. Codec fixtures, visual/A-V fidelity and broader
platform/release gates remain; see [WORKING-STATE.md](../WORKING-STATE.md).

AWE `b14436e` retains Shared `bdb9cd8` and completes the bounded image-source
increment: directory/header probes skip whole-container and palette buffering;
preview/thumbnail/scene reads share retained handles and bounded cursors. Textures
uses Shared owned preparation to retire stale results. Export jobs own their handle
cache and use cancellable shared PNG publication. Thumbnail hashing/decoding shares
one capped leaf copy, with streamed fallback for oversized inputs. Feature checks
pass 118/118 with corpus enabled; final test cleanup passes 76/76. Portable and
Windows GUI Release builds pass with 24/13 existing warnings. Actual desktop
lifecycle checks and unopened multi-container input snapshots remain acceptance
work; no complete application migration is claimed. See
[WORKING-STATE.md](../WORKING-STATE.md) for commits, files, receipts and limits.

AWE `bea228f` / Shared `bdb9cd8` adopts bounded CLI carving and streamed merged
TSV. Recovered ranges use registered processing plus shared raw/PNG publication;
access-denied item outputs are reported without preventing later successes. TSV
uses one table enumeration and the common serializer, retaining formatting and
completed independent outputs. Shared PNG removes its duplicate publication code.
Seven shared checks and 93 AWE checks, including the corpus, pass; source/build
receipts are in [WORKING-STATE.md](../WORKING-STATE.md). Image catalog/container
cache buffering and remaining application gates stay open.

AWE `3e4d13f` / Shared `3a69e17` moves explicit Audio recovery to bounded stream
reads. Shared owns the extracted binary reader and nested payload ranges; AWE's
OMT/WAVE/canvas/shape parsers use it without a duplicate application reader.
Mixed-asset extents, occurrence identities, duplicates, silence, metadata and source
lifetime remain intact. All 124 affected checks pass with the corpus enabled;
36 checks affected by final analyzer cleanup pass again. See
[WORKING-STATE.md](../WORKING-STATE.md) for source/build receipts. CLI carving and merged TSV buffering are addressed
by the checkpoint above.

AWE `544479b` / Shared `d6d9a22` adopts shared generated-stream publication for
script/table exports. Table JSON and plain text stream incrementally; GAM output
retains only one temporary entity tree. Cancellation/failure preserves existing
output, and GUI/CLI formatting and fields remain compatible. Shared has one
staging/publication implementation for copied and generated content. Current
build/test evidence and explicit skips are in [WORKING-STATE.md](../WORKING-STATE.md).
Audio recovery, CLI carving and merged TSV now use the later streamed paths above.

The preceding AWE checkpoint is `0f91361` / unchanged Shared `2460226`: compatible
rigid world placements and verified projected Granny binds now use the shared
writer, preserving native source fidelity, complete file bindings and compatibility
provenance. All 314 affected tests and both Release builds pass, with the prior
26/13 warnings; see [WORKING-STATE.md](../WORKING-STATE.md). Unsupported
deformation/animation and remaining writer policies stay explicit gaps.

The preceding AWE checkpoint is `e9b7d09` / unchanged Shared `2460226`: export-only
skin/morph defaults now feed the shared writer, preserve original row provenance
through triangle recovery and retain complete available bindings. Empty morph
targets retain authored timing. All 295 affected tests and both Release builds
pass, with the prior 26/13 warnings. Native admission remains strict; unadapted
producers and nonportable rest transforms still need application compatibility.
Shared `fb24416` separately supplies BMT's requested default-one emissive strength
and GLB round-trip/copy retention. `8832624` adds native linear intensity scaling,
verified by 49 admission tests, 16 GPU pixel cases and portable/native gallery
Release builds. The SDR viewport does not establish HDR/bloom/tone-mapping parity.
See [WORKING-STATE.md](../WORKING-STATE.md); no consumer pin moved.

The preceding increment is AWE `177cf7b` / unchanged Shared `2460226`: eligible
browser previews with extended skin bindings use Shared after an explicit
palette-specific four-slot adapter. Native and file output remain complete;
rigid/skinned morph placement, clip order and matrix-name errors preserve
browser compatibility. All 286 affected tests and portable/Windows GUI Release
builds pass; evidence is tracked in [WORKING-STATE.md](../WORKING-STATE.md).
At that checkpoint the application writer still served incomplete attributes,
now addressed above, unadapted producers and legacy rest-transform policies.
No Shared source or another application's pin changed.

The preceding export increment is AWE `aeada2b` / unchanged Shared `2460226`.
Supported damaged-triangle/empty-primitive recovery now feeds the shared writer,
retaining complete skin/morph attributes and original-index provenance. Standard
duplicate labels retain browser/CLI merging and ordering; generated native files
keep indexed clip identities and full bindings through a separate successful cache.
Ambiguous matrix labels retain their browser/CLI errors while native files use
Shared's indexed protocol. All 277 affected tests and both portable and Windows
GUI Release builds pass, with the prior 26/13 warnings. Exact source and evidence
are tracked in [WORKING-STATE.md](../WORKING-STATE.md).
Browser skin projection was still a writer gap at that checkpoint and is now
adapted above. Native validation, remaining migration gates and corpus/rendered
acceptance are unchanged.

The preceding Granny placement increment is AWE `7418641` / Shared `2460226`.
The shared scene pipeline now applies exact per-clip affine bases after TRS
sampling, retains quaternion interpolation, blends complete affine contributions
where required and round-trips the versioned `multitoolTransformBases` protocol.
Ordinary scenes retain their prior component blending. AWE retains raw GR2 model
placement, keeps native root channels separate from browser/CLI projection, and
defers historical export failures instead of blocking supported native playback.
Model placement flags and multi-root skeleton hints are deliberate fidelity
repairs. Equal singular placements need no inverse; unequal unsolvable corrections
remain explicit limitations. Eight new source-format cases and the updated static
placement case cover native and generated-file geometry, sparse/split tracks and
compatibility exports. Shared checks pass (105 Core, 141 Media); AWE `7418641`
passes all 255 affected tests and both Release builds, with its prior 26/13 warning
counts and zero errors or skips. Source verification and current files are in
[WORKING-STATE.md](../WORKING-STATE.md). New corpus/rendered acceptance
and remaining writer retirement are still outstanding.

The preceding Granny reader increment is AWE `28ce578` / unchanged Shared `21a4de7`.
Granny 1 and 2 retain original bone scale/shear, world transforms and inverse
binds for native preparation and generated native files. GR2 rigid-bone mesh
attachments retain their matching original inverse. Historical browser and CLI
output apply a separate projection with original/projected provenance. Previously
exportable singular original GR2 binds retain explicit compatibility export while
native admission reports their unresolved inverse. Model-placement shear and
root-track rebasing remain separately unsupported and recorded, not completed by
this bone-bind change.

All 240 affected tests and portable Release pass at that source/pin with 26
existing warnings and zero errors or skips. Windows GUI Release passes at the
same source/pin with 13 existing warnings and zero errors. Eight new cases use actual-layout
synthetic records and independent rest/animation points through production
readers, native preparation, browser/CLI and generated-file output. They also
cover stored-inverse tolerance and exported limitation provenance. Receipts are
`AweGrannyBind*` in the existing ignored output directory. New private-corpus and
rendered comparison remain acceptance gaps. Duplicate clip names and damaged
triangles were still writer gaps at that checkpoint; the current increment above
adopts supported cases. Broader interchange/application writer retirement remains open.

The preceding rest/implicit-scene increment is AWE `fac321b` / unchanged Shared `21a4de7`.
Generated prepared GUI exports now use the existing exact native rest-matrix
protocol for shear and singular transforms, including complete bindings and
matrix playback. Those files require a native matrix-aware consumer; ordinary
interchange is not completed. A separate successful-result cache preserves file
output across browser failures and cancellation. Missing explicit scenes now use
the legacy rigid source-node-order walk or skinned topological roots, preserving
first-visit semantics without changing native source hierarchy. Twelve new cases
verify independent world points, complete ten-influence playback, source/cache
retention, failure policy and canceling-shear legacy success. All 168 affected
tests and final portable Release pass, with 26 existing warnings and no errors or
skips. Windows GUI Release passes at the same source/pin with 13 existing warnings
and zero errors. Receipts are `AweRestScene*` in the existing
ignored output directory; no new desktop acceptance is claimed.

That checkpoint verified prepared documents, before the reader integration above.
The old corpus shear-export test proves its documented approximation, not exact
matrices; its historical evidence remains distinct from the new synthetic checks.

The preceding standard-key increment is AWE `ab823a2` / Shared `21a4de7`.
Shared `SceneKeyOrder` selects final original indices at each exact timestamp
under cancellation. AWE's export adapter uses it to merge repeated node/component
tracks and sort each component's paired time/value prefix. Values, source arrays,
clip durations and complete skin influences remain intact. Direct native source
admission and full-matrix keys remain unchanged; malformed standard times still
cannot enter full-influence file publication. The 53 focused Shared and 144 AWE
tests pass, including eleven new consumer cases across ordinary preview bytes,
document export and registered prepared export, independent native deformation,
unequal lengths, single keys and mixed matrix channels. Final portable Release
passes with 26 existing warnings and zero errors. Initial checks also passed;
two new analyzer warnings were corrected without weakening assertions.
Receipts are `SharedKeyOrder*` and `AweTransformExport*` in the existing ignored
output directory. Windows GUI Release passes at the same source/pin, with 13
existing warnings and zero errors. No new desktop or retained-browser visual
parity claim is made. Rest matrices, duplicate clip names, recovery geometry and
no-scene fallback remain open.

The preceding scene-union increment is AWE `75d9e97` / unchanged Shared `3820322`.
`AweExportSceneUnion` adapts the existing export policy before Shared validates
and writes the scene. The first depth-first visit selects each node's parent;
source indices, local transforms, complete skin bindings and animation targets
remain intact. Duplicate roots/edges do not duplicate geometry. Unused islands
stay outside the default export scene, and original scene labels/root lists and
changed child lists remain in versioned scene metadata. Native source adaptation
keeps separate scenes. Fourteen new cases include parent-first/child-first sky
inheritance, competing parents, shared meshes with separate placements, unchanged
source data, cancellation, empty unions and explicit omitted-joint refusal.
Cross-scene mesh/skeleton cases verify ten influences and matrix playback through
document export and the registered prepared GUI operation. All 133 affected
checks and the final portable Release build pass, with 26 existing warnings and
zero errors or skips. The initial build passed too; final changes remove new
analyzer findings without weakening tests. Windows GUI Release passes at the same
source/pin with 13 existing warnings and zero errors.
Receipts are `AweSceneUnion*` in the existing ignored output directory. No new
desktop or retained-browser visual parity claim is made. Rest matrices, repeated
TRS keys, recovery geometry and the no-scene fallback policy were separate work
at that checkpoint.

The preceding generated-GUI increment is AWE `17fe1d1` / unchanged Shared `3820322`.
`ModelPreviewPreparation.GetExportGlb` retains complete generated bindings without
borrowing the browser's reduced representation. It preserves GUI additive artwork
and material intent, exact original GLBs, ordinary cache reuse and native admission
without GLB preparation. Selected and deferred requests reach this method through
the existing registered operation. Extended bindings cache one separate successful
file representation, with serialized encoding, distinct counts and retry after
failure/cancellation. Seven new cases execute registered operations and compare
actual weight sets, five-/ten-influence deformation, matrix aliases, additive bytes,
source/cache retention and original-file publication. All 113 affected checks and
the portable Release build pass, with 26 existing warnings and no errors or skips.
Windows GUI Release passes at the same source/pin with 13 existing warnings and
zero errors; no new desktop claim is made.
Receipts are `AwePreparedExport*` in the existing ignored output directory.

This increment deliberately repairs a remaining fidelity failure: GUI and document
exports now reject a compatibility fallback that would discard extended bindings,
preserving previous files. The old browser representation is unchanged. Multiple
scene union, nonportable rest matrices, repeated keys and recovery geometry still
needed normalization at that checkpoint; unsupported combinations are not completed migration.

The preceding matrix-disk increment is AWE `6f8835e` / Shared `3820322`. The explicit
shared `InterchangeWithMatrixSidecar` mode preserves standard bind geometry and
complete matrix keys in embedded metadata, without weakening strict interchange
or admitting nonportable rest matrices. AWE's document/CLI export selects that
mode and retains its legacy aliases and shared additive-artwork preparation.
Document disk export also retains complete influences; the four-slot projection
applied only to Viewer intent at that checkpoint. Generated GUI exports still
published cached viewer bytes then; original direct GLBs remained exact.
Shared's 98 focused checks and AWE's 130 affected checks pass. AWE's final portable
Release build emits 26 existing warnings and zero errors. Five-/ten-influence
Granny 1/2 fixtures inspect every joint/weight set, inverse bind and native pose,
including animation driven by the final influence, and preserve the existing
browser-projection test. Matrix fixtures check ordinary bind geometry without
sidecars, complete reopened poses, additive pixels and source immutability.
The first consumer run passed 129/130; its new PNG test read an absent fallback
instead of the primary image. The correction retains all pixel assertions.
Windows GUI Release passes at the final source/pin with 13 existing warnings and
zero errors. Receipts are `SharedMatrixDisk*` and
`AweMatrixDisk*` in the existing ignored output directory. No new desktop claim
is made; remaining writer compatibility paths and broader migration stay open.

The preceding matrix-preview increment is AWE `ce232bb`, retaining Shared `0958895`.
Supported Granny matrix animation now uses the shared writer. A thin AWE metadata
adapter reuses exact node/accessor/standard-animation indices for the retained
viewer; native import validates both protocols without appending duplicate tracks
or copying key buffers twice. Matrix-only clips before mixed clips retain source
order. Blank names, raw-matrix child requirements and implicit morph `idle`
collisions preserve existing rejection. All 123 affected tests and AWE Release
pass at the final source/pin, with 26 existing warnings and zero errors. Windows
GUI Release also passes there with 13 existing warnings and zero errors. Tests
compare skin/joint poses through forward/backward/repeated samples, preserve
negative/equal/out-of-interval knots and disk output, and reject conflicting
metadata including durations differing below float precision. Existing legacy-only
reader tests still remove canonical metadata while retaining the real output's
binary accessors. At that checkpoint, the old matrix disk path and other compatibility cases remained;
the shared strict interchange default is unchanged. No new desktop or retained
browser-rendering parity is claimed for this metadata-processing increment.
Receipts are `AweMatrixExport*` beneath main's ignored
`TestOutput/archive-waveform-20260914/`.

The effect-export increment is AWE `8de7319` / Shared `0958895`. ASE, OMT and
Granny sky, billboard, flipbook and additive-material exports use the shared scene
writer. Shared prepares disk-only additive artwork, preserving original images,
authored mip chains and material bindings. AWE emits only the legacy presentation
aliases needed by its retained viewer; native import validates dual declarations.
Shared's 23 focused image/additive/mip checks pass. The final Shared build has 95
existing warnings and no errors. All 130 affected AWE tests pass at `7d60550`,
including sampled world/skin/effect poses, source metadata, malformed aliases and
existing export jobs. The first run's 12 failures were a new assertion comparing
raw source extras against the importer's metadata envelope; the corrected check
still verifies complete source extras. Final `8de7319` only records a narrow
S1244 suppression: duplicate protocol declarations require exact period equality,
not a measurement tolerance. Windows GUI Release at the final source/pin passes
with 13 existing warnings and zero errors. Actual `AweEffectExportModelsGui03`
passes: reviewed red/green/red captures, identical repeated viewport pixels, exact
occurrence picks 3/4/3, stopped/reset playback on departure, retained model/camera,
unchanged source and normal exit/restoration. Earlier GUI attempts failed the
helper's summary-label lookup; the final read records the owned peer's visible,
enabled state while preserving identity/source/hit assertions. No production fix
was needed. This remains scoped effect evidence, not complete renderer parity.
Matrix animation/rest matrices, extra skin influences,
multiple scenes and other documented compatibility cases retain the existing
writer; full retirement and broader corpus/platform release gates remain open.
Receipts are `SharedEffectExport*` and `AweEffectExport*` under main's ignored
`TestOutput/archive-waveform-20260914/`.

The ordinary GLB export increment is AWE `3ad5f84` / Shared `0891fcf`.
OMT and Granny scenes admitted for both the existing viewer and disk export now
use the shared graph writer. Hierarchy, repeated mesh placements, skins and
standard animation retain indexed identities. AWE's normal-smoothing copy is
removed; Shared owns the implementation and its scoped provenance. Compatibility
exceptions retain the existing writer rather than silently changing default-scene
visibility, extra-influence playback, coincident-key behavior or damaged-triangle
recovery. Shared Release and all 18 focused smoother/export tests pass. AWE Release
and all 92 affected checks pass, including exported world positions, skin
deformation, existing ASE/effects, prepared models and executable export jobs.
Shared has 95 existing warnings and AWE 26, with zero build errors and no new
diagnostics in the changed implementation/tests. The initial new skin assertion
was corrected to associate weights with joint indices rather than slot order.
Windows GUI Release passes at the same source/pin with 13 existing warnings and
zero errors. Complete writer retirement and private-corpus,
Linux/macOS and release acceptance remain open; no new desktop interaction is
claimed for this processing increment. Receipts are `SharedExportSmoothing*` and
`AweSharedExport*` beneath main's ignored `TestOutput/archive-waveform-20260914/`.

The shared native GLB increment is AWE `c3a8aa5` / Shared `8babd80`.
Shared now reads its own versioned presentation and matrix protocols, preserving
full affine rest/animated matrices, exact clip slots and associations, duplicate
names, channel-free flipbook clocks, complete material channels and source extras.
Tests compare poses through two export/import cycles and cover malformed identity,
scope, revision, budget and cancellation behavior. All 115 affected shared cases
pass at `36362ca`; final `8babd80` changes only a test constant allocation and
builds with 95 existing diagnostics and zero errors. AWE's thumbnail recipe is
v9. Final `SharedNativeGlbAweBuild02` passes with 26 existing warnings and zero
errors; `SharedNativeGlbAweTests02` passes all 47 affected consumer cases.
`SharedNativeGlbGuiBuild01` passes with 13 existing warnings and zero errors.
Actual `SharedNativeGlbModelsGui02` passes: inspected red/green/red captures have
identical repeated viewport pixels, and exact posed-triangle picks return
occurrences 3/4/3 with matching source despite equal display names. Navigation
deactivates playback and retains model/camera, source bytes remain unchanged,
normal exit is zero and restoration reports no errors. Gui01's foreground-only
capture failure remains recorded; Gui02 uses exact-owned read-only WGC capture,
retaining focus checks for mouse actions. Legacy writer retirement, broader
rendering/corpus parity and other applications' adoption remain outstanding.

The legacy GLB import increment is AWE `d1c5a61`, retaining Shared `2cdca43`.
AWE's source extras now restore sky, axial/spherical billboards, flipbook groups,
additive materials and version-one matrix animation through the existing shared
scene and renderer. Exact source bytes, standard animation indices, complete
affine values and endpoint policies survive; additional matrix decoding is capped
at 128 MiB. The model thumbnail recipe advances to v8. Shared's separate
`multitool*` protocol import was still pending at this checkpoint; the increment
above implements it. Retirement of the legacy writer remains open.
`LegacyGlbAweBuild03` passes with 26 existing warnings and zero errors;
`LegacyGlbAweTests02` passes all 69 affected import, presentation, matrix,
malformed-input, ownership and cancellation checks. Initial fixture failures
were corrected by unique armature names required by the pinned legacy writer;
animation data and assertions remain unchanged. `LegacyGlbGuiBuild01` passes at
the same source and pin with 13 existing warnings and zero errors. Actual
`LegacyGlbModelsGui03` shows red/green/red at 0.25/0.75/0.25 seconds with identical
repeated viewport pixels and exact distinct node/occurrence 3 and 4 hits despite
equal display names. Source hash and camera are retained; normal exit is zero.
The whole GUI helper remains failed after foreground ownership changed during
the third capture: captured pixels were reviewed offline, but the final repeated
inspection click was not executed. Gui01/02 retain helper-only failures.

The bounded archive increment is AWE `ee340bd` with Shared pin `2cdca43`.
The legacy `archive` command now calls registered `archive.extract`; the adapter
uses existing shared ordered execution, staged publication and file ranges.
Cabinet readers return independent owned sequential streams with one compressed
block and bounded decoded reads, and OMT extraction reads its directory and
requested ranges. Browser thumbnails, preview materialization and exports consume
the same cabinet decoder. Legacy overwrite/last-name-wins behavior stays separate
from browser collision-renaming/no-overwrite behavior. Directory/name/Wave suffix,
ordering, counts, failure codes and independent cancellation remain. Complete
outputs survive later failure, and incomplete replacements never publish.
Portable checks at `c23e36e` pass 84 cases with one explicit corpus sweep not
requested; final `ee340bd` passes the 24 affected decoder/CLI cases and builds with
26 existing warnings. Final Windows `CabinetStreamingGuiBuild02` passes with 13
existing warnings and zero errors. Actual `CabinetStreamingGui02` passes with
inspected fresh compressed thumbnails/image preview, exact prepared audio and
advancing native playback, three hash-matched checked exports, source retirement
and normal clean exit. The first helper run stopped before workflow checks on
window activation; its receipt remains and the owned-window restore was corrected.
The small synthetic GUI case establishes consumer compatibility and ownership;
full corpus, concurrent large-input cancellation and release gates remain separate.
Multi-volume payloads remain explicitly unsupported.

The authored-mip increment is Shared `2cdca43` / AWE `096bf54` (portable
checks at `cb8875d`; the followup forwards the same token in Windows capture).
Granny Raw/S3TC levels now reach immutable shared scene images, native upload and
GLB DDS alternatives with exact PNG fallbacks. Partial authored chains stay partial;
color/data views share their authored pixels and one native resource. Existing
base PNG extraction and nonmipped atlas defaults remain. Preview, export and
capture cancellation reach embedded decoding; the thumbnail recipe invalidates
previous appearances. Core 32, Media 46 and native 34 focused checks pass. AWE
passes 25 checks with three existing explicit corpus-loader skips. Seven analytic
GPU cases pass with completed fences, normal process exit and zero retained leases.
Final Windows `AuthoredMipGuiBuild02` passes with 13 existing warnings and
zero errors. Actual `AuthoredMipModelsGui01` and screenshot inspection pass on
that payload: the authored purple mip is visible, exact request/selection/camera
survive Settings, and normal shutdown leaves zero graphics leases with no owner
cleanup failures. This is decoded
mip preservation with synthetic reflected-reader and GPU evidence; original block
compression and a verified private multi-mip Granny fixture remain outstanding.
The [current work record](../WORKING-STATE.md) identifies exact checkouts and files.

The completed specular-color increment is Shared `60772b5` / AWE `d1d489d`;
its verified Windows payload is `14a53cc` (the followup changes only a test
assertion). The existing normalized material, GLB import/export and native renderer
now retain authored RGB factors and independent color/strength textures, UV sets
and samplers. Core 58, Media 74, native 46 and AWE eight focused checks pass.
Fourteen analytic GPU cases and the Release builds pass. Actual
`SpecularColorModelsGui03` and visual inspection show the colored native surface,
retained selection/camera through Settings and clean retirement. The first two
captures were inconclusive because the synthetic surface matched the background;
a node rotation toward the light makes the same material visible. Game-specific
lighting policies, compressed DDS/block adapters and remaining AWE gates stay open. See the
[exact sources, fixes and acceptance scope](../WORKING-STATE.md).

The completed Scenes/Gen4 summary increment is AWE `892527e` / Shared `2c040e6`.
Portable adapters reuse each map's domain; the shared native view displays bounded
plain text missing-art lines and localized facts. Existing picking and the Gen4
colored legend are retained; the unused application fact builder is removed.
Twenty-two Core and sixteen AWE checks, Release builds and actual
`ScenesSummaryGui02`/`Gen4SummaryGui01` interaction and visual inspection pass.
Scope is one synthetic generation-3 scene and the existing sbhappy Gen4 level;
other summary branches have portable coverage. Source/selection clearing,
language changes, inspector collapse and retained zoom/picking pass. Its subsequent material-fidelity work is recorded above; see the
[active files and acceptance scope](../WORKING-STATE.md).

The preceding Textures detail increment is AWE `c8db7ce` / unchanged Shared `44751df`.
It adopts the shared details view through a portable adapter, retaining source
ownership during decoding. Eleven checks, both builds and actual loose alpha-TGA
interaction/visual inspection pass, including live localization, image control
retention and source clearing. OMT facts have portable coverage only; see the
[files and exact acceptance scope](../WORKING-STATE.md).

The completed Audio details increment is AWE `6d4e5cb` / Shared `44751df`. Shared's
`DocumentSection` and native structured view retain named metadata groups within
the existing aggregate row budget. AWE's `AudioDetailsPresentation` replaces local
fact controls while retaining loops, cue labels, credits, notes and exact source
occurrences. Raw metadata remains invariant; display expressions localize without
replacing playback. Unknown duration is explicit while valid zero is retained.
The locked Core build and 19 checks pass. Final AWE portable build/tests at
`6d4e5cb` pass: 26 existing warnings, zero errors and 25 checks without skips.
That commit changes only a test array; the GUI payload remains `cb99206`, whose
build passes with 13 existing warnings and zero errors. Actual `AudioDetailsGui02`
and visual inspection verify sections, raw metadata, cue names, live pseudo
localization including later-realized content, retained source/selection/control
identities, playback through Details/Export and inspector collapse, and Settings
stop/reset. The helper receipt retains a failure from expecting zero rows after
refresh; manual review of saved UIA data verifies the retained empty-state title
and absence of old properties/sections. The application exits with code zero; all prepared files and
directories are removed. The subsequent Textures adoption is recorded above;
broader fidelity, operations and release gates stay open.

The completed bounded Audio increment is AWE `058e209` / Shared `30720e6`. AWE's registered
`AudioPreviewOperation` and `AudioPreviewSelection` retain exact prepared source
bytes and metadata; `AudioTab` reuses the original file across loop toggles.
`WaveLoopRenderer.WriteAsync` uses bounded reads and sequential output. Shared's
`PreparedMediaFile` producer enforces length/cancellation and cleanup, while file
leases retain selections through native playback and independent waveform reads.
The existing byte-returning loop API remains; this change targets Audio playback.

Shared's Release build and 40 focused checks pass at `30720e6`. The initial AWE
run at `cf80ce6` had 56 passes, six new test-fake failures and three explicit skips.
The test-only correction at `b2c94ac` leaves production unchanged; its portable
build passes with 26 existing warnings and zero errors, and 62 checks pass with
three existing explicit skips. `058e209` only removes two unnecessary GUI null
annotations; final `AudioBoundedGuiBuild02` passes with 13 existing warnings,
zero errors and no new diagnostics. `AudioPreviewGui03` passes on the final build:
original/306-second loop playback and seeking, unchanged original bytes through
loop toggles, derived-file retirement, Settings stop/reset with retained controls,
and source refresh to a distinct stereo sound. Exit is zero and all three observed
prepared files/directories are removed. This is scoped UIA/file-lifetime evidence;
waveform pixels were not reviewed. Next are remaining AWE details/localization,
fidelity and operations; broader migration and release gates remain open.

The preceding mip-filtering batch is AWE `b9a4401` / Shared `39ffb34`. Shared preserves
all four authored glTF mip minification modes and independent magnification.
Bounded, cancellable RGBA generation weights odd edges and filters sRGB color in
linear light, with linear data/alpha. Color/data uses share the CPU base but retain
separate lower chains within native budgets. Existing `Automatic`, `Nearest` and
`Linear` remain at mip 0, preserving AWE's atlas behavior. Original compressed DDS
mip adapters, colored specular and game extensions remain open.

Sixteen Core checks pass at `48ae646`; 82 Media and 39 native checks pass at
`b8f94d1`. Nine initial Media failures were malformed new PNG fixtures and pass
after encoder correction. At the built `b8f94d1` Gallery, `MaterialMipPixels01`
passes 18 GPU cases with distinct fractional-LOD colors, and
`MaterialMipUvRegression01` passes 19 previous UV cases. That build has five
existing warnings and two new warnings, fixed by the private type/static-helper
cleanup in `39ffb34`. Final AWE `MaterialMipGuiBuild01` passes at `b9a4401` /
`39ffb34` with 39 existing warnings and zero errors. The portable AWE build passes
with 26 existing warnings and zero errors; its five GLB preparation tests pass.
`MaterialMipModelsGui01` passes actual Models presentation, cached thumbnails,
mode/search and camera retention, Settings stop/reset and return, and preference
restoration. The inspected window shows the filtered surface and native controls.
Exit is zero, graphics leases return to zero and owner cleanup has no failures.
Broader rendering and release acceptance remain open.

The preceding material-coordinate batch is AWE `895b227` / Shared `9ede5ed`.
Shared preserves consecutive additional UV sets and each of the six material
bindings through GLB import/export and native rendering. Missing selected sets
are rejected; authored tangents remain intact without new tangent generation.
Twenty-five Core checks pass at `84b6694`; 63 Media and 39 native checks pass at
`9ede5ed`. The Gallery Release build and 19 GPU capture expectations pass,
including independent slot selection and mixed base-UV0/emissive-UV2 sampling,
with zero retained leases and exit zero. The first Media run's seven failures
were a malformed new PNG fixture, corrected using `PngExporter`. Native vertex
storage increases from 72 to 112 bytes per vertex in each pose bank within existing budgets.
The Gallery and actual AWE Windows Release builds pass with five and 39 existing
warnings respectively, zero errors and no changed-file diagnostic. The portable
AWE build passes with 26 existing warnings and zero errors, and its five GLB
preparation tests pass. `MaterialUvModelsGui02` passes actual Models presentation,
thumbnail generation, mode/search and camera retention, Settings stop/reset,
preference restoration and zero-exit shutdown with no graphics leases or cleanup
failures remaining. Its inspected capture shows the mixed-UV surface. GUI01's
default camera viewed the back of the single-sided fixture; GUI02 selects the
existing Back view on the same source and binary. Broader game adapters, rendering
and release acceptance remain open.

The preceding OMT metadata batch is AWE `6c41fc1` / Shared `9376195`.
Models discovery/container expansion and the `omt` CLI now reuse the existing
stream directory reader; the CLI reads only eight additional bytes for the
version. Ten focused checks pass without skips. Portable and GUI builds pass
with 26 and 13 existing warnings respectively, zero errors and no diagnostic in
the changed files. `OmtMetadataCli01` compares the actual built CLI with the
preceding `59d7bfa` build: all 100 retail Jimmy archives return zero with identical
stdout/stderr, retaining 2,155 shapes, 2,183 materials, 1,614 canvases and 875 waves.
`OmtMetadataGui02` passes actual Models interaction and exits zero: `doors.omt`
lists 15 shapes, expands and selects `door` / chunk 0 with the native viewport,
camera/capture controls and inspector identity available. The inspected capture
shows the textured door and readable controls; preferences are restored.
Remaining full-payload decoding, native-viewer fidelity and operations stay on
the AWE checklist; the single timing observation is not a benchmark.

The preceding dialogue-audio batch is AWE `59d7bfa` / Shared `9376195`.
Discovery uses a reused 64 KiB hash buffer. GUI and CLI share the registered
preparation/export operation and Shared's existing verified staged writer;
Scripts waveform cursors read the owned preview snapshot. Legacy `ReadAudio`
still materializes bytes but has no production callers.
Thirty-eight Shared checks pass at `97f6f4b`; 21 AWE checks pass at `41f9b3e` /
`9376195`, including unchanged 99-table LCP coverage/hashes and bounded 4 MiB
voice-discovery allocation. Later changes only rename a test type and adapt CLI
cleanup. Final `DialogueStreamGuiBuild01` passes with 13 existing warnings and
zero errors. `DialogueStreamingGui01/02` pass Scripts automation/lifecycle checks:
voice match, reported waveform readiness, seeking/native clock, Settings stop/reset,
retained preview/selection and refresh retirement; both exit zero.
`DialogueStreamCli01` exports the verified BM_Front row-1 voice (98,720 bytes,
original SHA-256), then refuses overwrite with exit 1 and unchanged output.
`DialogueStreamingGui05` passes the scoped lifecycle checks and exits zero on the
same build. Inspected GUI04/05 captures show native Settings, the matched mono
waveform, seek marker, timestamps and rounded transport below the waveform.
Ordinary mouse input restored captures after 1,181 seconds of desktop inactivity
against a 300-second display timeout; no application rendering patch was needed.
GUI04's remaining helper failure was an offscreen read-only status lookup; input
actions still require visible owned controls. The Scripts visual gap is closed
in GUI05's `visual-review.json`. Broader dialogue, scene fidelity, TB4, platform
and release gates remain open.

The preceding selector-caption batch is AWE `0ad2ed3` / Shared `90fbeca`.
Shared `ComboBoxCaption` and `LocalizationController.BindChoice` serve Settings,
scene map/camera choices and AWE's Levels story choices. They retain the original
caption element when native ComboBox moves it into the closed display.
Locked Windows Release build `NativeChoiceGuiBuild02` passes with 39 existing
warnings and zero errors. `NativeChoiceLevelsGui07` passes at those exact commits:
inspected map/scene screenshots show localized closed 2D/3D and Orbit captions,
popup choices are localized, and selection identities, map properties/scroll,
focus and source retirement remain correct. Exit is zero with no graphics leases
or window failures. The earlier GUI05 screenshot caught the real camera-caption
defect; other failed helper probes do not establish application failures.
Continue the existing AWE Levels/domain/operation checklist; broader rendering,
TB4 and release readiness remain open.

The preceding map-inspector increment is AWE `7cd6d83` / Shared `99ec7ec`.
`MapInspectionPanel` now uses one retained `StructuredDetailsView` with virtualized
property rows inside a fixed 160-DIP inspector. `MapPreviewControl` retains source
cancellation, activation and disposal; game providers and selection ownership are
unchanged. The portable adapter preserves exact target/domain identity and copied
raw properties. Caption refresh for the same occurrence retains native containers
and scrolling. Twenty-six focused `MapInspectionDetails`,
`ScenePlanMapPresentation` and `MapFocusCamera` checks pass at Shared `0372418`;
The final pin adds an empty-state guard and private collection-type cleanup.
Windows Release build `MapDetailsGuiBuild02` and actual Levels interaction
`MapDetailsLevelsGui03` pass at the final commits: localized properties retain
native rows and a 34-pixel scroll offset, 2D/3D selection/focus survive navigation,
and recomposition clears stale targets. The inspected window screenshot shows the
native untextured map, highlight and bounded rounded inspector. Clean shutdown
releases graphics/window owners and the original language is restored. Its screenshot
identified the closed 2D/3D caption defect addressed by the current selector batch.
Complete maps, rendering fidelity and TB4 remain open.

The preceding Models details increment is AWE `d2282be` / Shared `339bfeb`.
AWE adopts the native `StructuredDetailsView` through the portable
`ModelDetailsPresentation` adapter, retaining model facts, selected animation and
verified registration evidence. Animation and collision options remain beside the
workflow. Shared `CharacterLabel` supplies verified native-ID fallbacks without
invented names; tile labels and detail notes use live localization. Fourteen Shared
and 27 affected AWE checks pass. The final Windows Release build and actual Models
interaction pass at `d2282be`: the native inspector retains its instance, source
facts and raw actor identifier while captions switch to pseudo-localization.
Selection/camera survive mode, search and Settings navigation; leaving stops/resets
animation, and shutdown releases graphics/window owners. Original language, mode
and query are restored. `ModelDetailsGuiBuild02` reports 13 existing warnings,
zero errors; `ModelDetailsFinalGui01` passes at the final committed payload.
Broader character/equipment integration and full TB4 remain open; other consumer
pins have not advanced.

The preceding portrait increment is AWE `c361318` / Shared `c333181`. Verified
Jimmy/Cindy idle registrations and authored facial anatomy feed the existing native
thumbnail/cache implementation. The initial candidate passed interaction checks
but failed cached-pixel crop acceptance. The correction measures indexed geometry
in the camera orientation and frames the face/head and shoulders; long hair remains
rendered without determining the crop. Twenty-eight Shared and seven affected AWE
checks pass. The Windows build and actual Models interaction pass for both fixtures;
new 96x96 cache pixels show readable face/upper-body portraits. Source selection,
camera, original mode/query and clean shutdown are retained. Broader actor,
equipment and TB4 coverage remain open; other consumer pins have not advanced.
Exact checkpoints and the initial failure are recorded in [WORKING-STATE.md](../WORKING-STATE.md).

The previous batch is AWE `fc21418` / Shared `90c7028`: Models and the Granny/native
capture CLI accept explicit same-generation Granny 1 clips through validated
authored identities. The shared evaluator retains absolute source controls,
model skin/hierarchy and source provenance. Shared normal preparation repairs
Cindy's missing direction from incident geometry without weakening scene validation.
Twenty-one Shared geometry tests and 36 affected AWE binding/corpus/adapter checks
pass at `cb478e2` / `90c7028`. GUI-only warning cleanup `fc21418` passes the Windows
build and actual Cindy playback, mode/search retention and Settings stop/reset.
Shutdown releases graphics/window owners; native Jimmy/Cindy captures show textured
poses. Broader idle selection, equipment bindings, TB4 portraits and exact
runtime interpolation remain open. Current files, checkpoints and the initial
119-pass/two-failure result are recorded in [WORKING-STATE.md](../WORKING-STATE.md).

The previous batch is AWE `52e15df` / Shared `9a59461`: Models GUI and Granny CLI
texture exports now use one registered operation and the shared staged PNG writer.
GUI progress, cancellation and partial failures use the existing model job owner;
CLI naming, skipped-slot counts and per-source failure scope remain. Five Shared
PNG and 26 AWE operation/CLI checks pass; the final test-only warning cleanup
passes its four affected tests. The Windows Release build and actual GR2 texture
export pass with source-relative naming, 256×256 output, retained selection/camera
and clean source/window retirement. Native actor fidelity remains outstanding.

The previous batch is AWE `653d2e1` / Shared `a4c7099`. Selected/batch model exports
and existing model CLI commands invoke one registered operation and Shared's
atomic publisher; the GUI uses the shared export job presenter. Actual selected
and batch GUI exports preserve direct GLB bytes, selection/camera and normal
shutdown. Shared exporter, AWE operation/Granny corpus and existing CLI regressions
pass at the recorded source boundaries. Granny 1 self-contained animation now
uses explicit object-reference tables. The earlier `3958872` experiment's
24-pass/one-failure result remains recorded; its invalid automatic idle binding
is removed. Explicit cross-file binding is implemented in the latest batch;
automatic portrait binding and the other AWE gates remain unfinished. Current files and
exact checkpoints are in
[WORKING-STATE.md](../WORKING-STATE.md).

The previous accepted batch is Shared `bd40618` / AWE `aaeec55`: shared native scene warnings
and bounded thumbnail metadata are integrated in AWE Models. Unsupported Granny
textures are identified without disabling usable geometry/animation, including
when persistent thumbnail pixels already exist. Fifteen shared and 19 application
tests pass; one explicit corpus test is skipped. Shared `818743e` corrects the
existing synchronous thumbnail-retirement wait; AWE `639a893` pins it. Its final
Windows build and actual Granny interaction pass: native and previously cached
thumbnail warnings are accessible, mode/search retain selection/camera, Settings
stops/resets playback, and shutdown releases window owners without failures.
Window-pixel and texture-fidelity acceptance remain separate.
Missing decoding and verified idle/face bindings remain open. Other consumers
retain their pins; exact active files and results are in WORKING-STATE.md.

The preceding companion-identity batch is Shared `db6daf7` / AWE `6984afa`. Shared
fingerprints exact decoder reads; AWE uses it for primary models, ASE donors,
Granny animation and texture companions before native thumbnail cache lookup.
Twenty-five shared tests and five application invalidation checks pass, plus the
Windows Release build and actual Granny gallery/cache interaction. Independent
model thumbnails retain the inspector's installed texture lookup. Pixel inspection
also confirms an existing fidelity gap: Biologist's proprietary Granny Encoding 3
art is unsupported and both presentations remain white. It is not a textured or
idle portrait pass. The ASE extractor's reversed tag association is corrected
with three passing tests; generated game tables and idle semantics are unchanged.
Exact source/results and remaining work are in WORKING-STATE.md.

The preceding Models thumbnail batch is committed at Shared `5e770f7` / AWE
`2db1718`. Shared owns reusable native capture/cache production and explicit
portrait framing; AWE Models adopts shared List/Thumbnail/search controls and
extracts its game-specific preparation from the pane. Selected preview identity
survives visibility changes. GLB uses persistent same-read content identity;
companion-dependent formats currently use bounded session caching. Eleven framing
and five AWE preparation checks pass, along with the final Windows Release build
and actual gallery mode/search/preview-retention checks. Settings stops and resets
animation; the application closes normally. A uniquely identified native cached
thumbnail was visually inspected. This supplies full-model base/rest thumbnails, not verified idle
actor portraits. Face/idle/equipment adapters and complete persistent identities
remain open. WORKING-STATE.md identifies the current files and exact evidence.

The preceding native map/focus batch is implemented at Shared `898808e`, with the
test-fixture correction at `318c759` and 27 passing focused Core checks. AWE
`b613b05` adopts it only for native OMT/GAM Levels; its adapter supplies the explicit
scene X/Z plane while Shared retains original placement/domain identities, map
picking, selection and camera transfer. The map is untextured and distinguishes
projected geometry from degenerate bounds; texture alpha and 3D occlusion are not
claimed. Entering the map stops animation, and focus exchange retains camera
height, offset, basis and lens. The subsequent map-control namespace correction
is Shared `74f0627`, pinned by AWE `76a3146`. Its Windows Release build and both
AWE coordinate tests pass. Actual map switching, zoom, keyboard pan, camera focus,
exact occurrence transfer and layer-recomposition retirement pass. Window visual
acceptance and broader world/history cases remain open. WORKING-STATE.md records
the current files and acceptance step.

The preceding GLB batch feeds AWE Models and capture from Shared's complete imported
scene, preserving original bytes for export. Shared owns GLB parsing, authored
morph defaults and explicit metallic-roughness/emissive rendering; AWE owns the
source/capture recipe and its capability decision. The scoped portable and GPU
checks pass. Actual AWE Windows interaction now passes default-scene selection,
animation playback/loop/seek and stop-on-navigation with exact camera retention.
An importer duration omission found in that check is fixed and regression-tested.
Window visual acceptance remains open: even Settings captures contain only a black
initial WGC frame, including across a two-second pane transition. WORKING-STATE.md
records the exact commits and the pending environment/visual check. Additional
UVs were a gap at that checkpoint; the current batch above adds shared support.
Mip filtering was also a gap at that checkpoint; the current batch above adds
the glTF sampler modes. Subsequent increments add colored specular and authored
decoded mip preservation; compressed block retention and unsupported extensions remain gaps; this does not finish native rendering or
AWE's migration.

The preceding structured-details batch moves AWE Scripts properties, references and
decoded text into Shared's native virtualized `StructuredDetailsView`. AWE retains
catalog parsing, exact source/row identity, JumpTo/Back and dialogue resolution;
its existing native player occupies the shared content slot. The former local
detail controls are removed. WORKING-STATE.md records the exact committed pins,
focused checks and remaining acceptance. Record trees, hex views, character
presentation and other consumer adoption remain separate unfinished components.

Native copied capture commands are implemented at Shared `827bd1f` / AWE `45fde23`.
The shared capture dropdown and focused-viewport P binding supply complete native
state; AWE retains source options and replays `--view-state` without web fallback.
The copy-menu check preserves paused state and clipboard text after normal closure.
After correcting offscreen alpha handling, CLI output exactly matches all 553×439
pixels from the retained orthographic, wireframe animated ASE view. The batch has
88 passing focused tests; WORKING-STATE.md records exact test/GUI/replay revisions
and the final build, with broader keyboard, source-option and fidelity gates open.

Live native image capture is shared and adopted at Shared `8464d6c` / AWE `9719531`.
The native preview's Save image command captures the existing displayed buffer,
uses the window-owned stock picker, and drains cancellation/output work on shutdown.
AWE's image writer and native CLI capture delegate to the shared PNG implementation.
The final actual-GUI pass saves filled/wireframe/playing images, retains paused
source/camera/time and physical dimensions, creates no canceled output, stops/resets
playback on navigation, and exits normally. All 31 focused tests and portable/Windows
builds pass. Copied camera commands are recorded above; richer maps/portraits, broader fidelity and
release checks remain open; ImageSharp's internal IDAT buffering remains a memory
limitation. See WORKING-STATE.md for exact files and bounded evidence locations.

Native offscreen capture (Shared `af8e2c5`, AWE `5fa7300`) replaces the WebView renderer for
admitted AWE `capture` inputs, with `--renderer auto` fallback. `CaptureAweCli2` matches the
web captures on a door, animated and posed Granny model and Level1; see WORKING-STATE.md.
The capture repair batch (Shared `7202556`, AWE `cf685ed`) retains failed GPU/source
cleanup, adds capture-specific bounds/rest framing and simultaneous-clip admission,
and restricts automatic fallback to pre-render admission. It passes 53 focused
tests, portable/Windows builds, three real native captures and output-failure
handling without a second renderer. Full framing/mixing and GPU failure-path
acceptance remain open; see WORKING-STATE.md. Retiring browser callers requires
parity for existing supported workflows beyond the sampled corpus. Richer BMT
rendering remains in scope and becomes an AWE gate only where AWE requires it.

Native wireframe is shared and adopted by AWE at Shared `fd2b5d3` / AWE `a57e112`.
The existing preview header hosts the retained, localized toggle; cached pipelines
preserve material/depth behavior and expose all triangle edges, following BMT's
rasterization reference and AWE's existing wireframe behavior. All 64 focused
native tests, 11 GPU cases and three live-trace tests pass. The actual Release
GUI preserves source/camera/animation across fill changes, stops playback on
navigation, retires source controls on refresh, and closes normally.

Shared `9934e1f` / AWE `b9d811a` add simultaneous weighted capture clips through
the existing pose/normal pipeline and preserve source-specific capture bounds.
All 159 focused tests pass, plus portable/Windows builds and eight actual native/
web captures: a two-clip GR2 at one/three seconds, animated ASE and a textured OMT
door. Measured subject bounds agree within one pixel; all images were inspected.
Conflicting matrix/TRS ownership remains an explicit pre-render fallback.
Full framing parity, maps, portraits and remaining renderer
work stay open; see WORKING-STATE.md for active checkouts and limits.

[Shared owned exports and AWE Textures](owned-export-jobs-20260914.md) pass their
scoped integration check at AWE `e3a6049` / Shared `b5e4135`. Selected, shown,
filtered-all and malformed exports retain expected pixels and browser state.
Audio, Grids, Scenes and Canvas now share their respective GUI/CLI export
operations and shared job ownership. The local export runner is removed.
The following batch also shares Scripts/GAM processing and replaces complete-file
audio metadata/export buffers with bounded readers and the shared staged writer.
The native-material batch now extracts Bethesda's guarded tangent-space mapping
into Shared, adds linear normal/occlusion views, and adopts opaque/cutout/blended
ASE materials in AWE's existing native presenter. Shared `4fdf89c` passes the 52
retained pixel cases plus six material cases; its unchanged C# policies/layout pass
157 tests at `097a31b`. AWE `f3cba6f` builds in Release, passes 693 tests (191 corpus
skips), and actually renders a parsed overlapping-alpha ASE in its native pane.
Normal close releases source and graphics ownership. The previous Scripts analyzer
follow-up is included; the GUI retains its prior 17 warnings. AWE `85a29fb`, with
the same Shared pin, now admits representable unlit ASE morph clips with explicit
playback intervals, shared native clip/transport controls and stable source order
for equal-time poses. Its portable suite passes 698 tests (191 corpus skips).
The test-only invariant-formatting follow-up `8c5c9a2` builds the Release GUI with
16 warnings and no errors; its portable rerun confirms 698 passes and 191 corpus
skips. Native run
`AweNativeAnimation4` at that commit renders a parsed three-pose ASE: paused seeks
to 0.5/1.5/repeated 0.5 seconds pass with visually checked captures; play, pause,
stop and loop work, and navigation stops/resets playback while retaining request 1.
Normal exit releases the source and all graphics leases with no window failures.
The camera batch extracts Bethesda's motion into existing Core/native ownership:
orbit/fly/walk, jump, independent speeds, real collision-provider queries, named
views, projections and framing. AWE supplies its bounds-scaled standalone-model
units and actual posed-geometry ground/ceiling policy; authored wall collision
remains an explicit adapter capability. Shared `bae6a38` passes 724 Core tests
(six skips), and AWE `b792cc0` / Shared `59cb5c0` passes its Release builds and
698 portable tests (191 corpus skips). The viewport accessibility follow-up is
Shared `ecacae7`, adopted by AWE `c0db6ba`; its Release GUI passes with 43
warnings and zero errors. Actual native camera run `AweNativeCamera6` passes
projection/presets/framing, animation continuity, keyboard fly, authored-ground
seating, jump/landing and cancellation of held movement across navigation.
Detailed current interaction results are recorded in the active-work file below.
AWE `cd3e8f1` / Shared `7e436d3` extends the same native presenter to Granny 1/2,
including complete influences, scale/shear matrices and explicit clip selection.
The portable suite passes 721 tests (191 corpus skips); Release GUI passes with
19 warnings and no errors. Actual Jimmy own-animation and biologist explicit-clip
runs pass seeking, playback, navigation reset and normal retirement. Existing CLI
exports retain hierarchy, geometry, materials and TRS animation; Granny 1's omitted
scale/shear tracks now use its existing matrix-animation extras. Jimmy renders
textured; the biologist's unavailable texture decoder remains a gap. Higher-degree
varying Granny 1 scale curves remain unsupported, and degree interpretation is
inferred rather than independently engine-verified. Other consumers are unchanged.
The next Shared increment (`1337518`) retains authored morph normal/tangent deltas,
prepares complete skin-deformed bases in the existing sample owner, and uploads
those exact vectors to the native renderer. Shared glTF output retains the same
authored direction channels. Core/Media/native tests pass (746/432/157, with six
Core and one Media skip). RTX 4080 captures pass 52 retained cases plus 18 material
frames, including five influences and exact pixel restoration after reseeking.
AWE `d68fc84` adopts this revision; its 721 portable tests pass (191 corpus skips).
Release portable/GUI builds pass (46/19 warnings, zero errors), and the actual
Jimmy native playback/seek/navigation/closure check passes on the built consumer.
This shared capability does not complete additional game material adapters,
metallic/specular lighting or game-specific skin-normal and DQS policies.
Shared `a1aa1cb` additionally owns the actual native presenter and four-row preview
composition; AWE's controller is now a thin admission adapter. AWE `c0f80d3` uses
the shared composition and admits OMT shapes through the same normalized path.
Its 733 portable tests and Release GUI build pass; the actual textured OMT door
passes inspection/source retirement, and Jimmy retains animation/seek/navigation
behavior. The subsequent Levels batch uses the same shared presenter/composition,
source leases and camera state through layer recomposition. Shared `7d254e0` /
AWE `5e8dcff` passes its Release GUI build and actual static-world picking,
camera retention, navigation, refresh and retirement. The portable implementation
passes 755 tests with 191 corpus skips. Default sky/entity scenes retain the
populated legacy fallback; existing native Jimmy animation still passes. Current
`f81cfd1` corrects label encoding and comments only and awaits the next build.
The following batch, Shared `a1f1100` / AWE runtime `9545c53`, adds bounded typed
sky/billboard presentation, matched geometric picking and framing/collision
exclusions. The native sky pass uses BMT's depth and orthographic-background policy
while AWE's authored sky shape, billboard axes and camera roll remain explicit.
Shared glTF retains namespaced metadata; AWE CLI export routing remains unchanged.
Focused Core/Media/native checks pass, as do 108 selected AWE tests (eight explicit
cases not run) and the Release GUI build. Actual Level1 with default sky/entities
passes native presentation, camera retention, picking, refresh and retirement.
That checkpoint's AWE `d672f77` only changed one test assertion.
Shared `07bd3d3` / AWE `d987171` adds complete flipbook groups on the existing
native scene clock, matching visible-frame inspection and explicit export metadata.
The actual Negatron `level1_a` scenario passes pause, seek/reseek, play, navigation
reset and normal source/graphics retirement. It exposed authored NaN corner normals;
AWE now falls back to valid authored polygon directions and retains repair indices
in shared primitive metadata. The legacy game-specific GLB writer does not yet
retain that repair metadata. Focused portable checks and the Release GUI build pass.
Shared `eb7701a` / AWE `b60c04c` adds BMT's orange selection outline, measured
from the actual posed placement, optional enclosing-object hit priority, and the
shared source-bound inspection/history panel in Models and Levels. The Release
GUI build and both actual application workflows pass: cycling, Back/Clear, empty
click retention, stable viewport size, animated selection/seek continuity and
normal source/graphics retirement. The focused Core inspection suite passes 81
tests at the preceding identical geometry/picking runtime `e7750d7`; final edits
affect metadata presentation, provenance and test cancellation arguments.
Shared `278e88b5` / AWE `d253b093` adds native v8 admission of AWE `Add`
materials: RGB uses SrcAlpha/One and alpha uses One/One, both with Add. The
separate additive pass follows ordinary transparency, tests depth and does not
write depth. BMT remains the rendering reference; its arbitrary NIF blend factors
and Max alpha policy are not claimed equivalent. Focused Core/native/Media tests
pass (7/45/66), and 49 selected AWE tests pass with one explicitly filtered case
not run. `NativeAdditivePixels1` passes six production-renderer pixel cases across
12 frames, including source alpha, overlap, world occlusion and transparent-pass
ordering. The Release GUI build `AdditiveAweGui1` passes (13 warnings, zero errors).
Actual Levels run `AweNativeAdditive1` reaches an explicit fallback because an
existing animation interval is not an exact common flipbook cycle; it does not
establish native additive adoption. Normal close retires graphics successfully.
The failed receipt remains preserved. Shared `e20f47c` / AWE `12990f3` closes that
timing restriction in native v9: one native clock retains absolute presentation
time across clip loops, publishes it atomically with clip-local pose and normals,
and drives every flipbook group's independent period. Authored animation durations
remain unchanged; flipbook-only scenes use their longest period as a seek-bar
range, not a common cycle. Pause/resume retains phase; explicit seek, stop and
source replacement reset both domains. Focused checks pass 27 clock/interval,
35 Core presentation, 15 paired Media sample and 53 AWE admission cases. The exact
Release GUI build passes with 13 warnings and zero errors.
`AweNativeIndependentTiming2` presents the actual Level1 with editor icons enabled,
preserves its additive material across recomposition and passes wrap, paused
camera motion, reverse seek, navigation reset and source/graphics retirement.
Its original checker mistakenly required camera motion to advance a paused pose
revision; the corrected `timing-recheck-result.json` validates the unchanged trace
using the retained pose and changed acknowledged camera. The earlier automation
API failure and original checker receipt remain preserved. No application rebuild
or extra GUI run was needed for this correction. Capture inspection does not
establish close-up additive effect or full engine pixel parity.
Remaining deformation/visibility policies, richer BMT lighting, other animation
families, broader Levels pixel/engine evidence and complete parity remain unfinished.
See [current files, commits and results](../WORKING-STATE.md). Other applications
retain their pins.

The first component after the completed architecture gate is now accepted within
its recorded scope: Shared catalog loading at `281c7ab`, adopted by AWE `ef8e979`.
See [builds, tests and native interaction](shared-catalog-load-20260914.md).
AWE also passes scoped [window context adoption](awt-window-workflow-context-20260914.md)
at `0f63980` / Shared `02ef900`: seven retained folder panes, native picker ownership,
live language retention and actual native Models interaction. The subsequent
[window ownership/localization checkpoint](awt-window-localization-20260914.md)
at AWE `14257e3` / Shared `448d822` removes the remaining Archive/viewer globals,
adopts shared deferred display bindings and corrects detached Texture choices.
Actual seven-pane, Archive/export, waveform and native Models checks pass.
The [shared panel increment](awt-collapsible-panels-20260914.md) is accepted for
AWE Audio at `76ea00b` / Shared `c66326b`: native probe, visible/UIA controls,
physical resizing, keyboard disclosure, continued playback, stopped navigation
and fresh-window defaults pass. The same consumer passes retained Granny 1
animation captions before/after reopening localized choices, with the Models path
toolbar constrained. [Gen4 at `ca97ab9`](awt-gen4-panels-20260914.md) now passes
its committed Release build and native raster/panel/state/localization check;
Shared `18e7115` supplies the responsive native inspector selector; AWE `8b8791a`
adopts it and passes scoped [Scripts](awt-scripts-panels-20260914.md),
[Models](awt-models-panels-20260914.md), [Textures](awt-textures-panels-20260914.md)
and [Levels](awt-levels-panels-20260914.md) interaction checks. The source-bound
[Scenes check](awt-scenes-panels-20260914.md) at `4404803` / Shared `bc7a71e`
passes retained layer selection, readable inspector headers, the repaired count/action
row at 300 DIP and localized native splitter names. The separate
[Shared probe](splitter-native-names-20260914.md) at `9322344` passes 14 cases and
143 assertions, including the restored French test text. Those Scenes and French
results retain their original source boundaries.

AWE [Shared route integration and normal shutdown](awt-explore-registration-20260914.md)
now pass at `2a6e81e` / Shared `4a50477`: the three native folder, Audio replay
and Archive segments complete, with 702 observations and eight separately reviewed
captures. Build 2 passes with six matching assembly/PDB pairs and 23 emitted
application warnings; only the new CA1861 is repaired, while 25 prior dependency
warnings were not re-emitted. That run exposed inactive-pane footer results.
[Workflow status ownership](workflow-status-ownership-20260914.md) is now implemented
in Shared `64862fdd` and adopted by AWE `3e54e624`: shared Core passes 673/6 and the
expanded native registration probe passes 15/107. AWE GUI Build 2 passes with
20 emitted application warnings after 19 measured diagnostic repairs; 25 prior
dependency warnings were not re-emitted. The exact payload now passes all three
actual native segments, 786 observations and 43 exact footer readings, with eight
separately reviewed captures and normal exit. Pseudo-localized Audio inspector
clipping and remaining domain wording stay open; broad request races and complete
application migration are not established.

AWE [Scripts filtering](awt-scripts-filter-20260914.md) passes at `a94d1553` /
Shared `64862fdd`: the actual shared filter replaces the local matching loop,
with 628 portable passes / 191 explicit corpus skips and 608 native observations.
Four captures were separately reviewed and the application exits normally.
Selected dialogue survives retained results; exclusion stops/resets playback;
hidden same-file/cross-file references and Back navigation pass. Archive's GUI/CLI
batch extraction follows as the next operation increment; other pins remain fixed.

[Archive batch execution](awt-archive-batch-20260914.md) is accepted at AWE
`622d35aa` / Shared `64862fdd`: both entry points use the same shared sequential
runner and cabinet failure adapter. The portable suite passes 636/191 and the
actual GUI passes 149 observations, three reviewed captures and five exact
original files. Collision failure preserves earlier outputs and the next success;
focus/checks and completed-source replacement pass. The two earlier helper
failures remain recorded. Native in-flight retirement and the clipped scope
explanation after multiline errors remain open.

[OMT cache cancellation](awt-omt-cache-cancellation-20260914.md) passes at AWE
`646a1f2` / unchanged Shared `64862fdd`: a held real cache lease cancels without
poisoning the owner, and retry plus reopened-cache reuse pass. The portable suite
passes 637/191; portable and Windows builds have 23 and 18 existing warnings,
respectively. Five portable and six Windows assembly/PDB pairs match source.
No new native interaction is claimed. Shared serialized export ownership follows
with Textures, retaining confirmed outputs and draining writes before disposal.

[Shared registration](explore-registration-native-20260914.md) passes 10/69 at
`4a50477`, and [lifetime Probes 12/13](splitter-lifecycle-native-20260914.md) pass
15/164 consecutively on that same payload. The production splitter helper remains
`fe610d3`. All failed attempts and qualified native-source observations are retained.
The earlier [Models/shutdown](awt-direct-model-catalog-race-20260914.md) result stays
`b646235` / `fe610d3`; portable 615 passes / 191 explicit skips stay `1eccd0a` /
`bc7a71e`. These scoped gates do not establish full game-format, renderer, metadata
localization or release parity. Granny 2 options, remaining layout/context gaps and
other consumer migrations remain open; other pins are unchanged.
[Active files and gates](../WORKING-STATE.md) identify current work.

## Current implementation checkouts

The September 14 Windows GUI pass builds the current candidates directly and
launches their real application windows. Neversoft `c19f0923`, AWT `2582e27`,
Oregon Trail `27b1e64e` and Bethesda `9f08c55d` have passed startup, Settings
navigation and normal close. The owner explicitly waived the 4 GiB
admission threshold for this sequential pass. Exact commands, source/pin pairs,
payload correspondence and screenshots are recorded in
[the GUI validation record](validation/gui-startup-20260914.json).
These checks do not complete scene/media parity or release acceptance.

NMT's earlier portable verification checkpoint is `f4e4b83021d17b1fc6f5c6a579ad84734df30ee9` on
`migration/video-batch-v1` in
`C:/dev/Multitool-validation/20260913-poster-options/NeversoftMultitool`, pinning
Shared `d5072749a83f68d4b31947305f657153a77075ca` from `work/video-batch-v1`.
The Shared branch reuses `.worktrees/media-process-v1`. Its registered video batch
executor has GUI/CLI adapters; NMT's archive source and preview retirement retain
the actual Explore owner. Original archive-table occurrences now have separate
shared identities, and the video gallery uses them for protected VID1/STR poster
caching and existing FFmpeg poster processing. All 43 new Shared cases and 21 new
NMT cases passed at these exact commits. Follow-up analyzer corrections are active
in the same candidate checkouts and now committed: NMT `5da97adf` pins Shared
`8301d91`. This removes seven poster brace findings and the Shared cleanup/test
diagnostics without changing the tested CLI regression or output conventions.
Five new Shared cleanup cases require execution. `SharedTestsV8` timed out at
memory admission before SDK execution; the V7 successes remain tied to their
earlier exact sources.

The earlier Shared focused run passed 26/26 at `a00bf9d4`; Neversoft's portable
build passed at `5aa13424` with zero errors and 746 warnings. The test-only
corrections in `9f4e40e1` and new production changes compiled at `f4e4b830`:
zero errors, 749 warnings; 616 focused tests passed with 57 skips and no failures.
Shared `d507274` passed 102 Core cases (two skips) and 38 Media cases (one skip).
See the [exact-source portable results](validation/archive-posters-portable-20260914.json).
Current native, corpus and platform-publish acceptance remains pending. Existing
CLI regression tests and naming policies are preserved. Compressed/non-file
source materialization, downstream video buffers, other browser adoption and
full companion invalidation of converted-video caches remain open. Reviewed
owned Core 0BSD scopes are retained; notice distribution needs clean publish checks.

Bethesda's existing material checkout at
`C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` preserves checkpoint
`69863e2cd33c13d38d86f4c0276be251ef695a8d`, retaining Shared `2d498be3`.
The neutral adapter preserves independent skinned occurrences and their exact
source provenance. Eleven new synthetic cases and stronger corpus correspondence
checks are committed but unrun. Production legacy dispatch remains until parity
passes; this does not complete material or native-viewer adoption.

AWT's native preparation checkpoint is `78e68056773e475209d104412d23d14b663a0a68`
in `C:/dev/Multitool-validation/20260912-integration/AweMultitool`, with Shared
`0aee56736c1b2d0c29dc0987b8bde43152d2c85e`. Source inspection confirms the
`--viewer-parity` route and eligible ASE native presenter already exist. The next
native step is now committed in this candidate: enabling admitted scenes
during normal launch, separating normalized loading from mandatory GLB generation,
and retaining safe fallback work after delayed rendering failures. Active files
are `ModelsTab.xaml.cs`, `ModelPreviewPreparation.cs`, `MainWindow.xaml.cs`,
`AseNativeModelPresenter.cs`, `ObservedNativeSourceLease.cs` and
`ModelViewerControl.xaml.cs`, with twelve focused new tests. The fallback viewer
invalidates its generation before initialization and clears cached recovery bytes
on explicit clearing, preventing stale content from reappearing. Source-hashed
reviews cover all nine affected C# files and preserve unrelated callables.
Current portable/native parity and lifecycle checks remain required; these edits
do not yet establish an accepted default-renderer migration. The subsequent
`892810f` increment retains viewer activity and export lifetimes, isolates staged
viewer payloads, and adds 19 regression cases that subsequently passed (14 portable
naming cases and five actual-page-function groups).
`a9f363c` locks the native renderer dependencies and `2582e27` initializes the
required parity model summary; the GUI pass compiles both corrections.

AWT `a58997c` now pins Shared `38179c8`. The actual application joins its existing
source scan before selecting an explicit model, reuses an existing catalog row,
and rejects unsupported cabinet occurrence references. Shared exposes the native
viewport through an automation peer. Locked Windows and portable builds pass;
553 ordinary portable tests pass with 191 skips and no failures. The committed
opaque/unlit two-placement fixture renders through the native pipeline; exact
picking identifies both placements, an orbit drag adds no pick, Settings/return
preserves the source, camera and captured UI, and native/window owners retire
cleanly. Source hashes, payload correspondence, earlier failed/confounded harness
attempts and the narrow acceptance boundary are in
[the AWT validation record](validation/awt-native-source-20260914.json).
This does not complete richer rendering, native capture, corpus parity or the
other applications' native-viewer migrations.

AWT's next checkpoint `6e56786`, still using Shared `38179c8`, adopts the actual
shared List/Thumbnail gallery, search and checkbox filters in its cabinet browser.
The application adapter supplies bounded, record-specific cached image thumbnails
while the shared worker/gallery own scheduling and presentation. Exact original
paths and record identities remain distinct; checked export selection remains
separate from preview focus. The Windows GUI build and ordinary portable suite
pass (585 passed, 191 explicit skips). See [the archive acceptance and limits](awt-archive-browser-20260914.md).
This is M3 consumer integration and partial TB coverage; audio duration/artwork,
video posters, large lists, recursive trees and cancellation stress remain open.

AWT `8e0aadc8` / Shared `6c05e3c` adds the shared native waveform to Archive,
using a file-backed PCM source retained by the existing native playback session.
The exact Windows payload passes silent/stereo rendering, seeks against the
stock transport clock, source replacement, stopped playback after navigation,
selection retention and contextual image controls. Its ordinary suite passes
613 cases with 191 explicit skips; Shared's full Media suite passes 421 with one
platform skip after a test-fixture-only correction at `b9d869a`.
See [the waveform acceptance and remaining TB5 work](archive-waveforms-20260914.md).
This updates the AWT workflow; other consumers retain their separate adoption gates.

See [active files and verification](../WORKING-STATE.md) and
[the current boundary](completion-program-2026-09-12.md#video-archive-ownership-and-preview-retirement).
Other applications retain separate pins and acceptance records. M1–M6 and TB1–TB6
remain active. Routine full backup generations are suspended under
[storage retention](storage-retention.md).

The active repositories are under `C:\dev\Multitool`; the original directory names
below identify historical acceptance checkouts. The
[completion checkpoint record](completion-program-2026-09-12.md) identifies the
full-source validation commits and their current exact Shared pin. Original
application HEADs and staging are retained. Validation clones live outside the
original repositories under `C:\dev\Multitool-validation\20260912-build-v1`.

The completion record also tracks the combined AWT browser/native/audio/export candidate
`54175f2fd7bc8ce723053ea2f778386dc31f951a`, descended from complete checkpoint
`10a1e8832e4dddaa3263c421a8a78c5fff2420e2`, the separate BMT material candidate,
and shared waveform processing/native presentation. These are implementation
branches with explicit acceptance gaps, not replacements for the historical
accepted boundaries below. AWT Textures now has a candidate using Shared's actual
List/Thumbnail controls, filter controller and compact native search/filter
toolbar; its remaining browser/export workflow and the other
consumers still require their own migration and parity gates.

AWT's current candidate also routes Archive GUI and CLI original-byte exports
through Shared's executable registry. Its unchanged cabinet tests, three new
regression cases, application build and native interaction remain pending. The
native developer-route startup exit correction is included but unvalidated.
This does not advance the accepted boundaries in the following table or complete
AWT's remaining browser, decoder, conversion, Models/Levels or domain work.
Three [actual donor CLI observations](completion-program-2026-09-12.md#runtime-baseline-and-windows-cache-checks)
now bind original-byte, Unicode-name and partial-failure behavior to preserved
binaries and their relevant compiled source. They confirm the documented invalid-size
preflight difference; they do not run the new adapter or close its application gate.

The texture [browser filtering candidate](completion-program-2026-09-12.md#shared-browser-filtering-candidate)
removes Textures' local visible-collection rebuilding and substring matching.
Canvas rules remain in its adapter; hidden preview focus, visible-export scope,
source recovery and existing image jobs retain their behavior in source. The 17
new AWT cases and 28 new Shared cases are unrun. Actual XAML/native interaction,
all four consumer gates remain outstanding. The later
[grouped audio candidate](completion-program-2026-09-12.md#shared-grouped-audio-browser-candidate)
now adopts the same shared gallery/filter/toolbar in AWT Audio, with stable bank
adapters, duration metadata and leased, serialized recovery. Its 41 new duration
cases, generated grouping, playback and consumer/native acceptance remain unrun;
artwork/posters and the other applications remain open.

NMT's complete-source candidate `2312cce8a70f0c04131f4522a844aacded08b142`
now pins Shared `f280ba08e1eab8fa01a354ca34b611248216061d`. It adopts Shared's
actual table implementation across existing table declarations and the shared
search/List/Thumbnail presentation in Video. Original operation checks, columns,
controllers and CLI source remain preserved; no poster producer is present.
Its 34 authored portable cases, current builds/publishes and native check/sort/
filter/lifecycle acceptance remain open. See the [NMT source increment](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate).
AWT keeps its independently recorded `0aee567` pin; broader NMT Audio, Images,
Models/Levels and domain migrations, plus BMT/OTV adoption, remain assigned work.

The table below retains earlier accepted feature boundaries. Its prior pins and
build/native results do not establish acceptance for the new complete checkpoints.

| Application | Implementation checkout | Current accepted boundary | Next assigned gate |
| --- | --- | --- | --- |
| AWT / Jimmy Neutron | `.worktrees/JimmyPCTool` | Original and primary workspaces use `3c6615d`; Archive uses the shared snapshot-bound check controller, with six selection cases and four exact exports; accepted thumbnail/media ownership is retained | Begin native Models adoption with eligible opaque, unlit ASE using the existing shared-scene adapter; camera, texture and morph parity precede cutover; Levels, Granny and raw GLB require separate adapters; browser/filter and export-operation consolidation remains open |
| Neversoft | `.worktrees/NeversoftMultitool` | Original workspace uses `cd27421`; combined shell, images, native audio/video, toolbar, timestamps and settings passed normal build/default publish and actual native input checks; source-rig chooser cancellation and window closure pass six further checks; 164 existing warnings remain | Extract common browser/selection and conversion controllers and adopt shared scene presentation after fidelity checks |
| Bethesda | `.worktrees/Xbox360MemoryCarver` | Original and primary use `1f420da`; shared native viewport passes 277 native checks; Assets uses shared fixed-tree selection with 34 UI checks, eight new adapter tests and published Linux export checks; accepted dialogue/media/cards/Help/actor behavior is retained | Extract remaining browser/gallery presentation, normalized native rendering and broader viewer controls; retain Model Tools minimum-width limitation, bounded voice extraction and incomplete full quality gate |
| Oregon Trail | `.worktrees/OTWINRe` | Original and primary use `31b6bf8`; shared recursive selection and nullable native checkbox display pass 50 native checks and four exact exports, preserving accepted image/media paths; final GUI changes are qualified against the prior 179-pass Linux source | Extract remaining tree/table/filter presentation and conversion orchestration; retain resource-language identity and applicable portable capabilities |

Shared revision `551650b` supplies the accepted card-style foundation. Revision
`73da470` adds toolbar, settings-focus and native-media changes. AWT's accepted
`5561f70` increment adds shared prepared-media ownership and nonblank native errors;
Bethesda's asset-audio adoption has also passed and is integrated. NMT's accepted
`cd27421` increment includes explicit native Stop observation and shared window
shutdown. Real VID startup, seeking, replay, command retirement and closure passed
on the recorded fixture and native cases; its original source/submodule rollout
is complete. AWT's `124f8f7` increment replaces its actual thumbnail template and
container recycling with the shared gallery. Its `3c6615d` increment replaces
Archive's private checked set with `AssetCheckSelection<CabinetCatalogEntry>`;
visible filtering, native list presentation and export execution remain adapters.
The exact source and gitlink
identities are stored in the receipts below. An original workspace receiving an
earlier checkpoint does not imply that it contains the latest isolated candidate.

## Shared scene foundation and consumer gates

The accepted Shared foundation at `c6876f3` adds GPU geometry/texture owners,
the restricted 12-PSO/52-readback native pixel gate, strict PNG preparation,
portable camera math and atomic CPU pose/normal sampling. The
[foundation ledger](native-viewer-migration.md#accepted-scene-foundation) binds
the actual native and Windows/Linux evidence and its limits. Its combined normal
build covers 628 captured inputs with zero warnings/errors and five verified
assembly/PDB pairs; 32 CRLF/LF-only checkout differences are explicitly recorded.
That build does not add a native execution claim or advance any application pin
listed above.

The paired renderer now publishes complete sample revisions through GPU staging
and drawing. Its [atomic native gate](native-scene-atomic-probe.md) checks eleven
actual frames, complete GPU attributes, canceled and failed samples, camera
changes, physical resizing and surface remounting. These are restricted analytic
scenes; application skin, morph, texture and interaction parity remains open.
The [native scene control](native-scene-view.md) now passes actual playback,
source replacement, retained cleanup-failure, native callback and mounted GPU
retirement checks in three separate processes. The additional
[preparation gate](native-scene-view-preparation-probe.md) passes public factory
failure, PNG CRC rejection and retained cleanup failure through healthy replacement.
Browser-lease adapters remain additional integration work. The borrowed animation
session's clock/interval and ownership suite passes 42 cases on Windows and Linux;
the [native animation gallery](native-scene-animation-gallery.md#validation) now
passes 14 control, seven physical gesture and five pending-source shutdown checks.
Its normal composed build passes without warnings or errors; stock native media passes 51 regression
checks and the existing scene presentation gate passes 37 scenario/eight harness
checks on the same payload. The physical gate verifies continuous scrubbing,
outside-slider release, replacement during a held drag and departure during a
held drag. These shared checks do not change application pins. Shared
[posed bounds and framing](native-scene-framing.md) and
[orbit, pan and dolly math](camera-navigation.md) pass Windows/Linux checks.
The earlier combined native control and camera build passes without warnings or errors.
The historical native camera checkpoint `8a0f36d` passes 25 pointer interaction
cases, six same-source rebinding checks and one natural-playing orbit check. The
playing check preserves the addressed source and untouched sibling, advances
complete animation samples during camera input, pauses through the existing
playback route and drains both mounted views on normal close. Its root evidence
is `TestOutput/pending-native-viewer/native-camera-gallery-native-v1/playing-native-v1/root-acceptance-v1.json`.
The normal build retains 17 imported warnings with no authored warnings or errors.
Source/capture lifecycle, callback and held-close input checks, keyboard commands
and application adoption remain open.
The inspection bridge introduced at `e4f8b52` composes that camera input with the
portable picker. It checks exact click ownership, current source and acknowledged
pose/camera before querying, preserves same-source selection history, and revokes
old click authority before capture-release and source-retirement callbacks.
Its normal Release gallery build passes with no authored warnings or errors;
17 imported warnings remain. Five assembly/PDB pairs, 721 source inputs and 39
distributed notices are verified in
`TestOutput/pending-native-viewer/native-inspection-bridge-v1/build-readiness-v1.json`.
Camera input and the inspection bridge are now merged at `cf2156f`, including the
deferred capture-release fix with 9/9 fixed versus 0/4 control results. Four retained
native inspection runs report 29/29 outcomes each. The unchanged independent
geometry oracle now passes all 40/40 retained hit observations. The historical
run's source/payload correspondence and refreshed camera readiness remain open;
see the [handoff reconciliation](handoff-reconciliation-2026-09-12.md). The earlier
source/capture attempt that completed no cases because focus was unavailable is
historical evidence, superseded by these later runs. Consumer adoption is still
pending and must validate the actual application payload.
The portable [inspection selection controller](inspection-selection.md) now passes
39 new cases on both Windows and Linux for exact target identity, stale-query
rejection, ordered cycling and bounded back history. The shared
[posed-triangle provider](scene-triangle-inspection.md) adds 35 passing cases on
both platforms for actual deformed positions, original placements, clipping,
bounded queries and controller reuse. The full Core gate passes 340 cases with
one existing Windows skip and all 341 on Linux. Its geometric results do not
apply renderer alpha/occlusion rules. Native frame/source admission is implemented
in the merged bridge, with the payload validation gap noted above. Highlighting,
source navigation and 2D/3D maps remain separate work.
AWT Models/Levels, Neversoft viewers and Bethesda's normalized-scene adapters each
retain their own fixture/parity gate before replacing working renderers. Oregon
Trail receives only applicable controls, without invented 3D/map capabilities.

AWT's first bounded adapter can call `AseNeutralSceneAdapter.TryAdapt` directly
after the existing parser, welding and companion/texture resolution. Native
presentation must not encode GLB and parse it again. Folder previews acquire the
matching current `BrowserSnapshot` lease inside the shared input factory; direct
file picking needs its own explicit source context. The existing Models viewer's
framing, orbit/fly/walk controls, animation, wireframe and capture remain required
before replacing that user-visible route. The read-only producer/fixture map is
`TestOutput/pending-native-viewer/awt-native-adapter-map-v1/source-map.json`; it
records preserved source and existing fixtures, not a new application run.

## What Phase 3 settled for consumer adoption (2026-09-12)

Adoption has not started, but four things that constrain it are now fixed rather than assumed.

**BethesdaMultitool is the first consumer with a committed gitlink.** `git ls-tree
migration/foundation-pin shared/` reads `160000 commit 276b1643 shared/Multitool.Shared`; `main` has
none, and stays at its recorded baseline `c94ac2f1`. Before this every application carried its gitlink
in the index only and never committed it, which is why a fresh recursive clone produced no
`.gitmodules` and no `shared/` directory at all. The pin carries `Core/Models`, `Core/Presentation`,
`Core/Inspection` and `WinUI.Direct3D12` together, so the consumer bumps once rather than twice, and
the bump was clean across 121 commits with zero errors and zero warnings from BMT's own code. One
`SharpGLTF.Core` identity resolved, so the dual-identity risk did not materialise.

**R1-a is demonstrated, earlier than planned.** That committed gitlink made a fresh recursive clone
resolve the shared library from the private remote at the exact pin with no sibling checkout and no
`insteadOf`, and a credential-removed negative control failed on authentication. R1-a's acceptance
therefore belongs to this adoption sequence rather than to the release phase; the remaining three
applications each close it again when they commit their own gitlink.

**A Core/Models-only pin is not expressible, so it is a consumption rule instead.** BMT references only
`Core.Models` and `Media.Models` until the reference-expansion gate. That is now mechanically checkable
per repository: `multitool-dev layering` judges resolved first-party call and type-signature
dependencies against an ordered policy, and each application can carry its own
([reader-layering.md](reader-layering.md)). All four are tracked under
`src/Slfx77.Multitool.DevTools/policies/`. NMT constrains adoption differently from the
other two: its 474 crossings are structural rather than taxonomic, and the two ROM carvers have
no valid rank in any linear layering, so closing them means moving code during a cutover.

**BethesdaMultitool's suite must never be run unfiltered.** `tools/validation/bmt-test.ps1` refuses an
unfiltered run, caps threads at four and takes a minimum expected count, and every guard is proven.
An unfiltered run has already taken a session down, so any adoption step touching BMT budgets for
filtered runs plus one `RUN_BUCKET_B=1` pass over the affected classes.

## Per-component sequence in every application

1. Inventory the existing behavior, source lifetime, dependencies and fixtures.
   Record whether the code is common presentation, reusable processing or a
   game-specific adapter. Preserve modified and untracked source in an isolated
   checkout and keep private corpora external.
2. Reuse the existing implementation, or extract/extend it in Shared. Use AWT's visual baseline
   and retain the strongest applicable behavior from all applications. Review
   provenance before moving imported code.
3. Commit the shared source locally and advance the application's exact submodule
   pin. Replace the old control/controller with the shared implementation and keep
   format/game interpretation in the adapter. Remove superseded copies when parity
   is established; importing styles or wrapping an unchanged duplicate is partial
   adoption.
4. Capture a clean recursive consumer checkpoint. Restore committed locks using
   direct shared project references, build and publish the Windows executable, and
   verify that the tested source matches the built payload. Run affected portable
   tests and published CLI checks; record unavailable platforms or fixtures.
5. Exercise the actual application: its source paths, native keyboard/pointer
   input, resizing, themes, localization, selection, cancellation and disposal.
   Add the component-specific checks below. Record failed attempts separately
   from successful evidence.
6. Integrate only the accepted source and gitlink into the working application,
   retaining unrelated user edits and staged changes. Update the component and
   application ledgers. Public pushes, hosting and releases are separate operations.

## Application checklists

The six milestones, original requirement identifiers and TB1-TB6 remain active.
Current implementation, consumer integration and acceptance are separate states;
[WORKING-STATE.md](../WORKING-STATE.md) identifies their exact source checkpoints.
Game readers, interpretation and recipes remain application adapters where appropriate.

**Approved sequencing:** finish AWE's remaining common implementation, applicable
builds and focused portable checks, then begin Neversoft's background migration.
Advanced fidelity, unavailable desktop interaction and release/quality acceptance
continue as explicit parallel tracks. They do not block unrelated Neversoft work,
and beginning that work does not declare AWE migrated or release-ready. Keep
Bethesda and Oregon Trail's accepted checkpoints and coordinated ownership intact.
Desktop checks wait for explicit availability; no application windows are launched
or manipulated while the owner uses the desktop. Preserve compatibility fallbacks
until their corresponding replacements pass parity.

### AWE route dispositions

| Route | Shared implementation | AWE integration | Open acceptance and fidelity |
| --- | --- | --- | --- |
| Files / Explore Data and Assets | Shared browser/checks/gallery/cache, image and native media controls, bounded Contents, structured details, native model/inspection and artwork. Original extraction, PNG export and checked normalized model conversion use shared jobs/writers; `mesh convert --archive` uses the same discovery/execution pipeline. AWE `7c7da86` adds embedded OMT exact shape discovery/selection, fingerprint validation and original appearance preparation at Shared `defb726a`; 105 focused AWE tests and Full portable/Windows builds pass. | Integrated, including the committed nested OMT selector. | Embedded selector and recent archive-conversion desktop interaction, keyboard/language/layout and replacement checks remain open. Three explicit fixtures remain unrun; broader visual fidelity is separate. Retain original outer occurrence plus inner ordinal. |
| Models | Shared native presentation, camera/animation/inspection, details, cached model/verified actor artwork and source operations. Checked GUI, recursive-folder CLI and exact OMT occurrence conversion use Shared planning, writers and per-item results; source inspect, dump and package routes are integrated. | Integrated within qualified native/export capabilities; compatibility paths retained. | The common input-memory item below is integrated. Complete advanced source/controller/rendering and animated raw Granny 2 GLB/Blender fidelity on the separate track; expand verified portrait appearances. Preserve compatibility viewers and capture paths until their own parity passes. Recent checked conversion has scoped native evidence, not complete rendered/export acceptance. |
| Levels | Shared native scene and 2D plan-map controls, retained inspector, coordinated focus/selection and original-source export. GUI and CLI share `LevelExportOperation`; composed export preserves actor clips and existing layer/story options. Native capture is integrated. | Integrated through source/world adapters and shared export operations. | Plan-map/focus and retained inspector have scoped acceptance; do not repeat them as absent implementation. Broader game rendering, composed export/capture parity, pending-picker/replacement/shutdown and desktop coverage remain open. |
| Scenes / Gen4 | Shared native map/layer presentation, catalog table/filter behavior, structured summaries/inspection and export jobs. Source coordinate, chapter, collision and layer interpretation remain adapters. | Integrated; source interpretation remains application-owned. | Retain scoped table, map and export evidence. Finish remaining keyboard/copy/resize, large-catalog/lifecycle, DPI and game-specific visual acceptance; no new parallel table or map implementation is required. |
| Textures | Shared gallery/checks/search, image zoom/channel/mip/frame/palette controls, structured details, latest-result scheduling, cache and worker retirement. GUI and CLI use `TextureExportOperation` with shared PNG publication. | Integrated in GUI and CLI. | Common presentation and export are integrated. Rapid source/recovery replacement, failed adoption, pending decode/shutdown, broader texture fixtures and complete theme/DPI acceptance remain separate checks. |
| Audio | Shared grouped gallery/checks/artwork, native player/waveform, details, bounded source preparation and shared PCM loop processing. GUI and CLI use `AudioExportOperation`; GUI jobs retain their initiating source lease. | Integrated in GUI and CLI with retained job inputs. | Preserve the documented catalog-reload cancellation policy, source retention until jobs drain and reachable cancellation/status controls; ownership retention alone does not imply that replacement must keep a job running. Broader artwork/loop/waveform, long-source and native backend acceptance remain open. |
| Scripts | Shared tables/filtering, details, bounded original Contents and native dialogue audio/waveform. Text/JSON, streamed merged TSV and exact matched-voice export are implemented through shared jobs/writers and the same portable operations used by CLI. | Integrated for implemented grammars and verified voice bindings. | Preserve explicit missing/ambiguous dialogue bindings. Contents navigation, source replacement/pending picker, shutdown and independent voice-export desktop acceptance remain open; additional verified dialogue bindings are domain work. |
| Recovery / OMT carving | Independent inputs and results use shared layouts, table/gallery/search/checks, details, native previews and export jobs. The portable scan/filter and publication paths are shared with `carve`; Explore changes do not retarget recovery. | Integrated with an independent recovery source and jobs. | Current gallery, recovered-media/model preview, cancellation and shutdown need their remaining desktop/fixture acceptance. Recovery implementation is not an empty destination and must not be reimplemented. |
| Game setup | Independent native pane and CLI `fix` execute `GameSetupOperation`, using shared workflow ownership, structured results, progress and cancellation. Ordered partial outcomes, dry-run/apply/restore and existing patch/launcher choices are preserved. | Integrated with independent setup inputs and native controls. | Remaining picker, action, cancellation, source independence and shutdown interaction checks are acceptance work. Keep setup independent of Explore and preserve existing file-action semantics. |

### AWE common implementation checkpoint

The [committed handoff](awe-common-implementation-handoff-20261007.md) records
AWE `0a7873b` with exact Shared pin `00d66df3`. Common implementation, affected
builds and focused portable checks permit NMT background migration; deferred GUI,
advanced fidelity and release readiness remain explicitly open.

**ASE input-memory optimization (M3/M6) is integrated:** preview, metadata and
donor reads use Shared strict UTF-8 streaming with same-read original SHA256.
Full native retention still keeps exact bytes. BOM/invalid-encoding behavior,
source identities, cancellation and the existing 64 MiB limit are preserved.
73 Shared and 92 AWE focused tests pass; Full portable and x64 Windows builds
pass with existing diagnostic debt. The allocation checks exclude a complete
encoded copy; they do not claim parser, rendering or animation parity.

The targeted Audio and Textures source check confirms that both GUI and CLI
already use their portable export operations and shared publication. Do not
relabel those routes as missing extraction. In particular, Audio's deliberate
catalog-reload cancellation is a workflow policy, not proof of a source-ownership
defect; changing it would require preserving visible job status and cancellation.

<a id="neversoft-current-common-implementation-checkpoint-october-13"></a>

### Neversoft current common implementation checkpoint (October 16)

Committed source `d127011e`, handoff `e81b2503`, exact clean Shared `9ab17410`
contain the runtime/project/pin adoption. All four preparation callers with owned
inputs use existing Shared owning admission; native/input cleanup also uses the
shared owners. The latest Windows build has290warnings/0errors/no introduced
finding; six exact existing touched-file findings remain debt. Earlier source-bound
portable/ownership results are not new counts. The current PNG exporter candidate
and all pending interaction/fidelity/quality/platform work are in [WORKING-STATE](../WORKING-STATE.md).

The310inherited entries contain no runtime/project/pin changes at that checkpoint;
they are unrelated tests/goldens/research/docs/hooks/release/licensing. Preserve
separately. Recent Foundation next-step wording treating them as missing runtime
was incorrect; the earlier boundary below already distinguished them. [Correction](validation/nmt-runtime-checkpoint-reconciliation-20261016.json).

Earlier October15 source-bound qualification:


NMT common-workflow implementation handoff is committed at `89292adda487a8b48494b6ee91e28a54c2da1c9e`,
source `e06a3ac31914ad71eddfebad92baeca84b61939d`, exact clean Shared `d83bc64371760b9411c123eb77233412745c1b8c`. The primary
checkout contains adopted common controls, scheduling, native transport and
operation owners. The final model-companion component preserves full v1 cache
identity while streaming known companions.78affected Windows-applicable cases
pass,one unchanged Linux-only case is skipped,all14new cases pass. Full
portable/tests/Windows311/617/288warnings,0errors; introduced ordering findings
are repaired,one existing regex warning stays on untouched code. All48reviewed
callable bodies are unchanged by ordering fixes.

This permits independent OTV common adoption while BMT stays peer-owned. NMT's
native interaction, richer codec/renderer/material/animation behavior, remaining
reader buffers, quality, licensing, platform/publish and release gates remain
unfinished. OTV selected preview is committed at `c9dc454` / exact `d83bc643`;
Data reader scheduling/retry is committed at `ff53320` / handoff `b6be62c`. The active record remains
[WORKING-STATE.md](../WORKING-STATE.md); this is not a replacement program.
[Current companion receipt](validation/nmt-thumbnail-companion-stream-20261015.json).

Earlier nested-SDAT checkpoint (source-bound evidence):

Primary `f7147bb17e5cb6285072ae63f342d51e07abf088` (handoff), source `08388e37f4fd2ad9daee1f62845e04b77b25da69`, keeps exact clean
Shared `d83bc64371760b9411c123eb77233412745c1b8c`. Nested SDAT uses the existing captured PKR/PRE backend;
the parent whole-container array is removed while the original SDAT grammar,
full-input admission, FAT order/names/occurrences and member bytes remain.
Independent cursors preserve source-last retirement and cancellation. Requested
arrays and O(container/member bytes) temporary disk remain explicit limits.

All89affected cases pass,8new and1existing real-cart catalog/header check.
Full portable/tests/Windows311/617/288warnings,zeroerrors/no scoped findings.
An initial test-only missing namespace import is fixed; production and its
passing portable output were reused. Final review is clear, committed source
matches the qualified payload and all8deployed unchanged producers. Pin/locks/
staging/README remain preserved. [Current receipt](validation/nmt-nested-sdat-20261015.json)
and [active matrix](../WORKING-STATE.md) retain separate acceptance states.
STR source `bc56fac0` and SFD source `100da11b` remain in this lineage and keep
their own source-bound qualification; no repeat of those cohorts was needed.

Current runtime source/project/pin changes are committed; earlier recovered
common adoption was checkpointed at `d938af3e`. The312inherited dirty paths are
research/tools/tests/goldens/docs/root hooks, not missing application runtime
adoption. Preserve them separately. Next is consolidated route disposition and
native workflow acceptance when the desktop is available; wider buffering,
codec/rendering fidelity, quality/licensing and platform/release gates stay open.

Earlier October15 native PNG checkpoint (source-bound evidence):

Primary `47681b23` retains exact Shared `a25fe2d7`. Already presented ordinary
static Models now export through Shared NativeSceneCapture/PngExporter without a
GLB intermediate; existing world/animation/unsupported/rebuild/checked-batch paths
remain. Pre-picker exact source, native-before-source retirement, original camera
crop/view order and partial-output receipts are preserved. All 134 affected cases
pass (21 new, no skips); final Full tests / Windows builds report 617 / 288
warnings, zero errors and no changed-file findings. Original portable brace and
test-alias findings have narrow successors. Qualified unchanged references and
behavior-equivalent portable producer reuse remain explicit.

The actual Windows worker renders the retained 1,478-triangle archive controller
after browsing retires, retains then releases the exact source, and produces a
453 by 512 native PNG with matching CPU framing. No GUI was opened; picker
admission, native five-view cancellation, real static DFF and broader fidelity
remain open. The comparison GLB passes Khronos and is removed. Native lighting/AA
are not pixel-equivalence claims.
[Native PNG receipt](validation/nmt-native-png-20261015.json) and
[active work](../WORKING-STATE.md) identify exact committed files and visual proof.
Earlier nested PKR (82 cases, 17 new), Bitmap/PVR/common-processing/PSS checkpoints
remain separate overlapping scopes. Remaining common buffering/integration,
quality/licensing, clean recursive/platform/publish and full M1-M6/TB1-TB6 gates
stay open; no application or milestone is declared complete.

Historical October 13 checkpoint:

Primary `8f0d1e39` retains exact Shared `8e7fe705`. The current
[application handoff](../../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md)
includes retained archive/catalog cleanup, live export captions, recursive Unpack,
bounded nested GOB, source-ordered BinMesh topology, multi-atomic DFF rest skins
with complete matching palettes, and shared BSP/DFF material alpha/FIX decoding.
DFF retains raw metadata while preserving its existing texture/material alpha
policy. Latest Full locked portable/Windows builds pass with 921/311 warnings,
zero errors and no introduced warning identities or changed-file findings.
All 219 executed cases pass, including 30 new and both real source fixtures;
thirteen explicit corpus cases are unrun. Those fixtures still retain native
compatibility for unmatched winding and unqualified plugins; this metadata
retention does not establish real rendering or GUI/GPU parity.
[Current receipt](validation/nmt-material-alpha-20261013.json).
The preceding topology/skin batch's separate 194 passing cases remain recorded
in its [receipt](validation/nmt-binmesh-native-admission-20261013.json).

Historical October 12 common checkpoint:

Primary `631d74ae` records exact clean Shared `2d7a0304`. Seven Explore panes,
three independent tools and Settings adopt the common foundation; the current
[consolidated handoff](../../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md)
separates applicable common integration from remaining adapters and acceptance.
Bounded extensionless audio classification and live Models/Levels/animation/rig/
visibility captions are committed. Full portable/test and all-reference Windows
builds and 126 affected cases, including 15 new cases, pass with zero changed-file diagnostics.
Native interaction, richer game fidelity, remaining format-reader buffering,
quality/licensing/platform/release and full M1–M6/TB1–TB6 remain open. The current
bounded route review found no additional missing common owner and supports the
next application pass. [Receipt](validation/nmt-common-probe-localization-20261012.json).

Historical late-platform checkpoint:

Earlier conversion/audition checkpoint `961fce26` retains exact clean1fd pin.
Bounded original ranges and existing private-file/process/source ownership replace
physical FSB and archived late-platform arrays. 139 affected cases/16new pass;
two explicit corpus sweeps remain unrun. Portable/test/Windows builds and six CLI
cases pass, with no new scoped finding and two inherited exact-header warnings.
Native/corpus/global gates and Shared partial-preparation-owner hardening remain
open. [Current evidence](validation/nmt-late-platform-conversion-20261012.json).

Previous metadata checkpoint:

Metadata checkpoint `6b9634e5` retains exact clean Shared `1fdede08`.
Late-platform metadata uses one strict borrowed span/stream parser. Loose and
archive scans retain labels and nullable duration; XMA unknown duration is prepared
without re-probing. Bounded ranges/snapshots reuse existing cleanup ownership.
Full portable311/0, tests613/0 and Windows311/0 pass;99 affected cases/21new pass,
two explicit corpus sweeps unrun. Six CLI cases preserve63 descriptors/help.
Initial new test/UI findings have passing successors; two inherited exact FSB
header S1244 checks remain. Native/corpus acceptance stays open; whole-payload
FSB conversion/preview buffering is closed by the successor above.
[Current evidence](validation/nmt-late-platform-metadata-20261012.json).

Previous Scripts implementation:

NMT implementation `ae69731e` adopts exact clean Shared `1fdede08`.
Scripts now uses Shared's original-byte AssetContentView beside default Details.
Captured lengths avoid payload probes; exact loose/nested/duplicate openers retain
the existing source lease. Same-file node changes preserve page/search; language
changes retain the native control. Failed opening/reader retirement remains owned
before source retirement, including canceled and obsolete work.

Locked restores pass with unchanged locks. Full portable846/0, tests613/0 and
Windows1057/0 (references rebuilt) have zero scoped findings.76 affected plus3
compatibility cases pass,10 new; six actual CLI cases retain63 descriptors/help.
Post-build WinUI review has no scoped finding. Native interaction, keyboard/DPI,
language continuity and source replacement/shutdown remain open. Existing warning
debt remains; vulnerability data was unavailable, not audit-clear.
[Current source-bound receipt](validation/nmt-script-contents-20261012.json).

PMF metadata remains committed at `d9691763`: source cursors, shared archive
admission/duration and ordered retry ownership qualified131 cases/19new; three
explicit corpus sweeps were not selected. See [its own receipt](validation/nmt-pmf-metadata-20261012.json).
The [exact-opener prerequisite](validation/shared-content-opener-20261012.json)
is now integrated; its28 focused cases/fournew remain evidence for that source.
Next is the peer-offered narrow BMT Archive Browser composition. Shared prerequisite
`3cf83f1b` preserves DocumentsLibrary through a compatible native service constructor;
Windows Full537/0 and scoped review have no new changed-hunk finding. The BMT two-path
patch is prepared but unapplied, awaiting its owner's exact pin adoption and consumer
checks. [Current prerequisite evidence](validation/bmt-window-composition-20261012.json).
NMT encoded/corpus/native and complete fidelity/quality/licensing/platform/release
gates remain open; this composition does not complete archive job/source retirement.

Previous static-DDM checkpoint:

Current NMT `baebc2f5` contains source checkpoint `24bd80bc` and exact
recorded/clean Shared `49beb855`. Its default Blender exporter uses Shared for
strict ordinary opaque/unlit DDM; explicit unsupported profiles retain specialized
recipes and processing failures never trigger fallback. Original source normals,
hierarchy, textures, naming/accounting and ownership remain.

All 77 Shared and 91 NMT affected cases pass without skips (31 new). Configured
Blender 5.1 reopens an independently authored triangle and the exact THPS2X
boombox, checking source geometry/winding/normals/UV/color, bindings, original
packed PNGs and complete RGBA. A deliberate compatibility repair preserves opaque
source alpha instead of the legacy PS2 luminance heuristic. Every legacy RGB byte
is exact; all generated-alpha deviations follow that explicit rule. Source
geometry/data acceptance does not establish original-game framebuffer parity.

Portable312/0, tests620/0 and Windows332/0 have no scoped findings; global debt
remains. Both actual CLI payloads retain all63 descriptors/schema/help. Actual
standalone-source Windows export writes GLB876,848B/Blender2,805,257B; a saved-file
front render is available. The original placed CLI reference remains separate and
unchanged. All24 frozen implementation/test inputs match committed blobs; locks
and actual artifacts are bound. Overbroad input captures have explicit actual-
compilation qualifiers; original receipts are preserved. The final memory-
admission failure has a named passing retry.

Models retains complete immutable per-item warnings after partial failure/cancel;
Shared native details display bounded256-line pages with localized labels,
automation IDs and navigation dismissal. Presentation holds no sources/leases.
Native keyboard/resize/theme/localization and export-retirement interaction remain
open. The richer inverse-executable lifetime, specialized formats, advanced
animation/rendering and global/platform/licensing/release gates remain open.
ImageSharp3.1.12 stays; no key or dependency upgrade.
[Evidence](validation/nmt-static-ddm-blender-20261011.json).
[Actual saved-file render](../TestOutput/nmt-static-ddm-blender-20261011/boombox-front-review.png).

Earlier NMT `00a681ef` uses exact clean Shared `d9f9aec5`. Nine model/GBA
GLB/Blender/Both executable registrations reach actual Models/Levels, animated
Blender and common CLI callers. Borrowed documents/options/rigs/sources/tokens,
publication observers and partial results remain; GBA Viewer/Interchange, names,
static poses and pre-canceled returned receipts retain their current behavior.
Original animated Viewer bytes use Shared staged publication with main-source
validation; no parser/fidelity substitution or new postpublication cancellation.
98 focused cases plus the separately configured original Blender 5.1 smoke pass,
15 new. Original skip retained and closed by its named successor. Full portable
927/0 and Windows332/0 have no scoped findings; actual CLI payloads preserve old54
fields/schema/help with63 operations.18 hashes/three artifacts and post-build WinUI
review qualify this component; native/global gates remain open.
[Evidence](validation/nmt-model-export-registry-20261011.json).

Next component: reconcile remaining NMT common presentation/operation gaps against
its applicable workflow checklist, preserving specialized viewers until native
parity qualifies. Desktop acceptance is batched when the owner makes it available.
Renderer/peer/R6 paths remain unclaimed; current source-exact static DDM does not
complete advanced rendering or the six-milestone program.

Earlier NMT `f008e41f`:17 archive/15 texture/one bitmap registrations and actual
GUI/CLI dispatch, original conditional routes and bitmap retirement retained.
109 focused plus the original real-game TIFF check pass,21new; narrow warning
repairs and actual CLI/output smokes are source-bound. Native/global gates stay open.
[Evidence](validation/nmt-extraction-bitmap-registry-20261011.json).

Earlier NMT `89dc6a3e`: managed/companion audio inner dispatch is committed through
one format-admission adapter;17 families plus SEQ/VAB, WAV copy and PSS limits.
All94 selected checks pass, seven new; portable927/0 and Windows332/0 had no scoped
findings. Original retirement/source/payload/default behavior remains.
[Evidence](validation/nmt-managed-audio-registry-20261011.json).

Earlier NMT `e9c74281` uses exact Shared `d9f9aec5`. Existing GUI/QB/TRG
CLI invoke actual registered script item/batch handlers through shared execution.
Capability schema/video fields remain; two managed script entries are additive.
All27 focused checks pass, four new, no skips. Full portable runtime/test927/0 and
Windows App-only332/0 have no scoped findings; both actual CLI payloads preserve
help/video fields and list scripts. Source/lease/token/publication and CLI conventions
remain. Native script interaction and conditional audio registration remain open.
[Evidence](validation/nmt-script-registry-20261011.json).

Earlier NMT `bbbc7c05` uses exact Shared `d9f9aec5`. Native reusable path
controls now sit beside Models/Levels export and Audio MIDI output; the mixed
global dependency drawer/source command is removed. Existing window picker,
settings/admission and retained source/preview/jobs remain. Final Windows App-only
332/0 and portable745/0 compile without scoped findings; both CLI payloads preserve
root help and capability schema/operations. Scoped WinUI review qualifies source,
not native resizing, keyboard/focus, picker or language/preview interaction.
[Evidence](validation/nmt-workflow-dependencies-20261011.json).

Earlier NMT `38373dab` uses exact Shared `9a15962e`. GOB archive browsing
now reuses Shared's generated seekable snapshots; GUI/CLI extraction uses the same
validated chunk copier and the existing staged publisher. Complete concatenation
arrays are removed from these paths, with per-chunk codecs and parent/index arrays
explicitly retained. Integrity/size gates, names, callbacks and array compatibility
remain. All50 executed checks pass,18new, including configuration bytes from three
real DS carts. Four unchanged full-corpus checks remain unrun. Portable production
compiled; four test-token findings repaired by tests-only620/0. Windows App-only
332/0 passes, zero scoped findings. Four committed inputs/artifacts/18 unchanged
qualified references match. Exact pin and inherited source/staging/locks/peer are
preserved. [Evidence](validation/nmt-gob-cursors-20261011.json).
[Active work](../WORKING-STATE.md).

Owning Strict/mobile/CLI conversion remains integrated at `e49f4394`: original
errors/tokens and ordered process/stage/input/source retention qualify148 checks,
including two golden-PCM conversions. [Evidence](validation/nmt-owned-conversion-20261011.json).

Previous components retain their exact-source receipts below. BMT canonical
picker/composition handover remains pending. Remaining encoded paths, native
playback and full fidelity/quality/licensing/platform/release acceptance remain
open. No next source edit occurs before an exact-file claim.

The inherited NMT inventory contains research, tests/goldens, docs and tooling;
no inherited dirty GUI/reader/media runtime implementation remains. Preserve
staged SampleGenerator deletions and root README. Research assertions and golden
updates require their own reviewable checkpoints and are not migration acceptance.

#### Current route dispositions

This is the concise application view. Detailed component receipts below remain
bound to their recorded source; later repairs do not make old checks current.
The application handoff links here rather than maintaining another current plan.

NMT 4b18e0d2 retains exact Shared 4c75810f. NDS now uses one bounded byte/stream metadata grammar and the existing CUT snapshot/retirement holder; actual GUI/CLI jobs retain original bytes through source replacement and output aliases. Full portable/test/Windows builds, 81 ordinary cases including 20 new cases, three original DS carts and exact six-file CLI extraction pass. Three CUT sweeps and native/global acceptance remain open. [Receipt](validation/nmt-nds-streaming-20261012.json).

NMT 3e33de81 adopts exact Shared d16f3e87 for Scripts destination controls. The actual pane reuses shared editing, picker/validation, localization and automation, preserving automatic/manual defaults and captured job destinations. Canonical WinUI and all-reference consumer Windows builds pass; native interaction remains queued. [Receipt](validation/nmt-scripts-output-folder-20261012.json). NMT a1c67e03 closes the NDS listing/read generation gap with one captured handle and existing Shared ownership. Forty focused cases/eight new and three original cartridge cases pass; Full portable/test and Windows successors have no changed-file findings. [Receipt](validation/nmt-nds-captured-source-20261012.json). Wider native acceptance remains open.

NMT 388e15b2 extends the same captured-handle route to PRE, Compressed PRE, PKR, DDX, BON, ZIP and CUT without parser changes or snapshots. Independent source ranges, metadata, both member APIs and empty-PRE rejection pass in 139 focused cases/eight new. Fifteen explicit corpus cases remain unrun. Full portable/test and Windows builds have no changed-file findings. [Receipt](validation/nmt-captured-archive-sources-20261012.json).

NMT 2c045137 adopts exact Shared 2f7d09ae for all five remaining output-folder footers, joining Scripts. Actual Shared controls own editing, picking, validation and localization; default/manual policies and captured jobs remain in adapters. Bitmap legacy IDs are preserved. Canonical WinUI and all-reference Windows builds and post-build WinUI reviews pass; nine inherited Video diagnostics remain, none introduced. Native interaction stays queued. [Receipt](validation/nmt-output-folders-20261012.json).

NMT 993566a1 retains exact Shared 2f7d09ae and integrates bounded SDAT browsing/extraction through existing source owners, stream readers and staged output. NDS/CUT reuse the unchanged admission loop. Full portable/test/Windows and 132 affected cases/34 new pass, including one bounded original metadata fixture. No introduced diagnostics; native/global acceptance remains open. [Receipt](validation/nmt-sdat-streaming-20261012.json).

NMT 7ae245e5 retains exact Shared2f7d09ae and captures WAD/HED and J2ME/Zodiac sources through existing readers and owners. Complete ordered HED selection and retirement-before-publication are retained; borrowed mobile inputs preserve cursor/lifetime. Full portable/test graph, Windows and 197 affected/11 new cases pass,0 introduced scoped findings. Native/global acceptance remains open. [Receipt](validation/nmt-companion-capture-20261012.json).

NMT `ce25765d` at exact Shared `2f7d09ae` captures PAK main/PAB sources, preserving raw ranges and weak wrapped reloads through existing preparation/owners. Full portable/test and Windows builds plus 139 affected/20 new cases pass, with no introduced scoped findings. Native/global acceptance remains open. [Receipt](validation/nmt-pak-capture-20261012.json).

NMT `17a8b10e` at exact Shared `2f7d09ae` captures original JAMDAT numeric chunks for listing, members and weak reloads through existing owners. Public/parser rules and inherited corpus-test bytes remain. Full portable/test and Windows builds plus 67 affected/8 new cases pass, no introduced findings; native/global acceptance remains open. [Receipt](validation/nmt-jamdat-capture-20261012.json).

NMT `2735da66` at exact Shared `2f7d09ae` reuses original DTRZ stream grammar through captured primary listing/member reads; the independent path fallback is removed. Full portable/test and Windows builds plus 92 affected/5 new cases pass, no introduced findings. Borrowed cursor/lifetime and original assertions remain; native/global acceptance stays open. [Receipt](validation/nmt-dtrz-capture-20261012.json).

| Destination | Shared implementation and consumer integration | Remaining implementation | Acceptance |
| --- | --- | --- | --- |
| Shell / Settings | Existing shell, sources, pickers, localization, session panels and window progress | Remaining domain strings; no additional generic shell owner identified | Live language/themes/DPI, pending pickers, reentry and shutdown remain open |
| Data / Scripts | Shared structured layout/search/details, exact original-byte Contents with retained source ownership, staged exports and bounded classic/sectioned QB reads; complete source admission and existing cancellation | Legacy backend buffering and required parsed-graph/decompiler storage | Real streamed archive/native replacement, large-input, keyboard and localized checks remain open |
| Textures / Bitmaps | Shared browsers, List/Thumbnail/search/checks, image controls, exact DS source palettes and portable jobs | Format-specific buffering, decoder latency and applicable fidelity | Source/companion/cache, mip/frame/channel, cancellation and retirement coverage remains open |
| Audio | Shared native transport/waveforms, ordered owning process/stage/input/source retirement, portable operations and progress | Remaining encoded fallback paths and codec revisions | Native clocks, sound-bank rendering, archives and large-batch cancellation remain open |
| Video | Shared native playback/posters/fallback ownership; application STR/VID1 codecs/operations with unused VID1 bridge retired; capacity-aware readiness, reused audio metadata, bounded archived SFD/Bink conversion input and bounded TGR/SMO discovery | Internally buffering sources and codec fidelity. The malformed-STR audio whole-payload fallback was removed at `e7b0ce62`; fixed carried raw groups now use staged output ([NMT disposition](../../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md#route-disposition)). | First frame, A/V timing, track/seek, archive scan/replacement and drainage remain open |
| Models | Shared browser/native host/inspection/jobs; portable GBA clips, staged Viewer GLBs and combined-output receipts | Richer materials/animation, within-clip accounting and actor appearance retain explicit adapter work | Native conversions/picking/thumbnails and animated GLB/Blender fidelity remain open |
| Maps / Levels | Shared 2D layers, native world/inspection/camera presentation and source navigation | Unsupported world semantics and game rendering extensions retain compatibility | Picking/reveal, camera/focus continuity and source replacement remain open |
| Archive / Unpack | Shared independent window services/search/progress, retained application operations, bounded staged JAR/GOB/DTRZ/NDS extraction with original validation and partial-success rules | Other eager adapters; initial ROM/carver memory and extraction limits | Independent inputs, loaded cancellation/localization and storage-fault coverage remain open |
| Hash Reviewer | Shared BrowserWorkspace and image presentation; original candidate/search/paging adapters | No additional generic layout owner identified in this bounded review | Resize, focus, collapse during decode, language, theme and DPI remain open |
| Quality / Release | Scoped source-bound checks and preserved Git checkpoints | Inherited-input reconciliation, dependency/licensing, callable reviews, graphs, duplicate/analyzer remediation | Clean recursive locked builds/publishes, Linux binaries and applicable macOS checks remain open |

Seven Explore panes, three independent tools and Settings remain registered.
Specialized CLI inspection/animation commands do not imply empty GUI destinations.
No route is declared fully migrated or release-ready by this common-workflow pass;
M1-M6, TB1-TB6, deferred AWE acceptance and shared fidelity remain active.

#### Component receipts

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| GOB entry snapshots / extraction | Existing Shared generated snapshot and staged output reused; one application chunk copier retains game checksums/trailers/order/2GB limit and array API | NMT `38373dab`, exact unchanged9a15962e; actual archive-source OpenRead and GUI/CLI extraction share it | All50 checks pass,18new, three actual DS configuration entries; four unchanged corpus sweeps unrun. Initial portable931/0 has four test-token findings, fixed via tests-only620/0; Windows App-only332/0, zero scoped findings. Four committed inputs, artifacts,18 qualified references preserved. Per-chunk/parent memory, native storage/source replacement, platform/quality/release remain open. [Evidence](validation/nmt-gob-cursors-20261011.json). |
| Contextual dependency options | Shared native wrapping path/status/browse/reset control; native retained expanders and capped MIDI scrolling | NMT `bbbc7c05`, exact clean Shared `d9f9aec5`; Models/Levels export and Audio output use actual controls and existing window owners | Actual Shared and consumer builds pass; nullable repair qualified by final Windows332/0 and portable745/0 with no scoped findings. Both CLI payloads retain help/capability output. Native layout/focus/pickers/language acceptance and global warning/platform/release obligations remain open. [Evidence](validation/nmt-workflow-dependencies-20261011.json). |
| Executable script registration | Existing script handler and Shared sequential batch registered; application composes them with unchanged video registration | NMT `e9c74281`, exact unchanged clean `d9f9aec5`; actual GUI/QB/TRG CLI typed invocation and capability reporting | All27 selected checks pass, four new, no skips; portable927/0 and Windows332/0 with no scoped findings. Actual payload smokes preserve help/schema/video and add scripts. Sources, callbacks, outputs and cancellation receipts remain. Native interaction, conditional audio/other registration and global fidelity/quality/platform/release remain open. [Evidence](validation/nmt-script-registry-20261011.json). |
| Blender process and retirement lifecycle | Existing Shared streaming process with streamed input and bounded diagnostics; owning transaction, DDX input projection and command/workflow retry; deferred animation teardown | NMT `4986ed91`, exact recorded/clean `eca28fb0`; actual GUI/CLI Blender callers retain package/importer, arguments, stages and output accounting |52 Shared +95 NMT pass,17new including configured Blender. Final portable312/0 and Windows332/0, zero scoped findings; all63 descriptors/help/schema retained. Real Windows boombox outputs,21 frozen inputs/five artifacts/post-build review bound. Modern writer/package reuse, native interaction, fidelity/global gates remain open. [Evidence](validation/nmt-blender-lifecycle-20261011.json). |
| Model/GBA registration and Viewer publication | Existing shared registry/writers, nine GLB/Blender/Both routes; exact original documents/options/observers/GBA policies; shared staged Viewer payload and known source guard | NMT `00a681ef`, exact unchanged clean `d9f9aec5`; actual Models/Levels/animation/CLI callers and per-job state retained |98 focused + original configured Blender 5.1 smoke pass,15new. Portable927/0/Windows332/0, zero scoped findings; actual old54/schema/help preserved with63 entries.18 sources/three artifacts/post-build review bound; native, specialized Blender reuse and global gates open. [Evidence](validation/nmt-model-export-registry-20261011.json). |
| Archive/texture/bitmap registrations and cleanup | Existing handlers,17 archive/15 texture/one bitmap operation; conditional routes preserved; scalar CLI metadata and marked-input ownership retained | NMT `f008e41f`, exact unchanged clean `d9f9aec5`; actual GUI/CLI inner dispatch, worker/presentation drain and pane/command retry |109 focused plus one original real-game TIFF case pass,21new. Narrow finding repairs; final tests620/0/Windows332/0, zero scoped findings. Both CLI payloads retain old21 fields/help with54 entries; two output smokes pass.26 source hashes/three artifacts and post-build WinUI review qualify source; native/global gates remain open. [Evidence](validation/nmt-extraction-bitmap-registry-20261011.json). |
| Managed audio registrations | One format-admission adapter and unchanged audio handler;17 managed families plus SEQ/VAB requirement registered together, WAV copy explicit | NMT `89dc6a3e`, exact unchanged clean `d9f9aec5`; actual common GUI/CLI inner dispatch and capability composition | All94 checks pass, seven new, no skips. Portable927/0 and Windows332/0, zero scoped findings; both actual CLI payloads retain schema/help/script/video and report21 entries. Rate/payload/source/companion/cancellation/retirement behavior preserved. Native interaction, conditional/buffering/fidelity/global quality/platform/release remain open. [Evidence](validation/nmt-managed-audio-registry-20261011.json). |
| Owning audio conversion integration | Shared `9a15962e` owns stderr-only process lifetime; existing ordered owners retain actual stages, prepared inputs and borrowed sources | NMT `e49f4394` records clean exact pin and integrates Strict/mobile/actual CLI routes; legacy runner and transaction contracts remain | All148 checks pass,28new, including two real golden-PCM cases; corrected portable927/0, tests-only620/0 and Windows976/0, zero scoped findings. Sixteen inputs/artifacts/18 references bound; inherited staging/locks/peer preserved. Three existing cleanup cases strengthened for accepted retention order; initial failures retained. Unmarked cleanup, native/platform/quality/release remain open. [Evidence](validation/nmt-owned-conversion-20261011.json). |
| Owning ordinary conversion entry | Shared `9a15962e`: existing StreamingMediaProcess owns stderr-only conversion; original nonzero results, grace timing, cancellation and retry marker retained | NMT adoption now recorded at `e49f4394`, above | 48 passes, six new; corrected affected Full458/0, no scoped findings after two initial finally-throw findings repaired. Four inputs/payload match; legacy runner and orphan regression unchanged. Inherited-stderr, native/platform/release gates remain open. [Evidence](validation/owning-conversion-runner-20261011.json). |
| Streaming decoder job retirement | Shared `d6a3dd00` reuses StreamingMediaProcess; queried Windows job zero precedes root/callback/input drains; failures retain retry ownership | NMT `27a3742f` commits exact clean pin; actual Full portable and Windows dependency graphs compiled | Seven new cases; 167 unique Shared checks qualified after two initial resource-sensitive failures pass targeted retry. All 29 VID1 checks pass without skips, including real audio parity and MP4 conversion. Full consumer1361/0 and977/0, zero scoped findings; 18 rebuilt references and inherited staging preserved. Ordinary runner/caller, preassignment/portable orphan limits, GUI A/V, clean/publish/quality remain open. [Evidence](validation/nmt-streaming-job-retirement-20261011.json). |
| Video status localization | Existing application Audio/Bitmap catalog labels and Shared metadata notifications | NMT `5388fc68`, exact clean `37bf7f6b`; status cell, badge and full metadata refresh on language changes, pending remains blank in the table | Full Windows333/0; four shifted findings match preceding build, none introduced; scoped WinUI review. One committed input/current payload and 18 dependencies preserved. No mirrored/codec tests for display-only change. Retained-row native English/pseudo switching and full readiness remain open. [Evidence](validation/nmt-video-status-localization-20261011.json). |
| Archive video discovery | Existing NMT TGR/SMO gates use four/sixty-byte reads and actual length; Shared bounded snapshot handles unknown/forward SMO | NMT `4ca18569`, exact clean `37bf7f6b`; scan cancellation, retained cleanup prerequisites/source lease and shutdown scan drain integrated | 54 passes, 20 new; two unchanged explicit corpus cases unrun. Initial portable graph had two repaired test-only errors; final tests620/0 and Windows333/0 pass. Nine shifted pane warnings match the preceding build; no introduced finding. Seven committed inputs/three artifacts/18 references preserved. Actual archive GUI, internally buffering sources, benchmarks and wider readiness remain open. [Evidence](validation/nmt-video-discovery-20261011.json). |
| Async input retirement | Existing NMT projection admits async-only single/list owners through Shared MediaInputOwner; sync/dual paths, order, deduplication/cache preserved | NMT `0fa5ec2b`, exact clean `37bf7f6b`; actual failed prepared-owner markers now block later source leases | 58 passes, three new regressions; two unchanged explicit codec cases excluded. Full portable 928/0, Windows 333/0, no changed-file findings; three committed inputs/artifacts and 18 unchanged dependencies. Native/descendant shutdown and full acceptance remain open. [Evidence](validation/nmt-async-retirement-20261011.json). |
| Mobile compressed audio publication | Shared borrowed ranges/process inputs, existing strict PCM16 publisher and shared-backed owned-process runner; one GUI/CLI token path | NMT `9911e037`, exact clean `37bf7f6b`; MP3 recovery, codec probes, notices, errors, stems and deadline remain; output-WAV array and independent uncancellable wait removed | 224 focused plus 2 real AMR/Vorbis golden-PCM passes, 28 new cases. Full portable 935/0 with seven test findings repaired through tests-only 620/0; Windows 333/0, no final scoped finding. Six committed inputs/three artifacts/18 references match. Encoded probes, actual MP3/native and stronger canceled-child retirement remain open. [Evidence](validation/nmt-mobile-conversion-20261011.json). |
| JAR extraction and archived SFD/Bink input | Existing Shared snapshots/staged publication/process-input ownership and original JAR copy/CRC and converter pipelines | NMT a0526745, exact clean 37bf7f6b; original identities, naming, callbacks, audio maps and source/lease ownership remain | 61 passes, 28 new. Final portable 928/0 and Windows 333/0 have no scoped finding after 13 initial repairs. Six committed built inputs/18 references match. Native/real-codec/storage, inherited-source, platform/quality/release remain open. [Evidence](validation/nmt-jar-media-20261011.json). |
| Validated JAR member streams | Shared generated snapshots and existing owning cursor; one copy/CRC and capture/retirement implementation | NMT ddd5cdcf, exact clean 37bf7f6b; original identity, limits, errors, gate and source/lease ownership remain | 82 passes, 13 new; all 11 original JAR and 58 affected stream regressions pass. Full portable 928/0 and Windows 333/0 have no scoped findings or rerun. Current array/snapshot allocation observations retain disk/decoder costs; extraction and other eager paths remain. Native, storage, broader corpus/platform/quality/release stay open. [Evidence](validation/nmt-jar-stream-20261011.json). |
| Carved N64/GBA entry streams | Existing Shared bounded snapshot and borrowed-memory reader; one raw factory reused with buffered entries | NMT858a32eb, exact clean37bf7f6b; array copies, ordinal/extent/occurrence, logical seek, cancellation and one source owner remain |58 passes,27 new; Full portable928/0 and Windows333/0 have no scoped findings; no rerun. One warmed8 MiB observation reduces managed allocation while increasing copy/hash time; temporary disk remains O(N). Original carver/corpus sweeps unmodified/not repeated. Native/storage-fault, wider buffering, quality/platform/release remain open. [Evidence](validation/nmt-carved-stream-20261011.json). |
| Specialized CLI retained outputs | Existing per-writer observer/reporter in placed/standalone DDM, authored PSP archives and PS2 worldzones; one extracted test console helper | NMT1aeafe95, exact clean37bf7f6b; original verbose/errors, counts/exits, companions, all-level continuation and source disposal stay |77 affected passes, eight new; one old Blender smoke skip.32 actual Khronos zero-issue validations. Full portable928/0 and App-only Windows333/0, zero scoped findings; no rerun. Original worldzone regression/fixture and18 references unchanged; seven built inputs match. Native/fidelity, clean platforms/publishes and global quality/licensing remain open. [Evidence](validation/nmt-specialized-retained-20261011.json) |
| Common batch CLI retained outputs | Existing synchronous publication observer and one reporter; per-input copied paths; original planners/dispatchers stay | NMTa22c4568, exact37bf7f6b; seven ExportFiles consumers; continuation, relative/mirrored paths, counts/errors/exit/cancellation preserved | Combined latest58 passes/one old Blender skip, eight new cases and19 Khronos zero-issue outputs. Invalid old positive layout fixture corrected; success assertions and strict malformed rejection retained. Initial portable936/0 with eight test findings repaired; final Tests-only620/0 and Windows333/0 have zero scoped findings.18 unchanged references and committed source correspondence. Specialized adapters are qualified in the newer row above; native/global acceptance remains open. [Evidence](validation/nmt-mesh-batch-retained-20261011.json) |
| GBA/ordinary mesh CLI retained outputs | Existing per-writer observer reaches per-clip and ordinary dispatch; copied confirmed paths report only partial outcomes | NMTfc9daaf5, exact37bf7f6b; original error/cancellation/count/exit/stems/order/source policy preserved; shared bounded validator reused |47 passes, five new;13 Khronos zero-issue outputs. One original unconfigured Blender smoke skipped;217-clip sweep not repeated. Final incremental portable313/0, Tests-only620/0, Windows333/0; zero scoped findings,18 unchanged references and committed input correspondence. Native/fidelity, other batch routes and global acceptance remain open. [Evidence](validation/nmt-gba-retained-cli-20261011.json) |
| STR metadata census | Existing complete frame-sector census supplies original audio presence; separate search removed; bounded headers only | NMTf96b955e, exact37bf7f6b; standalone detection, timing/grouping, XA/predictor history, cancellation and source owners preserved |123 passes,20 new; original4,035-video manifest/331 STR accepted. Final Full portable928/0 and Windows333/0; zero introduced scoped findings, inherited40/17 occurrences,18 unchanged references and committed source correspondence. Native/A/V, malformed XA and global acceptance remain open. [Evidence](validation/nmt-str-metadata-20261011.json) |
| VID1 startup | Existing queue target bounded by admitted capacity; validated headers/counts reused by existing Ogg/PCM producer; same native player clock | NMT6c6d838d, exact37bf7f6b; original packet bytes/granules, track support, seek/cancellation and source leases retained |156 passes,12 added; Full portable929/0, App-only Full Windows334/0, zero changed-file findings and18 unchanged references. Six built inputs match committed source. Native first displayed frame/A/V timing and wider codec/fidelity/quality/platform/release remain open. [Evidence](validation/nmt-vid1-startup-20261011.json) |
| Classic QB stream parsing | Existing Shared range reader/snapshot; one token grammar with a bounded64KiB window; sectioned parser retains its actual buffered path | NMT55d38330, exact37bf7f6b; metadata, uncached details and GUI/CLI export pass original tokens and retain source owners |177 distinct passes,29 new, including existing QB corpus;43 revised-call reruns. Initial portable939/0, final tests620/0 and Windows334/0. Ten introduced warnings fixed; eight preexisting touched-file TRG findings remain inherited.18 unchanged references; source/payload correspondence. Sectioned/legacy buffering, graph costs and real streamed archive/native acceptance stay open. [Evidence](validation/nmt-qb-streaming-20261011.json) |
| Combined-writer output receipts | Borrowed synchronous observer after each normal writer return; existing Shared sequencing; independent path snapshots and original errors | NMTc2267886, exact37bf7f6b; Models/Levels retain partial outputs without changing CLI, writers, complete-item counts or source/job owners |37 passes, ten new; nine Khronos validations0errors/0warnings; one original configured-Blender smoke unrun. Initial portable930/0 and Windows337/0 findings repaired; corrected incremental portable314/0 and final Windows334/0 have zero changed-file findings.18 qualified references unchanged. Native, writer-throws-after-file, GBA clip/loss/fidelity and wider acceptance remain open. [Evidence](validation/nmt-combined-output-receipts-20261011.json) |
| GBA Viewer staged publication | Existing Shared generated-stream publisher protects prior destinations; no new payload copy, writer or source/job owner | NMTfb2b8ca9, exact37bf7f6b; original bytes/names/parser/Interchange/Blender paths and confirmed postcommit result preserved | Seven passes, three new real-source staging boundaries; six Khronos validations0errors/0warnings. Full portable929/0, App-only Windows334/0, zero changed-file findings,18 unchanged qualified references. Native, parent/transaction limits, noncooperative preparation and combined-writer partial outcomes remain open. [Evidence](validation/nmt-gba-staged-publication-20261011.json) |
| Hash Reviewer layout | Existing Shared BrowserWorkspace supplies rounded panels, splitter, collapse/keyboard and session-only width/state | NMT15cd69bf, exact37bf7f6b; original300-pixel image panel,22 named controls/four IDs and candidate/preview/source owners retained; localization/disposal integrated | App-only Full Windows334/0, zero changed-file findings,18 qualified references unchanged; static preservation/scoped review pass. Native resize/focus/collapse-during-decode/language/themes/DPI remain open. [Evidence](validation/nmt-hash-reviewer-layout-20261011.json) |
| GBA per-clip processing / partial outcomes | One portable game operation, existing Shared sequencing, immutable result snapshots; explicit skips and original fail-stop errors retained | NMT26fa5974; GUI/CLI preserve Viewer/Interchange policy, static poses, stems/order/filenames/helper/counts and original source/rig/job ownership; exact clean37bf7f6b |15 passes, including unchanged217-clip CLI coverage; five Khronos validations0errors/0warnings. Full portable929/0, Tests-only620/0, final Windows334/0; zero changed-file findings,18 qualified references unchanged. Native/live-language checks, direct non-atomic writes and combined-writer within-clip partial reporting remain open. [Evidence](validation/nmt-gba-clip-outcomes-20261011.json) |
| Live window progress / animation terminal results | Shared37bf7f6b retains immutable DocumentText labels in the existing progress controller, one borrowed language listener, outside-lock formatting and reentry/retirement fences | NMT2224af59, exact clean37bf7f6b; thirteen adapters/catalog paths; archive/unpack duplicate relabeling removed; original jobs, sources, output policy and guarded status retained | 21 affected passes, eleven new; Shared Core.Tests759/0, WinUI537/0, one locked project-reference NMT Windows978/0. Zero introduced scoped findings; two Shared inherited occurrences map to unchanged source. Source/commits match; live native language/jobs/shutdown, GBA partial per-clip outcomes, dependency/platform/quality/licensing/release remain open. [Evidence](validation/nmt-live-progress-localization-20261011.json) |
| Retained model export status / video List metadata | Existing Shared keyed window status and thumbnail metadata; NMT display-only adapters | NMT `4ca04234`, unchanged exact clean `42cdb1d3`; conversion/PNG/GIF results and live unknown captions | One App-only Full Windows334/0, five committed sources and unchanged qualified references; zero introduced findings, four inherited adapter occurrences.22 templates statically validate; no GUI claim or unchanged-suite rerun. Native language/metadata/pseudo-localization and wider acceptance remain open. [Evidence](validation/nmt-model-video-localization-20261011.json) |
| Resolved scene input diagnostics | Shared `42cdb1d3`: actual claimant release; conservative mixed/control classification; original failures retained | NMT `9bd5e827`, exact canonical pin; workers/native owners drain before task pruning and dependent source release | Shared native649/0, Tests46/0; NMT portable747/0, Tests620/0, initial Windows546/0 and final App-only334/0 with fixed IDE0011/unchanged references.93 focused passes/zero failures/skips; unchanged worldzone CLI and real archive checks. Native, dependency, platform/quality/release acceptance remains open. [Evidence](validation/nmt-resolved-scene-cleanup-20261011.json) |
| Native scene shutdown retry | Shared `9a41ed39`; exact mapped input release after actual preparation/native proof; original fault tasks and unrelated blockers preserved | Actual Shared Request/Controller/Presenter integrated; NMT stays `c8dab191` / exact `7f043f9a`, no application pin adoption | Initial native649/0, final incremental native108/0, final portable Tests46/0;40 affected passes, eleven new. Three new test findings fixed; eleven unchanged production diagnostic signatures and two exception-class findings remain inherited. NMT historical-error reconciliation, staging-tail classification, native fault/source replacement and release checks remain open. [Evidence](validation/native-scene-request-retirement-20261011.json) |
| Prepared native input retry | Shared `7781d658`; claimant retries only settled existing ordered-media-owner failures; public/arbitrary owners remain one-shot | Existing PreparedScene route compiled in native assembly; NMT stays `c8dab191` / exact `7f043f9a`, no consumer adoption yet | Native assembly649/0, final portable Tests46/0;29 managed passes, eight new. Five narrow test S5034 exceptions, two inherited exception findings; runner cleanup correction/recovery recorded. Shared request integration continues in the shutdown row above; historical evidence remains bound to this source. Actual native fault acceptance and release readiness remain open. [Evidence](validation/native-scene-source-retry-20261011.json) |
| Raw buffered archive cursors | Existing Shared disk snapshot and cursor preserve stored ranges, occurrences, mutation isolation and companion precedence; compressed and explicit array paths remain | NMT `c8dab191`, production OpenRead; deliberate concrete Stream storage migration; exact `7f043f9a` unchanged | Full portable runtime314/0, App-only Windows334/0 and Tests-only620/0;145 affected passes,18 new, three corpus compatibility checks, zero changed-file findings. 8 MiB synthetic opening:8,388,696 to8,568 managed bytes;3.510 to13.914 ms, with private temporary disk. Native/storage-fault/global-memory/quality/platform/release remain open. [Evidence](validation/nmt-buffer-raw-snapshot-20261011.json) |
| Mesh failed-input retirement | Common known-marker projection reuses existing ordered owners; unchanged audio cache/order; source-last explicit retry and settled export-drain errors | NMT `03911c50`, actual preview/thumbnail and Models/Levels batch/PNG/GIF callbacks; exact `7f043f9a` unchanged | Full portable runtime314/0, final App-only Windows334/0 and Tests-only620/0;30 focused passes, twelve new, zero failures/skips/changed-file findings. Two test-only S3877 exceptions document deliberate cleanup faults; original findings remain. Native failure/replacement/reentry, preview task faults, cancellation callback latches, wider buffering/quality/platform/release remain open. [Evidence](validation/nmt-mesh-input-retirement-20261011.json) |
| Ordinary DDM scoped DDX preparation | Existing bounded owning snapshots; complete catalog/range validation and original cursor close before LIT; requested DDS only | NMT `d229f6cc`, production parser; explicit `DdxTextures` to independent `DdxTextureNames` contract change; prepared document owns used PNGs; exact `7f043f9a` unchanged | Full portable runtime314/0, App-only Windows334/0, final Tests-only620/0;73 focused passes including eight new cases and actual GLB pixel readback after original input closure; zero changed-file findings. Successor failed-input transfer is recorded above; native/corpus/storage, memory/performance and release acceptance remain open. [Evidence](validation/nmt-ordinary-ddm-snapshot-20261011.json) |
| DFF thumbnail companions | Bounded ordered query/content fingerprinting; original loose/archive/LOD resolution and nearest-preceding fallback; DFF recipe v2 | NMT `dab86496`, production thumbnail parser/resolver/adapter; exact `7f043f9a` unchanged | Full portable runtime314/0, App-only Windows334/0 and Tests-only620/0;111 focused passes, zero skips. One inherited S6444 signature, zero introduced; native thumbnail pixels/replacement, companion winner provenance and release acceptance remain open. [Evidence](validation/nmt-dff-thumbnail-companions-20261011.json) |
| DFF declared texture sampling | Source sampler retained; existing Shared per-material samplers and bindings, complete original UVs and preparation correspondence | NMT `2f6f89da`, production native model normalization; exact `7f043f9a` unchanged | Full portable929/0 and App-only Windows334/0;187 affected checks pass, zero scoped findings. Companion/recipe adoption is implemented in the row above; native pixels, engine cached-TXD precedence, richer mip/material fidelity and native thumbnail capture/replacement remain open. [Evidence](validation/nmt-dff-texture-sampling-20261011.json) |
| Texture browser shutdown retry | Existing presentation attempt is shared; normal clear resets scrolling, shutdown clear omits retired-control reset | NMT `0105cfac`, one adapter; exact `7f043f9a` stays | App-only Windows334/0, one fixed source/six unchanged references and zero scoped findings. Native repeated/reentrant disposal, loader/outer-pane failure retry and broader lifecycle acceptance open. [Evidence](validation/nmt-texture-browser-retirement-20261011.json) |
| MIDI/SMAF bounded PCM | Existing Shared generated snapshot; synthesis/options/limits/preflight/publication stay | NMT `9e668a2c`, two adapters and two new cases; exact `7f043f9a` | Combined portable929/0, App-only Windows334/0, fixed committed source/six unchanged references. 124 aggregate focused passes include six original SMAF checks; native MIDI/cleanup-fault/storage acceptance remains open. [Evidence](validation/nmt-audio-source-buffering-20261011.json) |
| Archived/renamed ATRAC source conversion | Existing Shared process-input ownership plus unchanged exact ATRAC3+ fact/loop wrapper; other-codec fallback remains buffered | NMT `9e668a2c`, Core operation and actual nonphysical GUI preparation/export; prepared/physical routes stay | Same affected gates, seven new synthetic source/trim/failure cases and unchanged anchors; no changed-file findings. Actual ATRAC/native/corpus and inherited best-effort cleanup boundaries open. [Evidence](validation/nmt-audio-source-buffering-20261011.json) |
| Audio known-metadata search | Existing Shared filter/coalesced projection; no eager decoding or new owner | NMT `9e668a2c`, exact tile metadata notifications/unsubscribe; focus/check/player stay | Actual Windows adapter compiles; no changed-file findings. Native search/arrival/language/replacement/retirement acceptance open. [Evidence](validation/nmt-audio-source-buffering-20261011.json) |
| Exact PCM16 WAV output | Shared existing RIFF encoder plus exact borrowed/header/path APIs; bounded writes remove second whole-PCM byte array | NMT `2a257502`, thin writer and regression checks; exact `7f043f9a` | Combined Windows978/0; NMT portable1362/0, ten WAV and27 WiiDSP passes; Shared ten passes. Zero introduced scoped findings; native/storage/endian boundaries open. [Evidence](validation/nmt-pcm-wave-export-20261010.json) |
| Native preview panning | Shared gesture implementation reused by images and NMT video; original admission, offsets and capture semantics | NMT `2a257502`, exact `7f043f9a`; clear/unload/disposal ends borrowing and retains failed release | Shared final WinUI104/0, combined consumer Windows978/0; zero introduced scoped findings, narrow remountable CA1001 exception. Native pointer/transport/remount/shutdown remains open. [Evidence](validation/nmt-scroll-pan-20261010.json) |
| Window operation progress | Shared controller/scope/snapshot, window services and native renderer; display ownership only | NMT `2d7da1b3`, eight workflows; exact `a5e160b0`, old singleton removed | Affected dependency/app Windows978/0; ten focused passes, Shared WinUI104/0/test-only326/0. No introduced scoped signature; narrow disposal exception documented. Native multiple-window/reentry/shutdown remains open. [Evidence](validation/nmt-window-progress-20261010.json) |
| Independent input/settings picker ownership | Existing window services, panel retained reads/failed-lease retries and pane task drainage; no new source/job owner | NMT `7967c71d`, six model/animation inputs and two shell-admitted settings pickers; exact `8719c12c` | Final App-only Windows334/0, three fixed sources/six unchanged references, zero scoped/introduced signatures; initial338/0 private-type findings repaired. Native input/source/reconciliation/shutdown and complete recovery remain open. Window progress extraction is recorded above. [Evidence](validation/nmt-independent-inputs-20261010.json) |
| Source-opening admission and navigation | Existing workspace exclusive operation and captured window services own chooser/adoption/leased continuation; no new owner | NMT `9dfe0b26`, six source panes and source-identified Levels-to-Models navigation; exact `8719c12c` | Final App-only Windows334/0, eleven fixed sources/six unchanged references, five inherited scoped signatures/zero introduced. Native picker/source/navigation/shutdown and inherited post-publication cleanup recovery remain open. Independent rig inputs are next. [Evidence](validation/nmt-source-actions-20261010.json) |
| Model/map/animation destination ownership | Existing scoped window services; path-only save selection explicitly eliminates empty placeholders | NMT `b7a5021a` migrates six folder/ten save calls, retaining inputs/options/names/confirmation; exact `8719c12c` | Final App-only Windows335/0, three fixed sources/six unchanged references, zero scoped/introduced signatures. Initial343/0 cancellation findings repaired; native save/overwrite/GBA/shutdown/job checks open. [Evidence](validation/nmt-model-map-destinations-20261010.json) |
| Output-folder picker ownership | Existing scoped window service supplies stock picker through the owning HWND | NMT `735f9b7d` migrates five callbacks; manual destinations and jobs unchanged; dismissal/disposal guards retained; exact `8719c12c` | App-only Windows335/0, five fixed sources, six unchanged references; six inherited scoped signatures/zero introduced, no introduced review blocker. Native picker/shutdown/job acceptance remains open; model/map save repair recorded above. [Evidence](validation/nmt-window-output-pickers-20261010.json) |
| Scripts panel composition | Existing Shared BrowserWorkspace owns cards, file/property collapse, splitters, localization and cleanup | NMT `2bfc4082` retains 20 original named controls, node toolbar, widths/minima, splitter IDs and source/reference/export owners; exact `8719c12c` | App-only Windows335/0, two fixed sources, six unchanged references, zero scoped/introduced warning signatures; no introduced review blocker. Native layout, keyboard/focus, reference/export/source/language acceptance remains open. [Evidence](validation/nmt-shared-script-layout-20261010.json) |
| Bitmap/Texture panel composition | Existing Shared BrowserWorkspace owns cards, file-list collapse, splitters, localization and cleanup | NMT `b0ee2a90` retains 40 named body controls, width proportions/minima, splitter IDs and image/source/export policy; exact `8719c12c` | App-only Windows335/0, four fixed sources, six unchanged references and zero scoped/introduced warning signatures; no introduced review blocker. Native layout, keyboard/focus, source/image/language acceptance remains open. [Evidence](validation/nmt-shared-image-layout-20261010.json) |
| Audio/Video panel composition | Existing Shared BrowserWorkspace owns cards, file-list collapse, splitter, localization and cleanup | NMT `655adbbc` retains 45 named body controls, proportional widths/minima, splitter IDs, central preview and playback/source/job policy; exact `8719c12c` | App-only Windows335/0, four fixed sources and six unchanged references; six inherited scoped warning signatures/zero introduced, no introduced review blocker. Native layout, keyboard/focus, source/language/playback acceptance remains open. [Evidence](validation/nmt-shared-media-layout-20261010.json) |
| Models/Levels panel composition | Existing Shared BrowserWorkspace owns cards, panels, splitters, localization and cleanup | NMT `894a94a2` preserves body controls, width defaults, splitter IDs, source Reveal and preview/job owners; exact `8719c12c` | Windows335/0, fixed sources, six unchanged references and no introduced scoped warnings. Native resize/focus/collapse/source continuity remains open. [Evidence](validation/nmt-common-presentation-20261010.json) |
| Audio/Video retained status | Existing Shared scoped keyed status messages retain immutable formatting arguments | NMT `8c5b831b` replaces terminal/preflight literals; counts, F2 timing, authority and diagnostics preserved | Windows335/0, fixed sources, six unchanged references and no introduced scoped warnings. Live language/job/native acceptance remains open. [Evidence](validation/nmt-common-presentation-20261010.json) |
| Presenter-owned camera retirement | Shared `d5d419fa`: publish attempts before callbacks, explicit retry, existing retained input owner | NMT `ebd776e0`, exact clean `8719c12c` over `23ea8347`; same methods with old disposal preamble retained; canonical Windows649/0, consumer979/0, fixed sources | Zero scoped findings. Actual owner-thread deferred capture/failure/reentry/replacement/shutdown, controls recovery and lower-level request/controller retry remain open. No complete graph recovery claim. [Evidence](validation/nmt-world-presenter-retirement-20261010.json) |
| Placed-scene inspection framing | Shared `048a1a58` borrowed camera; NMT `384995b7` exact native request/input/binding refresh | Exact `23ea8347`; Full Windows979/0, final App-only335/0; three source identities and six unchanged references | Zero scoped findings; original-token cancellation repaired. Native picks/framing/restoration/recomposition/source/language/shutdown and existing failed-disposal retry limitation remain open. [Evidence](validation/nmt-placed-inspection-camera-20261010.json) |
| Native checkbox format filters | NMT `2d7e907f`; existing Shared control across Audio, Video, Textures, Bitmaps, Models and Levels | Exact `00a36cff` unchanged; final App-only Full Windows335/0, six committed inputs and unchanged references |16 inherited scoped findings, zero introduced; visibility-only checks retain preview/export state, lazy rows and explicit source Reveal. Actual flyout/keyboard/localization/source/loaded-media GUI acceptance remains open. [Evidence](validation/nmt-browser-format-filters-20261010.json) |
| ADX GUI source delegation and audio retry ownership | NMT `d49b535f`; existing source converter, cached retirement projection and Shared ordered owners; six runtime/two test files | Exact `00a36cff` unchanged; portable933/0, repaired Tests-only620/0, Windows335/0, six passes, four portable/six Windows references unchanged | Zero final scoped findings; initial test-helper crash and findings retained. Preview/export retain failed inputs before original source leases and export normalization; reset/shutdown retries after worker drainage. Actual native/archive/storage/corpus and wider acceptance remain open. [Evidence](validation/nmt-adx-gui-delegation-20261010.json) |
| Unprepared KAT raw source conversion | NMT `6c7c9155`; existing Shared owning capture and KAT parser, raw nonphysical/no-cue GUI delegation | Exact `00a36cff` unchanged; portable929/0, App-only Windows335/0, 37 passes including14 new, four source hashes and six unchanged references | Zero scoped findings; public/prepared/physical/cue/audition routes and earlier outputs retained. Native/archive/oversized-entry, malformed-source/storage/corpus, per-entry/PCM/table buffers and wider acceptance open. [Evidence](validation/nmt-kat-source-conversion-20261010.json) |
| Unprepared ADX source conversion | NMT `84942fb8`, one Shared owning capture and original close before existing decoder/output | Exact `00a36cff` unchanged; portable929/0, Windows335/0, 31 passes, six unchanged references | Zero scoped findings; decoded PCM, actual archive/oversized-entry, qualified malformed-source, storage/native/corpus/benchmark and wider acceptance open. [Evidence](validation/nmt-adx-source-conversion-20261010.json) |
| Placed-DDM lazy DDX preparation | NMT `637120b7`, existing Shared owning snapshots and requested first-wins texture arrays | Exact `00a36cff` unchanged; portable930/0, App-only Windows335/0, 66 focused passes, six unchanged references | Zero introduced final scoped findings; ordinary DDM eager, native/private-corpus/storage/benchmark and wider acceptance open. [Evidence](validation/nmt-placed-ddx-snapshot-20261010.json) |
| Standard image preparation/texture decoding | Shared `c51ab0f3`; NMT `c418ede2`, bounded input capture and one explicit decoder/RGBA copy | Exact `00a36cff`; portable Full929/0, repaired Tests-only620/0, Windows979/0; Shared70 and NMT98 passes | Zero introduced scoped findings; native/private-corpus/storage/benchmark and broader acceptance remain open. [Evidence](validation/nmt-standard-image-stream-20261010.json) |
| Bounded headerless VAG/KVAG admission | NMT `7728f9c6`, existing Shared-backed bounded source worker | Full runtime 1362/0, repaired Tests-only 620/0, App-only Windows 335/0; exact `3a0ea1e2`, six unchanged references | 101 focused passes; zero introduced scoped findings. Native/real-game/OS storage acceptance remains open. [Evidence](validation/nmt-vag-source-probe-20261010.json) |
| Scripts terminal callback fence | NMT `d6f81be9`, existing generation advances before awaited cleanup | App-only Full335/0, 91 fixed inputs, six unchanged references; exact `3a0ea1e2` | Zero introduced findings; native delayed callbacks/retirement acceptance remains open. [Evidence](validation/nmt-script-terminal-fence-20261010.json) |
| Late native final-decline recovery | Shared `1f9b8f5a`, retained original input and optional owning application preparation | NMT `b5230add`, exact `3a0ea1e2`; initial Full988/0, final App-only 335/0 with six unchanged references | 35 actual windowless request/ownership checks pass; real late-player events, NMT conversion, tracks/clock and native retirement remain open. [Receipt](validation/nmt-late-native-recovery-20261010.md) |
| Bounded PRE browsing | Shared `540a0c77` generated snapshot; NMT `57cba4f6` full stored capture then unchanged LZSS | Exact `82fec37a`; portable1362/0, Windows979/0, 134 passes | Parent/ReadEntry arrays and native/real-game/storage-fault acceptance remain |
| Confirmed script publication | Shared `52038f57` exact returned result; NMT `cbb5058b` real writer receipt and canceled-row reconciliation | Exact `1de60757`; Shared Full326/0, 44 passes; NMT portable1362/0, Windows979/0, 59 passes | No new count/output/CLI policy; native row/source/retirement and broader acceptance open |
| Headless native admission | Shared Gallery `7451d679`, explicit admission route before Window creation | Initial Full950/0; final Gallery-only Full299/0 with six unchanged references; Actual hidden Admission01: 15/15 checks, completed/released, exit 0, no forced termination; 19 live MainWindowHandle samples all zero. Two generated fixtures (90,116 bytes) remained unchanged. Sampling does not enumerate hidden windows or exclude unsampled transient windows. | Bounded admission evidence only; no NMT full playback/GUI/fidelity qualification |
| Initial provider-decline fallback | NMT `558f9ee6`, existing conversion/cache inside initial native factory | Exact `3767732e`, historical Windows979/0; final Full 979/0, 167 fixed inputs, 0 inherited controller findings/zero introduced | Initial ffmpeg-only mechanism implemented; actual codec/native checks and late recovery remain open |
| Structured provider decline | Shared `ebfeeda9`, origin-qualified final-null marker; nested/same-chain propagation revokes eligibility, retaining identity | Full Media 687/0, 47 focused passes; two runtime files adopted at `3767732e` | Five scoped inherited findings/zero introduced; initial consumer mechanism integrated, native/codec/late-fallback/fidelity/release acceptance open |
| Original-container video preview | NMT `4f239fe3`, existing Shared Windows-first content-qualified SFD/Bink route | Exact `b027c8e2` unchanged; attempt1 failure and attempt2 339/0 with four repaired findings retained; final App-only Windows 335/0, 166 fixed inputs, seven unchanged references, zero final controller findings | No new test/native execution; ffmpeg-only/no-ffprobe, audio/tracks/seek/sizing/source/retirement/fidelity/release remain open |
| Unpack presentation | Shared `5ef99bf9`, same native status with growing plans and caller catalog; no new catalog keys | NMT `b4fd9f84`, exact `b027c8e2`; initial Full Windows 983/0 with repaired CA1859; final App-only 335/0, 166 fixed inputs, 7 unchanged references, zero final affected-file findings | Original recursive/retry/percentage/error/cancel/drain policies retained; native growing discovery, source/language/fault/retirement and fidelity acceptance open; no portable or GUI test claim |
| Archive Extractor presentation | Shared `3ac98080`, one native coalescing status and independent percentages; Dispose fix included | NMT `f73f797f`, exact `c2d87999`; tests-only620/0, initial Windows982/0, final App338/0, 43 focused passes | Immediate shutdown fence built with nine unchanged references; zero affected-file findings; actual native source/language/cancel/reentry/retirement acceptance open; Unpack adoption recorded in its own row |
| Archived THAW banks | `2b2d050a`, Shared-backed owning cursor and existing parser/converter | Actual export, child discovery and audition; portable/Windows builds pass | 51 focused passes; two explicit corpus tests and native/real-codec checks open |
| Audio/Video export presentation | `89c3590d`, existing typed Shared presenter | Actual native panes; Windows build passes | Introduced findings: zero; inherited debt and native interaction open |
| PVR mips | `659dcb02`, complete authored square twiddled/VQ chain | Existing Shared native mip selector; portable/Windows builds pass | 24 focused passes; native selector and wider game fidelity open |
| Bitmap export presentation | `05bdbc42`, existing typed Shared presenter | Actual native pane; Windows338/0,36 frozen inputs fixed | No changed-file findings; native interaction open |
| Parallel Texture export presentation | Shared `c50a07ae`, single native display; canonical backport `94bf7f9d` | NMT `232d2f8f`, original four workers/source ownership; Windows982/0,61 frozen inputs fixed | Zero introduced scoped findings; native default/custom/parallel/language/retirement checks open |
| Models/Levels checked-export presentation | NMT `b4460da4`, pinned shared native count/status display | Both actual panes; Windows338/0, exact94bf7f9d; original job/lease/cancel/drain retained | Zero introduced findings; native counts/cancel/reentry/language/retirement checks open |
| ZIP/DTRZ seekable reads | Shared snapshots, one app exact-size codec adapter | NMT `9cf15d99`; initial Full portable933/0, final tests-only620/0, Windows338/0, 82 focused passes; clean94bf7f9d | Native/storage/allocation acceptance and parent/PRE/QB buffering remain open |
| Scripts staged publication | Existing Shared staged writer; exact QB/TRG text | NMT `e948e89e`; Full portable930/0, final tests-only620/0, Windows338/0; 56 focused passes, clean94bf7f9d | QB buffering, cancellation accounting and native/cleanup fault checks remain open |
| Scripts export presentation | NMT `87a67ed2`, pinned shared native counts/captions/coalescer | Actual pane; Windows App338/0, exact94bf7f9d; six unchanged references reused | Zero introduced findings; native counts/source/cancel/language/reentry/retirement checks and callback-retention gap remain open |
| Strict static DFF native admission | NMT `35adee26`, existing copier/presenter/cache with additive source facts | Actual Models and thumbnail routes; portable929/0, Windows338/0, exact94bf7f9d | 130 focused passes, zero failures, one explicit corpus test unrun; native and real DFF open; BinMesh/textured/effect/animated cases retain compatibility |

[Unpack receipt](validation/nmt-unpack-export-presentation-20261010.md). [Video receipt](validation/nmt-native-container-playback-20261010.md). [Shared provider receipt](validation/media-provider-decline-20261010.md). [Initial fallback receipt](validation/nmt-initial-provider-decline-20261010.md). Initial ffmpeg-only fallback is implemented but actual codec/native checks remain open. [Headless admission receipt](validation/headless-media-admission-20261010.md) records only the actual bounded checks. Late-native provider-decline ownership and preparation are integrated in the recorded late-recovery row; actual consumer events, clock restoration and retirement acceptance remain open. This does not qualify complete playback.

[THAW receipt](validation/nmt-thaw-bank-streaming-20261010.md). Full M1–M6,
TB1–TB6, platform, quality and release work remain open. Dated checkpoints below
retain their original source and evidence; their next-step text is historical.


**Current NMT 2D map checkpoint (October 9):** Runtime **74cb7dd1**
adopts existing Shared MapPreviewControl for GBA/GBC Levels; exact recorded/working
Shared **56ebdd27** is unchanged. The independent image preview and layer dropdown
are removed. NMT retains decoding, defaults, source ownership and PNG policies;
Shared provides native layer choices, navigation, filtering and presentation.
One lazy layer is prepared off-thread with stale-result rejection and drained
source leases. Separate layer views are retained without assuming art/collision
alignment or world coordinates. A classified unnamed-row routing repair preserves
the original GBC test and all named-row behavior.
Full portable **931/0**, Windows **338/0**;
**31 focused passes, 0 failures**, 3 explicit GBA corpus cases not run.
Each build's frozen inputs stayed fixed; deployed Shared WinUI matches the child output.
The initial 19-pass/1-failure run remains recorded. There are no scoped diagnostics;
inherited debt remains. GUI layer/source/nav/cleanup checks, full localization,
2D↔3D mapping, inspection and release acceptance remain open. Shared's nearest
filtering default is a deliberate visible change from the old enabled filtering.
Next: shared search for NMT's file/node script tables with retained hidden focus.
Full M1-M6/TB1-TB6 remains active.
[Receipt](validation/nmt-level-map-20261009.md).

**Previous VID metadata checkpoint (October 9):** NMT **03d1f9c0**
is committed; exact clean recorded/working Shared **56ebdd27** is unchanged.
The existing background metadata worker probes VID tracks through owned source
cursors and the existing scanner. Seekable scans skip compressed audio bodies;
forward input uses the existing bounded disk snapshot. Byte/source paths share
the longest-positive-duration rule, including unknown/malformed results.
Original errors, cancellation and caller leases remain; no new VID child list.
Full portable **931/0** and Windows
**338/0**, **43 focused passes (13 new cases)**;
6 explicit corpus tests not run. Four sources/29 locks stayed fixed;
committed-source/payload correspondence is recorded, with no scoped diagnostics.
Synthetic metadata checks do not qualify codec fidelity or interactive behavior.
Next: adopt Shared's native map presentation for NMT's GBA/GBC Levels.
Full M1-M6/TB1-TB6 and platform/quality/release acceptance remain open.
[Receipt](validation/nmt-vid-metadata-20261009.md).

**Previous FSB3 source checkpoint (October 9):** NMT **e0d98213** is committed,
with exact clean recorded/working Shared **56ebdd27** unchanged. Archived bank
export, child listing and selected-child audition use the original strict stream
parser/converters through borrowed source ranges or bounded disk snapshots.
Prepared payloads, physical routes, sample ordinals/names, cancellation throwing,
partial counts and staged output protection remain. The metadata worker keeps the
existing null parent duration without reading bank bytes. Source/cleanup errors
retain original identity; completed results attached to exceptions are diagnostics,
not new visible GUI counts or serialized fields.
Full portable **931/0**, Windows **338/0**, **70 focused passes (19 new cases)**;
two explicit corpus tests were not run. Six scoped sources and 29 locks remained
fixed; normalized committed-source and actual payload hashes are recorded.
Scoped review passed with no changed-file diagnostics. Inherited source/diagnostic
debt remains; these are scoped gates, not clean recursive or release validation.
No new GUI, real-codec/audio-fidelity, Linux/macOS or publish qualification.
Next: source-aware VID duration metadata through its existing stream probe.
Full M1-M6/TB1-TB6 and deferred acceptance remain active.
[Receipt](validation/nmt-fsb3-source-20261009.md).

**Previous VID audio source checkpoint (October 9):** NMT **c1a7280e** is committed;
exact clean recorded/working Shared **56ebdd27** remains unchanged. Archived and
renamed VID export/audition use the original scanner and one track loop through
owned source cursors. Seekable inputs remain direct; forward inputs use Shared's
existing 64 KiB/delete-on-close seekable snapshot. Prepared payloads, same-stem
physical routing, language naming/order and earlier successful outputs remain.
Source/seek-restoration failures retain original identity and secondary diagnostics.
Final Full portable **931/0** and Windows **338/0** pass;
**100 focused tests and one original GameCube conversion pass**. Seven scoped
sources/29 locks remained fixed, with committed-source/payload hashes recorded.
All 15 introduced initial findings were repaired; one test-only array-overload
assertion has a documented CA1835 exception. Existing diagnostic debt remains.
Real input hash is unchanged; WAV is PCM16, 44.1 kHz stereo with nonempty aligned
samples. This does not qualify broad codec/audio fidelity or GUI interaction.
Completed logs/draft were verified and retired, freeing **2,481,198 bytes**.
Next: archived FSB3 source routing for export, child listing and selected audition,
reusing its existing stream parser/converters. No next-component claim or edit yet.
Full M1-M6/TB1-TB6, deferred native/GUI checks and release readiness remain open.
[Receipt](validation/nmt-vid-audio-source-20261009.md).

**Current ASF/WMA metadata checkpoint (October 9):** Shared **eb59dad4** and NMT **dc7e6252** are committed; exact recorded/working Shared **eb59dad4**, clean child checkout. One Shared bounded reader replaces NMT's duplicated ASF parser and whole-payload admission/duration reads. Loose WAV/WMA discovery carries completed unknown duration; archives retain extension admission with deferred source-cursor inspection. Legacy object bounds, audio gates, identity/count and preroll timing stay intact. Full Shared **687/0**, portable **1364/0**, Windows **983/0**, no affected-file findings; **66 Shared +110 NMT focused cases pass**. **27 sources/28 locks** identify this scope. A sparse data object above int.MaxValue reads **279 bytes** with requests at most104 bytes and restores its borrowed cursor; synthetic evidence, not a corpus benchmark. Oversized extent overflow was repaired before build. GUI-only dispatch cleanup is excluded from the earlier portable build and covered by Windows. No new GUI/export run or player/transcoder/game-codec change. Completed logs compress with byte verification, freeing **2,059,021 bytes**. Inherited debt, OpenRead fallbacks, WMA conversion buffering and full program/release acceptance remain open. [Receipt](validation/nmt-asf-metadata-20261009.md).

**Previous WAV metadata checkpoint (October 9):** Shared **42deed0d**, NMT runtime **3b84947b/66421ddd** and test repair **dd2a3fcb** are committed; exact recorded/working Shared pin **42deed0d**. One Shared parser serves original-WAV export and bounded metadata inspection. Seekable inspection verifies actual endpoint/EOF and restores its borrowed cursor; forward streams drain with a fixed buffer. Loose discovery carries completed metadata, including unknown duration, avoiding a second read; archive admission remains extension-based with deferred inspection. **68 Shared +98 NMT focused cases pass**, with original exporter/CLI/scan anchors retained. The 512 MiB sparse-data test reads **45 source bytes**, requests at most16 bytes and restores position0; this is synthetic evidence. Full Shared **687/0**, all-reference portable **932/0**, all-reference Windows **984/0** followed by final Windows **339/0** and test-only **622/0**; final scoped files have no diagnostics, inherited debt remains. **22 sources/28 locks** identify the final scope. Earlier missing-import, brace-warning and stale source-contract failures are preserved. The test repair checks the existing shared job/cancellation/result guards; no controller runtime change. No new GUI or export run for this metadata-only slice; the prior WAV GUI receipt belongs to its historical payload. Logs were verified and compressed, freeing **3,755,615 bytes**. Canonical dirty-checkout builds are not clean publish/release acceptance. All waveform/fidelity/platform/quality and M1-M6/TB1-TB6 obligations remain open. [Receipt](validation/nmt-wav-metadata-20261009.md).

**Previous WAV export checkpoint (October 9):** Shared **48933fc4** and NMT **f68a8ea8** are committed; recorded and working Shared pins both equal **48933fc4**. Unprepared ordinary WAVE conversion uses one bounded Shared pass-through and the existing source cursor. Prepared bytes, other decoders, original metadata and trailing bytes retain their existing routes/identity. The owned cursor closes before atomic publication, including same-file replacement. Final Full Shared **455 warnings/0 errors**, NMT portable **1364/0**, Windows **983/0**; no scoped diagnostics, all **13 sources/28 locks** unchanged during selected builds. **72 focused tests pass** (30 Shared, 15 new NMT and 27 unchanged anchors). **Four actual native GUI checks pass** with the inspected WAV screenshot, native readiness, one exact export, normal exit 0/empty stderr, restored preference and released unchanged input. Actual CLI and GUI both produce the original **176,444 bytes**; those disposable exports were individually hash-verified and retired. Five logs compress losslessly from 2,749,892 to 128,070 bytes. Builds preceded the runtime commits; frozen bytes match committed blobs, not a clean-release build claim. [Receipt and actual preview](validation/nmt-wav-streaming-20261009.md). The type-local RCS1194 exception excludes obsolete formatter serialization; inherited analyzer debt remains. OpenRead fallbacks can still buffer. Streaming creates the stage parent before full validation, so concurrent malformed-input/destination failure ordering differs. Native WAV preview does not exercise the conversion fallback; broader fidelity and GUI acceptance remain open. All owned component jobs/windows are terminal, claims released at the mailbox checkpoint; four staged deletions and inherited source remain. Full M1-M6/TB1-TB6/platform/quality/release remain active.

**Next implementation:** Ordinary WAV/WMA catalog metadata extraction is complete for this scope. Resume the remaining NMT common-workflow checklist, including browser/media acceptance and native scene/inspection adoption; do not repeat unchanged checks or let advanced fidelity block unrelated migration. Bethesda geometry packing/world settings and their documentation/probe addenda remain peer-owned; no R6 freeze.

**Previous Scan Summary component (October 9):** Shared native Scan Summary implementation **164b36c1** and adaptive row repair **b9542a41** are adopted by NMT **bf94f6dc/70ca216e**, exact recorded/working Shared **b9542a41**. Existing scanners use one thin adapter and the existing window localization owner. Final scoped Shared Full **104 warnings/0 errors**, all-reference NMT Windows Release **983/0**; no final changed-file findings, six sources/27 locks unchanged. The compiled XBF matches canonical and consumer assets. **Two final native checks pass**: exact original metadata, Continue/navigation release, normal exit0/stderr0/preferences/unchanged-source release. The actual final screenshot was inspected and the clipped reason row is repaired. [Receipt and actual dialog](validation/nmt-scan-summary-20261009.md). Earlier alias and clipping failures remain recorded; broader localization/keyboard/DPI/large-list/Cancel/fault checks remain open. The separate GIF frame-interaction batch remains unaccepted and must not repeat. That next-step description is superseded by the WAV checkpoint above. Full M1-M6/TB1-TB6, inherited staging, fidelity/platform/quality/release gaps remain.

**Previous manual GIF component (October9):** NMT **ec3b9366** retains exact Shared **43c2fd03**. Optional manual GIF frame selection uses the existing Shared decoder/selector and source/job ownership; first-frame thumbnails/exports remain unchanged. **38 focused passes**, four explicit corpus cases unrun; final Full portable314/0 and Windows339/0, six source/24lock hashes unchanged, no scoped diagnostics. **Consumer GUI acceptance is open:** all three bounded attempts stopped before first preview; no capture and no proven readiness cause. The two-repair limit is exhausted. [GIF receipt](validation/nmt-bitmap-gif-frames-20261009.md). Previous normalized Bitmap90020bf8 evidence (17Shared/20NMT tests, five native checks, reviewed opaque Alpha capture) remains source-specific; Texture6fb9ceeb and the partial Audio suite remain separate. Full migration/fidelity/platform/quality/release obligations continue. The history below retains its original source and evidence.

Historical Video checkpoint (October9): canonical `NeversoftMultitool` on `migration/foundation-pin`
had runtime **1c679fce** (native Video browser retirement), following **42f688d1** (loose DDX companion file-range reads), **d6452013** (public compressed PAK browsing), **f426c3a0** (borrowed Deflate PAK/PAB and Models Format repair), **b94fa3de** (Shared PNG file/memory delegation and Models filename minimum), **42858eca** (BON1 shared PNG publication), **6fc78ae8** (retained tool display localization), **c0793ecf** (retained DDX and bounded staged extraction), **d72a462b** (archive terminal progress), **1a564a47** (retained compressed PRE and bounded exact-size LZSS), **dc909ca5** (PAK/PAB), **4d307c79**, **2649a009**, **16c72969**, **cbae6716** and **d3ac1fbd**
(placed meshes in Models/native thumbnails), **0a81e6d7**, **17030f26** and the
earlier streaming media/common-workflow checkpoints.
At that checkpoint, recorded and working Shared pins both equaled **a99845df58ab584a684d77e8f060c25d82e81644**, adopted at **b94fa3de** and unchanged at **1c679fce**. Video now transfers source leases into the existing Shared thumbnail loader, retains failed retirement for retry, prevents reentrant stale replacement and keeps the native player until preview retirement succeeds. **26 native observations and three actual original-VID1 GUI checks pass**, with source replacement/release, restored preferences and normal exit0/stderr0. Final combined Windows Full **35/0** (177.193 s), probe-only Full **35/0** (43.998 s); no introduced scoped findings, **27 inherited production findings remain**. [Current receipt and actual capture](validation/nmt-video-browser-retirement-20261009.md). Earlier failures remain recorded; no new portable, outer-tab fault, codec/A/V parity or release qualification is claimed. Probe SDK outputs **315,924,459 bytes** remain after automatic approval review blocked both cleanup forms with only “blocked by policy”; no removal command ran or bypass was attempted.

At **42f688d1**, loose DDX companions now reopen the existing resolved path through `DdxArchive.ReadAllEntries(path)`; the local handle closes before independently owned arrays return. Full portable **931/0** (266.511 s), Windows **344/0** (273.246 s), no introduced scoped findings; inherited S6444 is unchanged. **24 distinct passes** comprise 20 focused and four parser/CLI cases, including six new cases. [DDX companion receipt](validation/nmt-ddx-loose-companion-20261009.md). The eager raw dictionary and archive/thumbnail byte fallbacks remain. Original-game/GUI acceptance stays open; optional whole-level corpus validation was not run. No new GUI, exports, corpus/payload copies or clean-release/Shared-runtime/R6 acceptance is claimed.

At **d6452013**, the public compressed PAK browsing API now reuses stream-based Deflate input; raw false verdict, companion policy and caller-owned decoded arrays remain. Full portable **931/0**, Windows **344/0**, no scoped findings; **139** focused passes (29 explicit-not-selected in that run), then **four** retained-original and **one** real P8 public-filesystem pass: **144 distinct passes**. [Browsing receipt](validation/nmt-pak-compressed-browsing-20261009.md). P8 discovery indexes directory filenames but limits payload reads to dbgq; the retained-original THAW pair is available, but no existing original-THAW public-browsing test qualifies that route. Decoded arrays, array-backed fallback and LZSS/legacy buffers remain. Presentation is unchanged; **no new GUI** or clean-release/Shared-runtime/R6 acceptance is claimed.

The **f426c3a0** [retained Deflate/Format receipt](validation/nmt-pak-deflate-streaming-20261009.md) retains its 137 distinct passes and one reviewed four-check Format GUI run: **0 px** center difference at 0/60% scroll, original source/selection/check/native preview retained, preferences restored and normal exit0/stderr0 releasing six inputs. That capture is historical, not GUI acceptance of the new browsing payload. Other columns and UIA glyph ranges remain unqualified.

The **b94fa3de** [PNG/layout receipt](validation/nmt-shared-png-20261009.md) retains Shared27/NMT22+95 passes, its Full build counts and the real −8 px Format failure; the later source repair above closes only that exercised Format issue. The earlier **014df367/087390b9** [pin receipt](validation/nmt-shared-adoption-20261009.md) retains its six GUI checks. Historical results stay tied to their own source and pin.

**BON1:** Runtime42858eca reuses Shared's borrowed-pixel/staged PNG encoder. Full portable931/0, Windows344/0;30 focused tests, independent CLI pixels and five actual GUI checks pass. Exit0/stderr0 releases the unchanged source; no scoped diagnostics. [Receipt and actual Archive screenshot](validation/nmt-bon1-shared-png-20261009.md). The extra ImageSharp pixel copy is removed; decoded surfaces/encoder workspace, broader corpus/alpha and clean-release acceptance remain open. The ImageWriter file/memory callers now delegate to Shared at b94fa3de; compressed encoder workspace and encoded-byte/locked-file parity remain separate limits.
**Tool localization:** Runtime6fc78ae8, exact09f6610c; five paths reuse Shared window bindings. Full Windows344/0 (234.232s), portable314/0 (98.661s),24 resource keys and no scoped findings. Actual GUI8pass/1fail of9 reached/13 planned: loaded Hash Reviewer preview/filter/page2/manual/live language retention and Archive English extraction100% pass. Repeated Settings.Language discovery prevented Archive translation acceptance; existing navigation clears global status, so its harness expectation also needs correction. Two fix/rerun cap reached. Preferences restored, normal exit0/stderr0 releases all five unchanged inputs. [Receipt](validation/nmt-tool-localization-20261009.md). Exports32bytes individually removed; logs compressed losslessly; about0.20MiB evidence retained. Broader integration/release remain open.

DDX extraction now retains original GUI/CLI input and uses Shared bounded ranges/staged publication. Full portable931/0, Windows344/0;69 focused passes and nine actual GUI checks verify four exact outputs/56bytes, replacement and normal release. [DDX extraction receipt and screen](validation/nmt-ddx-retention-20261009.md). The later 42f688d1 companion change above removes the extra loose-source whole-container copy; original-corpus parity and eager raw texture arrays remain open.
Archive terminal rows now reconcile the captured processed prefix after failure or
cancellation, before resource retirement; late callbacks cannot regress that result.
Full portable931/0, Windows344/0;55 focused passes include seven new cases, with
nine explicit cases unrun. Nine actual GUI checks pass: failed rows are OK/Pending
at UIA-verified50%, successful rows both OK at100%; three exact outputs/15bytes,
unchanged source replacement/release and normal exit0/stderr0 pass.
[Current progress receipt and actual failed-row capture](validation/nmt-archive-progress-20261009.md).
This remains scoped source plus actual dirty-consumer payload validation; loaded
GUI cancellation/picker races and wider fidelity/quality/release gates remain open.
Compressed PRE v2/v3/v4 now retains caller inputs and uses Shared bounded ranges/staged
publication with one exact-size span/stream LZSS state machine. Full portable932/0,
then final incremental622/0 after one test-analyzer repair; Windows344/0. All122 distinct
focused/original passes and eight actual GUI checks pass;35 outputs/604,231bytes match
independent hashes. Both original/synthetic inputs remain unchanged and released;
normal exit0/stderr0 and owned compiler retirement pass. This is scoped source plus
actual dirty-consumer payload validation; [receipt and capture](validation/nmt-compressed-pre-20261009.md).
Placed DDMs now enter Models as well as existing Maps, retaining original rows,
checks and transforms; Models defaults to Orbit and Maps to Fly. Final Full
portable931/0, Windows344/0,95 focused passes and six actual GUI checks pass.
The [receipt and native previews](validation/nmt-placed-models-20261009.md) record
source/payload/fixture hashes, thumbnail preparation, normal exit0 and remaining gates.
QZip now retains one internal listing/extraction handle and uses Shared bounded
range/staged-output helpers. Full portable931/0, Windows344/0 and32 focused passes
include two original THAW fixtures; one explicit corpus sweep is unrun.
[QZip receipt](validation/nmt-qzip-streaming-20261009.md). The caller interval is
now retained at16c72969 using Shared child leases, exclusive cursor access and
reachable retryable retirement. Final Full portable622/0 (incremental after
test-only repairs), Windows344/0,44 focused passes and nine actual GUI checks
pass. Both original THAW archives extract exact bytes, replacement releases the
previous source, and normal close exits0 with empty stderr and both inputs released.
[Retained-input receipt and actual screenshots](validation/nmt-zip-input-retention-20261009.md).
PRE, PKR and BON caller inputs are also retained at2649a009 through the same
generalized adapter. Plain PRE/BON3/4 raw copies and PKR zlib/CRC use bounded
Shared ranges and staged output. Full portable931/0, Windows344/0;83 focused
passes/three explicit unrun and13 actual GUI checks pass. Two original PRE/BON
inputs and one synthetic stored/zlib PKR produce exact bytes; replacement and
normal exit0/stderr0 release all inputs. [Current archive receipt and actual screenshot](validation/nmt-single-input-archives-20261009.md).
BON1's decoded surfaces/encoder workspace, remaining PAK decoded arrays/LZSS wrappers, eager DDX raw dictionaries/archive-byte fallback and broader loaded
cancellation/partial-failure, dynamic-localization and fidelity/release checks remain open.
Component rows retain the source and results of their own recorded checks; the
latest Texture/layout checks do not revalidate every earlier workflow.
Recovered common source is committed as `d938af3e`; aliases, GBC, CHK and the
existing VID frame-mode fix have separate preservation commits. The verified
144-path recovery from `c19f0923` did not overwrite newer game readers.

Four original staged SampleGenerator deletions and unrelated corpus-test,
research, license and README edits remain. The two previously staged submodule
entries were deliberately reconciled into the committed adoption. Do not blanket
commit the remaining test redesign or claim a clean checkout.

| Component | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Recovered shell/browser/video foundation | Preserved and committed | Current exact Shared pin, renamed DDM model contract and Full analyzer policy integrated | Full locked restore, portable build 928 warnings/0 errors and Windows build 327 warnings/0 errors pass; existing debt and clean-checkout/platform/release qualification remain open |
| Bitmap normalized channels | Shared PixelBuffers opaque RGB/RGBA expansion, existing image controls and bounded preview scheduling | NMT90020bf8 pins43c2fd03; worker preview and thumbnails remove duplicate expansion, retain original decoding/alpha/export guards | Shared17/NMT20 cases pass; Full portable1364/0 Windows983/0; five scoped native checks and inspected synthetic16x16 Alpha capture. Existing diagnostics, nonopaque/game-pixel and wider release gates remain. [Receipt](validation/nmt-bitmap-normalized-preview-20261009.md) |
| Texture normalized channels and authored N64 mips | Existing Shared normalized image/channel/mip presentation and cancellation | NMT1604def9/6fb9ceeb retain decoder arrays, source generation and viewport; no generated levels | Two Full Windows339/0; four scoped native checks pass on119byte synthetic chain, actual2x2 capture reviewed. Earlier Audio1PASS1FAIL/6PASS1FAIL stay partial; original-game/nonzero-pan/frame/palette acceptance remains open. [Receipt](validation/nmt-audio-texture-mip-20261009.md) |
| Texture source and job ownership | Uses Shared snapshot/input leases; nested children retire before parents | Window callbacks, scan/count/preview/expansion retirement, retained export inputs and asynchronous shutdown integrated | 101 focused passes including seven lifetime cases; one explicit DDM case unrun. Actual pane switching, dialog cancellation and export retirement interaction queued |
| Audio source and playback ownership | Shared NativeMediaSession, Windows-first preparation, optional fallback providers and progressive waveform | Retained nested/N64 inputs, complete preparation/playback retirement and retryable cleanup; existing game codecs remain adapters | 169 focused passes/2 explicit unrun across current media/browser slice; Full portable928/0 (test617/0), Windows323/0. Native interaction, complete BYOC and remaining game buffering stay open |
| Texture browser presentation | Shared search/List/Thumbnail, checks, metadata, bounded workers and 512 MiB app cache | Original container entries and export leases; preview independent of checks; exact eligible content keys; nested/companion-dependent caching withheld | Same current 169-check/build receipt; actual mode/search/focus, source-switch and export interaction deferred |
| STR video and converted MP4 playback | STR application decoder after optional FFmpeg; Windows-first admission and Shared native playback/sample ownership | Retained source/stage/cursors and exact references; individual compressed frames; preserved XA/timing/seek; original standalone sources retained for comparison | 78 focused passes/3 explicit VID1 cases unrun; Full portable930/0 then final test617/0, Windows323/0; no introduced final diagnostics. GUI first-frame/seek/replacement, whole-XA buffering and wider codec parity remain open |
| VID1 custom codec and native playback | Portable adapter retains original ordering, variant rules, anchored seeks, PCM alignment and bounded startup queue | Windows-first chain and Shared native session replace the private GUI player/coordinator; original source/stage ownership retained | 56 focused passes, zero skips, including real provider/seek checks; Full portable928/0, test617/0, Windows323/0. GUI, whole-input/PCM streaming and additional audio-track decoding remain open |
| Bitmap source, browser and conversion | Shared List/Thumbnail/search/checks/cache, bounded workers and ordered operation execution | Original source/nested occurrence lifetime, independent captured export leases, width-aware artwork, protected all-source output naming and common GUI/CLI helper | 69 focused passes, zero skips; Full portable311/0 plus tests617/0, Windows320/0. GUI, legacy full-image allocations, decoder latency, common wiring consolidation and wider qualification remain open |
| Script source, details and export ownership | Common QB/TRG adapter, Shared sequential/exclusive jobs and latest-only details; original full-family source borrowing | Exact root/nested occurrences, independent export leases, source-aware window callbacks/drain, direct seekable TRG parsing and selected-file scope | 80 focused passes/zero skips; Full portable928/0 (application311, tests617), Windows318/0. GUI, QB/nonseekable buffering, parsed graphs and parser latency remain open |
| Structured script details | Existing Shared StructuredDocument/StructuredDetailsView; NMT portable TRG/QB projection and raw formatting | Two private presenters removed; background preparation, exact links after sorting, visible malformed input and live detail labels integrated at 0da56cbb | 92 portable passes and11 actual GUI checks; Full portable928/0, Windows318/0. Shared45212bfe repairs sortable-header localization; five current GUI checks and Full Windows857/0 pass. Narrow pseudo-caption clipping and broader themes/DPI/large/archive/picker acceptance remain open |
| Native table localization | Target-local binding lookup and existing per-header language owners | NMT bf2ddec4 adopts exact Shared45212bfe; sort, source, selection and widths retained | 11 native cases/58 assertions, five actual GUI checks and reviewed English/pseudo captures; Full Windows857/0, original language restored. Existing diagnostics and narrow long-caption clipping remain |
| Root and archive retirement | Shared session/snapshot/lease retain failed cleanup; callbacks drain before cleanup | NMT real archive source/base share attempts, close reads permanently and retain retry handles; exact Shared dda61723 | Shared73 passes; NMT114 passes/four explicit corpus cases unrun; locked restore, Full portable928/0 and Windows421/0. Narrow synchronous-reentry exception documented. GUI and separate AWE catalog caller retries remain open |
| Models/Levels scans, archive inputs and native DDM previews | Shared source-load/latest-only ownership, native admission and inspection; NMT game/source adapters | Window-owned scanner, exact nested occurrences, independent preview/export leases and retained cleanup retries integrated at 59791abd/ce7e4e67/a7e8043a | Prior component receipts record 43 Shared/29 NMT, 64 and 66 focused passes plus actual previews, inspection, source navigation and refresh; GUI export confirmation, wider fidelity and forced GUI cleanup faults remain open |
| External animation catalog retirement | Shared asynchronous input ownership and retained retry handles | NMT59ee2504 drains scans and complete caller-side preview release, children before parents | 28 focused passes; one explicit corpus sweep unrun. Full Windows348/0, portable940/0 then affected test622/0; no new GUI coverage |
| Models/Levels browser and thumbnails | Shared gallery/search/preferences/cache/native capture, one NMT presentation adapter | NMTdf5f2eea preserves original rows, checks, hidden exports and independent preview; exact primary/companion/occurrence keys; static DDM artwork | 71 focused passes, Full Windows348/0 and portable933/0. Actual nested artwork/previews, hidden checks, modes, panel collapse, refresh and exit0 pass. Actual Levels rows, other-format/actor artwork, narrow list layout and legacy whole-array reads remain open |
| Audio browser and artwork | Shared gallery/search/preferences/cache, native player/waveform and retained cleanup | NMTa9a1acf5 adopts exacta09315f7; lazy bank identities, visibility-only search, independent preview and original conversion inputs retained | Final Full Windows348/0;69 portable passes/one corpus skip on unchanged payload;26 Shared loader/cache passes. Actual bank count, waveform, mode/filter, Settings reset, refresh and exit0 pass. Real artwork/archive, precise mid-clip departure, narrow columns and wider acceptance remain open |
| Audio operation | Existing Shared executable-operation contract | NMT e2b8ca2e uses one portable decoder dispatch from GUI and CLI | 143 focused passes/one corpus skip across affected Audio and lookup checks; actual VAG native preview and GUI/CLI byte-identical WAV pass. Audio batch adoption is recorded below; legacy buffering remains |
| WMA retained conversion input | Shared forward-stream process input, ASF reader and bounded process runner; NMT source/format adapter | Shared56ebdd27, NMT8aab2dc9; unprepared export/audition and both operation entry points integrated | 31 Shared +46 NMT focused passes; final portable931/0 and Windows982/0, exact pin/source/payload correspondence. Original cancellation and prior outputs survive cleanup faults. Real WMA/GUI acceptance, buffering backends and release remain open. |
| Hash Reviewer | Shared image/latest-only scheduling and shutdown drain | NMT48ddae18 retains candidate semantics with captured input/revision guards | Windows348/0 and portable lookup checks pass; empty route/picker cancellation/exit0 pass. Loaded native32×32 preview and live-language checks now preserve filter/page2/manual text/raw identities at6fc78ae8. Broader acceptance remains open; the combined localization suite was not fully successful |
| Independent window services | Shared IWindowWorkflowServices and WindowWorkflowServices native pickers/status/localization | NMT0a46f222 injects the existing owner into Archive, Unpacker and Hash Reviewer; exact eb59dad4 unchanged | Actual Windows Release Full339/0, four sources/28 locks unchanged, no changed-file findings; focused WinUI review passes. [Receipt](validation/nmt-window-services-20261009.md). Interactive picker/owner/language acceptance, pane-authored status localization and broader status/progress authority remain open; no new portable/GUI or release qualification |
| PNG file and memory encoding | Shared PngExporter borrowed RGBA8/RGB24 and staged file publication | NMT b94fa3de adopts exact Shared a99845df; all three ImageWriter APIs preserve pixel/row/alpha/trailing-byte contracts | Shared 27 and NMT 22 PNG/caller tests pass; Full portable 1364/0, Windows 988/0, no final scoped findings. [Receipt](validation/nmt-shared-png-20261009.md). Encoder workspace, encoded-byte identity, locked-file parity and clean-release qualification remain open. |
| Retained Archive/Unpacker localization | Existing Shared keyed messages, localization controller and raw binding retirement | NMTba2b3c3e localizes authored rejections, same rows/counts/progress and terminal captions; exact eb59dad4 unchanged | Full Windows339/0 and portable314/0;29 built-resource assertions per assembly, five sources/28 locks fixed. [Receipt](validation/nmt-tool-status-localization-20261009.md). Native interaction remains open; settled-route/status implementation is recorded in the following row |
| Registered Explore routes and scoped status | Shared pane/route registration, settled presentation, WorkflowStatusController and immutable native services | NMT2fa1a324 mounts seven retained panes once and injects ten workflow identities; exact eb59dad4 unchanged | Actual Windows Release Full338/0,22 sources/28 locks fixed and committed correspondence. [Receipt](validation/nmt-settled-status-20261009.md). Native navigation/stale-callback/retained-result checks remain open; request admission is delivered in the following row. No new portable/GUI/release claim |
| Native request-scoped diagnostic admission | Shared NativeScenePresenter additive overload; constructor localization/pickers and legacy callers retained | Shared6ba1b0ab, NMTdc395d12 passes captured request.Status and records exact clean submodule | Full Shared649/0 and actual Windows consumer982/0; source/lock/payload correspondence and scoped review. [Receipt](validation/native-request-status-20261009.md). Native fault/reentrant checks, AWE/BMT callers, remaining diagnostic debt and full migration/release gates remain open |
| Independent Archive/Unpacker | Shared input leases, bounded ranges/staged output and app-owned executable dispatcher | NMT6fc78ae8 adds dynamic Archive localization; retained DDX/terminal progress and prior ZIP/PRE/PKR/BON/WAD/PAK remain | Full portable931/0, Windows344/0;69 focused passes (17 new) and nine actual GUI checks, four exact outputs/56bytes, 100%, replacement and exit0/stderr0 release. [Current receipt](validation/nmt-ddx-retention-20261009.md). Dynamic Archive localization is built; English extraction100% passes, localized terminal rows/global status remain unverified after Settings lookup failure. Original DDX corpus, eager raw dictionaries/archive-byte fallback, remaining wrapper buffering, BON1 decoded surfaces/encoder workspace, loaded races and wider quality/fidelity/release remain open |
| Shell action retirement | Shared complete-action owner around startup, source/dependency pickers, refresh and navigation | NMT597adb26 closes admission before pane retirement, rejects late adoption and drains before resources close | Actual source startup, canceled picker with source/rows retained and exit0 pass; forced late result during close remains open |
| Audio column spacing | Native margins and trimming | NMTe21e4bee separates Duration, Size and Status | Actual successful conversion screenshot; wider narrow/localized layout remains open |
| Audio batches | Shared SequentialOperation and OwnedSequentialJob | NMT c0526c91/63bdc9e4 preserve CLI reporting boundaries and GUI completed-output accounting | 40 focused passes; Windows346/0; actual conversion/row retention/clock reset/closure pass. Large-batch GUI cancellation remains open |
| Video batches | Shared SequentialOperation and OwnedSequentialJob | NMT8b14330b/523e6e6b preserve CLI boundaries, confirmed outputs and retained source cleanup | 34 focused passes; Windows346/0; identical synthetic GUI/CLI MP4, retained row and exit0. Real-game fidelity and loaded cancellation remain open |
| Video browser retirement | Existing Shared ThumbnailLoader owns the source lease through dependent drainage; no new lifetime framework | NMT1c679fce at exact a99845df retains failed owners for retry, reserves generation before callbacks and keeps the native player until preview retirement succeeds | Final combined/probe-only Windows Full35/0; 26 native observations and three original-VID1 GUI checks pass, source replacement/release, preferences restored and normal exit0/stderr0. [Receipt and actual capture](validation/nmt-video-browser-retirement-20261009.md). 27 inherited production findings and earlier failed attempts remain; no new portable, outer-tab fault or codec/A/V/release qualification. Probe SDK output315,924,459 bytes remains after policy-blocked cleanup; no removal command ran. |
| Texture export dispatch | Existing Shared executable contract; one portable application operation and DS writer | NMT30a67701/a23f27bd share PSX/NGC dispatch; c15d102f retains four-worker terminal results; f988e3e8 shares DS output | Earlier36/28 focused passes and actual GUI/CLI PNG/DDS retention remain source-specific. DS34 passes/six explicit cases unrun; distinct caller failure policies retained. Forced retirement races, corpus/buffering and wider gates remain |
| Video default spacing | Native pane allocation, gutters, trimming and tooltips | NMTcb5fb467 | Actual default columns readable; narrow/localized horizontal reachability remains Shared work |
| Native table reachability | Shared e3cf496c/52c3ca37 native scroller, complete column widths and retained view offsets | NMTc9fd68f5 and balanced Texture columns | First actual consumer exposed layout clipping; repaired59 native checks and actual narrow/mode/navigation/check retention pass. Other consumers and wider DPI/theme checks remain |
| Models/Levels conversion results | Shared sequential execution and occurrence-indexed result retention | NMTe0527d8b preserves captured rows, service/leases, partial outputs and cancellation policies; reconciles results before retiring queued updates | Full portable/test933/0, Windows346/0, all12 focused cases pass. Forced dispatcher/source replacement, destination-picker interaction and richer fidelity remain open; no new mesh GUI claim |
| STR conversion/probe buffering | Existing retained sector reader and synchronous encoder backpressure | NMTfe196a9b replaces whole-input/all-frame buffering while retaining output/channel policy | Full portable/test932/0, Windows345/0 and43 focused passes; [receipt](validation/nmt-str-streaming-20261008.md). Conversion audio and STR playback are covered below; live encoder-retirement races and broader game/GUI acceptance remain |
| Conversion audio and process cancellation | Existing Shared process runner, application sector/packet decoders and executable operation | NMT87d829dc streams STR/XA sectors and VID1 packets, preserves channel/language/output policy and forwards cancellation | Full portable932/0, Windows345/0, 97 focused passes/11 explicit corpus cases unrun; six real WAVs byte-identical. [Receipt](validation/nmt-audio-streaming-20261008.md). VID1 playback PCM and compressed video are covered below; malformed-XA compatibility buffering and loaded GUI retirement remain open |
| VID1 native playback PCM | Existing Shared PCM stream, process runner and decoded-media/input ownership | NMT5c851feb streams metadata/packets and reads session-owned PCM scratch through a 64 KiB buffer; original samples, first-track policy and seek rounding retained | Full portable932/0, Windows345/0;42 focused plus one real atvi sample/seek parity case pass; [receipt](validation/nmt-audio-streaming-20261008.md#vid1-playback-follow-up). Desktop discovery unavailable; loaded GUI A/V and preparation latency remain open; indexed video is covered below |
| VID1 indexed playback video | Shared retained file ranges/input ownership; original game codec and presentation queue | NMT86d7a475 reads indexed packets with inherited sprite state and independent audio/video cursors on one protected handle | Full portable931/0, Windows344/0;106 distinct passes, including real packet/pixel/PCM parity and explicit seeks; [receipt](validation/nmt-vid1-indexed-playback-20261008.md). Full parser census, live GUI A/V/retirement, audio preparation latency remain open; native conversion is covered below |
| VID1 indexed native conversion | Shared ed3ff8b1 bounded process stdin, output/error drain and retryable input retirement | NMT6e880b79 uses indexed packets for MP4/PNG/probe while preserving tracks, ordering, output staging and cancellation | Full portable931/0, Windows988/0;31 Shared and114 NMT passes,30 explicit cases unrun;61 real MP4/PNG outputs byte-identical. [Receipt](validation/nmt-vid1-indexed-conversion-20261008.md). GUI A/V, startup latency, eager diagnostic rebuild and broader fidelity/release remain open |
| STR native playback PCM | Existing Shared decoded-media session, coordinated timeline and input owner | NMT0ac4a9db replaces whole-soundtrack arrays with a bounded sector cursor; original all-sector history, format and seek rounding retained | Full portable932/0, Windows345/0 and39 focused passes; [separate playback evidence](validation/nmt-audio-streaming-20261008.md#str-playback-follow-up). Actual loaded GUI A/V and replacement checks remain open; seeks replay history from origin |
| VID1 streaming playback startup | Shared1129b70e unknown-length PCM with bounded process delivery/input retirement | NMT7cbd1fa1 replaces complete scratch preparation with one-frame readiness, replay seeking and verified actual EOF; video duration/sample policy retained | Full portable931/0, Windows988/0;46 focused plus unchanged real sample/seek case pass; Shared22 streaming/24 fixed tests pass. [Receipt](validation/nmt-vid1-streaming-playback-20261008.md). GUI first-frame/A/V and measured latency, other tracks/revisions and wider qualification remain open |
| Native placed-DDM Levels | Shared09f6610c world presenter, source-coordinate composition, camera, ordering/view-depth and original-coordinate inspection | NMT0a81e6d7 adopts exact09f6610c: ranked opaque placement adapter, retained source ownership, unchanged hierarchy/CLI/export and guarded compatibility fallback | Historical Full portable314/0, Windows988/0;74 focused passes/one explicit corpus case unrun; six actual GUI checks and named views. [Receipt and renders](validation/nmt-native-ranked-ddm-20261009.md). Model routing is addressed below; pointer/source reveal and broader fidelity/release remain open. |
| Authored opaque/masked draw order and explicit view depth | Shared0070deaf/09f6610c retains material rules, authored priorities and original/tested depth pairs; exporter limitations explicit | NMT0a81e6d7 adopts09f6610c for ranked opaque DDMs; wider consumers and masks remain independently qualified | All382 focused Shared checks and actual GPU37cases/891checks pass,18sourceleases released,exit0. [Mechanism evidence](validation/native-view-depth-offset-20261009.md); [NMT integration](validation/nmt-native-ranked-ddm-20261009.md). Wider fidelity/GUI/quality/release open. |
| Placed meshes in Models and native thumbnails | Existing Shared native world composition, source-coordinate capture, bounded gallery/cache and retained input owner | NMTd3ac1fbd exposes placed DDMs as mesh assets without reclassifying source facts; Models Orbit/Maps Fly share original rows/checks. Exact observed PSX/object/DDX/trigger reads preserve loose/archive placement and cache identity | Full portable931/0, Windows344/0;95 focused passes and six actual GUI checks, reviewed native controller/thumbnail captures, exit0/stderr0. [Receipt](validation/nmt-placed-models-20261009.md). Claimed missing/invalid PSX now fails explicitly; actual pointer picking, wider fidelity/quality/platform/release remain open |
| Other browser, operation and native viewer paths | Existing shared controls and application adapters retained | Continue remaining adoption without replacing qualified game-specific behavior | Broader codec, material/animation, native inspection, GUI, quality and release checks remain open |

Shared `04edf8e0` separately repairs native world source-coordinate admission and view-scoped status.
Its173 focused cases and43 native probe checks pass, with actual 3D picking and2D identity continuity;
see the [world receipt](validation/world-source-coordinates-20261008.md). At that checkpoint NMT had not adopted the world host; its subsequent adoption is recorded above. Bethesda's pin remains separately owned.
Shared `d9dab607` then keeps measured grid labels inside cells and anchors inspection at the top.
The affected Full Windows build passes (920 warnings/0 errors), with 43 native checks and actual
20%/100%/Fit interaction. The same receipt records its separate payload and remaining acceptance.

The [application receipt](../../NeversoftMultitool/docs/foundation-reconciliation-20261007.md)
ties results to the source and preserves earlier failures. Compact local manifests
and logs remain in `TestOutput/nmt-reconciliation-20261007/`. The structured-script increment has eleven actual GUI checks and three reviewed screenshots; earlier component interaction gaps remain. Root BrowserSnapshot/lease/archive retries are integrated in NMT. Shared7115012f/69c3d9f7 and AWE01ad8c6 subsequently integrate source-load and binding/pane/window retirement; their own receipt records the validation boundary. Shared table reachability and Texture terminal results are adopted with the component evidence above. Models/Levels conversion-result reconciliation is integrated at e0527d8b. The [common-workflow handoff](../../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md), committed as0a478d39, records unfinished buffering, legacy source reopening and acceptance; advanced rendering remains a separate fidelity track. Retaining an object behind a permanently faulted shutdown task is not a retry route.

### Other consumer checkpoint descriptions

The current NMT CUT increment `2918d0c1` adopts exact Shared4c75810f. Listing,
names, members and metadata use bounded streams; CIFstruct shares its span/stream
grammar. Physical/retained operations use one delete-on-close snapshot and close
the original before Windows alias replacement. Shared source observation also
replaces NMT's audio implementation with a thin facade. Final Full portable/test/
Windows builds, 94 runnable cases/35 new and actual CLI checks pass; three explicit
corpus sweeps remain unrun. The earlier held-handle alias failures have passing
successors with their assertions unchanged. Other eager adapters, native/global
acceptance and full NMT migration remain open.
[Receipt](validation/nmt-cut-streaming-20261012.json).

These retained descriptions guide each consumer's migration; they are not a fresh
source survey or claims that a Shared change has reached an unmodified pin.

| Application | Actual shared instances | Application adapters and remaining extractions |
| --- | --- | --- |
| Neversoft | Current primary `273acb45` / exact `81a19e96`; ordinary Video posters now use Shared Windows-first decoding/cache/metadata/retirement and custom-list checks use Shared visual guards. The FFmpeg-only wrapper is removed; VID1/STR remain adapters. [Video poster receipt](validation/nmt-video-posters-20261015.json): 51 affected behavior cases pass; Full portable/final Windows builds pass with 921/291 warnings and zero errors, with no introduced diagnostic identities; nine inherited code-behind findings and one documented field-only S1450 exception remain. New producer callable reviews are source-hashed; native pixels/codec/failure/GUI acceptance remain open. Previous `dee2c791` / same pin: independent Audio parent-file/bank checks now use Shared selection/gallery, with Convert checked alongside Convert All and full-catalog output naming/input protection. PSS batch/preview/portable dispatch uses Shared bounded encoded capture before the existing ADS decoder; internal audio buffers remain. [Checked Audio/PSS receipt](validation/nmt-audio-checks-pss-20261015.json):106 affected cases pass (85behavior/21source guards,10new PSS),1explicit corpus case unrun; Full portable/final Windows921/308warnings,0errors/no scoped findings, source review clear. Native check/conversion/replacement/shutdown acceptance remains open. Previous `7778d939` / same pin: loose GAX recognition now scans bounded input; archived DSP conversion reuses Shared snapshots/retirement without an adapter-sized encoded array. [Audio source receipt](validation/nmt-gax-probe-dsp-source-20261015.json):147 affected cases pass,29new,17explicit corpus cases unrun; Full portable/final Windows builds and scoped source review pass. Native interaction remains open; strict static DFF thumbnails (established at `5f03da86` / exact `64f53d28`) now reach the existing prepared-scene capture route; actual skins/clips remain refused as idle artwork. [DFF thumbnail receipt](validation/nmt-static-dff-thumbnails-20261014.json): Windows/135 domain cases pass, native pixels pending. Hash/Textures/Script Contents also use retained Shared preview scheduling, removing local predecessor and completion registries. [Preview lifetime receipt](validation/nmt-preview-lifetimes-20261014.json): Full Windows/64 domain cases pass, post-build review clear; native acceptance open. Audio/Video selection preparation and retained cleanup use Shared `LatestOnlyJob`, removing local CTS/predecessor completion ownership. [Retained preview receipt](validation/nmt-retained-preview-20261014.json): 47 Shared/78 consumer cases pass; locked Windows/portable builds and post-build review pass, native acceptance open. Hash Reviewer native acceptance remains separately tracked; `NativeMediaPreview` in Audio/Video; `ImagePreviewControl` in Texture/Bitmap/Levels; Video/Textures/Audio/Bitmaps `BrowserFilterToolbar`, `ThumbnailGallery` and shared thumbnail worker/cache; Audio/STR/VID1/converted-MP4 `NativeMediaSession`, with progressive Audio waveform; common shell/settings/source controls; the local `FileTableBehavior` facade forwards sorting/sizing/copying to Shared; Models retained actions use `RetainedWorkflowOperation`, and independent Archive JAR listing/extraction use original leased inputs. [Retained workflow/JAR receipt](validation/nmt-retained-workflows-20261014.json): 27 Shared/91 consumer cases pass, locked portable/Windows builds pass; native interaction acceptance remains open. Checked Models/Levels PNG/GIF batches now use Shared sequencing with portable output receipts and counted native status; 32 cases/11 new plus portable/Windows builds pass. [Render batch receipt](validation/nmt-render-batch-20261014.json). The three single-preview/source-entry PNG/GIF routes now reuse the same receipts/counts. Full locked Windows311/0 passes with no new diagnostics; existing32-case portable evidence reused, post-build WinUI review clear. [Single-render receipt](validation/nmt-single-render-20261014.json). Native pixel/cancellation acceptance remains open | Texture/Script export source ownership and Texture bounded-parallel scheduling/accounting are implemented in Shared and adopted at NMT `9cff4f9d` / exact `81a19e96`. Local retry lists, the parallel loop/counters and obsolete GUI wrapper are removed; format recovery, independent jobs, relative paths and Script trace-only cleanup remain adapters. The affected Shared/consumer cohorts pass 75/62 cases, Full portable/Windows builds and post-build WinUI review pass; deployed Core matches the exact-pin build. Final scoped findings are zero with one field-only S1450 callback-capture exception. [Texture/Script adoption receipt](validation/nmt-texture-script-ownership-20261015.json). Native cleanup/cancellation/shutdown interaction, remaining route adoption and release acceptance stay open. Shared browser/image/media/document/native control families are already instantiated; route-specific native acceptance remains open. Audio/Video/Bitmap conversion ownership now executes Shared at NMT `b3edc74b` / exact `c9cb01fb`, with 62 Shared/224 consumer cases passing, Full portable/Windows builds passing and no final changed-file findings. [Conversion ownership receipt](validation/nmt-conversion-ownership-20261015.json). Shared independent prior-input retry resolves the earlier Script draft ownership gap without coupling new sources to older failed cleanup; its existing retry/reporting order is preserved. `ModelViewerControl`, animation fidelity, game decoders and source interpretation remain adapters or separately qualified native work. Video, Textures, Audio and Bitmaps have snapshot-aware Explore callbacks; VID1 uses Shared with equivalent queue/preroll. Bitmap jobs/preview use Shared scheduling. Scripts now borrows the full DDX/BON/ZIP/CUT filesystem with independent export leases and shared detail scheduling/presentation with exact links and live labels; sortable-header localization is already implemented by Shared `45212bfe`, adopted at NMT `bf2ddec4`; its historical native checks passed, while narrow pseudo-caption clipping and wider/current native acceptance remain open; root cleanup retries are integrated at dda61723  PSP model/level byte addressing now delegates to Shared;11 Shared/137 consumer cases pass,3 explicit sweeps unrun,Full locked-mode portable/Windows builds pass with existing/exposed diagnostic debt. [PSP adoption receipt](validation/psp-ge-layout-20261013.json). Real pixel/mip tests do not close native GPU, HAnim/winding, complete animated conversion or release gates.  Shared chunk/BinMesh readers now supply DFF/BSP/TXD headers and DFF topology while NMT keeps salvage/admission/ownership.34 Shared/101 consumer tests pass,12 explicit corpus cases unrun; portable/Windows builds pass and final changed-file findings are zero. [Reader adoption receipt](validation/renderware-readers-20261013.json). WORLD header/sector decoding and iterative plane traversal now execute Shared; NMT retains its geometry/material/collision policies. All 82 Shared/105 executed consumer cases pass, 12 opt-in corpus cases unrun; locked portable/Windows builds pass with no new warning identities. [WORLD adoption receipt](validation/renderware-world-20261014.json). BMT modern-layout adoption remains separate. FRAME decoding now executes Shared while NMT retains count, salvage, hierarchy and extension policy. All 23 Shared/163 executed consumer cases pass, 2 opt-in cases unrun; Full locked portable/Windows builds pass with no new warning identities. [FRAME adoption receipt](validation/renderware-frames-20261014.json). Complete GEOMETRY prefixes and first morphs now execute Shared, retaining NMT raw-version, salvage, cursor and exception policy. All 41 Shared/182 executed consumer cases pass, 2 opt-in cases unrun; locked portable/Windows builds pass with no new warning identities. [Geometry adoption receipt](validation/renderware-geometry-20261014.json). PS2 upload mapping kernels now execute Shared; superseded local bodies/tables removed while NMT retains eligibility, caches and copying. All 20 Shared/118 executed consumer cases pass, 16 opt-in cases unrun; locked portable/Windows builds pass with no new warning identities. [PS2 mapping adoption receipt](validation/ps2-upload-mapping-20261014.json). Imported provenance/terms remain recorded, separate GS addressing and remaining CLUMP/geometry work stay open. |
| Bethesda | Common shell/settings/source controls, presentation lifecycle and shared style aliases; asset/dialogue audio use `NativeMediaPreview` and `NativeMediaSession`; `AssetTreeSelection` uses `AssetCheckSelection<AssetNode>`; native asset previews use `NativeViewport` | Asset gallery/tree/cache/loading, image/frame-video controls; native game rendering/maps and domain tables/toolbars; dialogue identity and LIP inspection remain adapters |
| Oregon Trail | Primary source `402a84b4` / handoff `88f6f324`, exact Shared `43fcf43e`: retained preview/Data/native retry, borrowed-stream DLS, original extraction staging and MIDI output publication are committed. Shared shell/workspace, browsing/checks/table/gallery/cache, images, WAVE/MIDI/waveforms, documents/properties and registered operations are instantiated. [MIDI receipt](validation/otv-midi-publication-20261015.json): 23 affected cases pass, 9 new; Full Windows/portable/test builds20/5/6 warnings,0errors/no introduced findings. [Extraction receipt](validation/otv-extraction-staging-20261015.json) retains its separate21-case/reporter-successor scope. | Native playback/source replacement/fault/close, picker and canceled-job presentation, source-format fidelity, sample/PCM/synth allocations, MIDI seeking and broader quality/licensing/platform/release remain open. Earlier receipts retain their exact scope in the [route handoff](../../OTWINRe/docs/foundation-workspace-adoption-20261012.md). Unsupported maps/3D/video/actors remain absent. |

The primary Oregon Trail source is now captured in `7aa4b487` before deliberate
layout adoption at `3f95b70f`, rather than represented by a pin-only checkpoint.
Shared layout **implementation and consumer integration are committed**; Full
portable/Windows builds, locked solution restore, 28 existing focused tests and
actual help/capability commands pass. **Native acceptance remains open** for
startup, resizing/DPI, collapsed-panel keyboard focus, flyouts and live language.
This closes the duplicate layout slice, not OTV's browser/media/domain or final
quality/platform/release work. [Receipt](validation/otv-workspace-adoption-20261012.json).

| Area | Neversoft | Bethesda | Oregon Trail |
| --- | --- | --- | --- |
| Shell and styles | Adopt donor cards, compact source commands, rounded paths and preview layout | Preserve title icon, aligned history/help actions, Data/Maps/Assets and independent Recovery | Apply cards and settings to implemented views; no placeholder destinations |
| Browsing and images | Adopt shared browser/image behavior while retaining archives, companions and format options | Fixed-tree checks accepted; extract remaining gallery/tree/image presentation while preserving source leases and archive discovery | Fixed-tree checks accepted; extract remaining tree/table/filter presentation while preserving resource-language identities and embedded images |
| Added thumbnail modes and search | Adopt the same modes, search and cache for supported image/audio/video and actor browsers | Adopt shared modes and resolved idle portraits, retaining actor equipment, label and dump-offset identity | Adopt supported image/audio modes and visibility-only search; preserve category export-check semantics |
| Audio and video | WAV/VID native transport accepted; retain bounded source ownership, exact-size/pan behavior and separate STR/conversion-fallback evidence | Asset/dialogue audio accepted; migrate frame-based video and bounded extraction; retain independent recovery jobs | WAVE and MIDI share native controls, clock and retirement; contextual SF2/DLS selection reaches preview and conversion. MCI removed; native interaction remains pending |
| Added audio waveform | Reuse the same waveform and session clock without delaying audio readiness | Reuse the same waveform for supported audio paths and retain source-bound dialogue ownership | WAVE/MIDI use shared progressive waveforms; MIDI analysis has independent cursors and actual bank/renderer identity. Native presentation remains pending |
| Models, maps and inspection | Adopt the same native viewport and source-bound inspection; preserve Neversoft animation, materials and rendering extensions before retiring the browser renderer | Extract reusable native scene/map machinery; preserve visibility, occlusion, hit cycling and 2D/3D focus | Not applicable to unsupported 3D/map capabilities |
| Domain presentation | Share applicable scripts, tables and character presentation | Preserve Records, Dialogue, Actors, Reports, saves, load order and reference navigation; finish synchronized dialogue/character integration | Data text/hex, decoded resource documents, properties and diagnostics use Shared controls through CatalogDocumentPreparation and StructuredDetailsView; native acceptance remains open |
| Operations and cleanup | Preserve existing CLI contracts while sharing conversion/export orchestration | Preserve donor ordering, reconstruction and provenance in independent recovery adapters | Preserve portable CLI and resource identity; replace platform-dependent common processing where applicable |

For every media caller, leaving its pane stops playback, resets position and
dismisses transient controls. Returning retains the source and volume without
automatic replay. Language-only changes retain the active player and position.
Hover/scrubbing feedback uses the native slider target and completed seeks use
the native clock. Bounded decoding remains distinct from control adoption.

For every viewer migration, preserve hierarchy, animation, material behavior and
game extensions before removing the old backend. Inspection carries source
generation and placement/node identity, rejects stale results and distinguishes
exact geometry from bounds fallbacks. Browser-hosted interaction does not prove
native renderer acceptance. Full callable/analyzer/graph/license, cross-platform,
locked publish and release checks remain M6 obligations; focused component checks
do not silently complete them or all TB6 acceptance.

## Accepted Archive check selection

The [fixed-catalog controller](browser-selection.md) and its
[32-callable source/complexity review](reviews-browser-selection.md) are merged in
Shared. AWT Archive uses the window's existing `BrowserSnapshot` and native
multiple-selection list. The controller owns check state and ordered capture;
the adapter owns visible filtering, focused preview, source leases and export
execution. No per-tab session, recursive AWT tree or texture checkboxes were added.

The accepted application commit is `f8cb4ead`, with clean recursive checkpoint
`8f3f8bbf` (`abs3`) and Shared pin `3c6615d`. The original and primary AWT
checkouts received exactly these three files and that gitlink:

- `src/AweMultitool/App/Tabs/ArchiveTab.cs`
- `src/AweMultitool/packages.lock.json`
- `tests/AweMultitool.Tests/packages.lock.json`

Both HEADs, READMEs, configs, every other staged entry and unrelated working files
were preserved. Private corpora were not traversed or written. The accepted
runtime pin remains `3c6615d`; the separately merged test XML/complexity-review
follow-up changes no executable source lines and asserts no new binary test run.

The normal Windows build/default publish has no errors or authored warnings,
with 17 existing imported SharpGLTF warnings. Five assembly/PDB/source checks,
one source-built patched Core and all 25 bundled notices passed. The native
Archive gate covers six added selection cases, pointer/keyboard filtering,
hidden checks, Clear with retained focus details, refresh/source replacement,
stock audio stop/manual replay and four byte-identical cabinet exports. Both
owned validation processes closed normally and restored preference bytes.

The changed dependency also passed a published real ASE export and textured
Cursor/Benny pause/resume checks in the existing WebView renderer. Those checks
establish this dependency smoke, not native rendering migration or broad model
parity. Core passes 173 cases with one existing Windows symlink-privilege skip;
the exact Linux snapshot passes all 174, including the 14 new selection cases.
This increment does not claim a fresh complete AWT Linux or macOS suite.

Bethesda adopts this controller through its accepted `AssetTreeSelection` adapter.
Oregon Trail adopts it through its accepted
`ScanCheckSelection` adapter. Keep resource IDs, including language, opaque
and separate from tree topology. Late child discovery/nested archive inheritance
is unsupported by this fixed controller; the existing `AssetSelection` path-rule
engine remains separate. The fast native fixture did not force a retired
ItemClick or source replacement during export; exact-node guards were independently
reviewed and portable tests cover snapshot/lease contracts.

Local records are under `TestOutput/pending-browser-selection/`:
`acceptance-v3.json`, `accepted-integration-v3.json`, `integration-v3.json`,
`native-archive-v3-2/navigation-archive-receipt.json`,
`native-model-v3-3/receipt.json`, `ase-export-v3/receipt.json` and
`linux-v1/acceptance.json`. `preserved-attempts-v3.json` retains the corrected
test-query, screenshot-path and fixture-root attempts. These artifacts are
ignored local evidence, not published fixtures.

## Integrated Oregon Trail recursive selection

The isolated Oregon Trail checkpoint `ee2f0a25` uses Shared `31b6bf8`.
`ScanCheckSelection` adapts the existing source snapshot and opaque resource IDs
to `AssetCheckSelection<ScanNode>`. The removed private tree propagation and
ancestor rescans are replaced by shared aggregation. The native tree and category
commands remain application presentation adapters; category commands change export
checks rather than hiding asset kinds.

The shared `CheckBoxState.Value` bridge preserves a nullable mixed parent state
through native toggles. Actual WinUI checks cover mouse, keyboard and automation
input, mixed/checked/unchecked states, hidden Clear, independent preview focus,
pane return, same-path refresh and a new source. All 50 checks pass, and four
exports match exact expected bytes, including duplicate WAVE names and two PE
resource languages. The published process closes normally with verified exit code
and HWND disappearance. The normal build/default publish has no errors and 17
existing imported warnings.

The prior actual portable candidate passes 156 Windows cases with 30 unavailable
corpus skips and 179 Linux cases with seven Windows-bank skips. All seven new
adapter tests pass. The Linux published CLI independently scans 521 resources and
converts 421 with no failures, including explicit DLS MIDI rendering. Final GUI
and shared display changes are qualified against 288 unchanged portable repository
PDB documents; 17 generated/package documents are accounted for separately. These
are source-equivalence statements, not newly executed final portable binaries.

`TestOutput/pending-otv-selection/acceptance-final.json`,
`shared-checkbox-acceptance.json` and `root-independent-review-v1.json` bind this
candidate. Original and primary received exactly five replacements, two additions, one
deleted superseded test and the shared gitlink. Root independently verified all
1,164 present files and the one absence in each checkout, the 1,131 unrelated index
tuples, retained HEAD/README bytes and clean modules. The receipts are
`integration-applied-v1.json` and `integration-root-verification-v1.json` in the
same evidence directory. Late child
discovery and in-flight export/source replacement are not established by this
native fixture; the complete eager tree, snapshot guards and lease tests remain
the documented boundary.

## Integrated Bethesda recursive selection

Bethesda's `AssetTreeSelection` adapts the current `BrowserSnapshot` and exact
existing `AssetNode` identities to shared fixed-tree aggregation. Native tree and
gallery checkboxes use the shared nullable-state bridge. The superseded recursive
check propagation is removed. Export captures original nodes under the existing
source lease before opening a destination picker; VFS ordering, DDX format filters
and individual export failure behavior remain in their existing operations.

The `bms2` Windows source passes normal build/default publish with nine existing
application warnings and 34 actual UI checks. Checks cover mixed states, pointer
and keyboard toggles, preview identity retention on Clear, pane return with media
stopped, source refresh/replacement, and three exact unique exports. Preview
identity retention does not mean the Clear button leaves keyboard focus unchanged.
The corrected `bms3` test source differs in one static expected-value array; all
eight adapter tests pass. The full scoped Windows run has 161 passes and 13
existing corpus/disabled skips. The actual Linux `bms3` snapshot has 160 passes and
14 skips, plus seven published assets CLI checks. Its extra skip is unavailable
external Redguard data. The normal Linux build retains 87 baseline warnings.

The original and primary checkouts received exactly ten source/test files, with
their entire indices, HEADs, READMEs, native viewport changes, dependency locks,
Shared `1f420da` and DDX state preserved. Local evidence lives under
`TestOutput/pending-bmt-selection/`: `acceptance-final.json`,
`independent-linux-review-v1.json`, `integration-applied-v1/acceptance.json`,
`integration-applied-v1/independent-verification.json` and
`integration-applied-v1/root-verification.json`. The fixed eager tree does not
establish late nested discovery or a native source-replacement-during-picker gate.

## Integrated native Bethesda viewport

The [native host extraction](native-viewport.md) is integrated into the original
and primary Bethesda workspaces at Shared `1f420da`. The application now uses
`NativeViewport` for panel scheduling, physical sizing and surface lifetime.
Scene construction, camera policy, render passes, animation controls and capture
remain explicit Bethesda adapter responsibilities.

The final recursive consumer at `05a36033`, prepared from `1e319988`, retains the
real DDX `805ef26` gitlink. Public locked restore, normal Windows build and default
publish pass. Three native gates pass 277 checks against that exact executable;
five canonical rendered frames match the accepted donor pixels exactly. Source
replacement and actual camera input/reset pass. The cold build reports 17 existing
imported SharpGLTF warnings and nine existing Bethesda warnings, with no errors.

Exact compiled bytes for 29 files and the Shared gitlink are transferred to both
working checkouts. HEAD, README, other working/staged source and both existing DDX
layouts are preserved. The primary historical flattened DDX directory is recorded
separately from the original and fresh recursive checkout's real Git metadata.
The maintained integration ledger reports no remaining native transfer delta.

Local records under `TestOutput/pending-native-viewport/` include
`bmt-final-native-acceptance-v1.json`, `bmt-final-v1/acceptance-final.json`,
`integration-applied-v1/acceptance.json` and its independent/root verification.
Earlier Linux execution remains bound to its exact captured native candidate and
its GUI-only source qualification; it is not relabeled as final-pin execution.
The separate selection migration changes portable source and requires its own gate.

The shared two-host gallery and explicit owned-device-removal checks are recorded
separately. These establish shared native host behavior and the preserved Bethesda
adapter, not normalized scene rendering, AWT/NMT native parity or map inspection.

## Checkpoints and local evidence

The following paths are under the ignored `TestOutput/pending-stock-controls/` directory;
they are local validation artifacts, not published fixtures or CI guarantees.

| Boundary | Record |
| --- | --- |
| AWT accepted application source and integration | `awt-recursive-checkpoint-v6.json`, `awt-foundation-acceptance-v6.json`, `awt-settings-integration-applied.json` |
| AWT accepted Archive WAVE/styles/settings increment and original integration | `awt-archive-media-checkpoint-v3.json`, `awt-archive-media-acceptance73.json`, `awt-media-original-integration73.json`; prepared in `.worktrees/AwtArchivePlayback` and validated in clean `recursive/awma` |
| AWT shared Audio/Archive ownership and original integration | `awt-media-session-checkpoint-v5.json`, `awt-media-owner556-acceptance.json`, `awt-owner556-integration.json`; clean `recursive/awms5`, 45 native checks and four exact exports; bundled MIT notices verified in `awms5-playback-bundle-notices/receipt.json` |
| AWT shared Scripts dialogue and original integration | `awt-dialogue-checkpoint-v3.json`, `awt-dialogue-v3-acceptance.json`, `awt-dialogue-v3-source-applied.json`; clean `recursive/awdg3`, 27 native checks, six portable resolver/CLI tests with source equivalence, two published Windows CLI checks, and MIT bundle notices |
| AWT shared thumbnail gallery and original integration | `awt-thumbnail-gallery-checkpoint-v2.json`, `awt-thumbnail-gallery-v2-acceptance.json`, `awt-thumbnail-gallery-v2-integration.json`; clean `recursive/awtg2`, zero warnings/errors, 13 native checks with two normal exits, independent source review and bundled MIT notices; 331 authored portable source paths unchanged from the six-test dialogue gate |
| Neversoft VID startup | `nmt-vid-startup-evidence-v5.json`; later immediate seek/Play diagnosis remains separate |
| Neversoft source-rig chooser callback and original integration | `nrd1-checkpoint.json`, `nmt-rig-dialog-native-acceptance.json`, `nmt-rig-dialog-final-integration.json`; clean `recursive/nrd1`, normal build/publish with 164 unchanged warnings, six actual chooser/cancellation/close checks and normal exit; only the managed callback changes, with all other captured primary bytes and both indexes/READMEs preserved; `nrd1-primary-newline-equivalence.json` records validation-clone line endings separately |
| Neversoft combined foundation and initial original integration | `nmt-combined-checkpoint-v19.json`, `nmt-v19-native-acceptance.json`, `nmt-v19-original-integration.json`; clean `recursive/nmt-combined-v19`, normal build/default publish with 164 unchanged warnings, eight VID seek/lifetime cases, tracing-off video progression, 13 WAV and 16 toolbar checks, three compact close regressions and static textured-model preview; 90 prior portable tests retain explicit input-equivalence evidence |
| Bethesda accepted settings integration and later style candidate | `bmt-settings-integration-applied.json`, `bmt-styles-checkpoint.json`, `bmt-styles-acceptance.json`; compact layout source in `bmt-actor-responsive-source.json` |
| Bethesda accepted shared styles/compact layout increment | `bmt73-checkpoint.json`, `bmt73-acceptance.json`, `bmt-media73-integration.json`; the Windows UI build uses `SkipAnalyzers=true` |
| Bethesda shared asset audio, pre-close teardown and original integration | `bma6-checkpoint.json`, `bmt-audio-session-acceptance.json`, `bmt-media-owner556-final-integration.json`; clean `recursive/bma6`, normal analyzers with 14 prior warnings, 82 native checks and two compact close regressions |
| Bethesda shared dialogue audio and original integration | `bmd7-checkpoint.json`, `bmt-dialogue-native-acceptance.json`, `bmt-dialogue-native-final-integration.json`; clean `recursive/bmd7`, normal build/default publish with nine prior warnings, 49 native checks including trace-free LIP-dialog closure, 15 prior portable tests with exact input equivalence, PDBs and bundled MIT notices; immersive actor synchronization remains open |
| Oregon Trail previous native playback and integration | `otv-final91-acceptance.json`, `otv-settings-integration-applied.json`; initial card proposal in `otv-card-styles-source.json` |
| Oregon Trail accepted shared styles/timestamps increment | `otv73-acceptance.json`, `otv73-integration-manifest.json`, `otv-media73-integration.json` |
| Oregon Trail shared image and window-lifetime adoption | `otv-image-checkpoint-v2.json`, `otv-image-acceptance.json`, `otv-image-cd274-integration.json`; clean `recursive/otim2`, zero warnings/errors, 31 native checks, 184 Windows tests and 177 Linux tests with seven Windows-bank skips; published Linux conversion and explicit-bank MIDI pass; private cursor/strip pixels and bundled MIT notices verified |
| Oregon Trail responsive image panes and original integration | `otv-responsive-checkpoint-v2.json`, `otv-responsive-acceptance.json`, `otv-responsive-d49-primary-transfer.json`, `otv-responsive-d49-integration.json`; clean `recursive/otrs2`, zero warnings/errors and 15 native checks; exact accepted two-page source transferred from `.worktrees/OtvResponsiveImages`, with source/zoom/check retention and complete controls at 800 pixels |
| Shared revised toolbar and settings focus | `settings-toolbar-acceptance.json` |
| Shared below-video transport, timestamps and lifecycle | `video-transport-final-acceptance.json` |
| Shared prepared-media ownership and native error reporting | `native-owner-acceptance.json`, `native-owner-linux-acceptance.json`, `native-error-fallback-acceptance.json`; Windows and Linux owner/file tests plus actual AWT native failure recovery |
| Shared explicit native Stop observation | `native-stop-gallery-acceptance.json`; 23 native checks, normal build/PDBs and normal exit; NMT source-specific seek/visual behavior remains a separate gate |
| Shared coordinated window shutdown | `window-lifetime-component-acceptance.json`, `window-lifetime-native-v2-1/receipt.json`; seven actual close/failure/reentry modes pass; consumer cleanup coverage remains application-specific |
| Shared virtualized thumbnail gallery | `thumbnail-gallery-component-acceptance.json`; six isolated and eight combined native checks, normal builds, source/PDB identity and MIT donor notices; AWT adoption is recorded separately above |
| Shared retained media pane remount | `media-remount-acceptance.json`, `media-remount-combined-2/receipt.json`; 27 checks on the combined payload refresh stock captions while retaining the player, source and volume; Bethesda's actual Dialogue/Maps gate also passes in `bmd7` |
| Shared responsive pane layout and combined gallery | `responsive-gallery-acceptance.json`, `responsive-merged-gallery-acceptance.json`; ten isolated and nine merged native checks, normal builds and matching PDBs; the merged gallery retains exclusive media, thumbnails, remount and responsive-pane destinations |
| Oregon Trail original image adoption inventory | `otv-shared-image-proposal.md`, `otv-shared-image-inventory.json`; historical proposal, superseded by the accepted image increment above |

The source-preservation and integration mechanism is `tools/workspace.py`.
`tools/validation/clone-source-checkpoint.py` captures clean consumer checkpoints;
`tools/validation/check-shared-consumer.py` verifies the pin and restored source
dependency graph. A receipt identifies its source hashes, build flags, payload and
validation limits. Analyzer-disabled UI builds do not complete the quality gate.

The full [brainstorming ledger](brainstorming-coverage.md) remains in force,
including processing reuse, domain features, quality, documentation and licensing.
