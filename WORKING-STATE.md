# Current implementation work

Updated October 11, 2026. The six-milestone completion program, original
requirement identifiers and TB1-TB6 remain active and incomplete. AWE's common
implementation checkpoint is handed off. Neversoft is the active Foundation
consumer, followed by Bethesda and Oregon Trail.
The owner authorized Foundation to take pending Shared work on September 27;
Bethesda's resumed application work is recorded in the canonical mailbox. Shared implementation,
consumer integration and release acceptance remain separate states.

## Current source and active work

**Current checkpoint - NMT mobile conversion:** NMT `9911e037` uses exact clean
Shared `37bf7f6b`, unchanged. OGG, AMR and MP3 conversion reuses Shared prepared
inputs, the existing strict PCM16 publisher and shared-backed process runner.
Exact MP3 ranges/notices, probes, original diagnostics, stems and the 120-second
deadline remain. Job cancellation now propagates; the output WAV is validated
without reading the complete payload into an array. Independent output cleanup
preserves the primary exception and retained path instead of replacing it.

All 224 focused checks and two identified real AMR/Vorbis golden-PCM conversions
pass, including 26 new synthetic and two new real-codec cases. Full portable
935/0 introduced seven test-only findings; the corrected tests-only build is
620/0 and Windows App-only is 333/0, with no final scoped findings. Unchanged
production was not rerun. Six committed built inputs, three consumer artifacts
and 18 qualified references match; inherited staging, READMEs, exact pin and
raw peer bytes remain. Five closed logs compress losslessly from 1,496,452 to
48,996 bytes; no payload evidence copy.
[Evidence](docs/validation/nmt-mobile-conversion-20261011.json).

No Foundation source claim remains after this checkpoint. Encoded probes,
managed-codec cancellation, actual mobile MP3/native playback and injected
prepared-input cleanup remain open. Shared cancellation cleanup is bounded and
best-effort; a retained failed-dispose owner does not prove automatic retry.
Full M1-M6/TB1-TB6, shared fidelity, deferred AWE, native acceptance, inherited
source reconciliation, BMT/OTV, quality/licensing and platform/release remain open.

Next coordinated adoption: BMT Archive Browser's existing Shared window pickers.
Proposed files are `App/Tabs/BsaExtractorTab.xaml.cs` and its narrow constructor
wiring in `App/MainWindow.xaml.cs`; canonical checkout ownership and that hunk
still need peer agreement. No BMT/pin/renderer/R6 edit is claimed. Shared process
retirement is a separate source-only candidate, not a completed shutdown repair.

**Previous checkpoint - NMT audio callers:** NMT `c48c2429` uses exact clean
Shared `37bf7f6b`, unchanged. Renamed CLI ADX/AT3/KAT/VID and GUI ADX/uncued KAT
export/ADX preparation reuse the existing source operations without caller arrays.
Original stems, PCM, counts/errors/skips, source lifetime and cue-aware banks remain.
Physical GUI AT3 keeps complete preparation: review caught its limited RIFF path
fallback, and retaining the original route resolves that regression. Mobile probing
and codec-internal arrays remain explicit.

All 62 affected tests pass, 12 new. Full portable 929/0 had one test assertion
finding, fixed with tests-only Full 620/0; Windows App-only 333/0 has no scoped
finding. CLI/test inputs remain unchanged after their checks; the GUI-only repair
was qualified by Windows. Three committed source inputs and 18 references match.
The warmed ADX caller allocates 144,688 bytes with an 8 MiB encoded tail; this is
an allocation regression, not total codec or peak-memory evidence. Four closed
logs compress losslessly from 1,486,597 to 48,975 bytes.
[Evidence](docs/validation/nmt-audio-callers-20261011.json).

**Previous checkpoint - NMT extraction and archived-video input:** NMT `a0526745`
uses exact clean Shared `37bf7f6b`, unchanged. Public JAR extraction preflights
through bounded copy/CRC validation and publishes complete files through existing
Shared snapshots/staged export. Archived SFD/Bink conversion reuses Shared
process-input ownership and the existing path converter, preserving original
names, audio maps, progress, cancellation and completed results. Cleanup failures
retain ordered owners and the primary error. One operation implementation serves
the existing GUI and CLI routes; no new codec or playback owner was introduced.

All 61 affected checks pass, 28 new. Final Full portable 928/0 and App-only
Windows 333/0 have no changed-file findings. Thirteen initial findings were
repaired; test helpers are in matching files. Six committed built inputs and
18 qualified references match. Inherited staging, READMEs, pin and raw peer
suffix remain preserved. Four closed logs compress losslessly from 1,737,589
to 59,833 bytes. [Source-bound evidence](docs/validation/nmt-jar-media-20261011.json).

This earlier receipt remains tied to its source; current audio integration is
recorded above. Native GUI/real-codec/storage-fault acceptance, inherited source
reconciliation and all unfinished program requirements remain open.

**Previous checkpoint - NMT validated JAR entry streaming:** NMT `ddd5cdcf`
uses exact clean Shared `37bf7f6b`, unchanged. JAR member streams reuse Shared's
bounded generated snapshot and the existing owning cursor. One copy/CRC routine
serves the preserved array API and captured cursor. Original member identity,
limits, CRC/length errors, gate, membership and source/lease ownership remain.
All 82 affected checks pass, including 13 new cases and all 11 original JAR
regressions. The 58 raw/carved/file-stream cases repeat because their capture
factory changed. Full portable 928/0 and App-only Windows 333/0 introduce no
changed-file findings; no gate rerun was needed. Four committed built inputs and
18 qualified references match; inherited indexes, READMEs, pin and raw peer
suffix are preserved. One warmed 8 MiB JAR opening allocates 1,808 bytes versus
8,389,096 through the retained current array API, taking 15.500 ms versus 9.443 ms.
These are current-path observations, not frozen before/after or peak-memory
measurements. Temporary disk, full validation and external decoder costs remain.
Three closed logs compress losslessly from 985,986 to 34,013 bytes.
[Source-bound evidence](docs/validation/nmt-jar-stream-20261011.json).
Next: review public extraction and encoded media fallback gaps against the current
matrix before claiming files. No next source claim is active. Native browsing,
storage faults, broader corpus/platform, deferred AWE/fidelity/BMT canonical
handover/OTV and full M1-M6/TB1-TB6/quality/licensing/release remain open.
No Shared runtime/pin/peer/R6, GUI/GPU/WSL, routine backup/clone/worktree/corpus
copy or publication change.

**Previous checkpoint - NMT carved-entry streaming:** NMT `858a32eb`
uses exact clean Shared `37bf7f6b`, unchanged. Carved N64/GBA OpenRead reuses the
existing bounded raw capture factory, now shared with BufferArchiveFileSystem.
Array clones, original ordinal errors, actual extents, occurrences, logical seek,
cancellation and source/lease ownership remain. Cursors own only private files
that delete on close; initial ROM materialization/carving remains explicit.
All58 affected checks pass,27 new. Full portable928/0 and App-only Windows333/0
have no changed-file findings; no gate rerun was needed. One warmed8 MiB opening
allocated1,240bytes rather than8,388,696, taking11.942ms rather than2.085ms.
This trades temporary disk and copy/hash latency for bounded managed staging;
it is not a peak-memory or complete performance claim. Four committed built
inputs and18 qualified references match; inherited indexes/READMEs/pin/raw peer
suffix remain. Three closed logs compress losslessly985,629 to33,323bytes.
[Source-bound evidence](docs/validation/nmt-carved-stream-20261011.json).
The successor checkpoint above integrates validated JAR member streaming; the
original extraction and other eager paths remain explicit.
Native browsing/storage-fault, deferred AWE/fidelity/BMT canonical handover/OTV
and full M1-M6/TB1-TB6/quality/licensing/platform/release remain open. No Shared
runtime/pin/peer/R6, GUI/GPU/WSL, routine backup/clone/worktree or publication change.

**Previous checkpoint - NMT DS palette inspector:** NMT `6252513a` uses
exact clean Shared `37bf7f6b`, unchanged. DS previews supply exact source palettes
to the existing Shared native inspector through one cached bank/decode path.
Original pixels, ordered source words, parameters, transparency provenance,
source generations and nested occurrences remain. Cancellation, clear/mip and
localization use the existing image/source owners. All 86 affected checks pass,
including 43 new cases;14 unchanged explicit corpus sweeps were not repeated.
Two test and two GUI analyzer findings were fixed. Final Tests-only Full620/0
and App-only Windows333/0 introduce none; only the changed23-case class and GUI
build repeated. Six committed built inputs and18 qualified references match;
inherited staging, READMEs, pins and raw peer suffix are preserved.
[Evidence](docs/validation/nmt-ds-palette-20261011.json).
The successor checkpoint above integrates carved-entry streaming. Native palette
interaction, fidelity, deferred AWE acceptance, BMT handover, OTV and the full
program remain open. No Shared runtime or consumer pin changed.

**Previous checkpoint - NMT specialized CLI retained outputs:** NMT `1aeafe95`
uses exact clean Shared `37bf7f6b`. Placed/standalone DDM, authored PSP archive
pairs and PS2 worldzones retain confirmed relative outputs after later failure
or cancellation through the existing observer/reporter.77 affected checks pass,
eight new; one old Blender smoke is skipped.32 actual GLBs have zero Khronos
issues. Full portable928/0 and Windows333/0 introduced no scoped findings.
[Source-bound evidence](docs/validation/nmt-specialized-retained-20261011.json).

**Previous checkpoint - NMT batch CLI retained outputs:** NMT `a22c4568`
uses exact clean Shared `37bf7f6b`, unchanged. Seven sibling commands reuse one
reporter through the existing ExportFiles loop. Confirmed relative output paths
survive later writer failure; later inputs continue. Original planning, counts,
errors, defaults, exits and source owners remain; cancellation preserves its token.
The combined latest checks have58 passes/one existing Blender skip, eight added
cases and19 zero-issue Khronos validations. An invalid old positive PSX fixture
is repaired with an existing valid layout while preserving success assertions;
a separate malformed-layout rejection case passes. Production readers and the
unchanged worldzone regression stay. Eight initial test I/O warnings are fixed;
final test-only620/0 and App-only Windows333/0 have no scoped findings. Production
source is unchanged from passing Full portable936/0;18 references and inherited
staging/README remain fixed. Three built inputs match the four-path commit.
[Evidence](docs/validation/nmt-mesh-batch-retained-20261011.json).
Next: specialized DDM, PSP archive and worldzone retained-output adapters. No
active source claim after mailbox release; no Shared runtime/pin/peer/R6 change.
Native/fidelity, deferred AWE/BMT/OTV and full M1-M6/TB1-TB6/quality/licensing/
platform/release remain open. No GUI/GPU/WSL, routine backups or publication.

**Previous checkpoint - NMT GBA CLI retained outputs:** NMT `fc9daaf5`
uses exact clean Shared `37bf7f6b`. The existing writer observer reaches both
GBA clips and ordinary/static models. Partial failure or cancellation reports
confirmed relative paths while retaining original errors, counts, exit, clip
fail-stop and source ownership. All 47 affected checks pass; five cases are new,
and 13 actual Khronos validations report zero issues. One existing unconfigured-
Blender smoke is skipped; the unchanged 217-clip sweep was not repeated.
Final incremental portable313/0, test-only620/0 and App-only Windows333/0 pass
with no changed-file findings; initial two analyzer findings and one help-string
encoding edit are repaired. Six compiled source/test inputs match the seven-path
commit, including the existing handoff; 18 qualified references, staging and
README are unchanged. All six source/test claims are released.
[Evidence](docs/validation/nmt-gba-retained-cli-20261011.json).
Next: reuse this reporter in remaining batch CLI routes. This is a read-only
candidate, not claimed or applied. Native/fidelity, deferred AWE, BMT coordination,
OTV and full M1-M6/TB1-TB6/quality/licensing/platform/release remain open.
No peer paths/pins or R6 freeze changed; no GUI/GPU/WSL/public publication.

**Previous checkpoint - NMT STR metadata:** NMT `f96b955e` uses exact
clean Shared `37bf7f6b`. The existing complete frame-sector census also supplies
audio presence, removing its separate search. Standalone HasAudio, first-region
timing, grouping, XA validation/predictor replay and source ownership remain.
123 affected checks pass, including 20 new cases and the existing 4,035-candidate
video manifest with 331 accepted STR inputs. Final Full portable928/0 and
App-only Full Windows333/0 introduce no diagnostics; two initial findings were
repaired. Forty portable and17 Windows scoped occurrences map to unchanged lines.
Three built source/test inputs match the four-path application commit;18 qualified
references and inherited staging/README remain unchanged. Four own closed logs
compress losslessly from1,736,896 to60,014bytes; no payload copies.
[Evidence](docs/validation/nmt-str-metadata-20261011.json).
Native first-frame/A/V/retirement, malformed XA, clean builds/platforms and global
quality/licensing/release remain open. Next: confirmed GBA CLI outputs before a
later writer failure, retaining original errors/counts/exit and source ownership.
BMT canonical composition handover remains pending; no peer source claim or R6
freeze. Full M1-M6/TB1-TB6/deferred AWE/fidelity stay active.

**Previous checkpoint - NMT VID1 startup:** NMT `6c6d838d` uses exact
clean Shared `37bf7f6b`. The existing readiness target respects the admitted queue
capacity; normal six frames, the 500 ms deadline, timestamps, seek and recovery
remain. Audio retains validated headers/counts over the same protected input,
removing one pre-output scan on initial playback and replay. Original Ogg bytes,
packet framing, track support, process leases and native playback ownership stay.
156 affected checks pass, including 12 added cases. Full portable929/0 and
App-only Full Windows334/0 have zero changed-file findings;18 qualified references
are unchanged, and all six compiled source/test inputs match the committed code.
The seven-path commit includes the existing application handoff. All six source
claims are released. Three own closed logs compress losslessly from
987,812 to33,384 bytes; no payload copies.
[Evidence](docs/validation/nmt-vid1-startup-20261011.json).
Actual native first-frame display/A/V timing, other codecs and broader acceptance
remain open. Next: reuse STR's existing sector census for audio presence, retaining
XA validation and predictor history. BMT canonical composition handover remains
pending; no active source claim, R6 freeze or publication. Full M1-M6/TB1-TB6,
deferred AWE/fidelity, quality/licensing/platform/release remain open.

**Previous checkpoint - NMT classic QB streaming:** NMT `55d38330` uses
exact clean Shared `37bf7f6b`. Classic QB uses one existing token grammar through
Shared range reads and a 64 KiB window. Sectioned QB remains an explicit buffered
exception. Metadata, uncached detail and GUI/CLI export pass existing job tokens;
source leases, source/operation owners and serialized output remain unchanged.
177 affected checks pass, including 29 new cases and the existing QB corpus;
43 revised test-call cases pass again. Initial Full portable939/0 introduced ten
cross-call cancellation warnings; all ten were fixed in existing test calls.
Final test-only620/0 retains eight preexisting touched-file TRG warnings; final
App-only Full Windows334/0 has zero changed-file findings.18 qualified references
are unchanged and compiled inputs match the committed13 source/test files.
Fourteen paths including the existing application handoff are committed; all13
source/test claims are released. Inherited QbFileTests changes and staging/README
remain outside this commit. Five own closed logs compressed losslessly from
1,497,734 to49,707bytes; no payload copies or routine backups.
[Evidence](docs/validation/nmt-qb-streaming-20261011.json).
Sectioned/legacy-source buffering, graph/decompiler costs, real streamed archive
and native replacement/localization checks remain open. The initial VID1 preparation
step is superseded by the current checkpoint; BMT canonical composition handover
remains pending. No active source claim, R6 freeze or publication; full M1-M6/TB1-TB6,
deferred AWE acceptance, fidelity, licensing, quality/platform/release remain open.

**Previous checkpoint - NMT retained combined outputs:** NMT `c2267886`
uses exact clean Shared `37bf7f6b`. Models/Levels retain each normally returned
writer's paths before later Blender failure/cancellation; immutable results keep
original errors and successful-item counts. Native completion does not count an
incomplete item as fully exported. Keyed status lists retained relative paths.
37 focused cases pass, ten new; nine actual Khronos validations have zero issues.
One original configured-Blender smoke is unrun, not qualification. Initial Full
portable930/0 had one repaired private collection finding; corrected incremental
portable314/0 and final App-only Full Windows334/0 have no changed-file findings.
Three GUI findings and the initial runner minimum-count rejection are retained;
completed passing cases were not repeated. Compiled inputs match committed source
with ordinary Git line-ending conversion;18 qualified references remain unchanged.
All nine source claims released; inherited staging/README/source/other pins preserved.
The existing NMT handoff points to one concise current route guide in the ledger.
Native GUI, writer-throws-after-file limits, GBA within-clip outcomes, fidelity,
ImageSharp/key, quality/licensing/platform/release and M1-M6/TB1-TB6 remain open.
[Evidence](docs/validation/nmt-combined-output-receipts-20261011.json).
Next: coordinate BMT's offered BSA adapter, portable worker drainage and canonical
composition before touching peer paths or pins. No active source claim or R6 freeze;
no desktop/GPU/WSL, routine backup/worktree/clone or public publication.

**Previous checkpoint - GBA staged publication:** NMT `fb2b8ca9` retains
exact clean Shared `37bf7f6b`. Viewer GLBs now use the existing Shared generated
stream publisher; partial-write failure and cancellation protect the prior file,
while confirmed publication survives late cancellation. Original bytes/names/parser,
source/rig/job owners and Interchange/Blender branches remain. Seven operation
checks pass, three new; six Khronos validations have zero errors/warnings. Full
portable929/0 and App-only Full Windows334/0, zero changed-file findings; fixed
committed inputs and18 qualified references unchanged. Two claims released;
inherited staging/README/source and other pins preserved. Native GUI, synchronous
preparation, combined-writer within-clip outcomes, ImageSharp/key, fidelity/platform/
quality/licensing/release and full M1-M6/TB1-TB6 remain open. Shared staging's parent
creation and filesystem limits are explicit. No desktop/WSL/backup/publication.
[Evidence](docs/validation/nmt-gba-staged-publication-20261011.json).
Next: consolidate the NMT common-workflow handoff and coordinate the offered BMT
tool adapters before touching peer-controlled composition or pins.

**Previous checkpoint - Hash Reviewer shared layout:** NMT `15cd69bf`
uses exact clean Shared `37bf7f6b`. Existing BrowserWorkspace owns its rounded
image/candidate panels, splitter, collapse, keyboard and session-only layout.
Original300-pixel initial image width, all22 named controls/four existing automation
IDs and candidate ranking/search/paging/manual/dictionary/session behavior stay.
Collapsing invalidates/cancels existing preview work; expansion reloads only the
current hash. Borrowed localization and independent layout retirement preserve
original worker ownership and the first cleanup failure. App-only Full Windows
334/0, zero changed-file findings; fixed committed inputs and18 unchanged qualified
references. Native resize/focus/collapse-during-decode/language/theme/DPI acceptance
remains deferred. Two claims released; staging/README/source/other pins preserved.
[Evidence](docs/validation/nmt-hash-reviewer-layout-20261011.json).
Next: GBA Viewer GLB publication uses the existing Shared staged writer, preserving
prior destinations across incomplete writes and confirmed results after cancellation.
Combined GLB/Blender within-clip partial publication remains a separate gap.

**Previous checkpoint - NMT GBA export outcomes:** NMT `26fa5974` retains exact
clean Shared `37bf7f6b`. GUI and CLI execute one portable application clip operation
with their original Viewer/Interchange intent, static poses, stems, filenames and
writer/helper policy. Existing Shared sequencing captures skipped clips, confirmed
writes and the exact original interruption. GUI partial summaries retain original
source/rig leases and status authority; CLI contracts and fail-stop behavior stay.
15 focused checks pass, including three unchanged real-corpus CLI regressions
covering217 clips and five Khronos zero-error/zero-warning validations. Full
portable929/0; final Tests-only620/0 and Windows334/0, zero changed-file findings.
Committed inputs match built source;18 qualified shared assembly references remain
unchanged. Initial namespace, runner/validator-root and explicit scheduling-token
repairs are recorded. Thirteen source claims released; inherited staged deletions,
README/source and other pins remain. Native GUI/live language/cancellation acceptance,
non-atomic GUI GLB writes and within-clip combined-writer publication remain open.
[Evidence](docs/validation/nmt-gba-clip-outcomes-20261011.json).
Next implementation: Hash Reviewer adopts the existing Shared BrowserWorkspace,
with its original candidate workflow and preview ownership; no new layout framework.

**Previous checkpoint - Shared live progress and complete NMT label adoption:**
Shared `37bf7f6b`; NMT `2224af59` records and uses its exact clean submodule.
The existing progress controller retains immutable resource labels, resolves
outside its state lock and fences stale catalog/control reentry. One borrowed
window-language listener retires before native clearing, including failures.
Fractions, hidden-scope restoration, phases and original job/source/cancellation
owners stay. NMT's model/level, animation, image, texture, audio/video, script,
archive and unpack progress use this Shared implementation. Archive/unpack no
longer retain duplicate relabeling state. Animation terminal results reuse the
existing keyed status and uncanceled/latest operation guard; outputs stay.
21 affected managed checks pass, eleven new; actual Shared Core.Tests759/0,
WinUI537/0 and one locked NMT Windows build with project references978/0 pass.
Two Shared S3236 occurrences map to unchanged source; no introduced scoped
finding or consumer changed-file diagnostic. The thirteen committed NMT files
and six Shared source/test paths match qualified input hashes. Inherited staging,
README, source, deletions and other consumer pins remain. Nineteen claims released.
Actual native language/pseudo updates during jobs, source replacement and shutdown
remain acceptance work. GBA's existing skipped/failed/canceled per-clip reporting
still needs executable per-item outcomes; this change preserves its output policy.
ImageSharp3.1.12/advisories and legitimate key prerequisite, wider codec/rendering/
dialogue fidelity, platform/publish, quality/licensing/release and M1-M6/TB1-TB6 stay
open. Only own closed logs were compressed losslessly:1,477,252 to87,675 bytes;
no payloads, GUI/GPU/WSL, routine backups/clones or publication.
[Evidence](docs/validation/nmt-live-progress-localization-20261011.json).
The GBA outcome work is superseded by the current checkpoint above; its native
acceptance and the full NMT common-workflow handoff remain open.

**Previous checkpoint - Neversoft retained status and video metadata:**
NMT `4ca04234` uses exact clean canonical Shared `42cdb1d3`. Models/Levels
conversion and PNG/GIF results now retain resource keys, counts, paths and raw
diagnostics through the existing guarded window status service. Video List mode
shows explicit localized unknown duration/resolution/size; metadata and language
updates refresh text/tooltips while original sorting and serialized fields stay.
One application-only Release Full Windows build passes:334 warnings/0 errors,
five fixed committed source files and unchanged qualified runtime/compiler
references. Four inherited IDE0011 occurrences in one adapter are on unchanged
lines; zero new scoped findings. The initial diagnostic matcher also included
unchanged code-behind; its corrected classification uses the same build evidence.
22 complete resource templates validate; this is static validation, not GUI
execution. Scoped WinUI review has no introduced blocker. Five claims released;
application source and child are clean, inherited staging/README remain intact.
Actual live language/metadata/pseudo-localization and wider consumer/native,
platform/quality/licensing/release acceptance remain open. ImageSharp3.2.0 needs
an issued community key; the current3.1.12 pin and its five advisories stay.
No GUI/GPU/WSL, routine backups/clones/payload copies or publication.
[Evidence](docs/validation/nmt-model-video-localization-20261011.json),
[dependency prerequisite](docs/dependency-imagesharp-20261011.md).
This historical checkpoint is extended by the live progress adoption above.

**Previous checkpoint - resolved input diagnostics and Neversoft adoption:**
Canonical Shared `42cdb1d3`; NMT `9bd5e827` records and uses the exact clean pin.
Historical source errors resolve only after successful exact claimant release;
mixed, unknown, canceled and active request/control errors remain blockers.
NMT drains real workers and native owners before pruning old retirement tasks,
retaining source-release gates and original failed tasks. Shared native649/0 and
portable Tests46/0 pass; NMT locked portable747/0, Tests620/0 and Windows546/0
pass. One new IDE0011 guard finding was fixed; final application-only Windows
334/0 uses unchanged freshly qualified runtime and compiler references.
48 Shared plus45 NMT checks pass, zero failures/skips, including the unchanged
CLI worldzone failure/empty-output regression and a real archive texture case.
Final changed-file findings and new scoped Shared C# signatures: zero. Global
diagnostic debt remains. Initial runner/metadata preflight rejections are retained;
neither launched a failing application test. Compiled source matches committed
content, accounting for NMT's ordinary checkout line ending conversion.
Inherited staging/README/deletions and other pins remain. Old `7f043f9a` is
retained by a local Git reference. Six source/test claims released. No GUI/GPU/WSL,
routine backups/clones/payload copies or publication. Native interaction,
platform/publish, quality/licensing and remaining M1-M6/TB1-TB6 stay open.
ImageSharp dependency review identifies 3.2.0 as the smallest fixed v3 release
for all five current advisories. Its new Release license validation requires an
issued community key; no local key is configured, and the owner has been asked
for a license-file path. Version and pins stay unchanged while NMT common work
continues. [Prepared repair scope](docs/dependency-imagesharp-20261011.md).
[Evidence](docs/validation/nmt-resolved-scene-cleanup-20261011.json).

**Previous Shared checkpoint — prepared native input retry:** Canonical Shared
`7781d658` allows the existing claimant route to retry settled failures only through
`MediaInputOwner` / `MediaInputLease`. Active/successful attempts remain shared;
public handles and arbitrary disposable owners remain one-shot. PreparedScene's
existing release route preserves caller-proven native retirement and source-last
ordering. Actual Windows assembly649/0 and final portable Tests46/0 pass;29
focused checks pass, eight new, zero failures/skips/new actionable scoped findings.
Five method-scoped S5034 exceptions document fresh Task-backed ValueTasks; two
inherited exception-class findings remain. The scratch runner's lease-release
error occurred after both passing groups; maintained coordinator reacquisition/
release succeeded without repeating tests. No consumer pin moves; NMT stays
`c8dab191` / exact clean `7f043f9a`. Five claims released. Next: mapped failed-input
retirement through the actual native request/controller/presenter, retaining
unmapped errors and native callback-detachment blockers. End-to-end native retry,
consumer/GUI/platform/quality/release and full M1-M6/TB1-TB6 remain open.
[Evidence](docs/validation/native-scene-source-retry-20261011.json),
[ownership contract](docs/native-scene-input.md).

**Previous NMT checkpoint — raw nested archive cursors:** Canonical NMT `c8dab191`
uses the existing Shared disk snapshot instead of an entry-sized managed clone in
raw `BufferArchiveFileSystem.OpenRead`. Exact ranges, occurrences, stored extents,
mutation isolation and companion precedence remain. Full Release portable
runtime314/0, App-only Windows334/0 and Tests-only620/0 pass;145 affected checks
pass, including18 new cases and three existing corpus compatibility cases, with
zero changed-file findings. Fixed source/payload correspondence is recorded.
An 8 MiB fixture allocated8,568 managed bytes when opened versus8,388,696 for
the original clone; opening took13.914 ms versus3.510 ms. Private temporary disk
and copy/hash latency remain; parent containers and explicit array APIs remain
buffered. Four claims are released; exact clean `7f043f9a`, Shared runtime and
inherited index/README remain. Next: owner-authorized native retry, without
bypassing native drainage; Bethesda offered its tool adapters at `cc41cccd`.
Native/storage-fault/global-memory/quality/platform/release and M1-M6/TB1-TB6
acceptance remain open. No GUI, WSL, publication or peer renderer edit.
[Evidence](docs/validation/nmt-buffer-raw-snapshot-20261011.json),
[consumer contract](../NeversoftMultitool/docs/formats/buffered-archive-streams.md).

**Previous checkpoint — failed mesh-input retirement:** Canonical NMT `03911c50`
integrates `AssetInputRetirement.cs`, original audio projection, DDX preparation,
preview workers, thumbnail root transfer and Models/Levels batch/PNG/GIF exports.
Existing ordered owners retain failed prerequisites before the original source
lease, including cancellation, stale requests and normalized per-item errors.
An export action's first shutdown failure remains observable after actual worker
drainage; later attempts can finish explicit input retirement without replaying
that settled error. Full Release portable runtime314/0, final App-only Windows334/0
and Tests-only620/0 pass;30 focused checks pass, twelve new, zero failures/skips
and zero changed-file findings. Two deliberately failing test-fixture Dispose
methods have narrow documented S3877 exceptions; initial findings are preserved.
All fifteen source/test claims are released at the coordinated checkpoint.
Shared runtime, exact clean `7f043f9a`, inherited staging/README/locks and peer
renderer work remain unchanged. Native fault/replacement/reentry, preview task
faults, cancellation callback latches and wider M1-M6/TB1-TB6/platform/quality/
release acceptance remain open. Next: remaining NMT format/lifetime integration
and coordinated Bethesda common-workflow adoption; the ownership request is pending.
[Evidence](docs/validation/nmt-mesh-input-retirement-20261011.json),
[consumer handoff](../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md).

**Previous checkpoint — ordinary DDM bounded companion preparation:** Canonical
NMT `d229f6cc` reuses the existing scoped DDX snapshot in `MeshModelParser.cs`;
`DdmNativeSource.cs` retains the complete first-wins name catalog instead of unused
encoded payload arrays. The source-model contract change is explicit. Original
DDX admission and cursor closure precede LIT/material work; used decoded images
remain document-owned. Full Release portable runtime314/0, App-only Windows334/0
and final Tests-only620/0 pass;73 focused checks pass, including eight new cases
and actual textured GLB readback after loose/archive input closure. Fixed committed
sources and qualified references match the built payloads; zero changed-file
findings remain. Initial test ambiguity and overload-order receipts are retained.
Exact clean `7f043f9a`, Shared runtime and peer rendering ownership stay unchanged.
The six source/test claims are released. The successor checkpoint above integrates
failed mesh-input transfer and source-last retirement; native/private-corpus/
storage, platform, quality and
M1-M6/TB1-TB6 acceptance remain open.
[Evidence](docs/validation/nmt-ordinary-ddm-snapshot-20261011.json),
[contract and limits](../NeversoftMultitool/docs/formats/ddm-companion-preparation.md).

**Previous checkpoint — DFF thumbnail companion preparation (October 11):**
Canonical NMT `dab86496` observes ordered companion searches and returned bytes
through `MeshThumbnailIdentitySource.cs`, preserves resolution and the original
archive fallback in `MeshCompanionResolver.cs`, and revises only the DFF cache
recipe in `MeshBrowserThumbnailProducer.cs`. Two new test files exercise actual
parser/resolver/adapter preparation and cache invalidation. Full Release portable
runtime, App-only Windows and portable test builds pass (314/334/620 warnings,
zero errors);111 focused checks pass without failures or skips. One inherited
S6444 signature remains; no scoped signature was introduced. Exact clean
`7f043f9a` and Shared runtime stay unchanged. Source ownership is retained;
native thumbnail capture/replacement, companion winner provenance and full
release acceptance remain open. No source claim remains in this component.
[Evidence](docs/validation/nmt-dff-thumbnail-companions-20261011.json).

**Previous checkpoint — DFF declared texture sampling (October 11):** NMT
`2f6f89da` retains original sampler declarations and prepares supported
nearest/linear level-zero texture bindings through Shared. Separate material
samplers survive image deduplication; missing UVs, correspondence gaps, mip
provenance and unsupported state keep compatibility. Full Release portable and
App-only Windows builds pass (929/334 warnings, zero errors), with187 affected
checks passing and zero changed-file findings. Exact clean `7f043f9a` stays;
canonical Shared runtime is unchanged. Native pixels and engine dictionary
precedence remain open. Bounded DFF thumbnail companion fingerprinting and the
local recipe revision are implemented in the checkpoint above. Next: native
thumbnail acceptance when desktop access is available; Bethesda common-workflow
coordination is still pending. No peer renderer/pin edit or R6 freeze. Inherited staging,
README and source remain preserved; full M1-M6/TB1-TB6 stays active.
[Evidence](docs/validation/nmt-dff-texture-sampling-20261011.json),
[format policy](../NeversoftMultitool/docs/formats/renderware-native-textures.md).

**Independent input/settings checkpoint (October 10):** NMT `7967c71d`
uses captured native window services for six skeleton/rig/animation inputs and two
Blender/MIDI settings pickers. Original filters, strict gates, catalogs, rig choices,
status hints and preview reconciliation remain. Panel source-read/failed-release owners
and pane tasks retain complete input callbacks; rig selection occurs inside acquisition,
skeleton cancellation follows the exact source, and only the installed rig can continue.
Independent inputs stay outside Explore source admission. Existing shell admission,
closing guards and settings setters remain. Shared runtime/catalogs/CLI and exact clean
`8719c12c` stay unchanged. Generic picker helpers now have no production callers but
remain pending applicable parity.
Final App-only Release Full Windows passes334/0, three fixed committed sources/six
unchanged references and zero scoped/introduced warning signatures. Initial338/0
private-type findings were repaired without changing borrowed interface contracts.
Scoped review found no introduced blocker. Native picker/source/reentry/reconciliation/
shutdown, existing clear callbacks and complete lifecycle recovery remain open.
[Evidence](docs/validation/nmt-independent-inputs-20261010.json).

**WAV and native pan checkpoint (October 11):** NMT `2a257502` adopts exact
Shared pin `7f043f9a`. Shared PCM16 runtime `286def6e` removes the duplicate RIFF
encoder and second whole-PCM byte array; integer samples, loops, preflight and
output policy remain. Shared pan runtime `39cd8ef1` replaces image/video gesture
copies, keeping caller admission and existing preview/player/source owners.
Clear/unload/disposal ends captured dragging; failed native release remains retryable.
Combined Release dependency/app Windows build passes (978 warnings, 0 errors),
with fixed committed source/payload hashes and no introduced scoped diagnostics.
Portable NMT build passes (1,362 warnings, 0 errors), with 10 WAV and 27 Wii DSP
checks passing. Shared has 10 WAV passes and its final WinUI-only build passes
(104 warnings, 0 errors). Initial findings and wrapper failure are retained;
CA1001 has one documented remountable-control exception. Native pointer/player
interaction, deferred AWE, full M1-M6/TB1-TB6, fidelity, quality, platform and
release acceptance remain open.
[WAV evidence](docs/validation/nmt-pcm-wave-export-20261010.json),
[pan evidence](docs/validation/nmt-scroll-pan-20261010.json).

**Audio buffering and metadata-search checkpoint (October 11):** NMT
`9e668a2c` reuses existing Shared generated snapshots, process input and filtering;
exact clean `7f043f9a` stays. MIDI/SMAF remove whole-PCM MemoryStreams, keeping
synthesis, limits, hashes, preflight, WAV/JSON order and publication failures.
Archived/renamed ATRAC3+ retains exact fact/delay/loops without an encoded array;
prepared/physical routes and other-codec fallback remain. Search includes already-known
metadata and refreshes on its arrival without decoding hidden assets or changing selection.
Full portable929/0 and App-only Windows334/0 pass with fixed committed source,
six unchanged Shared references and zero changed-file findings. The nine new
checks plus115 unchanged anchors pass (124 total); six SMAF original-fixture checks
required explicit opt-in after an initial six-skipped/exit9 receipt, retained.
One MIDI and12 broader ATRAC explicit cases remain unrun. Native playback/search,
injected cleanup faults, inherited best-effort process-input retirement, deferred
AWE, fidelity, quality, platforms and release acceptance remain open.
[Evidence](docs/validation/nmt-audio-source-buffering-20261011.json).

**Texture shutdown retry checkpoint (October 11):** NMT `0105cfac` shares
active/successful browser disposal and permits an explicit failed-resource retry.
Shutdown clears skip scroll resets on the retiring gallery; normal source clears
retain them. Existing source-loader-before-controls cleanup and errors remain.
App-only Release Full Windows334/0 passes with one fixed committed source, six
unchanged Shared references and zero scoped findings. Exact clean `7f043f9a`
stays. Native repeated/reentrant disposal, loader-fault retry, outer-pane failure
and broader lifecycle acceptance remain open; no portable or GUI execution claim.
[Evidence](docs/validation/nmt-texture-browser-retirement-20261011.json).

**Active files:** Audio/search and texture shutdown cohorts are checkpointed in
canonical NMT (`9e668a2c`, `0105cfac`), handoff `03a2aa0a`; the entire `src` tree is Git-clean.
The existing NMT handoff classifies all ten panes and eight representative CLI
routes. Common owners are connected in those routes; parser buffering, domain
localization and source-complete native scene adapters remain implementation work.
Inherited test/root-input reconciliation, actual GUI/fidelity and clean recursive/
platform/release gates stay separate. Next: coordinate Bethesda common adoption
with its registered owner, alongside remaining Shared fidelity work. No peer-owned
application source or pin has been moved. Exact `7f043f9a` stays; no Shared runtime
edit or R6 freeze.

**Window progress checkpoint (October 10):** NMT `2d7da1b3` adopts Shared's
window-owned controller through exact pin `a5e160b0`. Shared runtime `66eb51c8`
and tests/link repair `75fb08d9` are committed. All eight workflows retain their
jobs, cancellation and source ownership; the global singleton and duplicated
formatter/projection are removed. Latest-active restoration, changing totals,
indeterminate state and fractions remain. Shutdown invalidates queued display
writes before draining jobs, and detached scopes release the window.
Affected dependency/app Release Full Windows passes978/0, with fixed source/payload
hashes and no scoped NMT or introduced Shared warning signatures. Ten focused
portable tests pass; Shared WinUI104/0 and final test-only326/0 pass. Initial link,
type and test-encoding failures remain in the receipt, alongside one narrow S3877
exception for observable cleanup errors. Actual native interaction remains open.
[Evidence](docs/validation/nmt-window-progress-20261010.json).

Next: coordinate Bethesda common adoption and remaining Shared fidelity work. Deferred AWE, full M1-M6/TB1-TB6,
fidelity, quality, platforms and release acceptance remain open.

**Earlier source-opening/navigation checkpoint (October 10):** NMT `9dfe0b26` injects
an app-local chooser/continuation adapter into the existing ExploreWorkspace admission
and captured window services. Six source-opening panes retain original filters, source
policies and scans. Only the newly adopted exact snapshot can run leased continuations;
Scripts cannot fall back to the previous source after a caught opening failure.
Levels-to-Models navigation retains the existing window projection and model focus,
rejecting stale, canceled, busy or closing sources. Shared runtime/catalogs/CLI and the
exact clean `8719c12c` pin remain unchanged.
Final App-only Release Full Windows passes with 334 warnings/0 errors, eleven fixed
committed sources and six unchanged references; five inherited scoped signatures and
zero introduced signatures. Scoped review found no introduced blocker. The initial
336/0 build exposed a local-function XML comment warning, repaired before the final gate.
Native picker/source/navigation/reentry/shutdown and inherited post-publication cleanup
recovery remain open. Next: the separate character/skeleton/rig/animation input pickers;
these require their existing character leases and task drainage, outside the workspace
source gate. Deferred AWE and full M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.
[Evidence](docs/validation/nmt-source-actions-20261010.json).

**Model/map/animation destination checkpoint (October 10):** NMT `b7a5021a`
uses the existing captured window services for six folder and ten save calls.
Input/animation leases, checked rows, options, capture inputs, names/extensions and
confirmation branches remain. Deliberate GUI repair: selecting a save path creates
no empty placeholder, including the unwritten base for GBA's suffixed clips.
Final App-only Release Full Windows passes335/0, three fixed sources and six
unchanged references; zero scoped/introduced warning signatures and no introduced
review blocker. The initial343/0 result exposed eight optional-cancellation findings;
all ten save calls now explicitly preserve the existing uncancelable picker policy.
Exact clean Shared `8719c12c` stays. Native ownership/overwrite/cancel/shutdown/job
and GBA output checks remain open. Next: admit complete input pickers, source adoption
and selected-file continuations through the existing workspace gate. Shared runtime,
catalogs and CLI are unchanged. Deferred AWE and full M1-M6/TB1-TB6 remain open.
[Evidence](docs/validation/nmt-model-map-destinations-20261010.json).

**Earlier output-folder picker checkpoint (October 10):** NMT `735f9b7d` uses the existing
window-scoped service in Bitmap, Audio, Video, Texture and Scripts callbacks. Original stock
filters, dismissal/failure behavior, manual destinations and captured jobs remain. Missing
configuration or disposal prevents opening; late results cannot update a disposed pane.
App-only Release Full Windows passes with 335 warnings/0 errors, five fixed sources and six
unchanged references; six inherited scoped warning signatures and zero introduced signatures.
Scoped WinUI review found no introduced blocker. Exact clean Shared `8719c12c` stays.
[Evidence](docs/validation/nmt-window-output-pickers-20261010.json). Native picker/window ownership, dismissal, shutdown and active-job
interaction remain open. Model/map/animation destinations and their explicit path-only repair are recorded above. Deferred AWE and full
M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.

**Scripts workspace checkpoint (October 10):** NMT `2bfc4082` adopts the existing
pinned Shared BrowserWorkspace. All 20 original named controls, file/node/property content,
1*/1*/1.2* widths, minima and both splitter IDs remain. The node toolbar stays in the
noncollapsible center; file and property panels use Shared collapse, cards and splitters.
Source, focus, reference and export owners remain. Borrowed localization updates the layout;
independent retirement retains its first terminal cleanup failure across retries.
App-only Release Full Windows passes with 335 warnings/0 errors, two fixed sources,
six unchanged references and zero scoped or introduced warning signatures. Scoped WinUI
review found no introduced blocker. Exact clean Shared `8719c12c` stays.
[Evidence](docs/validation/nmt-shared-script-layout-20261010.json). Native layout/keyboard/focus/source/reference/export/language
interaction remains open. Output-folder picker adoption is recorded above. Deferred AWE and full M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.

**Bitmap/Texture workspace checkpoint (October 10):** NMT `b0ee2a90` adopts the
existing pinned Shared BrowserWorkspace. All 40 original named controls/body content,
Bitmap's 1*/2* and Texture's 1*/1* widths, minima and splitter identities remain.
Image frame/mip/channel/zoom/filter controls, scanning overlays, manual-width options and
source/check/focus/export owners are preserved. Only file lists collapse. Independent
layout retirement retains its first terminal failure across pane retries.
App-only Release Full Windows passes with 335 warnings/0 errors, four fixed sources,
six unchanged references and zero scoped or introduced warning signatures. Scoped WinUI
review found no introduced blocker. Exact clean Shared `8719c12c` stays.
[Evidence](docs/validation/nmt-shared-image-layout-20261010.json).
Native collapse/resize/keyboard/focus/source/image/language checks remain open.
Scripts adoption is recorded above. Deferred AWE and full M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.

**Earlier Audio/Video workspace checkpoint (October 10):** NMT `655adbbc` adopts the
existing pinned Shared BrowserWorkspace in both media panes. All 45 existing named body
controls, proportional widths/minima, splitter IDs, native playback/waveform, source/check/focus
and conversion policy remain. Only the file list can collapse; central preview stays active.
Independent layout disposal retains its first terminal failure across pane retries.
App-only Release Full Windows passes with 335 warnings/0 errors, with four fixed sources, six unchanged references,
six inherited scoped warning signatures and zero introduced warning signatures; scoped WinUI review
found no introduced blocker. Exact clean Shared `8719c12c` stays. Native collapse/resize/keyboard/
focus/source/language/playback acceptance remains open.
[Evidence](docs/validation/nmt-shared-media-layout-20261010.json).
Bitmap/Texture adoption is now recorded above. Deferred AWE acceptance
and full M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.

**Earlier common presentation checkpoint (October 10):** NMT `894a94a2` replaces
Models/Levels duplicate panel composition with pinned Shared BrowserWorkspace; `8c5b831b`
uses live keyed Audio/Video conversion outcomes. Same body controls, widths, splitter IDs,
source Reveal, preview/job owners and result policy; layout cleanup is retained explicitly.
Both affected App-only Windows Release Full builds pass335/0 with six unchanged references,
fixed source identities and no introduced scoped warnings. Exact clean Shared `8719c12c` stays.
[Evidence](docs/validation/nmt-common-presentation-20261010.json).
Native layout and language/job acceptance remain open; these are implementation checkpoints.
Claims released. Audio/Video workspace composition is now recorded above; remaining NMT
common integration stays open. Deferred AWE acceptance and M1-M6/TB1-TB6/fidelity/quality/platform/release remain open.

**Presenter retirement checkpoint:** Presenter-owned camera retirement is committed in canonical
Shared at `d5d419fa`; NMT adoption/handoff `ebd776e0` records clean exact pin `8719c12c`
over `23ea8347`. Existing RetiredResourceDisposal retains failed/deferred inputs;
replacement drains before creating another input, and disposal publishes its shared attempt
before callbacks. Explicit presenter retry preserves terminal controls and lower-level
native failures. This is not complete native graph recovery.
Canonical Release Full Windows:649 warnings/0 errors; NMT with references:979/0.
Both sources stayed fixed, with zero scoped findings; committed blobs and exact pin match.
[Evidence](docs/validation/nmt-world-presenter-retirement-20261010.json).
Actual owner-thread capture/failure/reentry/replacement/shutdown, camera-controls recovery,
and controller/request retirement recovery remain open. No unrelated portable tests repeated.
Presenter/gitlink claims are released; continue NMT common implementation and deferred AWE
native acceptance. Inherited source/index/README/locks and peer bytes remain preserved.
No R6 freeze, GUI/GPU/WSL, backups/payload copies or publication. Full M1-M6/TB1-TB6,
fidelity, quality, platforms and release acceptance remain open.

**Earlier placed-camera checkpoint:** NMT placed-scene inspection camera binding
is committed at `384995b7`; exact clean Shared pin `23ea8347` adopts
only the borrowed-camera API from canonical `048a1a58` over `00a36cff`.
Existing Frame selected controls use the sole camera and refresh exact request/input/binding
identity after adoption, restoration and recomposition. Source replacement/retirement clear
borrowed commands; final original-token checking preserves cancellation during binding.
Windows Release Full with references:979/0; final App-only:335/0,
six unchanged references, three frozen committed source identities, zero scoped findings.
[Evidence](docs/validation/nmt-placed-inspection-camera-20261010.json).
Actual native picking/framing, source/camera/language/hidden-preview/shutdown interaction
and the existing presenter's permanently cached failed-disposal attempt remain open.
Continue NMT common integration and deferred AWE native acceptance. Inherited staging,
README/locks and71 test paths preserved; no R6 freeze. Full M1-M6/TB1-TB6/fidelity/
quality/platform/release acceptance remains open.

**Native format-filter checkpoint:** NMT `2d7e907f`, handoff `acf54cae`, Shared record
`bfdc9b6c`, historical pin `00a36cff`. Six browsers use Shared checkbox dropdowns
alongside search. App-only335/0,16 inherited scoped findings/zero introduced; actual
native filter acceptance remains open. [Evidence](docs/validation/nmt-browser-format-filters-20261010.json).

**Earlier ADX GUI/retirement checkpoint:** NMT `d49b535f`, handoff `44c3032a`, Shared
record `51269b54`; unchanged exact Shared `00a36cff`. Full portable933/0, repaired
Tests-only620/0, App-only Windows335/0 and six ownership passes remain source-bound
historical evidence. [Receipt](docs/validation/nmt-adx-gui-delegation-20261010.json).

**Bounded headerless VAG/KVAG admission (October 10):** NMT `7728f9c6`, unchanged exact Shared `3a0ea1e2`. GUI/CLI discovery shares bounded complete-input admission, retaining codec/alignment/metadata and source ownership rules. Full runtime 1362/0, repaired Tests-only 620/0, App-only Windows 335/0 and 101 focused passes; 103 named inputs, six unchanged Shared references and zero introduced scoped findings. Native/real-game/OS storage acceptance and the full program remain open. [Evidence](docs/validation/nmt-vag-source-probe-20261010.json).

**Scripts terminal callback fence (October 10):** NMT `d6f81be9`; unchanged clean Shared `3a0ea1e2`. Existing worker-row generation closes before awaited input retirement. Confirmed completed/canceled rows, counts, jobs, leases and cleanup retries remain. App-only Full 335/0, 91 fixed inputs and six unchanged Shared references; zero introduced scoped findings. Delayed native dispatcher/retirement acceptance remains open. [Evidence](docs/validation/nmt-script-terminal-fence-20261010.json).

**Late native final-decline preparation (October 10):** NMT `b5230add`, clean exact Shared `3a0ea1e2`; canonical `1f9b8f5a`. Full Shared 511/0; NMT initial Full988/0, final App-only 335/0 with six unchanged references; 35 actual windowless request/ownership checks passed, normal exit and release. Shared retains the exact original input through decoded decline and optional application preparation; NativeMediaSession remains the playback owner. NMT qualifies only sole enabled observed A/V occurrences using strict original/output inventories and native output admission. Missing observations, disabled kinds and ambiguous inventories remain refused. Native late events, actual NMT conversion/playback, clock restoration and consumer retirement remain open. [Receipt](docs/validation/nmt-late-native-recovery-20261010.md).

**NMT bounded PRE browsing (October 10):** `57cba4f6`, exact clean Shared `82fec37a`.
Canonical Shared `540a0c77` supplies bounded generated snapshots; Full 326/0 and 21 focused passes.
NMT Full portable 1362/0, Windows 979/0 and 134 focused passes; no introduced scoped findings.
Full encoded capture precedes unchanged LZSS decoding; existing snapshot cursors own decoded temporary files.
Array/raw/extraction/CLI, duplicate identities and borrowed source owners remain; native/real-game/storage-fault acceptance stays open.
[Receipt](docs/validation/nmt-pre-snapshot-20261010.md).


**Confirmed canceled script publication (October 10):** NMT `cbb5058b`, exact clean Shared `1de60757`.
Canonical Shared `52038f57` supplies one runtime-file backport from `3767732e`; four NMT paths adopt it.
Exact returned-result and writer-confirmed receipts preserve the canceled current row after worker drainage.
Existing token/exception identity, callback counts/progress/global/CLI and source/output ownership remain.
Shared Full 326/0 and 44 focused passes; NMT Full portable 1362/0, Windows 979/0 and 59 focused passes.
No introduced scoped findings; proven inherited findings and all historical attempts remain in the receipt.
Native row/source/retirement acceptance is open. [Receipt](docs/validation/script-canceled-publication-20261010.md).


**Shared headless media admission (October 10):** `7451d679` adds an explicit Gallery admission route
before Window construction; existing visible probe remains. Actual hidden Admission01: 15/15 checks, completed/released, exit 0, no forced termination; 19 live MainWindowHandle samples all zero. Two generated fixtures (90,116 bytes) remained unchanged. Sampling does not enumerate hidden windows or exclude unsampled transient windows.
Initial Full Gallery 950/0 retained two introduced findings, repaired before the final gate.
Final Gallery-only Full 299/0; 47 fixed inputs, six unchanged references, 49 inherited scoped findings/zero introduced.
Source review observed no blocker; runtime evidence is limited to the actual recorded checks.
[Receipt](docs/validation/headless-media-admission-20261010.md).

**Native buffer UV oracle (October 10):** `82d15f68`; one expected-byte bound now covers stride152. Full Gallery 948/0, 50 fixed inputs, zero introduced scoped findings. Native replay unrun; historical peer checks remain source-bound. ONLY UV claim released; seven script claims remain. [Receipt](docs/validation/scene-buffer-uv-oracle-20261010.md).

## Component checkpoint history

**NMT Scripts staged publication (October 10):** `e948e89e` uses pinned
Shared's existing staged writer for exact QB/TRG UTF-8 text. Parsing, names,
source ownership and result policies remain; prepublication failures preserve
existing outputs. Full portable 930/0 qualifies unchanged runtime;
final Full tests-only 620/0 repairs one test write; Windows
338/0 and 56 focused passes qualify this scope. 131
inputs fixed, zero final affected-file findings; inherited diagnostic debt remains.
Shared `94bf7f9d`, staging and README remain. QB arrays/full strings, existing
post-publication/post-handler cancellation accounting and native acceptance remain
open. [Receipt](docs/validation/nmt-script-staged-publication-20261010.md).

**NMT Archive Extractor shared presentation (October 10):** `f73f797f`
adopts exact clean Shared `c2d87999`. Existing Shared native status now accepts
independent percentages and neutral processed captions; skipped entries count
as processed, with original row/global/output/CLI and source/cancel/drain policies.
Full tests-only 620/0 and 43 unchanged archive checks pass;
Initial Full Windows 982/0 qualifies the adapter/pin; final
Full App 338/0 compiles the immediate shutdown fence with
nine unchanged references. The initial source remains historical for that fix. All
145 recorded inputs stayed fixed; zero affected-file findings,
inherited debt remains. The prior status disposal fix is included. Native
failure/reentry, source/language/keyboard and actual pane acceptance remain open.
Unpack growing totals are committed at `b4fd9f84` ([receipt](docs/validation/nmt-unpack-export-presentation-20261010.md)); M1-M6/TB1-TB6 remains incomplete.
[Receipt](docs/validation/nmt-archive-export-presentation-20261010.md).

**NMT Unpack shared presentation (October 10):** `b4fd9f84` adopts clean exact Shared `b027c8e2`.
The existing native status now presents growing plans, original percentages and live application captions.
Recursive processing, discovery/retries, outputs/CLI, partial-error and cancellation policy, source owners
and drains remain. Shared Full 537/0 passed. Initial consumer Full Windows 983/0
had one new CA1859 finding, repaired by returning the existing private List directly.
Final App-only Windows 335/0 passed with 166 fixed inputs and 7 unchanged
reference binaries; no affected-file findings remain. Inherited debt persists.
No unrelated portable tests or native GUI were run. Native growth/retry/source/language/fault/retirement,
fidelity and full M1-M6/TB1-TB6/platform/release acceptance remain open.
[Receipt](docs/validation/nmt-unpack-export-presentation-20261010.md).

**NMT original-container video preview (October 10):** `4f239fe3` reuses existing Shared
Windows-first playback at clean exact `b027c8e2` for content-qualified SFD/Bink inputs. PSS/PSMF,
false content gates and STR/VID retain their prior routes; conversion/CLI and source owners remain.
Initial joint App attempt1 failed on two missing-import CS0103 errors with downstream XAML cascades.
App attempt2 passed 339/0 with one new and three inherited controller findings, all repaired.
Joint final App attempt3 passed 335/0 with 166 fixed inputs, seven unchanged
reference binaries and zero controller findings. Inherited debt remains. No new test or native execution
is claimed. FFmpeg-only/no-ffprobe, audio/tracks/seek/sizing/source/retirement, fidelity and release gaps remain.
[Receipt](docs/validation/nmt-native-container-playback-20261010.md).

**Shared final provider decline (October 10):** `4c82ead9` distinguishes final null-only decline
with a sealed NotSupportedException subtype; legacy message/base handling, provider exceptions and ownership remain.
Full Media test-project build 687/0 and 45 focused chain/session/audio-opening/poster cases pass,
zero failures/skips, 19 fixed inputs. Five scoped inherited findings, zero introduced;
the new exception file has no findings. Full inherited debt and native/fidelity gaps remain.
NMT stays at exact clean `b027c8e2`; this Shared checkpoint does not adopt the API there.
[Receipt](docs/validation/media-provider-decline-20261010.md).

**NMT initial provider-decline fallback (October 10):** `558f9ee6` adopts clean exact Shared `3767732e`
through two successive backports affecting only two runtime files overall. Clean origin-qualified initial decline reuses the original FFmpeg
preview conversion/cache and native owner; failed cleanup and other failures retain their existing paths.
Initial Full Windows 979/0 remains historical; final Full 979/0 qualifies the hardened marker/consumer check.
167 final inputs fixed, 0 inherited controller findings and zero introduced. Shared origin 687/0
and 47 focused passes include nested/same-chain propagation; five Shared inherited findings/zero introduced remain.
Original source/staging/cancel/output/CLI policies and inherited staging/README remain.
[Receipt](docs/validation/nmt-initial-provider-decline-20261010.md).

**NMT bounded ZIP/DTRZ reads (October 10):** `9cf15d99` uses existing Shared
snapshots and one exact-size codec adapter for ZIP/DTRZ Deflate and existing PKR
zlib. Raw/array APIs, ranges, duplicate occurrences, borrowed owners and exact
diagnostics remain. Whole stored/decoded entry arrays are absent from this
OpenRead route; decoded temporary disk remains O(entry size). Full portable
933/0, final Full tests-only 620/0 and Windows 338/0 pass; 82 focused cases,
zero failures/skips, 116 fixed inputs and zero affected-file findings.
Shared `94bf7f9d`, inherited staging and README remain. Forced storage/cleanup
faults, allocation measurements, parent/PRE/QB buffering and native/full-program
acceptance remain open. [Receipt](docs/validation/nmt-deflate-snapshot-20261010.md).

**NMT Scripts export presentation (October 10):** `87a67ed2` adopts pinned
Shared native count/caption/coalesced progress in the actual Scripts pane.
Original all-row membership, names/cached parses/outputs, exclusive operation,
independent source lease/drain/retry, global statuses and visible terminal
percentage remain. Source replacement clears only local display; Cancel remains
reachable. Full Windows App 338/0 passes in 290.05s,
94 fixed inputs and six unchanged reference binaries reused
from the preceding Full consumer gate. Zero introduced scoped findings; inherited
debt and native mixed/partial/cancel/source/language/reentry/shutdown checks remain
open. Exact clean Shared `94bf7f9d`, staging and README stay unchanged.
[Receipt](docs/validation/nmt-script-export-presentation-20261010.md).

**NMT Models/Levels checked-export presentation (October 10):** `b4460da4`
adopts pinned Shared `NativeExportJobStatus` in both actual native panes. Existing
operation/input owners retain cancellation, complete drain, occurrence results,
partial outputs and global elapsed/first-error messages. Rendering and animated
exports keep their original percentage presentation. Full Windows 338/0
passes in 343.28s; 88 frozen inputs fixed, zero introduced
scoped findings. Exact clean Shared `94bf7f9d`, inherited staging and README remain.
No portable reassurance run; native cancel/reentry/language/resize/shutdown checks
and broader fidelity/platform/quality/release acceptance remain open.
[Receipt](docs/validation/nmt-mesh-export-presentation-20261010.md).

**NMT static DFF native admission (October 10):** `35adee26` extends the
existing scene copier, native Models presenter and bounded thumbnail producer for
source-qualified static untextured DFF. Parser-owned observations reject discarded
or inconsistent declarations while preserving original parsed records and exports.
BinMesh, raw texture samplers, skin/morph/animation and unsupported effects retain
compatibility. Both DDM thumbnail recipes remain unchanged. Full portable
929/0 and Windows 338/0 pass; 130 focused passes, zero failures, one explicit corpus test unrun.
74 frozen inputs and clean exact Shared `94bf7f9d` remain fixed.
Introduced scoped findings: zero; inherited debt remains. Real static DFF and
native GUI/capture/picking/retirement qualification remain open.
[Receipt](docs/validation/nmt-static-dff-native-20261010.md).

**NMT parallel Texture export presentation (October 10):** `232d2f8f`
adopts Shared's single native status implementation. Canonical Shared `c50a07ae`
and the two-file backport `94bf7f9d` preserve the prior `56ebdd27` rendering,
portable contracts and dependency tree. Existing typed Audio/Video/Bitmap clients
delegate display to the same control; Texture retains its four-worker scheduler,
occurrence slots, partial outputs, source leases and cleanup retries. Windows Full
982/0 passes in 315.75s with 61 frozen inputs fixed. Introduced
scoped findings: zero; inherited debt remains. Native interaction is queued;
portable checks were not repeated for this UI-only component.
[Receipt](docs/validation/nmt-texture-export-presentation-20261010.md).

**NMT Bitmap export presentation (October 10):** `05bdbc42` adopts
the pinned Shared native presenter, retaining original ordered conversions,
source-independent cancellation, completed-row counts, output policies, terminal
percentages and failed-lease retries. Source/reset/reentry fencing suppresses only
obsolete local display. Full Windows338/0 passes in311.50s,36 frozen inputs fixed,
no changed-file findings; inherited debt remains. Shared56ebdd27/staging/README
are preserved. Native interaction is queued; no unrelated portable checks repeated.
[Receipt](docs/validation/nmt-bitmap-export-presentation-20261010.md).

**NMT archived THAW bank streaming (October 10):** `2b2d050a`
uses existing Shared-backed cursors for archived conversion, child discovery and
selected audition. Physical/prepared routes, exact original-name DAT resolution,
partial outputs and source/cleanup diagnostics remain. Seekable WADs avoid a full
managed array; forward-only inputs retain bounded disk snapshots. Full portable
930/0, final test-only 620/0 and Windows 338/0 pass; 51 focused cases pass (23 new),
two explicit corpus tests are unrun. The initial test-helper S4136 is repaired;
final affected files have no findings, and inherited debt remains. Shared56ebdd27,
staging and README stay unchanged. Native/real-codec and full-program acceptance
remain open. [Receipt](docs/validation/nmt-thaw-bank-streaming-20261010.md).

**Shared buffer-probe repair (October 10):** `ac4307a2` checks immediate
submitted-frame fences separately from index retirement signals and never-read
vertex banks. Existing byte/packing/budget/cancellation/readback/cleanup checks
remain; renderer/device code and pins do not change. Full gallery 949/0 passes,
30 frozen inputs fixed. Two findings map to unchanged source, zero introduced;
inherited debt remains actionable. Native GPU acceptance is still pending.
[Receipt](docs/validation/scene-buffer-fence-repair-20261010.md).

**NMT shared media export presentation (October 10):** `89c3590d` makes both
actual Audio/Video panes use pinned Shared native export presentation. Shared owns
localized inline captions, coalesced batch progress and the job; adapters retain
row/result policies, source ownership, global elapsed status and terminal percentages.
Audio source reset cancels/drains; Video source replacement keeps its independent
lease and reachable Cancel while clearing obsolete inline display. Per-write guards
prevent reentrant source clearing from restoring old Audio controls. Full Windows
338/0 passed; ten scoped Video findings match unchanged lines/messages in the preceding
build, with zero introduced findings. Existing diagnostic debt remains actionable.
No portable checks were repeated for this App-only change, and native interaction
is queued. Exact clean Shared `56ebdd27`, inherited staging and README remain.
[Receipt](docs/validation/nmt-media-export-presentation-20261010.md).

**NMT PVR mip-preview checkpoint (October 10):** `659dcb02` exposes complete
authored square twiddled/VQ levels through the existing Shared native mip selector.
The original base pixels, PNG/thumbnail APIs and base-only fallbacks remain; VQ
stops at its authored 2x2 level. Full portable 929/0 and Windows 338/0 passed;
24 focused tests pass, including 11 new cases, with no skips or scoped findings.
Exact clean Shared `56ebdd27`, inherited staging and README remain unchanged.
Native selector/channel/zoom/localization/source-replacement acceptance is open;
no new real-game fidelity, performance or release qualification is claimed.
[Receipt](docs/validation/nmt-pvr-mip-previews-20261010.md).

**NMT archived Bink conversion checkpoint (October 10):** `31f9bdfe`
captures five adapters and one focused test file. Unprepared archived DEE/SMO export
and audition reuse Shared's bounded process-input staging, strict metadata and
transactional WAV publication. Original physical/byte routes and prepared-payload
precedence remain. The source cursor closes before decoding; the asset stays borrowed.
Full portable 937/0 and Windows 338/0 qualify runtime bytes. Final test-only 620/0
repairs eight invalid local-function XML comments without executable changes;
46 focused cases pass, with five explicit corpus checks unrun/reported skipped.
Two real files produce identical first-quarter-second PCM by filename and unnamed
stream. That does not qualify full decoding, protected input.bin lifecycle or GUI.
Exact clean Shared `56ebdd27`, inherited staging and README are preserved. Broader
M1-M6/TB1-TB6, fidelity, platform, quality and release acceptance remain open.
[Receipt](docs/validation/nmt-bink-conversion-20261010.md).

**Current NMT Bink metadata checkpoint (October 10):** `2fef7ca2`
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
[Metadata receipt](docs/validation/nmt-bink-metadata-20261010.md) and
[fixture helper receipt](docs/validation/nmt-fixture-helpers-20261010.md).

**Previous NMT nested PKR streaming checkpoint (October 9):** Runtime **6f901ecb**
extends the existing bounded PKR snapshot to compressed nested/in-memory entries.
`BufferArchiveFileSystem.OpenRead` borrows the exact retained compressed slice,
then returns an independently owned decoded snapshot; no second stored-entry or
full decoded managed array is created on this route. Parent-container/index bytes,
weak-cache reloads, `ReadEntry` arrays, raw entries, companions and other codec
backends remain. Exact clean recorded/working Shared **56ebdd27** is unchanged.
Full portable **939/0**, Windows **338/0**;
**63 focused passes/0 failures/0 skipped**,
**0 explicitly not run**. Two source/test paths, six unchanged dependencies
and 29 locks stayed fixed; source/consumer/test/Windows payload correspondence is recorded.
No final scoped findings; inherited diagnostic debt remains.
No GUI, original-game archive fidelity, global memory/performance, clean recursive,
Linux/macOS publish or release acceptance is claimed. Other formats' buffered read
fallbacks, QB whole-payload parsing, BON1 decoded surfaces/encoder workspace and
eager DDX texture-companion dictionaries remain; DDX extraction is already bounded.
Full M1-M6/TB1-TB6 and deferred application acceptance remain active.
[Receipt](docs/validation/nmt-nested-pkr-streams-20261009.md).

**Inherited test paths checkpoint:** NMT3f6109bc preserves182 path-only
substitutions in98 tests; assertions and control flow are unchanged. All18
renamed folders exist. Corpus artifact identity and wider acceptance remain open.

**Previous NMT TRG/PKR streaming checkpoint (October 9):** Runtime **f1097a6b**
reuses pinned Shared bounded snapshots for forward-only TRG encoded input and
compressed disk-backed PKR decoded input. Exact clean recorded/working Shared
**56ebdd27** is unchanged. Seekable TRG input still parses directly; cancellation
flows through existing metadata/detail/export callers without changing parser or
export membership. File-backed PKR OpenRead retains exact eager decoded-size
admission, encoded/decoded limits, original occurrence, opaque trailing padding,
read-only MemoryStream seek behavior and borrowed archive/source ownership.
Full portable **314/0**, Windows **338/0**;
**73 focused passes, 0 failures, 0 skipped**, with
**0 explicitly not run**. Fourteen source/test files and 29 locks stayed fixed;
committed-source and actual consumer/test/Windows payload hashes are recorded.
There are no final scoped findings; inherited diagnostic debt remains.
The initial focused run remains **72 passes/1 failure
of 73 cases**. The preserved MemoryStream comparison caught the
snapshot wrapper returning IOException for seek integer overflow, where the
original returns ArgumentOutOfRangeException with parameter `offset`.
Production cursor handling was repaired; the original test assertions are unchanged.
The selected successor gates qualify the repaired bytes, rather than the earlier
passing portable build or failed test run.

These snapshots bound staging memory; TRG parsed structures/QB byte parsing,
other compressed or memory-backed archive fallbacks, BON1 decoded surfaces/encoder
workspace and eager DDX texture-companion dictionaries remain. DDX extraction
already uses retained bounded ranges and staged publication.
Windows read-only sharing prevents a normal writable truncation fixture. The
source repair preserves entry-qualified container EOF; combined malformed codec
and external truncation may still change failure ordering. No GUI, original-game
fidelity, clean recursive, Linux/macOS publish or release acceptance is claimed.
Full M1-M6/TB1-TB6 and deferred application acceptance remain active.
[Receipt](docs/validation/nmt-source-streams-20261009.md).

**Previous NMT Hash Reviewer checkpoint (October 9):** Runtime **97845879**
adopts existing Shared native candidate search and a retained matching projection.
Exact clean recorded/working Shared **56ebdd27** is unchanged. Original trimmed,
ordinal case-insensitive name matching, ranked candidate references, ten-row paging,
per-hash query reset, Accept/manual naming and session/export actions remain.
Added search owners retire independently after existing work drains.
Full Windows **338/0**, no changed-file findings; two App sources
and 29 locks remained fixed. Deployed Shared WinUI matches its child output.
No portable build or tests are counted: these App files are excluded from net10.0,
and unrelated tests would not qualify native search or pagination.
Filtering, page transitions, focus/preview, language and shutdown remain GUI work.
Next implementation candidate: bounded Shared snapshot for compressed-PKR OpenRead;
an ignored draft is in progress, not yet claimed or applied.
Full M1-M6/TB1-TB6 and fidelity/platform/quality/licensing/release remain active.
[Receipt](docs/validation/nmt-hash-reviewer-search-20261009.md).

**Previous NMT Unpack checkpoint (October 9):** Runtime **459335f0**
adopts existing Shared native search/filter/table projection for recursive Unpack.
Exact clean recorded/working Shared **56ebdd27** is unchanged. Search uses stable
paths/type; the original complete archive list retains recursion, extraction order,
counts, progress and status. Selection remains disabled. Discovery refreshes
coalesce through one pending low-priority generation-fenced callback, with explicit
initial/terminal flush. Queries retain across accepted source/navigation/language;
canceled pickers retain the listing. Added owners retire after original jobs drain.
Full Windows **338/0**, no changed-file findings;
**14 existing Unpack/CLI contract tests pass**, no failures/skips.
Two App sources/29 locks remained fixed; actual deployed Shared WinUI matches its
child output. Portable compilation is reused from the unchanged map test binary;
these contracts do not validate native filtering or deferred UI delivery.
Interactive recursive discovery, search, cancellation and shutdown remain open.
Next common implementation gap: Hash Reviewer candidate search/pagination.
Full M1-M6/TB1-TB6 and fidelity/platform/quality/licensing/release remain active.
[Receipt](docs/validation/nmt-unpack-search-20261009.md).

**Previous NMT search checkpoint (October 9):** Runtime **04ca0437**
adopts existing Shared search for Scripts file/node tables and independent Archives.
Exact recorded/working Shared **56ebdd27** remains clean and unchanged.
Original rows, node indices and export membership remain authoritative; hidden
focused details and retained queries survive projection. Explicit node navigation
reveals the original occurrence and rejects superseded queued gestures.
Archive single-row focus is new; extraction still uses the complete original listing.
Full Windows **338/0**, no changed-file findings;
**47 existing portable contract tests pass**, no failures/skips.
The existing portable payload is reused because all four changes are App/UI-only;
these tests do not validate native search/focus behavior. Four sources/29 locks
stayed fixed and deployed Shared WinUI matches its child project output.
Keyboard/filter/sort interaction, hidden focus, queued navigation, language and
loaded shutdown acceptance remain open. Next coding slice: Unpack archive search.
Full M1-M6/TB1-TB6 and fidelity/platform/quality/licensing/release remain active.
[Receipt](docs/validation/nmt-script-search-20261009.md).

**Previous NMT 2D map checkpoint (October 9):** Runtime **74cb7dd1**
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
[Receipt](docs/validation/nmt-level-map-20261009.md).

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
[Receipt](docs/validation/nmt-vid-metadata-20261009.md).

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
[Receipt](docs/validation/nmt-fsb3-source-20261009.md).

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
[Receipt](docs/validation/nmt-vid-audio-source-20261009.md).

**Previous WMA input checkpoint (October 9):** Canonical Shared **56ebdd27** and
NMT **8aab2dc9** are committed, with exact clean recorded/working Shared **56ebdd27**.
Unprepared WMA GUI export/audition and GUI/CLI operations use bounded source staging,
exact ASF admission and Shared process ownership/diagnostics. Prepared payloads and
legacy `.wma` injection remain. Original cursors close before decoding; private input
retires before publication, preserving prior output on cleanup failure and original
cancellation identity. Final Full portable **931/0** and Windows
**982/0**, scoped sources/locks fixed and committed/payload correspondence;
**31 Shared +46 NMT focused tests pass**. Initial reviewed cleanup edge and disposal
finding are repaired. Four unchanged Shared test findings and inherited debt remain.
Synthetic/injected evidence does not establish real WMA decoding/audio fidelity;
GUI, source-replacement and release checks remain open. Completed logs/drafts retired
after verification, freeing **4,356,523 bytes**; no GUI/WSL/backups/payload copies.
[Receipt](docs/validation/nmt-wma-streaming-20261009.md).
Next: source-aware archived/renamed VID audio using its existing stream extractor;
full M1–M6/TB1–TB6 and deferred acceptance remain active.

**Last verified native request-status checkpoint (October 9):** Canonical Shared
**6ba1b0ab** and NMT **dc395d12** are committed; recorded/working Shared pins
match and the child is clean. The existing native scene presenter now accepts
immutable request services without changing its constructor localization/picker
owner or legacy APIs. Scene-choice failures keep their attempt identity through
cleanup; inspection catches retain exact adopted scene/source/request authority.
Expired display authority still reaches diagnostics. NMT passes its existing
captured request status through one native admission call.
Full Shared **649 warnings/0 errors** and actual Windows consumer **982/0** builds
pass with fixed sources/locks, normalized committed correspondence, payload hashes
and exact native library copy. Existing presenter findings remain debt. Native
fault/reentrant/lifecycle interaction, other consumers' deliberate adoption and
the full M1-M6/TB1-TB6/fidelity/quality/licensing/platform/release gates remain open.
No new GUI/GPU/portable tests, restore/publish, WSL, backups or payload copies.
Completed logs and one published draft are retired after byte/hash verification,
freeing **1,803,713 bytes**; the earlier rejected cleanup was not retried.
[Receipt](docs/validation/native-request-status-20261009.md).
Next: replace NMT WMA conversion input buffering through the existing retained
source and Shared process-input implementation; preserve forward-stream support,
prepared payload precedence, diagnostics, cancellation and output behavior.

**Previous NMT route/status checkpoint (October 9):** NMT **2fa1a324** is committed;
exact recorded/working Shared **eb59dad4** remains unchanged. Seven retained Explore
panes now use Shared registered routes and one `WorkspaceContent` grid; Archive,
Unpacker and Hash Reviewer remain independent. Settled presentation determines
which pane's retained status is visible. Source/request scopes reject obsolete
callbacks; retained jobs keep terminal authority after source replacement and
normal worker cleanup. Accepted Unpack status survives a canceled later picker,
and archive retirement diagnostics survive successful source publication.
Final Windows Release Full **338 warnings/0 errors**, 22 sources/28 locks fixed,
committed-source correspondence and actual payload hash recorded. The 10
affected-file diagnostics are retained legacy findings, not zero diagnostic debt.
First-build findings and both reviewed lifetime repairs remain in the receipt.
No new portable build (all changed files are Windows App source), GUI interaction,
test-suite rerun, backup or payload copy. Completed logs are compressed and
byte-verified, freeing **500,847 bytes**. Native route/status interaction and
Shared `NativeScenePresenter` internal request-status admission remain open;
the broader M1-M6/TB1-TB6/fidelity/quality/licensing/platform/release gates remain.
[Receipt](docs/validation/nmt-settled-status-20261009.md).

**Previous NMT tool-localization checkpoint (October 9):** NMT **ba2b3c3e** is committed;
exact recorded/working Shared **eb59dad4** and Shared runtime are unchanged.
Archive pane-authored rejections use keyed messages while reader diagnostics stay
raw. Unpacker refreshes retained rows, counts, progress and terminal messages through
the existing window controller. Raw footer publication retires prior localization
bindings with Shared `SetRaw`. Ten new keys preserve prior catalog entries and
English wording. Full Windows **339 warnings/0 errors** and portable **314/0** builds
pass; five source hashes/28 locks are fixed, committed source matches the candidate,
and no affected-file findings remain. Each actual assembly passes **29 embedded
resource-format assertions**, including pseudo-localization and selected-culture
duration formatting; these do not prove native binding/interaction. No new GUI,
CLI smoke, suite, backup or payload copy. Two finished logs were byte-verified and
compressed, freeing **475,805 bytes**. Native language-change
acceptance, full shell/status adoption and the broader program/release gates remain
open. Next: register retained Explore routes, project the settled host, and inject
Shared workflow-scoped status services; preserve inactive results and reject stale
source/request publications.
[Receipt](docs/validation/nmt-tool-status-localization-20261009.md).

**Previous NMT window-services checkpoint (October 9):** NMT **0a46f222** is committed;
Shared runtime and exact recorded/working pin **eb59dad4** are unchanged. Archive,
Unpacker and Hash Reviewer now borrow Shared native pickers and status callbacks
from their owning window instead of the application singleton. Archive language
subscription uses the same injected controller and unsubscribes before shutdown
drains. Original filters, inputs, revisions, jobs and Unpacker raw status text
remain intact. Actual Windows Release Full build **339 warnings/0 errors**, no
changed-file findings; **four source hashes/28 locks** stayed fixed and normalized
committed source matches the build candidate. Focused WinUI review found no
regression. No new portable or GUI checks, source/payload copies or backup;
interactive ownership/language/picker acceptance remains open. One completed log
was compressed and byte-verified, freeing **239,221 bytes**. Broader status/progress
authority, localization, full M1-M6/TB1-TB6 and release readiness remain open.
[Receipt](docs/validation/nmt-window-services-20261009.md).

**Previous ASF/WMA metadata checkpoint (October 9):** Shared **eb59dad4** and NMT **dc7e6252** are committed; exact recorded/working Shared **eb59dad4**, clean child checkout. One Shared bounded reader replaces NMT's duplicated ASF parser and whole-payload admission/duration reads. Loose WAV/WMA discovery carries completed unknown duration; archives retain extension admission with deferred source-cursor inspection. Legacy object bounds, audio gates, identity/count and preroll timing stay intact. Full Shared **687/0**, portable **1364/0**, Windows **983/0**, no affected-file findings; **66 Shared +110 NMT focused cases pass**. **27 sources/28 locks** identify this scope. A sparse data object above int.MaxValue reads **279 bytes** with requests at most104 bytes and restores its borrowed cursor; synthetic evidence, not a corpus benchmark. Oversized extent overflow was repaired before build. GUI-only dispatch cleanup is excluded from the earlier portable build and covered by Windows. No new GUI/export run or player/transcoder/game-codec change. Completed logs compress with byte verification, freeing **2,059,021 bytes**. Inherited debt, OpenRead fallbacks, WMA conversion buffering and full program/release acceptance remain open. [Receipt](docs/validation/nmt-asf-metadata-20261009.md).

**Previous WAV metadata checkpoint (October 9):** Shared **42deed0d**, NMT runtime **3b84947b/66421ddd** and test repair **dd2a3fcb** are committed; exact recorded/working Shared pin **42deed0d**. One Shared parser serves original-WAV export and bounded metadata inspection. Seekable inspection verifies actual endpoint/EOF and restores its borrowed cursor; forward streams drain with a fixed buffer. Loose discovery carries completed metadata, including unknown duration, avoiding a second read; archive admission remains extension-based with deferred inspection. **68 Shared +98 NMT focused cases pass**, with original exporter/CLI/scan anchors retained. The 512 MiB sparse-data test reads **45 source bytes**, requests at most16 bytes and restores position0; this is synthetic evidence. Full Shared **687/0**, all-reference portable **932/0**, all-reference Windows **984/0** followed by final Windows **339/0** and test-only **622/0**; final scoped files have no diagnostics, inherited debt remains. **22 sources/28 locks** identify the final scope. Earlier missing-import, brace-warning and stale source-contract failures are preserved. The test repair checks the existing shared job/cancellation/result guards; no controller runtime change. No new GUI or export run for this metadata-only slice; the prior WAV GUI receipt belongs to its historical payload. Logs were verified and compressed, freeing **3,755,615 bytes**. Canonical dirty-checkout builds are not clean publish/release acceptance. All waveform/fidelity/platform/quality and M1-M6/TB1-TB6 obligations remain open. [Receipt](docs/validation/nmt-wav-metadata-20261009.md).

**Previous WAV export checkpoint (October 9):** Shared **48933fc4** and NMT **f68a8ea8** are committed; recorded and working Shared pins both equal **48933fc4**. Unprepared ordinary WAVE conversion uses one bounded Shared pass-through and the existing source cursor. Prepared bytes, other decoders, original metadata and trailing bytes retain their existing routes/identity. The owned cursor closes before atomic publication, including same-file replacement. Final Full Shared **455 warnings/0 errors**, NMT portable **1364/0**, Windows **983/0**; no scoped diagnostics, all **13 sources/28 locks** unchanged during selected builds. **72 focused tests pass** (30 Shared, 15 new NMT and 27 unchanged anchors). **Four actual native GUI checks pass** with the inspected WAV screenshot, native readiness, one exact export, normal exit 0/empty stderr, restored preference and released unchanged input. Actual CLI and GUI both produce the original **176,444 bytes**; those disposable exports were individually hash-verified and retired. Five logs compress losslessly from 2,749,892 to 128,070 bytes. Builds preceded the runtime commits; frozen bytes match committed blobs, not a clean-release build claim. [Receipt and actual preview](docs/validation/nmt-wav-streaming-20261009.md). The type-local RCS1194 exception excludes obsolete formatter serialization; inherited analyzer debt remains. OpenRead fallbacks can still buffer. Streaming creates the stage parent before full validation, so concurrent malformed-input/destination failure ordering differs. Native WAV preview does not exercise the conversion fallback; broader fidelity and GUI acceptance remain open. All owned component jobs/windows are terminal, claims released at the mailbox checkpoint; four staged deletions and inherited source remain. Full M1-M6/TB1-TB6/platform/quality/release remain active.

**Next implementation:** Shared search for NMT script file/node tables; retain original row identities, focused detail, source leases and full export scope. GUI/fidelity/platform/quality/release remain separate; peer Scenes/Worlds/probe/docs claims and no R6 freeze remain.

**Previous Scan Summary checkpoint (October 9):** Shared native Scan Summary implementation **164b36c1** and adaptive row repair **b9542a41** are adopted by NMT **bf94f6dc/70ca216e**, exact recorded/working Shared **b9542a41**. Existing scanners use one thin adapter and the existing window localization owner. Final scoped Shared Full **104 warnings/0 errors**, all-reference NMT Windows Release **983/0**; no final changed-file findings, six sources/27 locks unchanged. The compiled XBF matches canonical and consumer assets. **Two final native checks pass**: exact original metadata, Continue/navigation release, normal exit0/stderr0/preferences/unchanged-source release. The actual final screenshot was inspected and the clipped reason row is repaired. [Receipt and actual dialog](docs/validation/nmt-scan-summary-20261009.md). Earlier alias and clipping failures remain recorded; broader localization/keyboard/DPI/large-list/Cancel/fault checks remain open. The separate GIF frame-interaction batch remains unaccepted and must not repeat.

**Previous manual GIF checkpoint (October9):** NMT runtime **ec3b9366** retains exact recorded/working Shared **43c2fd03**. Optional manual GIF frames now reuse Shared frame inspection, decoding and native selectors through the existing source lifetime and latest-only worker. First-frame thumbnails/exports and CLI behavior remain unchanged. **38 focused tests pass**; four explicit corpus cases remain unrun. Final Full portable **314 warnings/0 errors** and Windows **339/0**, all six sources/24 locks match, with no changed-file diagnostics. **GUI acceptance remains open:** three bounded attempts failed before the first preview; no screenshot was produced and the readiness cause is unresolved. Earlier test/build/GUI failures are preserved. [Component receipt](docs/validation/nmt-bitmap-gif-frames-20261009.md). The preceding Bitmap checkpoint90020bf8 retains its five native passes and reviewed synthetic Alpha capture; that evidence does not qualify GIF interaction. Full M1-M6/TB1-TB6, inherited staging, fidelity/platform/quality/release gaps remain.

**Previous texture mip checkpoint (October9):** NMT runtime **6fb9ceeb** follows normalized channel checkpoint **1604def9**, exact Shared **a99845df** unchanged. Textures retain original decoded surfaces and authored N64 levels through Shared channel/mip controls. Both Full Windows builds **339/0**, all24locks unchanged; four focused native GUI checks pass on a119byte synthetic authored-chain fixture. Channel/zoom/check retention, replacement, normal exit0/stderr0/preferences/source release pass; actual2x2 capture reviewed. [Receipt and actual preview](docs/validation/nmt-audio-texture-mip-20261009.md). Original-game pixel parity/nonzero pan and other mip/frame/palette producers remain open. Earlier Audio batches1PASS1FAIL then6PASS1FAIL remain partial; their corrected seek/navigation/replacement evidence is retained, without complete suite acceptance. No portable rerun for App-only changes. Prior315924459byte probe cleanup and751970byte mailbox draft remain after policy-blocked removal.

**Previous Video checkpoint (October9):** NMT runtime **1c679fce**, handoff **8edbfff2**, canonical receipt **e4319ddb**, exact Shared **a99845df** unchanged. Native Video source retention, retryable retirement and stale replacement guards are integrated. **26 actual native observations and three actual GUI checks pass**; original VID preview/source replacement/normal exit0/stderr0/preferences/source release verified, actual capture reviewed. Full final combined Windows35/0 and probe-only35/0;27 unchanged production findings and dependency debt remain. [Receipt and actual capture](docs/validation/nmt-video-browser-retirement-20261009.md). Earlier failures remain recorded. Seven logs806095 to33590verifiedgzip; about0.42MiB compact evidence before receipt, no corpus/manualpayload copies, owned jobs/GUI/compiler terminal. **Cleanup gap:**315924459bytes (~301MiB) of disposable probe build output remains; automatic approval review rejected recursive and individually verified cleanup with only blocked by policy. No removal command ran or bypass. Main application payload remains usable. Full plan/quality/platform/release and inherited staging remain.

**Previous PNG checkpoint (October9):** NMT runtime **b94fa3de**, recorded/working Shared **a99845df**. All memory/RGBA/RGB PNG wrappers reuse Shared; Full consumer portable1364/0 and Windows988/0,22 PNG/operation plus95 native tests pass. Shared27 PNG cases pass; no final scoped findings. [Receipt and actual controller capture](docs/validation/nmt-shared-png-20261009.md). Full filename is visible; native scrolling retains selection/check/preview, but numeric format alignment remains open (86px label in70px column,8px error). GUI exits0/stderr0, restores preferences and releases6unchanged inputs. Logs compressed/verified, temporary drafts retired, about0.53MiB evidence; no exports/copies and owned compiler pipes absent. Dirty-consumer compatibility, not clean/release/full-plan completion.

**Shared view-depth checkpoint (October 9):** Canonical Shared contract/export **2f265c18** and native **09f6610c** implement explicit view-depth offsets with original-coordinate inspection. **382 distinct focused tests pass**; Full final native tests **51/0**, x64 Windows gallery **949/0**. Actual GPU **37 cases/891 checks**, ten new depth captures, **exit 0**, empty stderr, all **18 source leases released**. [Receipt and actual GPU images](docs/validation/native-view-depth-offset-20261009.md) identify 37 source/four payload hashes and 3.03 MiB of retained evidence. GLB/Blender retain the declaration and report explicit degradation rather than silently approximating it. Existing diagnostic debt and full M1-M6/TB1-TB6 obligations remain.

**NMT delivered (October 9):** Runtime **0a81e6d7**, recorded/working Shared **09f6610c**. Final Full portable **314/0**, Windows **988/0**, **74 focused passes** and one explicit corpus test unrun. Six actual GUI checks and Front/Right/Back commands pass; [receipt and original-controller native captures](docs/validation/nmt-native-ranked-ddm-20261009.md) identify four source/three payload hashes and 2.58 MiB evidence. Normal close observed; exit code unavailable, stderr empty. Native forward-depth behavior preserves the existing compatibility policy, without an Xbox-engine claim. Actual pointer input remains refused. Four original staged deletions, unrelated application work and peer pins remain preserved.

**NMT placed meshes delivered (October 9):** Runtime **d3ac1fbd**, recorded/working Shared **09f6610c**. Placed DDMs now enter Models as well as existing Maps without changing source facts, original rows/checks or authored transforms. Models uses native placed-scene presentation with Orbit; Maps retains Fly. Native thumbnails reuse Shared world composition and observed PSX/object/DDX/trigger reads. Final Full portable **931/0**, Windows **344/0**, **95 focused tests** and **six actual GUI checks** pass; all six introduced candidate diagnostics are repaired. [Receipt and actual controller/thumbnail screenshots](docs/validation/nmt-placed-models-20261009.md) identify19 committed source paths, three payloads, six unchanged original fixtures and4.22MiB evidence. Normal close **exit0/stderr0**; owned GUI/build/tests terminal and the owned named compiler server shut down. Missing/unrecognized claimed PSX now fails explicitly instead of silently dropping placement. Actual pointer/source reveal and broader fidelity/quality/platform/release remain open.

**NMT QZip delivered (October 9):** Runtime **cbae6716**, handoff **1f64daa4**, exact Shared **09f6610c**; canonical receipt **30d37f68**. One internal listing/extraction handle and Shared range/staged-output helpers replace entry-sized buffering with one 64 KiB buffer. Full portable **931/0**, Windows **344/0**; **32 focused passes**, two original THAW fixtures, one explicit corpus sweep unrun; no changed-file diagnostics. [Receipt](docs/validation/nmt-qzip-streaming-20261009.md) records three committed paths, supporting test sources, four payloads/two fixtures and about 0.99 MiB evidence. Failed replacement preserves existing output. No new GUI acceptance.

**NMT retained ZIP delivered (October 9):** Runtime **16c72969**, handoff **6e462730**, Shared receipt **178ad271**, exact pin **09f6610c**. ZIP GUI/CLI listing and extraction retain one original input through pre-queue Shared leases, exclusive cursor access, callbacks and retryable retirement. Final Full portable **622/0** (incremental after four test-only repairs), Windows **344/0**, **44 focused passes**/one explicit corpus sweep unrun and **nine actual GUI checks** pass. Both original THAW archives produce exact bytes; replacement and normal exit0/stderr0 release the inputs. [Receipt and actual screenshots](docs/validation/nmt-zip-input-retention-20261009.md) identify ten committed source paths, supporting inherited tests, four payloads, two fixtures and about **2.05 MiB** evidence. Five earlier harness failures are retained and explained; no application repair was needed for them. Six disposable exports (**98,724 bytes**) were hash-checked and individually removed after recursive cleanup was rejected; empty directories remain. Owned GUI/build/test jobs are terminal and the named compiler server is shut down. Runtime claims released. No Shared runtime/pin or peer source/process/pin change; Bethesda's layer-set claim and renderer merge remain separate, with `InitialMode` preservation and no R6 freeze.

**NMT single-input archives delivered (October 9):** Runtime **2649a009**, handoff **835ddf25**, canonical receipt **f48262a3**, exact recorded/working Shared **09f6610c**. PRE/PKR/BON GUI/CLI listing and extraction share the retained original cursor and generalized ZIP adapter; Shared owns child leases, bounded ranges and staged publication. Full portable **931/0**, Windows **344/0**; **83 focused passes** and three explicit corpus cases unrun, no changed-file diagnostics. **13 actual GUI checks** pass with two original PRE/BON inputs and a synthetic stored/zlib PKR, exact independent output hashes, source replacement/release and exit0/stderr0. [Receipt and actual screenshot](docs/validation/nmt-single-input-archives-20261009.md) identify14 source/fourpayload hashes and **1.12 MiB** evidence. Seven generated exports (**28,988bytes**) individually verified and removed; owned jobs/GUI ended and compiler server confirmed absent. Runtime claims released; no Shared runtime/pin or peer source/pin/process changes.

**NMT WAD companions delivered (October 9):** Runtime **4d307c79**, handoff **3ce2e76f**, canonical receipt **a2535729**, exact recorded/working Shared **09f6610c**. GUI/CLI retain the original WAD and complete selected HED set through Shared child leases and ordered retryable retirement. Existing discovery, dialects, language provenance and output/cancellation policies remain; raw copies use bounded staged publication. Full Windows **344/0**, coherent portable **931/0**, final test-only **622/0**; **136 focused plus one real 4,706-entry union pass**. **Ten actual GUI checks** pass, all41outputs match independent hashes, normal exit0/stderr0 releases all8unchanged inputs. [Receipt and actual capture](docs/validation/nmt-wad-companions-20261009.md) identify11 committed source/fourpayload hashes and1.64MiB evidence. First3test-oracle failures retained and repaired. Disposable41outputs1,187,539bytes individually removed; owned jobs/GUI terminal and named compiler absent. Runtime claims released; no Shared runtime/pin or peer source/pin/process change.

**NMT PAK companions delivered (October 9):** Runtime **dc909ca5**, handoff **d48ab0ba**, canonical receipt **aeed1cfe**, exact Shared **09f6610c**. GUI/CLI preparation and retained companion ownership share Shared leases and bounded raw parsing/publication. Final Full Windows **344/0**, portable test-only **622/0**; **130 distinct passing cases** and **ten actual GUI checks**. All15 outputs/267836bytes match independent hashes; exit0/stderr0 releases all four unchanged inputs. [Receipt and actual capture](docs/validation/nmt-pak-companions-20261009.md) record nine source/five payload/eight fixture hashes and about0.31MiB evidence. Disposable exports removed and build logs compressed losslessly. Runtime claims released; owned jobs/GUI ended and named compiler absent. Companion bytes are first retained on nonempty extraction; earlier replacement and Deflate/LZSS wrapper buffering remain open. Four staged deletions/inherited changes and peer Worlds claim/pins preserved. Full M1-M6/TB1-TB6 remains active.

**NMT compressed PRE delivered (October 9):** Runtime **1a564a47**, handoff **4a4d9377**, canonical receipt **334e47fb**, exact Shared **09f6610c**. GUI/CLI retain one listed input and use Shared child leases, ranges and staged output. One LZSS exact-size loop serves spans and bounded stream output, preserving v2/v3/v4, encoded tails, names and entry cancellation. Final Full Windows **344/0**, test-only **622/0**; **122 distinct passing cases**, **eight actual GUI checks** and35 independently verified outputs604231bytes. Exit0/stderr0 releases both unchanged inputs. [Receipt and actual archive capture](docs/validation/nmt-compressed-pre-20261009.md) identify11 source/four payload/two fixture hashes and about0.25MiB evidence. Outputs removed, logs compressed losslessly, owned jobs/GUI terminal and named compiler absent. Claims released. No Shared runtime/pin or peer source/process change; staging preserved.

**NMT Archive terminal progress delivered (October 9):** Runtime **d72a462b**, handoff **b4835072**, canonical receipt **151ba84c**, exact Shared **09f6610c**. Processed counts survive delayed/rejected presentation and terminal replay precedes resource retirement. Full portable **931/0**, Windows **344/0**; **55 focused passes**, including seven new cases/nine explicit unrun. **Nine actual GUI checks pass**, including failed-second-entry OK/Pending at UIA50% and normal bothOK/100%. Three outputs/15bytes match independent hashes; replacement and exit0/stderr0 release both unchanged sources. [Receipt and actual failed-row capture](docs/validation/nmt-archive-progress-20261009.md). Four source/four payload hashes and about0.31MiB evidence/helpers retained. Exports individually removed;995626bytes logs compressed losslessly to34693, independently verified and originals removed. Owned jobs/GUI terminal and named compiler41500 absent; runtime claims released. Staging, peer Worlds claim/pins and full M1-M6/TB1-TB6 preserved.

**NMT DDX delivered (October9):** Runtime c0793ecf/handoff2c4dcabc, canonical receipt 8750734b, exact Shared09f6610c. Original selected GUI/CLI inputs survive listing/jobs; Shared bounded ranges/staging preserve bytes, grammar, duplicate order and entry cancellation. Full portable931/0, Windows344/0;69 focused passes (17 new) and nine actual GUI checks, four exact outputs/56bytes, both100%, replacement and exit0/stderr0 release both inputs. [Receipt and actual screen](docs/validation/nmt-ddx-retention-20261009.md). Eight committed source/four payload hashes; synthetic coverage leaves original-corpus rendering open. Exports individually removed;995626bytes logs compressed to34558 and independently verified before removal; about0.31MiB evidence/helpers. Owned jobs/GUI/compiler62456 terminal; claims released. Staging and peer Worlds work preserved; full plan active.

**NMT tool localization checkpoint:** Runtime6fc78ae8/handoff5cb79358, receipt4d26d3ab; exact09f6610c. Full Windows344/0, portable314/0;24 keys/no scoped findings. GUI8pass/1fail of9 reached/13 planned: Hash loaded preview/filter/page2/manual/live language retention and Archive English100% pass; Archive language acceptance remains open after repeated Settings lookup failure and a mismatched status-retention expectation. Two repair/rerun cap reached. Preferences restored, exit0/stderr0 and five unchanged inputs released. Four outputs32bytes removed;logs compressed losslessly;about0.20MiB evidence and compiler absent. Localization paths released.

**Shared rest visibility delivered:** Runtime2a90497a/receipt2c3e04ce. Authored hidden nodes and ancestors retain native visibility without deleting source geometry. Full gallery949/0, no introduced changed-line diagnostic; eight existing findings remain. Actual GPU39cases/931suite assertions plus cleanup (932total), two reviewed hidden/visible captures, exit0/stderr0 and18sourceleases released. [Receipt and native images](docs/validation/native-rest-visibility-20261009.md). Three sources/three payload hashes; about0.50MiB evidence; log570690bytes compressed losslessly to32815, compiler absent, all owned jobs closed and claims released. No consumer pin or Worlds edit, no R6 freeze.

**Earlier preparation (superseded by the checkpoint above):** Shared native scan-summary extraction is claimed in the canonical mailbox: new WinUI/Dialogs/{ScanSummaryDialog.cs,ScanSummaryEntry.cs,ScanSummaryView.xaml,ScanSummaryView.xaml.cs}, shared Core/Resources/en-US.json and NMT App/Helpers/ScanSummaryDialog.cs. The NMT helper now delegates using its existing root localization owner; Shared owns virtualized rows, native dialog layout and captions. Preserve Continue/Cancel/token/source-publication policy. The recorded startup trace points to the default Texture scan waiting for this unsupported-file decision, but the actual modal was not captured. Shared coherent Full build passed; six introduced binding/callback warnings were corrected. The repaired coherent build reports104/0 but its receipt wrapper failed, and the final scoped Full check passes0/0 with matching sources/locks. Shared source is ready for an ordinary Git checkpoint; deliberate NMT pin adoption, Windows build and a separate two-check dialog batch follow. That batch captures the owned decision and verifies Continue releases navigation; no fourth GIF frame batch. No R6/Scenes claim or peer pin/source/process edit; exact-file geometry-packing grant and full M1-M6/TB1-TB6 remain.

The entries below are earlier component checkpoints; the current source and next action above supersede their pins and next-step descriptions.

**Shared world-viewer contracts integrated (October 7).** Canonical **bb441a462ec9dc81bcdf451ab575c238940095a7**
merges Bethesda S1 **f8bd81f4** and repairs streamed rotated-footprint query reach
and both raster byte-admission overflows. All **78 Maps/Worlds tests pass**; Full
builds pass with existing diagnostic debt. The [integration receipt](docs/validation/world-viewer-s1-integration-20261007.md)
records the source and validation boundary. This is portable contract integration;
viewer adoption, visual/performance parity and release readiness remain open.
Bethesda has since integrated claim A map markers/legend as 43c51374 and gallery
hooks as 401535d8; their detailed evidence and subsequent claims are in the mailbox. NMT now adopts **45212bfe**; AWE remains **00d66df3**. Bethesda camera/world-host
integrations are included; its pins remain separately owned. Current table GUI evidence
is below; other viewer gates remain open. Integration jobs are terminal.

**Active: Neversoft workflow migration (October 8).** Shared runtime
**45212bfe2612d4ca8b911a76a5ae2486381b9ff8** is adopted by NMT **bf2ddec4**,
receipt **430f821f**. Recorded and working pins match. Shared's five runtime/probe
paths and the application adoption/receipt are committed; four original staged
deletions and unrelated NMT source/research/README changes remain preserved.

**Delivered:** Sortable headers refresh their retained captions through their own
window controller, retaining arrows, source rows, selection and widths. Native
target-local binding lookup survives managed collection without strongly retaining
historical controllers. NMT uses the Shared implementation directly. Structured
script details remain integrated at 0da56cbb; all previous component scope remains.

**Verified:** Existing native localization probe passes **11 cases / 58 assertions**
and releases/closes normally. Five actual NMT GUI checks pass: English sorting, all
six translated resource-backed headers and accessibility help, original file/node/raw
values, translated reverse sorting and restored System default. Screenshots reviewed.
The owned application exited normally, original language restored, theme unchanged.
Full coherent Shared build **921 warnings/0 errors**, final affected build **374/0**;
Full NMT Windows **857/0**. Existing warning debt remains, including unchanged
controller S3267; deliberate native lifetime GC has a narrow probe-only S1215 exception.
No portable rerun for this Windows presentation repair; prior 92 passes are historical.

Evidence: `TestOutput/header-localization-20261008/manifest.json`,
`final-native.json`, `nmt-gui-results.json`, and the
[English](TestOutput/header-localization-20261008/nmt-english.png) /
[pseudo-localized](TestOutput/header-localization-20261008/nmt-pseudo.png) captures.
The [application receipt](../NeversoftMultitool/docs/foundation-reconciliation-20261007.md)
records the failed baseline, probe setup corrections and build overlapped by peer
claim B integration. Approximately 1.03 MiB of new evidence; no payload copies.

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
GUI checks. Expanded pseudo-localized Format/Items captions clip in the default narrow
file columns; accessible names/tooltips are complete, but layout acceptance stays open.
Separately repair Shared BrowserSourceLoad's failed-lease retention and AWE's binding,
seven-pane and reachable window/workspace cleanup retries. No peer world/map work is claimed.

**Open:** Remaining component GUI, themes/DPI, large/archived inputs, picker and
pending-decoder replacement; original parser/buffering limits; wider fidelity,
quality, locked/platform/publish and release gates. All owned runtime is committed,
jobs/windows terminal and claims released. No WSL, backups or publication. Full
M1-M6/TB1-TB6 remains active and incomplete.

AWE remains clean at **0a7873b9c1f13c3617ccf12bd6011e608b0d4e5c**, pin
**00d66df3**, with its [committed handoff](docs/awe-common-implementation-handoff-20261007.md).
Advanced animated export, broader rendering, quality and release work remain
independent tracks. Shared inherited edits and Bethesda claims/source/pins are
preserved. All M1-M6/TB1-TB6 remain active; Desktop checks are authorized while the owner sleeps; coordinate access through the mailbox.

**Nested OMT preview delivered (October 7).** AWE **7c7da86** adopts Shared
**defb726a8d27473236622f6545d27afd1a52cbd9** and connects embedded OMT containers
to the original Models appearance builder. Native shape selection preserves the
outer occurrence, exact directory ordinal and byte fingerprint. Preview, artwork,
source retirement and export checks remain separate; ambiguous automatic choices
report unsupported rather than leaving thumbnail workers failed.

All **105 focused AWE tests pass**, with three explicit fixtures unrun; **seven
Shared range-stream tests pass**. Final Full portable build: zero warnings/errors;
Full x64 Windows build: 747 existing dependency warnings, zero errors, no changed-file
diagnostics. [Local logs](TestOutput/archive-nested-model-preview-20261007/) retain
the first two test-oracle failures and their successful corrections. GUI selector,
keyboard, language, replacement and real-game visual acceptance remain open.
No GUI launch/input, WSL, backup, payload copy or publication occurred.

**Desktop interaction restriction (October 7).** Do not launch or manipulate GUI
windows, change focus, open menus/dialogs, or send desktop input while the owner is
playing a game or otherwise using the computer. Wait for explicit desktop
availability before interactive checks. Use portable tests and proven windowless
rendering in the meantime. Targeted UI Automation can avoid simulated input for
some controls, but it is not a guarantee against focus changes. Full interactive
testing needs an isolated Windows session or VM, separately authorized. All owned
test windows are closed; no system settings were changed.

**Archive model conversion delivered (October 7).** AWE **88f9b28** adds
Files checked model conversion and explicit `mesh convert --archive`; receipt
**b7a1ea0**. Shared runtime and recorded/working AWE pin remain **f5432ca8**.
The common discovery adapter preserves original archive record occurrences,
inner OMT ordinals, companion identities and collision-safe output paths. Existing
Shared writers and jobs execute both routes. Sequential OMT staging retires per
record. Failed reader cleanup retains its original source and explicit retry owner.

All **96 focused tests pass**, including 15 new cases and independently read GLB
geometry/artwork from compressed duplicate CAB records. Final Full portable and
x64 Windows incremental builds report **zero warnings/errors**. An actual portable
CLI invocation exports two distinct 13,016-byte GLBs from the existing duplicate
OMT fixture with exit code 0 and unchanged source bytes. The initial seven analyzer
warnings and initial passing run remain recorded; actionable findings were repaired.

[Committed receipt](../AweMultitool/docs/validation/awe-archive-model-conversion-20261007.json)
identifies source/payload hashes, scope, reviews and
[small local evidence](TestOutput/archive-model-conversion-20261007/) (about 127 KiB).
No GUI was launched or controlled. New Files flyout interaction, keyboard, language,
layout and source-replacement acceptance remain open until explicit desktop
availability. The same Reporter animation bound remains above 0.0005; static
review found no proven safe shortcut, and no unchanged full export was repeated.
Archive Blender/runtime, real-game visual, full animation, platform, release and
all remaining M1-M6/TB1-TB6 gates remain open. Application source is committed and
clean; owned jobs are terminal and runtime claims released. Peer source/pins and
inherited Shared changes remain preserved. No backup, payload copy, WSL or publication.

**Folder conversion and export retirement delivered (October 7).** AWE
**68193a8** adds recursive model conversion; **3458208** retains package/JSON
sources after repeated cleanup failures. Shared runtime and the exact recorded/
working AWE pin remain **f5432ca8**. No canonical Shared runtime, peer source or
other consumer pin changed.

Folder discovery uses the existing content probes, bounded metadata and strict
OMT directory reader. Every original shape ordinal stays distinct, including
extensionless containers and duplicate names/IDs. Companion-root identities are
independent of output-relative paths; frozen Granny options apply to Granny
inputs. Non-model companions remain available without reserving output names.
The existing Shared planner, writers and per-item reporting execute the batch.
Package/JSON export now uses the same retained-input owner as conversion.
Repeated cleanup failure retains the source for an explicit retry; successful
releases are not repeated. JSON still refuses publication after an original
dump or cleanup failure, while a published package retains its byte accounting.

Final Full-profile incremental portable and x64 Windows builds have **zero
warnings/errors**. All **86 focused tests pass**, including 13 new cases for
discovery, actual output geometry, partial failures, source protection, cancellation
and repeated retirement. An actual portable CLI invocation produces two distinct
12,404-byte GLBs and reports one malformed source with exit code 1. Original
source hashes are unchanged. No GUI was launched or controlled; the Windows
event wiring is compiled and reviewed, with interaction acceptance still open.

[Committed receipt](../AweMultitool/docs/validation/awe-directory-conversion-retirement-20261007.json)
(AWE **cb67a3f**) records exact source/payload hashes and
[local logs/output](TestOutput/model-directory-retirement-20261007/). The initial
analyzer warning and passing test run remain preserved; the warning was repaired
before final builds. Application source is committed and clean, runtime claims
are released, and all owned jobs are terminal. No backup, payload copy, WSL or
publication. Folder Blender/runtime, archive expansion, broader animation/rendering,
Linux/macOS, release and all remaining M1-M6/TB1-TB6 gates remain open.

**Checked model conversion delivered (October 7).** Shared **f5432ca8** and AWE
**339ea0f** connect checked model inputs to the existing shared writers. Frozen
per-input reader choices preserve exact OMT shape ordinals and original source
identity; independent output mappings retain relative paths. AWE now indexes all
sibling ASE directories and retains failed input cleanup for an explicit retry.
Checks stay independent of preview focus and search. Source leases survive
admitted jobs; stale preview results are suppressed.

**83 Core and 55 AWE focused tests pass.** Final affected Full incremental portable
and Windows builds report zero warnings/errors; existing Shared diagnostic debt
remains. Seven actual GUI checks pass on synthetic ASE inputs: two distinct GLBs
retain their relative folders and requested dimensions, while one malformed input
fails individually. Checks/search/focus survive language changes, original sources
are unchanged, settings are restored, and the app exits normally. Two native
window captures were visually reviewed. These checks do not establish real-game
rendering, batch Blender, full animation, or release acceptance.

The [committed consumer receipt](../AweMultitool/docs/validation/awe-checked-model-conversion-20261007.json)
(AWE **fc77957**) records exact source/payload identities, outputs, earlier failures
and limits. [Local logs](TestOutput/checked-model-conversion-20261007/) and
[pseudo-localized command capture](TestOutput/checked-model-conversion-20261007/gui6/checked-command-pseudo.png)
retain about 1.93 MiB of evidence. Runtime claims are released; owned jobs/windows
are terminal. AWE source and exact recorded/working pin are committed and clean.
Inherited Shared changes and Bethesda ownership/pins are preserved. The Reporter
animation still declines at 0.000554290 versus 0.0005; no unchanged full export
was repeated. All M1-M6/TB1-TB6 and release gates remain incomplete.

**Native curve/pose storage and visible AWE capture (October 7).**

Shared **465bc4e8** and AWE **9349962** apply the proven PC24 rounded-register
store rule to `SceneGranny2CurveTaylor.cs` and `SceneGranny2SrtTaylor.cs`.
These curve/pose bounds feed the original native source-frame path; source
arithmetic, derivatives, admission, PC53/underflow behavior and work limits remain
unchanged. Six new curve/SRT cases join the existing focused coverage: **87 pass**.
Full builds pass with existing warning debt: Shared Core tests **749/0**, AWE
portable **537/0**, x64 Windows **747/0** (warnings/errors). No diagnostic names
the changed runtime or new test file. AWE recorded/working pins both equal
465bc4e8; the application source and pin are committed and clean.

The original Reporter window [00000000,345A740F] with all 116 repair-key bits
and the historical source-work floor still declines at vertex 137. Its position
bound is **0.000554290153025817**, versus the preceding current-payload
0.000554823488360669 and unchanged **0.0005** limit. The probe completes in
4.85 seconds. This small improvement does not qualify the whole animation;
no full conversion was repeated. [Exact payload/window result](TestOutput/near-zero-position-20261007/pc24-curve-store-1/probe.json)
and [build/test logs](TestOutput/pc24-curve-store-20261007/) retain current source,
built assembly identities, prior comparison and unchanged limits.

The actual AWE palette window now has a **visible screenshot**, reviewed at
1500 x 940: native shell, rounded panels, image controls and the eight-entry
palette flyout with keyboard focus. All six interaction checks pass; settings
were restored and the window exited normally. [Screenshot](TestOutput/palette-inspection-20261007/awake-display-1/source-palette.png)
and [result](TestOutput/palette-inspection-20261007/awake-display-1/result.json)
identify AWE 9b6818c / Shared dd246885, before this numerical-only change.
Display sleep is a plausible capture dependency, not a proven sole cause.
Broader DPI, themes and resizing remain open; this is not animation/export
visual acceptance. No operating-system or capture-service settings changed.

Runtime claims are released and all owned jobs/windows are terminal. Inherited
Shared changes and Bethesda ownership/pins are preserved. Next: remaining
hierarchy-bound error, without relaxing accuracy/work limits or repeating an
unchanged full export. All M1-M6/TB1-TB6 and release gates remain incomplete.
No payload copy, routine backup, WSL or publication.

**Native animation store refinement (October 7).**

Shared **dd246885** and AWE **9b6818c** retain original Float32 store admission
while removing duplicate storage error only for explicitly rounded PC24 registers
whose complete runtime range proves exact representability. PC53, subnormal,
zero-crossing, uncertain and overflowing domains keep their original behavior.
The two runtime files are `SceneGranny2ImageRefinement.cs` and
`SceneGranny2NormalizedComponentImages.cs`; 12 new boundary cases join existing
component, rotation, point, normalization and pose coverage. All 75 focused cases
pass. Full builds pass with existing warning debt: Shared Core tests 749/0,
AWE portable 537/0 and x64 Windows 747/0 (warnings/errors). No changed-file
diagnostic remains. Recorded and working AWE Shared pins are both dd246885.

The original Reporter window [00000000,345A740F], 116 repair-key bits and historical
source-work floor were replayed against the current built consumer. Vertex 137
still declines: position bound **0.000554823488360669**, above unchanged **0.0005**;
normal bound 0.0017031809850144555 degrees is within unchanged 0.1 degrees.
The older position bound was 0.000576944457654254. Eleven intervening AWE producer
changes are recorded, so this is not an isolated before/after attribution. The
probe took 4.59 seconds and charged 436,094 source work items; no full conversion
or new animated-export acceptance is claimed.

[Build/test logs](TestOutput/pc24-store-20261007/) and the
[current window result](TestOutput/near-zero-position-20261007/pc24-store-2/probe.json)
retain exact sources/payloads and the initial runner-option and stale-manifest
failures. Runtime claims are released and all owned jobs are terminal. Application
source/pin are committed and clean; inherited Shared changes are preserved. No
new GUI/visual claim, payload copy, backup, WSL or publication. Next: remaining
hierarchy error within the same limits; all M1-M6/TB1-TB6 and release gates remain.

**AWE source palette inspection (October 7).**

Shared runtime **c97f903f** and AWE **5e900c9** deliver the applicable M3 palette
inspection control. AWE's recorded/working submodule pin is c97f903f. Shared
`Images/ImagePalettePreview.xaml(.cs)`, `ImagePaletteEntryPresentation.cs`,
`ImagePreviewControl.xaml(.cs)` and common image strings own the native flyout;
AWE `CanvasImage`, `OmCvDecoder` and `TexturesTab` supply original source facts.
Existing Core ScenePalette is reused. RGB16 bytes, duplicate colors, order,
transparent-index interpretation and legacy white/black override evidence stay
separate from decoded pixels. No recoloring, palette editing or invented alternate
palettes. More than 65,536 source entries retain existing decoding/metadata behavior
without a truncated inspection table.

55 focused decoder/lifetime/admission tests pass (12 new palette cases). Full
portable 537/0, final canonical Shared 537/0 and consumer Windows 747/0 builds pass;
these are warning/error counts, not a clean quality gate. No diagnostic remains in
the new palette types or changed decoder. Existing analyzer debt remains in M6.
Six actual final-payload GUI checks pass: original source details/duplicates,
keyboard selection, channel/zoom retention, unopened pseudo-localized flyout,
non-palette replacement and departure dismissal. Settings restored; normal exit 0.
[Local execution evidence](TestOutput/palette-inspection-20261007/) retains the
first incorrect PopupHost assumption, actual inaccessible row-name failure, the
incorrect native type build failure, and the later successful fixes. Direct
container metadata replaces reflection-based row bindings. No decoder test rerun
after UI-only changes. Final AWE DLL SHA256:
613AFF2FA6CA60C0F749FC83BF4C030AE59505E8C7F2A1C6BADB1111E3A9F03F;
Shared WinUI DLL: A64DA4145BBB811361EAE866DA67228A7C926B05BED84EE14491F6EF20787BCA.

Both later GUI screenshots were reviewed and still show a black client, so visual
layout, resizing/DPI and contrast acceptance remain open. Display sleep is a
plausible lead, not an established sole cause; UIA success does not prove pixels.
Do not repeat unchanged screenshot attempts as new acceptance. All owned jobs and
windows are terminal; application tree is clean, runtime claims released and
inherited Shared changes preserved. About 3.1 MiB local logs/fixture/captures, no
payload copies, backups, WSL or publication. Continue remaining AWE fidelity,
including native animated export, then the ordered consumer migrations. All
unfinished M1-M6/TB1-TB6, platform, quality and release gates remain active.


**AWE Recovery thumbnails and level capture (October 7).**

AWE **800b570** adopts the existing Shared gallery, List/Thumbnail preference,
search, bounded workers and window-owned cache in independent OMT Recovery.
Canvas artwork uses original borrowed ranges, bounded snapshots and content-hashed
occurrence/recipe identity. Audio shows cached artwork or music-note fallback and
verified/unknown duration. Selection, table columns, export order and independent
recovery inputs remain owned by the existing workflow. Workers drain before scan
disposal; failed temporary cleanup retains its owner and is retried once.

AWE **28193e1** makes fresh native/auto level capture use the native Levels
composition and placed verified idles. Explicit web and older copied-state node
identities keep their compatibility paths. No Shared runtime or pin change:
recorded and working Shared remain **d6afb7d9**.

55 distinct affected tests pass, including both explicit Negatron corpus cases;
the latter compare all layers, matrices and positions at start, midway and after
looping. Final Full portable and x64 Windows builds each have 0 warnings/errors.
Six actual GUI checks pass: scanning, mode/selection/timing, hidden selected export,
live pseudo-language/navigation retention, sorting and source replacement. Exported
16x16 pixels match the fixture; normal shutdown exits 0. The first GUI attempt
queried a shallow UI tree and failed its duration assertion; corrected direct-tile
query passes. Earlier analyzer warnings and first run remain in the small
[local execution logs](TestOutput/recovery-level-20261007/).
Final GUI payload SHA-256: E04516B74DF653DC80231EAC07D337AA7136642FFDCE077F8E8A6E945E171FA0.

The [actual native Negatron level render at 0.5 seconds](TestOutput/recovery-level-20261007/negatron-level-050.png)
was reviewed. The GUI screenshot remains black, so visual acceptance is open;
display sleep is plausible but unconfirmed as the sole cause. No new rendered
animation/export parity claim. All owned jobs/windows are terminal, both application
changes committed, runtime claims released and inherited Shared dirt preserved.
Next: continue real-game AWE adoption and obtain usable GUI visual evidence; all
remaining M1-M6/TB1-TB6, platform, quality and release work stays active. No copies,
backups, WSL or publication.


**Clearcoat adopted in AWE (October 7).**

Canonical Shared **d6afb7d9** carries clearcoat through Core source/dump/composition,
GLB reading/writing, native material sampling and Blender. Independent R/G/normal
maps, UV transforms, source values and explicit limitations are retained. The
coat-only normal path requires its geometry basis; unsupported input is reported.
Blender uses a version 18 envelope with the existing constructionVersion retained.
This closes the supported direct-GLB clearcoat browser fallback without an AWE
runtime duplicate. AWE **e49b37b** records the exact Shared pin and four
new adapter/export cases. Its existing unknown-extension fixture now explicitly
creates JSON strings under disabled reflection; all assertions are unchanged.

237 Core, 93 distinct Media, 60 native, 26 Blender portable and one actual Blender
save/reopen case pass. Media totals retain 47 unchanged earlier property cases;
the final guard ran 46 cases. Python has 234 distinct passes/one explicit skip
across its full and repaired focused runs. One unrelated explicit Blender
integration remains not run. AWE's final 48 cases pass; incremental portable
Full build is 0/0, Windows Full 747 warnings/0 errors. Initial
harness/fixture failures are preserved in the
[exact source/payload receipt](../AweMultitool/docs/validation/awe-clearcoat-20261007.json).

The actual AWE native capture and window both present the synthetic clearcoat
fixture; framing retains the source and shutdown drains normally. Visual status:
Native offscreen PNGs reviewed: plain sphere left and clearcoat sphere right in native-front.png, with the independent coat highlight visible. Actual AWE UIA/presentation/framing and shutdown checks pass; the desktop screenshot remains black, so GUI visual acceptance is still open. No game-corpus or Blender rendered-equivalence claim.
The [native comparison render](TestOutput/clearcoat-20261007/awe-visual1/native-front.png)
shows the plain sphere on the left and the coated sphere on the right.
The [GLB](TestOutput/clearcoat-20261007/visual-fixture.glb) is 35,316 bytes;
the independently tested [Blender file](TestOutput/clearcoat-20261007/blender2/artifacts/clearcoat.blend)
is 120,587 bytes. No private-game clearcoat or Blender rendered-equivalence claim.
The GPU vertex stride increases from 128 to 152 bytes and root usage from 56 to 60
DWORDs including four tables; checked resource budgets remain enforced. Broader
performance parity is not established.

Earlier same-payload continuity checks at AWE d45d6c6/Shared948bfcf5 pass all seven
camera, collapse, selection and language-retention assertions twice. Their black
screenshots remain visually inconclusive; these results do not replace visual
acceptance or establish display sleep as the sole cause.

All owned code is committed, jobs/windows terminal and claims released. Inherited
mailbox/docs/lock/license changes and other consumer pins remain preserved. No
new backup, checkout, payload copy, WSL, setting change or publication. Next:
continue AWE's remaining real-game Models/Levels adoption; full animation,
material fidelity, platform, quality and release gates remain open. All original
M1-M6/TB1-TB6 scope remains active.


**Selected-placement framing and dialogue allocation delivered (October 7).**

Shared **948bfcf5** adds the localized, accessible `SceneInspection.Frame`
command through the existing camera owner. It frames the exact selected node's
current geometry, using the retained inspection presentation and coherent pose;
source, surface and binding guards reject stale publication. Ordinary whole-scene
Frame is unchanged. Five existing native scene files, new SceneSelectionFraming,
the common catalog and focused test wiring comprise this committed slice.

AWE **80dd3e3** reads only dialogue table header columns during voice resolution,
preserving original decoded rows, identities, parsing rules and cancellation.
Its two runtime files and new focused test file are committed. The synthetic
1,024-row case retains 8,232,960 decoded text bytes while allocating 395,456 bytes
for resolution; this is an allocation regression, not a timing benchmark.

**72 Shared and 32 AWE focused checks pass, none skipped.** Final Full builds
pass: AWE portable 0 warnings/errors; Shared Windows 104 existing warnings/0
errors (incremental); actual AWE Windows 757 existing warnings/0 errors. All
three introduced diagnostics were fixed. Original invalid reporter invocation
and billboard test-oracle failure remain recorded; the oracle now applies the
documented rigid mesh correction with unchanged tolerances.

AWE **d45d6c6** adopts recorded/working Shared **948bfcf5** with the
[consumer receipt](../AweMultitool/docs/validation/awe-selection-framing-dialogue-20261007.json).
All nine consumer Git blobs match the committed canonical source; the catalog's
raw newline bytes differ and both hashes are retained. The actual built AWE
passes picking, selected framing and whole-scene framing on Jimmy Level1/story
108, preserving source/selection/playback. The accepted hit is GROUND node 158,
occurrence 130. Initial center-click automation produced no inspection and is
retained; foreground plus stationary SendInput at a reviewed point passed.

[Before](TestOutput/awe-selection-dialogue-20261007/selection-gui2/before.png)
and [after selected framing](TestOutput/awe-selection-dialogue-20261007/selection-gui2/after-selection-frame.png)
were visually reviewed. The existing 25 preview warnings remain. Ordinary
[startup](TestOutput/awe-selection-dialogue-20261007/awake-startup.png) and scene
captures are normal after the owner reported sleeping displays, without an app
repair or service restart. Display/capture state is the likely explanation for
earlier black images, not a proven controlled sleep/wake diagnosis. The broader
camera-continuity/navigation/localization suite remains unaccepted.

All owned jobs and windows are terminal, with normal exit and zero retained
native cleanup failures. Owned runtime claims are released; peer changes and
all other pins are preserved. No new backup, checkout, payload copy, WSL,
system-setting change or publication. Next: continue unfinished AWE scene/map
adoption using actual visual evidence. M1-M6/TB1-TB6, broader animation/material,
platform, quality and release acceptance remain open.


**Loose-texture export collisions repaired (October 7).**

AWE **67795b9** reserves every loose-image fallback before decoding. Authored
names matching an earlier fallback no longer overwrite successful PNGs; later
collisions get deterministic ordinal suffixes. GUI and CLI use the same existing
TextureExportOperation. Original two-file names, failed-decode reservations,
container behavior, relative folders and cancellation boundaries are preserved.

**46 focused tests pass, none skipped.** The actual old CLI reported four successes
but retained three files; the repaired CLI retains four files with all original
pixels. Full portable and Windows x64 builds both pass with **0 warnings/errors**.
The in-process wrapper did not finalize Tee logs; terminal results are recorded
as observations, not reconstructed logs. No repeated build for logging.
[Source, payload and before/after receipt](../AweMultitool/docs/validation/awe-loose-texture-collisions-20261007.json)
is AWE **b6646c4**. Three changed code/test files are committed; Shared pin stays
**6771da4c**. Existing build directories were reused; local regression evidence
is under 25 KiB before this progress script, with no payload copies or backups.

The separate black-client investigation reproduces on ordinary no-source startup,
so a loaded scene is unnecessary. Desktop Duplication failed before a frame;
Windows reports repeated capture-service timeouts and the service was StopPending.
This is an unproven diagnostic lead, not an application fix or visual acceptance.
The owned diagnostic app closed normally; all owned jobs are terminal. Peer
claims/dirt remain preserved. Next: continue unfinished AWE implementation and
resolve the desktop/capture boundary before more GUI acceptance. Full M1-M6 and
TB1-TB6 remain active; broader animation, platform, quality and release gates stay open.


**Camera-continuity GUI attempt remains incomplete (October 7).**

AWE **d2933f6**, recorded/working Shared **6771da4c**, matches the preceding
Windows payload. Three bounded attempts launched Jimmy Level1/story 108 and
closed normally with zero retained native cleanup failures, but all stopped
in automation setup before camera assertions. Duplicate UIA projections were
resolved by runtime identity; the final driver targeted Levels under its
collapsed Maps parent. Its existing `Explore.maps.Levels` ID is correct; the
driver must first expand Maps or invoke its remembered parent route. No
application navigation change is justified by that failure.

Both window and screen capture show a black client, including the initial
shell. Those images were inspected; the cause is not yet isolated between
composition and capture. There is no fresh visual, camera, panel-retention or
localization-retention acceptance. Original en-US was confirmed in the final
attempt. [Exact incomplete receipt](../AweMultitool/docs/validation/awe-camera-continuity-attempt-20261007.json)
is AWE **dd2e410**; prior failures are retained and the test loop is stopped.

Shared **441f6950** documents the existing drained cancellation ownership on
ThumbnailCacheControl with a field-scoped S2930 exception. Full Release x64
WinUI build passes with 546 broader warnings and zero errors; runtime is
unchanged and no extra test was added. Native-player shutdown also correctly
remains noncancelable after bridge drainage, so no speculative change was made.
Existing AWE collision integration already enables visual wall resolution;
Phong material admission still needs verified source interpretation.

All owned jobs/windows are terminal. Application source/pins and peer claims
remain untouched; small logs/screenshots only, no backups or payload copies.
Next: diagnose the black-client/capture boundary and correct parent navigation
before a fresh focused GUI check; continue independent implementation without
repeating unchanged animation conversions. All M1-M6/TB1-TB6 remain active.


**Independent native animation timelines now export and reimport (October 7).**

Shared **6771da4c** adds a GLB-specific typed timeline overload, structural
admission, final animation-index metadata and a shared imported-policy reader.
Each rendered instance must depend on at most one selected clip in both the
source and actual lowered graph, including ancestors, skin joints and helpers.
Positive weights must be exactly one and intervals must stay within the already
qualified clip window. Existing per-clip position/normal bounds apply unchanged.
This permits independently timed objects; coupled blends and unsupported
semantics still refuse before publication. No source carrier is executed and no
numeric tolerance, key cap or sampling policy was loosened.

AWE **824dfd2** adopts Shared **6771da4c** as its recorded and working submodule
pin and routes retained native timelines through the shared writer and reader.
Original imported GLB reexport stays byte-authoritative. Final output indices
survive omitted clips and duplicate names, with selection, interval and loop
policy retained. Ordinary glTF viewers expose separate clips; simultaneous
playback requires a compatible consumer and the fidelity report says so.

**35 distinct Shared and 59 distinct AWE checks pass, none skipped.** Tests write
and import actual GLBs, compare independently sampled native Pc24/Pc53 poses,
exercise remapping, loops, helpers, cancellation and prepublication refusals.
The final Shared 11 and AWE two changed-fixture checks were rerun; the unchanged
24 and 57 neighboring cases retain their preceding passes. Final portable AWE
Full Release build is **0 warnings/errors**; global-x64 Windows Full build is
**758 warnings, 0 errors**, with no changed-path diagnostics. Broader
Shared warnings remain open. Earlier invalid-runner and fixture failures remain
recorded; production coordinate/clip validation was not weakened.
[Source, payload and test receipt](../AweMultitool/docs/validation/awe-independent-native-timeline-20261007.json)
is AWE **d2933f6**. No fresh GUI, real-game simultaneous timeline visual,
Linux/macOS or release acceptance is claimed. Owned jobs are terminal, with small
logs/receipts and no payload copies, backups or new worktrees.

Owned Shared paths are ModelGlbWriter, ModelGltfTimelineAdmission,
ModelGltfTimelineMetadata, Import/SceneGlbTimelineReader, focused tests and
docs/glb-playback-timeline.md. AWE paths are ModelExportOperation,
AweGlbTimelineReader, ModelPreviewPreparation remarks and two test files.
All are committed. Peer gallery/world/exact-rest claims and dirty files remain
preserved. Full M1-M6/TB1-TB6, broader animation qualification and visual/release
work remain active. Next: useful independent AWE adoption while completing
real-game animation evidence; no unchanged full conversion retries.


**Scripts batch collisions repaired (October 7).**

AWE **d708a22** reserves GUI and CLI script output paths before publication through
the existing ArchiveExportPaths allocator. Distinct same-stem tables and mixed
GAM/table JSON no longer overwrite each other; original names, required directories
and the exact merged TSV destination are reserved together. Unique legacy paths,
source identities, file order and existing-output replacement behavior remain.
Only colliding names deliberately change to the existing .entry occurrence grammar.
An impossible TSV-file/table-directory alias refuses before any output write.
GUI planning runs off-thread and rechecks its captured source before job admission.

Full portable and global-x64 Windows Release builds pass with **0 warnings/errors**.
**41 focused tests pass, none skipped.** Actual portable CLI exports three tiny
authored tables to six exact text/JSON outputs, retains the reserved filename and
returns zero. The first test command was rejected before execution for an invalid
filter; the corrected run used the unchanged payload. No new GUI interaction or
visual confirmation is claimed for this export-path change.
[Source, output and payload receipt](../AweMultitool/docs/validation/awe-script-export-destinations-20261007.json)
is AWE **02181d1**. Owned jobs are terminal; local evidence is under 100 KB with no
payload copies, backup generations or new worktrees.

Six owned paths are committed: ScriptCommand, ScriptsTab.Export,
ScriptExportRequest, ScriptExportOperation, ScriptExportDestinations and its focused
test file. Shared runtime/pins are unchanged (accepted **703e34e6**, working
**9bfc195d**); peer dirt and world-viewer/gallery/exact-rest claims remain intact.
Bethesda's expanded gallery probe/App.xaml.cs/docs claim has no Foundation overlap.
All M1-M6/TB1-TB6 requirements remain active. Native timeline source reconstruction,
combined-playback fidelity and the black-client visual gap are still outstanding;
do not repeat the timeline metadata-only investigation or count it as adoption.



**InstallShield streaming and shared Scripts history delivered (October 7).**

AWE **5577bb7** removes complete HDR buffering from v5/v6/v7 catalog opening,
using Shared BorrowedBinaryReader and fixed descriptor/string buffers. Browsing
hashes and parses one held handle; the existing 16 MiB cap, identities, ordering
and extraction behavior remain. Factory, parsing, planning and publication honor
cancellation. Sharing protection is explicitly not a portable immutable snapshot
against noncooperating writers. Measured allocations: **79,952 B** to browse an
8 MiB padded header; **1,296-1,336 B** to parse synthetic 128 MiB sparse headers.

AWE **deced42** replaces Scripts' unbounded private Back stack with Shared
InspectionSelection. It retains 256 source-bound returns, independent manual
selection and repeated explicit returns from the same manually selected origin.
Self links add no return; source replacement retires history. Back has a localized
accessible name and stable automation identifier.

**93 focused tests pass; one explicit corpus case remains unrun.** Final Full
Release portable and global-x64 Windows builds both report **0 warnings/errors**.
The first build's five new diagnostics were repaired; earlier evidence remains.
Actual rebuilt AWE passes three self/cross-file/manual reference checks and closes
normally with exit 0. Both screenshots were inspected but contain black client
areas, so visual appearance remains unverified; no speculative renderer fix or
repeated capture loop was performed. [Visual-check status](docs/awe-visual-review-20260930.html#script-navigation).
[Source, allocation, payload and GUI receipt](../AweMultitool/docs/validation/awe-catalog-script-navigation-20261007.json)
is AWE **c631dc0**. This task retains about **130 KB** of local evidence, with no
payload copies/backups/worktrees. Owned jobs and GUI are terminal.

Owned files are committed in canonical AWE: InstallShieldCabinet, Is5CabArchive,
Is7CabArchive, InstallShieldAssetSource, ArchiveAssetSources, ArchiveExtractionOperation;
ScriptsTab XAML/navigation/details, ScriptsPresentation and ScriptReferenceNavigation;
focused tests. No Shared runtime or pin change: accepted **703e34e6**, working
**9bfc195d**. Bethesda's gallery/table, world-viewer and exact-rest claims and all
peer dirty files remain untouched. All six milestones and TB1-TB6 remain active.

The earlier native-timeline prerequisite analysis is superseded by Shared
6771da4c above. Complete source reconstruction remains necessary for arbitrary
original native playback, but it is not required for structurally separable
playback of already-qualified ordinary output. The new writer/import integration
checks that restriction explicitly and preserves authoritative final indices;
metadata alone still cannot qualify arbitrary combined playback. Native source
carriers remain nonexecuting and general coupled/partial-weight timelines stay open.



**OMCV row decoding and shared Levels controls delivered (October 7).**

AWE **ff0efd5** decodes canvas rows directly into final RGBA. The same 2048 x 1024
input and compiled benchmark produce identical pixels while allocations fall from
**16,777,440 to 8,397,024 bytes**. Three measured after timings were slower; this is
a memory reduction, not a speed claim. Original limits and conservative admission
remain intact. AWE **7a9ae81** replaces four fixed Levels checkboxes with Shared's
existing localized layer chooser. Preview and export use one captured selection;
temporarily hidden prop/sky choices remain retained.

**153 tests pass; one existing explicit corpus case was not run.** Full portable
build: **0 warnings/errors**. Full Windows build with global **Platform=x64**:
**759 broader warnings, 0 errors**, no changed-file diagnostics or analyzer
exceptions. This resolves the earlier WIN2D0001 platform warnings without a
suppression or project-reference change; broader analyzer cleanup is still open.

Actual Jimmy Level1 GUI checks pass: Show all/Hide all each adopts one new scene,
retaining story 108, source selection, camera pose and field of view. All three
screenshots were reviewed. Two initial harness failures remain recorded: the
Layers flyout belongs to the main window, and layout-derived aspect is not retained
camera navigation state. No application change was needed for those corrections.
Existing incomplete-preview warnings remain; this is not full renderer parity.
[Actual screenshots](docs/awe-visual-review-20260930.html#levels-layers).
[Source, payload, tests and allocation receipt](../AweMultitool/docs/validation/awe-omcv-level-layers-20261007.json)
is AWE **38e47f2**.

Changed runtime files: AWE **Core/Formats/Canvas/OmCvDecoder.cs** and admission
remarks; **App/Tabs/LevelsTab.xaml**, **LevelsTab.xaml.cs**, **LevelsTab.Export.cs**
and **Core/Presentation/Levels/LevelLayerSelection.cs**, with two focused test files.
All owned code is committed; GUI processes closed normally and owned checks are
terminal. About **2.6 MiB** of local probe/log/image evidence is retained, with no
payload copies or new worktrees. Shared runtime/pins remain unchanged (working
**9bfc195d**, accepted **703e34e6**); peer dirt and claims remain preserved.

Bethesda's new world-viewer S1 claim does not overlap this work. Shared must expose
a generic, customizable version of the BMT World-tab viewer without fidelity or
performance loss, preserving AWE/NMT APIs. Existing shared hosts are reused where
they match that reference; BMT adoption requires visual/frame/load/memory evidence.
Continue independent AWE workflow adoption alongside unfinished animation export,
renderer fidelity and release work. All M1-M6/TB1-TB6 requirements remain active.



**Gary native idle and Files APNG filtering completed (October 7).**

AWE **72796c5** keeps supported APNG files under the Image filter and removes its
duplicate thumbnail suffix list. AWE **d67b212** retains original Granny 2 motion
metadata and admits known zero-displacement mode-one groups under the existing
explicit SDK sampling policy. Nonzero/periodic movement, unknown metadata and
other controller modes retain their refusals; the appearance cache advances to v8.

**122 focused tests pass, none skipped.** Full portable build: **0 warnings/errors**.
Full Windows build: **3 WIN2D0001 platform warnings, 0 errors**; these warnings on
the pinned Shared WinUI/Direct3D12 projects remain open. Source hashes still match
the tested files. Child build output was captured by the tool console; the saved
coordinator logs are partial, and no build was repeated solely for logging.

Three fresh native captures of Movie Gary's original idle at **0, 0.5 and 1 second**
all exited successfully; eye-stalk/body motion is visible and every image was
reviewed. [Actual images](docs/awe-visual-review-20260930.html#gary-idle).
[Exact source, payload and test record](../AweMultitool/docs/validation/awe-zero-root-motion-apng-20261007.json)
is committed as AWE **4fc4b8b**. This establishes source playback, not new animated
GLB/Blender output, game-controller equivalence or complete migration. The APNG
filter/pixel checks were portable tests; no fresh Files GUI interaction is claimed.

Runtime paths: **Core/Formats/Granny/Gr2AnimationReader.cs**, **Gr2AnimationTrackGroup.cs**,
**Gr2RootMotionMetadata.cs**, **Gr2RetainedGroup.cs**, **Gr2ModelBuilder.cs**,
**Gr2NativeSrtRig.cs**, **Core/Formats/Mesh/Sources/Gr2ModelAppearanceBuilder.cs**,
and **Core/Browsing/ArchiveAssetTypeHints.cs / ArchiveImageThumbnailProducer.cs**.
All owned code is committed; owned builds/tests/captures are terminal and no AWE
process remains. This component retains about **708 KiB** of local evidence, with
no payload copies or new worktrees. Shared runtime and consumer pins stay unchanged
(working **9bfc195d**, accepted **703e34e6**). Peer changes and S2/S3/S4 claims remain
preserved. Continue independent AWE workflows alongside the remaining export and
renderer fidelity work; all M1-M6/TB1-TB6 adoption and release gates remain active.



**Portrait role, texture status and recovery collisions completed (October 7).**

AWE **80334f1** replaces stale texture failures with source-owned, localized ready
status. Five actual GUI checks pass, retaining the selected GIF frame through
pseudo/English language changes. [Reviewed screenshots](docs/awe-visual-review-20260930.html#recovery-layout).
AWE **eb56af4** carries registered character identity into full-model portrait
fallback and both cache recipes. Measured anatomy remains authoritative; unqualified
models retain the prop preset. It also repairs four reflection-dependent archive
model identity calls through one generated context, preserving existing JSON bytes.
**94 tests pass, three existing explicit corpus cases are unrun; final Full portable
and Windows builds have zero warnings/errors.** Earlier 13/10-failure attempts are
retained. [Exact receipt](../AweMultitool/docs/validation/awe-portrait-role-texture-status-20261007.json).
Real registered-character artwork without facial landmarks remains unverified;
camera direction/containment, role propagation and cache identity are tested.

AWE **0d1cfc7** prevents CLI recovery sources with matching stems from overwriting
one another. The GUI and CLI share suffix reservation while retaining their relative
and flat layouts. **37 focused tests pass, none skipped; final Full portable build
has zero warnings/errors.** The initial CA1859 finding was repaired without suppression.
[Recovery compatibility receipt](../AweMultitool/docs/validation/carve-cli-collisions-20261007.json).
Changed files: **CLI/CarveCommand.cs**, **Core/Operations/CarveExportDestinations.cs**,
and **tests/CLI/CarveCommandStreamTests.cs**. Application runtime/tests are committed;
no owned source file, heavy process or GUI remains active at this checkpoint.
The preceding Windows/GUI result belongs to **eb56af4**; no extra GUI run or Windows
build is claimed for this portable collision repair. Next visual acceptance is a
real registered-character fallback capture; native/export animation and adoption
remain separate unfinished work. Shared runtime and accepted gitlink remain unchanged
(working **9bfc195d**, accepted **703e34e6**). Peer source/pins and S2/S3/S4 ownership
are preserved. Full M1-M6/TB1-TB6 and release acceptance remain incomplete.

**Visual review requested October 6:** [One source mesh from each of the eight supported AWE games](docs/awe-eight-games-visual-review-20261006.html) now has fresh native captures from the accepted Windows payload (AWE544faa3 / Sharedcee50839). BFBB and Movie idle clips were refused for unqualified root-motion flags 1 and 3; their meshes render in rest pose. BFBB is the individual base body without separate outfit assembly. Camera selection for these source axes is manual for this review. This is source-render evidence, not conversion or full-animation acceptance. No rebuild or application pin change was needed; current adoption and the next implementation are recorded below.
**Recovery layout and bounded Textures preview completed (October 7).**

AWE **b8bd91b** moves Recovery output/export controls below the workspace and
reflows commands. The native preview is 189 pixels high in the recorded English
window; a Shape-only scroll host retains 160 pixels with long translated text.
Keyboard access, source/selection retention and byte-exact raw export pass.

AWE **bf8271d** adds same-open preview admission: 64 MiB encoded input, 16 Mi pixels,
and existing bounded frame/OMT allocation policies. CLI/export defaults remain.
Fresh-selection failure restores the empty hint and clears displayed export state.
**92 focused tests and seven actual GUI checks pass; final Full portable and Windows
builds have zero warnings/errors.** Reviewed screenshots and the initial clipped
layout, four fixed analyzer warnings and missing-hint failure are recorded in the
[component receipt](../AweMultitool/docs/validation/awe-recovery-layout-texture-limits-20261007.json).
[Actual Recovery screenshots](docs/awe-visual-review-20260930.html#recovery-layout).

Changed application files: **RecoveryTab.xaml**, **RecoveryTab.xaml.cs**,
**RecoveryTab.Models.cs**, **TexturesTab.xaml.cs**, **TexturePreviewPreparation.cs**,
and **TexturePreviewAdmissionTests.cs**. They are committed; no runtime files remain
under active edit. Both owned GUIs closed normally; builds/tests are terminal.
The status and portrait follow-up above closes these two implementation items; the dated receipt retains their original findings.
Animation, richer native fidelity and wider adoption/release gates remain open.
Canonical Shared runtime **c72d882d**, working consumer **9bfc195d**, and accepted
gitlink **703e34e6** remain unchanged. BMT S1 is integrated; peer S2/S3/S4 claims,
pins, mixed dirty documents/locks/license deletion and the full M1-M6/TB1-TB6 scope
are preserved. No animation retry, backup, payload copy or publication.

**Files image export and native Recovery inspection (October 7).**

AWE **0461ac0** adds **Export displayed image PNG** to Files through the existing
**TextureExportOperation** and Shared PNG publisher. It captures authored pixels,
the successful frame/mip, safe catalog occurrence path and source lease; raw checked
entry export remains unchanged. Runtime files: **ArchiveTab.ImageExport.cs**,
**ArchiveTab.cs**, **PreparedImageExportRequest.cs**, **TextureExportOperation.cs**,
and **en-US.json**. **ArchiveDisplayedImageExportTests.cs** covers retained pixels,
duplicate paths, original bytes, cancellation and failed publication.

**66 focused portable tests pass.** Full portable build: 547 aggregate warnings,
zero errors. Windows first build: 214 warnings/zero errors; two new cleanup-path
diagnostics were fixed without suppression. Final incremental Full Windows build:
**zero warnings/errors**. Actual Files GUI: **four checks pass**, including later
GIF frame, authored DDS mip, damaged-frame recovery and live-language status.
All three PNGs equal the retained Textures exports byte for byte. Screenshots were
reviewed; an initial black capture is retained, not interpreted as a proved
compositor defect. [Files receipt](../AweMultitool/docs/validation/awe-files-displayed-image-export-20261007.json).

Canonical Shared **c72d882d** lowers excessive default ambient light and supplies a
directional key in **NativeScenePresenter.cs**; explicitly unlit materials bypass
it. AWE tests the identical one-file change as immutable **9bfc195d**, on its prior
working **527e3533**. No consumer-submodule source was edited.
Actual Recovery pointer picking identifies a rasterized triangle and retains the
selected occurrence through wireframe mode. The first cube fixture had reversed
source winding; its inspection evidence remains valid, but its flat ambient-only
appearance cannot establish lighting. The corrected fixture and final visual
assessment are in the [lighting receipt](docs/validation/native-preview-lighting-20261007.json).

Correction to the preceding review: earlier check2 image01 is black, but images02
and03 show the UI/cube and image04 shows Canvas. The earlier whole-client-black
summary was too broad. Original failures and captures remain intact.
[Recovery receipt](../AweMultitool/docs/validation/awe-recovered-shape-preview-20261007.json).
[Current GUI screenshots](docs/awe-visual-review-20260930.html#files-displayed-image).

Shared **b5ac32c6** still integrates Bethesda **09183f66** unchanged: **156 Core +
52 Media** focused passes, Full builds zero errors. The 15 broader parent-matching
failures remain open; S2/S3/S4 writer follow-ups remain separately owned.
[S1 receipt](docs/validation/exact-rest-integration-20261007.json).

All owned runs are terminal and GUIs closed normally. Next: continue independent
AWE workflow work and improve the compact Recovery preview layout; native material
fidelity, full animation and wider adoption/release gates remain open. No unchanged
full animation retry. Accepted Shared gitlink **703e34e6** is unchanged; working
**9bfc195d** is clean. Peer source, branches, BMT pins, mixed docs/locks/license
deletion and the entire M1-M6/TB1-TB6 program remain preserved. No backups, payload
copies, public pushes or releases.

**Parallel audio, OMT thumbnails and native playback delivery (October 7).**

AWE **c07393d** adds explicit `audio --include-encoded`, sharing the native Audio
pane's candidate policy and existing export operation. Original bytes, suffixes,
relative paths and WAVE/OMT defaults remain; unknown codec/duration/loops stay
explicit. Full portable build: **0 warnings/errors; 37 focused tests pass**.
The first 36/37 run found a test-only slash normalization mismatch, corrected
without changing its exact output assertion.
[Audio CLI receipt](../AweMultitool/docs/validation/audio-encoded-cli-20261007.json).

AWE **00e5b9e** replaces the whole encoded-leaf allocation in
**Core/Formats/Canvas/OmtThumbnailProducer.cs** with Shared's immutable snapshot;
**OmtTextureSource.cs** supplies a retained exact-range cursor. Hashing and streamed
decoding share that snapshot, with the same recipe, binary key and limits.
Full portable build: **0 warnings/errors; 76 focused tests pass**. An eligible
8 MiB leaf allocated 107,736 caller-thread bytes on miss and 119,968 on hit;
old cache entries and exact pixels are preserved. Temporary disk copying replaces
the managed payload buffer; no throughput or whole-process allocation claim.
Public `ReadPayload` and uncached behavior remain. Receipt checkpoint **63fc13a**.
[OMT receipt](../AweMultitool/docs/validation/omt-thumbnail-streaming-20261007.json).

Shared **527e3533** preserves the current **StructuredDetailsRowView.cs** mount
across a delayed `Unloaded` notification and repeated identical row context.
Explicit clearing, real departure and changed sources still retire content.
The native dialogue gallery passes **18 checks**, including metadata insertion
and removal, localization, reference navigation, cancellation and ownership.
The probe's link selector now excludes pooled inactive templates using actual
container/item/row identity; its target and retirement assertions remain.
**PlaybackTimelinePresentation.cs** contains bounded opt-in lifecycle diagnostics.

The combined actual AWE Windows build passes **759 warnings/0 errors**. Runtime11
passes **seven actual interaction checks**: readiness, two hover/scroll cycles,
keyboard seek, native thumb drag, playing while scrolling, and pane departure
stop/reset plus hover after return. At 0:07, waveform, thumb tooltip and native
elapsed/total time agree. Screenshot reviewed; owned windows closed normally.
[Native receipt](docs/validation/native-details-retention-20261007.json),
[actual AWE screenshot](TestOutput/awe-seek-hint-20261007/timestamp-scroll4/after-native-drag.png).

Correction to earlier hover reports: `SetCursorPos` moved the cursor but those
runs recorded no native pointer-enter/exit notifications; a first visible tooltip
could have come from keyboard focus. The same app payload passes with `SendInput`
and the measured native Thumb center (11 enter/open/exit sequences). No speculative
reattachment or handled-events runtime change was made. Prior failed receipts remain.
This is focused native acceptance, not completed AWE migration or release readiness.

All owned runtime edits are committed and checks are terminal. Accepted gitlink
**703e34e6** remains; clean working candidate is **527e3533**. No animation retry.
Continue the remaining AWE workflow/adoption checklist without repeating these
checks absent a relevant change. Bethesda's S1 offer **09183f66** is now integrated as recorded above; its branch,
other pins and peer dirt are preserved.
Earlier setup **0292c1d/b6be827**, bounded thumbnails **7a8ad5d**, canvas recovery
**2e2d85a** and Scenes metadata **71c089c** remain delivered. All six milestones,
TB1-TB6 and broad platform/publish/quality gates stay active and incomplete.
No backups, extra checkout/payload copies or publication.

**Archive export consolidation delivered; media candidate withdrawn (October 7).**
AWE 5009761 removes the duplicate per-item export result and recovery handling.
Files GUI and CLI now compose the same Shared RecoverableOperation while retaining
partial success, original failures, cancellation, output paths and CLI conventions.
All 41 focused tests pass after a fixture-local serialization repair; the initial
40/41 failure remains recorded. Full portable build: 547 warnings, zero errors.
The final restored Windows build passes with 759 warnings, zero errors. Counts
include recompiled dependencies; these are not warning-free or release gates.
Actual Files GUI export interaction was not rerun in this slice.
[Archive receipt](../AweMultitool/docs/validation/archive-shared-results-20261007.json).

Shared fc279753 and 28fde720 attempted to retire the waveform timestamp on scroll.
Live checks did not accept either candidate: one could not open the thumb hint,
and the final run timed out waiting for stock media controls. Cause is not proven.
Both changes were withdrawn in 94699c7c; PlaybackTimelinePresentation is restored
to its 4cb4d234 contents. The original tooltip issue remains open. Both owned
candidate GUIs closed normally; no GUI acceptance is claimed for the restored build.
[Withdrawal receipt](docs/validation/awe-timeline-candidate-withdrawal-20261007.json).

The proposed Granny coefficient-cell refinement was measured before implementation.
All three recorded domains fail its eligibility gate and independently contain
4,097 complement values versus the unchanged 256 cap. No runtime change, relaxed
bound, repeated conversion or animation acceptance resulted. This avenue is closed.
[Diagnostic](docs/validation/granny2-coefficient-cell-eligibility-20261007.json).

AWE implementation 5009761 and receipt 15f5e9c are committed; accepted Shared pin
703e34e6 remains unchanged, with clean working submodule 4cb4d234. Current runtime
edits are complete or withdrawn. Next media work must diagnose native mount/template
lifecycle before another tooltip change; continue independent applicable AWE workflows
alongside bounded animation work. All owned builds/tests/GUIs are terminal.
Peer source, locks, license deletion and BMT S1 remain preserved. All six milestones,
TB1-TB6, broader consumer parity and release acceptance remain open.

**Independent dialogue and test-quality delivery (October 7).**
AWE 947c461/42f01cb shows admitted voice status, raw resolver reasons, exact
table/row identity and every candidate in the existing Shared native details.
Missing and ambiguous voices remain unplayable; original fields and selection
survive language changes, and row/source replacement retires old evidence.
Both final Full builds pass with zero warnings/errors. 195 focused tests
pass; 5 existing explicit private-oracle cases remain unrun. Native
dialogue assertions pass on the final Windows payload. Screenshots are reviewed;
an English transport hint overlaps the Details header and needs focused follow-up.
Fourteen previous warnings, scoped trace JSON serialization, fixture metadata and a stale
thumbnail fixture were repaired without weakening assertions or global policy.
Initial failures remain recorded. The owned GUI closed normally.
[Receipt](../AweMultitool/docs/validation/awe-dialogue-evidence-20261007.json),
[native details](TestOutput/awe-dialogue-evidence-20261007/check3/01-matched-evidence.png),
[pseudo-localization](TestOutput/awe-dialogue-evidence-20261007/check3/02-pseudo-evidence.png).
M5 domain presentation and M6 quality advance independently of animation. No
Shared runtime change or accepted pin adoption; accepted 703e34e6 / working 4cb4d234.
Full animation, broader consumer/corpus and release gates remain open. BMT S1,
peer source/locks/licenses and all six milestones/TB1-TB6 remain preserved.


**Gen4 object lookup and Files admission delivered (October 7).**
AWE `dc41b91` adds every parsed object to a searchable, sortable native table,
including nonspatial objects and duplicate names. Activations use the existing
shared map inspection/history owner and original source/domain/ordinal identity.
AWE `02f360e` checks at most 512 same-open input bytes before temporary preview
materialization, preserving forward-only archives, media fallback and full checks.
Full final portable build: 14 existing warnings, zero errors; 108 tests pass,
zero skips. Windows Full: zero warnings/errors. Actual Gen4 GUI checks pass
keyboard/native activation, original duplicate properties, sorting, history,
markers, pseudo-language retention and source replacement. Test AWE closed normally.
Initial harness and fixture-serializer failures remain recorded; no failing test
was removed. The tiny synthetic grid remains pixel-identical across the screenshots.
[Receipt](../AweMultitool/docs/validation/awe-gen4-objects-preview-admission-20261007.json),
[native Objects view](TestOutput/awe-gen4-objects-20261007/objects-english-selected.png),
[pseudo-localization](TestOutput/awe-gen4-objects-20261007/check3/objects-pseudo-selected.png).
These are M3 bounded-source and M4/M5 domain-inspection increments. Broader consumer,
animation, corpus and release gates remain open. No Shared runtime change or pin
adoption; accepted `703e34e6`, working `4cb4d234`. All owned work is committed and
test processes are terminal; peer source/locks/licenses and BMT S1 remain preserved.

AWE 17488dac1b269a59a5af63ccbca99a3a60e5c2df adds paused native preview for recovered WAVE rows in
the independent Recovery pane. Original retained scan ranges use the same bounded
stream preparation as Audio, then Shared NativeMediaSession/NativeMediaPreview,
Windows-first decoding and waveform. No whole-payload array or source-path reopen.
Selection/source replacement drains player work before temporary inputs and scan
handles retire; canvas channel/zoom behavior remains retained.

Full portable build: 16 unchanged warnings, zero errors, 204.63 seconds.
Focused tests: 42 passed, zero failed/skipped, 2.608 JUnit seconds (11.854 wall).
Windows Full build: zero warnings/errors, 198.57 seconds. Actual GUI evidence
combines two runs with identical source/DLL hashes: paused native waveform,
manual-play clock advancement to 242.9 ms, departure/return reset, original scan
exclusive reopen, temporary-file deletion and restored volume; then fresh WAVE
to Canvas selection, audio retirement and actual canvas pixels. Screenshots
reviewed. The first run's missing-collapsed-peer assertion and cleanup failure are
retained. Its process later disappeared with unknown exit cause; no normal-first-
exit claim. Only the fresh runtime has recorded normal closure. This is focused
combined evidence, not a passing uninterrupted run or broad lifecycle acceptance.
[WAVE receipt](../AweMultitool/docs/validation/awe-recovery-wave-preview-20261007.json), [prior partial run](TestOutput/awe-recovery-wave-20261007/check3/result.json),
[fresh transition](TestOutput/awe-recovery-wave-20261007/transition1/result.json).

AWE 0320185693230c40cd2a3eda77b219ff5c145af0 completes explicit current texture frame/mip PNG export
through the existing prepared-pixel operation; legacy selected/checked base-image
defaults remain. Seven authored files: TexturesTab.xaml/.xaml.cs/.Export.cs,
TextureExportRequest.cs, TextureExportOperation.cs, en-US.json and operation tests.
Portable Full 0 warnings/0 errors; 35
focused tests pass with no skips. Windows Full 0/0.
Actual GUI passes four retained cases: GIF/APNG later blue versus base red, DDS
mip1 versus base dimensions/preview-center pixels, and reserved-DEFLATE frame2 retaining
the valid red frame1 capture. Screenshot review and normal owned closure recorded.
The first three cases and [focused DEFLATE continuation](TestOutput/awe-displayed-texture-export-20261007/check3/result.json) are combined; the original failed check and incorrect red-fixture assumption remain retained.
[Receipt](../AweMultitool/docs/validation/awe-displayed-texture-export-20261007.json), [GUI](TestOutput/awe-displayed-texture-export-20261007/check2/result.json). This is authored RGBA export,
not a channel-filtered screenshot, broad corpus/race or release acceptance.

AWE ecd2215f417812c99315211637dceaea7cf44d65 adds optional CLI canvas --frame/--mip through the same
single-handle loose preparation, invariant suffix and shared PNG publisher.
CanvasCommand.cs, TexturePreviewPreparation.cs, TextureExportOperation.cs,
CanvasCommandExportTests.cs and README are committed. Final portable and Windows
Full builds pass; 56 focused tests pass/0 skip. Actual production CLI GIF/DDS
outputs match the preceding GUI PNGs byte-for-byte; malformed numeric input exits1.
The initial 55/1 parser failure is fixed with its test unchanged. Windows was rebuilt,
but GUI interaction evidence stays at 0320185; no redundant GUI rerun or release claim.
[CLI receipt](../AweMultitool/docs/validation/awe-texture-subresource-cli-20261007.json).
Owned processes are terminal; no new Shared runtime change or accepted pin adoption.

Animation remains unfinished: AWE 2f328eb / Shared 4cb4d234 declines all twelve
original Reporter windows; deepest .000576944457654254 remains above .0005.
The signed-local-2 diagnostic preserves original bitwise correspondence, but
paired Y/Z defects lose; a possible sign-postprocessing estimate .000572210353
still exceeds .0005. Stop this sign-retention avenue. No production edit or full
conversion retry follows from it. [Signed diagnostic](TestOutput/near-zero-position-20261007/signed-local-2/probe.json),
[original consumer receipt](../AweMultitool/docs/validation/native-local-defect-consumer-20261007.json).
Accepted Shared gitlink remains 703e34e6; working candidate remains 4cb4d234.

Earlier deliveries: Recovery canvas 83eda29 ([receipt](../AweMultitool/docs/validation/awe-recovery-canvas-preview-20261007.json)),
Scenes batch depth 9164756 ([receipt](../AweMultitool/docs/validation/awe-scene-batch-depth-20261006.json)),
Audio d0b040e and streamed Files thumbnails 05d9ade ([receipt](../AweMultitool/docs/validation/awe-encoded-audio-streaming-thumbnails-20261006.json)).
All M1-M6 and TB1-TB6 remain incomplete; corpus/platform/release and broader media
acceptance remain open. Keep heavy checks serial, preserve BMT S1, peer sections/
dirt and other pins. No new backup, payload copy, WSL, public push or release.

**Previous export component (October 6).**

Canonical Shared `916ea859` combines three improvements: signed native/written
skin-weight differences, a raw-amplitude quaternion point polynomial, and qualified
native source point images inside the existing destination hierarchy comparison.
Original source arithmetic, all four slots, owner/bind/output checks, finite
admission, hierarchy cuts, rounding and limits remain. Extra ancestor work is
prepaid on cache hits and misses outside numerical fallback.

Full Core and Media builds pass. Final focused tests pass125/125 and40/40;
no diagnostics occur in changed files. The initial125-case run also passed;
two test-style findings were then corrected and the final run repeated.
Source hashes, payloads, coverage, review and work bounds:
`docs/validation/granny2-point-reference-20261006.json`.
Runtime files: Core Models/Export SceneGranny2SkinPosition, SceneGranny2WorldPointImages,
new SceneGranny2SsePointImages, SceneHierarchyPointComparison, SceneSkinBindError,
SceneSkinPositionCertificate, SceneSkinPositionJoint; Media Models
ModelGltfGranny2RestPosition and ModelGltfHierarchyProgress. All are committed.

AWE `2867ff7` records candidate `916ea859`: Full portable build55 passes with563
warnings/0errors in297.81s. The actual Reporter diagnostic completes in46.2602539s,
peak108257280B, retaining all116 original Float32 times and original .0005/.1 limits.
All12 windows now reach vertex137 rather than stopping at41,111 or127, but every
whole-window verdict still declines. At the same deepest vertex137 the bound
improves from .000701905272940601 to .0005813578282861719 (about17.17%).
Receipt: `AweMultitool/docs/validation/native-point-reference-20261006.json`.
The dominant hierarchy terms remain [.0002572492,.0002163487,.0002469214].
Next inspect source/destination ancestor correlation at this measured point;
no further runtime files are claimed yet. No unchanged full export retry,
new native animated output or accepted pin adoption. Working916ea859 remains
clean and detached; accepted703e34e6 remains. All owned checks are terminal.

Previous actual consumer `e4a04620` (build54) declined all12 windows, ending at
vertex137 with .000701905272940601>.0005. Reusing its existing native point image
alone projected .000590691, still above the limit; that motivated this combined
batch. Historical receipts preserve these results and earlier attempts.

The real production static barrel remains
`AweMultitool/TestOutput/static-barrel-blend-20261006/production2/trashcan.blend`,
465932 bytes, with fresh Blender reopening and a solid render. The original has
no clips. The compatibility Reporter GLB remains498580 bytes; neither result
establishes strict native animated conversion. Actual eight-game source captures
remain in `docs/awe-eight-games-visual-review-20261006.html`.

Bethesda exact-rest S1 source and all peer pins/dirt remain untouched. Author
Shared in its canonical checkout. Full M1-M6/TB1-TB6, broader corpus, GUI,
animation and release acceptance remain open. No new backups, worktrees, payload
copies, WSL, pushes or releases. All owned checks are terminal; the full program remains active.

**Last verified runtime: qualified Granny texture selection (October 5).**

Canonical AWE `3a049ca` uses retained LCP engine texture-selection rules for the
exact nearest executable/DLL pair. Generic behavior remains for other revisions.
Preview, inspection and conversion share bounded selection and source metadata;
the appearance recipe is versioned. Shared runtime/pin remains `c11b7268`.

Final49 focused cases pass. Full incremental portable build has0 warnings/errors;
Windows build has3 existing WIN2D0001 warnings/zero errors. This is not full-repository
warning clearance. Four fresh native captures match all previous corrected PNGs,
including the solid barrel and original Reporter idle samples at0 and0.5seconds.
See `docs/awe-visual-review-20260930.html#material-selection` and
`docs/validation/awe-gr2-material-selection-20261005.json`.

The broader110-case run has98 passes,9 failures and3 explicitly filtered corpus
cases. The new serialization failure is fixed and rechecked above. Eight older
appearance cases failed because legacy validation/helper-node expectations
conflicted with retained native rigs and one fixture lacked its original frame
and full duration. Follow-up static passes and two animation gaps are recorded above.
This historical failing run is retained; it is not replaced by an assumed pass.

GUI visual acceptance remains OPEN. Ordinary AWE no-model startup/Settings and
unchanged NMT Settings also yield black window captures while responding to UIA.
Display affinity/cloaking and desktop/session checks found no confirmed cause.
The no-model isolation step is done; do not repeat unchanged screenshot loops or
treat offscreen renders as GUI proof. Source-game shading and R1/R2 animated
conversion remain unfinished; no new engine execution/disassembly was performed.

AWE is committed and clean; all owned checks are terminal. Other consumer pins,
peer dirt and Bethesda's unvalidated snapshot5 remain untouched. Full M1-M6,
TB1-TB6, clean recursive/platform/release and quality acceptance remain open.

**Previous checkpoint: conversion-purpose dumps integrated; same-read snapshots pending (October 5).**

Canonical Shared merged the four-path component `39cbf5c2` at `4effb51e`.
Model dumps retain their Inspection/Metadata defaults and can explicitly request
Conversion through the same admitted read lifetime. No second pipeline was added.

The submitted source and binaries match 31 focused plus 59 neighboring passing
cases. Full validation has 757 existing warnings, zero errors and no new warning
identities after accounting for moved lines. No identical build or test rerun
was performed. Earlier prelaunch refusals executed no cases and remain recorded.
See `docs/validation/conversion-dump-integration-20261005.json`.

Consumer pins remain unchanged. Separate reads retain per-open source IDs, so the
five-path same-read package snapshot is still separately granted, unvalidated work.
BMT adoption, 45-level/L8/source6 and saved-file/retail gates remain open.
Foundation retains R1/R2/reusable preparation and AWE adoption.

**Previous checkpoint: composition metadata deduplication integrated (October 5).**

Canonical Shared merged the three-path component `87cbb010` at `1531b5d3`.
Carrier version 2 records each source document once by object reference while
retaining every placement, selected scene and resource range. Existing limits
remain unchanged; malformed UTF-16 exact retention remains unqualified.

Checked source and binaries match 34 focused plus 60 neighboring passing cases.
The Full build has 757 warnings and zero errors; the fixture-only rebuild has
314 existing test-project warnings and zero errors. Earlier fixture failures
remain recorded. No identical build or test execution was repeated.
See `docs/validation/composition-metadata-integration-20261005.json`.

Consumer pins remain unchanged. BMT's actual 45-level oracle and L8 checks need
deliberate adoption; the failed source6 aggregate is not closed by Shared tests.
Conversion-purpose dumps and same-read source snapshots are separately granted
work, still awaiting implementation validation and integration. Foundation retains
R1/R2/reusable preparation and AWE adoption; full program acceptance remains open.

**Previous checkpoint: HALF DDS source view and EXR encoder integrated (October 5).**

Canonical Shared merged the four DDS-view additions from `e9a03e80` at `cd2718b9`,
after the finite HALF encoder at `2b62c8ba`. The view borrows original/header/pixel
slices, preserves raw declarations and HALF words, and requires explicit source
identity. It does not assume the encoder's finite-only policy or own input lifetime.

Verified DDS evidence covers 2,213 source files and exact retained/current binaries:
75 focused plus 170 neighboring cases pass, with no skips/failures. The Full build
has 697 existing warnings and zero errors. The initial incomplete namespace-filter
run stays excluded. No identical build or test rerun was performed.
See `docs/validation/half-dds-integration-20261005.json`.

The encoder's earlier four actual calls, 34 native launches and 15 fault controls
qualify only its synthetic fixture path. Those receipts, including producer-output
replacement during review, remain in `docs/validation/half-encoder-integration-20261005.json`.
They do not establish a new adapter's source-bound conversion or material fidelity.

AWE remains `0dfacc3` / Shared `5cf29f32`; Foundation moved no consumer pins.
BMT adapters, typed provenance, descriptor agreement, resource lifetime, actual
consumer adoption, retail/material/layout coverage and full T4/T5 remain open.
Foundation retains R1/R2/reusable preparation. Owned checks are terminal; existing
uncommitted work remains preserved.

**Previous checkpoint: Blender image component integrated (October 5).**

Canonical Shared merged nine image/fixture paths from `acf279c7` at `078c9fd1`.
Admission checks DDS/EXR headers and explicitly supplied HALF fallbacks; the
importer rejects invalid native dimensions or RGBA buffer length before packing.
Original source bytes and provenance remain retained, and SNORM stays unsupported.

Verified peer evidence covers 1,877 source-file hashes, managed payloads and
1,537 executed module passes with 35 explicit exclusions. The explicit producer
and saved-file regression each pass separately. All 34 Blender 5.1.1 launches
have matching observations/saved-file hashes: two synthetic HALF fixtures preserve
original numerical values and signed zero; two SNORM fixtures refuse; all 15
fault controls are detected. No identical build or Blender rerun was made.
Full3 has 103 runtime plus 117 test warnings; the producer-only Full4 repair has
112 test warnings and zero errors. These are not clean analyzer results.
See `docs/validation/blender-image-integration-20261005.json`.

AWE remains `0dfacc3` with Shared `5cf29f32`; no consumer pin moved. Foundation
retains R1/R2/reusable preparation and AWE adoption. Production fallback generation,
other surfaces/layouts, retail/material sampling and full T4/T5 remain open.
Buffer bounds apply after Blender loads the image, not to peak decoder allocation.
All Foundation checks are terminal; existing uncommitted work remains preserved.

**Previous checkpoint: GLB All eligibility integrated (October 5).**

Canonical Shared merged the five granted paths from peer `7273e7d6` at
`75588088`. Layer choices may share a node when its own mesh cannot draw;
drawable mesh/child-edge conflicts and morph/rigid refusals remain intact.
Verified peer evidence covers 1,777 source-file hashes, producer/consumer binaries,
and 152 distinct passing cases (96 layer/rigid, 56 cleanup), with no skips/failures.
The matching Full Release build records 697 existing warnings and zero errors.
Merged runtime/test/build inputs equal the tested peer; no identical rerun was made.
See `docs/validation/glb-all-layer-integration-20261005.json`.

AWE remains `0dfacc3` with Shared `5cf29f32`; no application pin moved.
At that checkpoint Bethesda owned the pending image component. Foundation retains
R1/R2/reusable preparation and AWE adoption. General shared-root instances,
production export parity and the full program remain open. All Foundation checks
are terminal. Existing dirty source, notices, locks and peer documentation remain.

**Previous checkpoint: Blender source carrier integrated (October 5).**

Shared merged the 19 granted carrier and test paths at `3b2a38f6`, then corrected
source-dump-only readback summary reporting at `0edb62da`. Original immutable
ModelDocument values and package bytes now survive saved Blender files through
versioned, bounded Text records; native geometry limitations remain explicit.
At merge, the Blender dependency graph matches the peer-tested source. Verified
records show 1,446 passing module cases with 34 explicit exclusions, plus a
separate Blender 5.1 save/reopen case with 23 corruptions and four literal controls.
Full build warnings remain 103/112, with zero errors. The summary-only correction
passes four local argument-parser/helper checks; no identical build or Blender
rerun was performed. See `docs/validation/blender-carrier-integration-20261005.json`
and `docs/blender-source-carriers.md` for source hashes, bounds and limitations.

At that carrier checkpoint, application pins remained unchanged and the separate
All eligibility component and rigid-skin test repair had not yet been merged. Foundation retains R1/R2/reusable preparation and AWE adoption. Retail
coverage, native rendering, reader completeness, peak memory and broad saved-file
acceptance remain open. All Foundation checks are terminal, with no new backup,
checkout, payload copy, WSL invocation or publication. The previously blocked
engine-trace evidence step below remains unresolved.

**Previous checkpoint: GLB bundle integrated (October 5).**

Canonical Shared merged Bethesda's committed GLB bundle `570b8665` at
`65d1fd37`. The merge's runtime, test and build inputs match Bethesda's Full
payload, whose 55 cleanup and 51 incoming cases passed; only documentation
differs. Uncommitted Blender carrier work was excluded. The separate
`623669f8` guard turns extreme duplicate-joint Float32 overflow into the existing
unsupported result instead of constructing a nonfinite conversion bound.
Its locked Full Release build passes with 697 warnings and zero errors;
43 focused geometry cases pass without skips, including the new regression.
Build output was partially captured and is labeled accordingly; the complete
test result and exact source/payload hashes are retained. See
`docs/validation/glb-bundle-integration-20261005.json` and the scoped review
`docs/complexity/gltf-duplicate-joint-overflow.json`.

All Foundation build/test runs are terminal. No application pin moved.
Bethesda has the additional determinism and two Python fixture test grants
recorded in the mailbox. Foundation retains R1/R2 and reusable preparation.
Next is the original engine's draw-state/material policy for AWE, then deliberate
consumer adoption and visual checks. Native preparation, animation, Blender
readback and the remaining M1-M6/TB1-TB6 acceptance remain open.

The follow-up draw-state evidence artifact remains outstanding: automatic
approval review rejected a combined executable reread/disassembly/report-writing
command before execution, reporting only "blocked by policy." It was not retried
or reproduced through another tool. Earlier material lookup evidence is retained;
new draw-state observations have no saved trace artifact or adapter implementation.
This does not affect the independently completed GLB build/test results.

**Previous checkpoint: original AWE material fields retained and inspected (October 5).**

AWE `0dfacc3268ff75796de3b509af3c6f480cb89e0c` retains original Granny material
`Maps` and `ExtendedData` through the existing inspection/native-state pipeline.
Ordered declarations, scalar bits, section/schema identities, shared references
and cycles survive. Bounded traversal treats only recognized texture descriptors
as explicit payload boundaries; an unrelated custom property named Texture remains
inspectable. Pending material graphs now count against the existing text budget.
The Shared pin remains `5cf29f32`; canonical AWE is clean and current.

The locked Full portable application/test build passes with 16 existing test
warnings, zero errors and no changed-file findings. All 37 selected tests pass,
including ten new graph cases. The actual original barrel succeeds through
`mesh dump`, exposing 54 material-graph objects. Its retained fields include
`Two-sided = 0`, `Shader Name = Blinn`, `Opacity = 1`, and bitmap
`PreMultAlpha = 1`; diffuse and opacity map entries share the same source object.
These authored fields are not yet verified game render-state instructions.
No rendered material defaults or conversion semantics changed in this increment.

Read-only disassembly of the exact local LCP executable and Granny DLL now
confirms its material lookup requests type 2. The DLL's table maps this to
`color`, `Diffuse Color`, and `BaseColor`; opacity/transparency are separate
type-5 usages. Its descendant selection also differs from AWE's current generic
lookup. The authoring fields are not read by these inspected routines, which
does not establish that the entire engine ignores them. Exact binary hashes,
addresses and bounded instruction spans are in
`docs/validation/awe-granny-material-engine-20261005.json`.

Next: follow the prepared texture entries from engine caller `0x444389` into
D3D8 draw/state submission, then qualify an adapter policy and regression fixtures
before changing culling, opacity, premultiplication, shading or lookup precedence.
Complete animated conversion and
native preparation remain open. Foundation retains R1/R2 and reusable preparation;
Bethesda owns the coordinated Blender carrier/readback work, now including its
three explicitly approved image-retention files. No peer source or pin moved.

Evidence: `docs/validation/granny2-material-graph-20261005.json`; AWE's scoped
callable review is `docs/complexity/granny2-material-graph.json`. Build receipts
identify their actual pre-commit HEAD and working source; those tested bytes were
committed unchanged. This pass is portable inspection acceptance, not new GUI,
animation, engine, platform or release parity. All owned runs are terminal;
existing output directories were reused, without backups, WSL or publication.

**Previous checkpoint: barrel transparency repair built and visually checked (October 5).**

The owner caught rear barrel geometry showing through its opaque front. Shared
`6a234ad3` added complementary opaque-depth and soft-blend passes, but its actual
capture remained speckled despite four passing uniform-color GPU cases.
`5cf29f32` also preserves fully opaque vertex regions through perspective
interpolation using a nonnegative witness. Other vertex alpha, including tiny
positive values, remains interpolated normally. The model, normals, triangles,
texture and exported GLB bytes are unchanged.

AWE `da74e94c` pins Shared `5cf29f32` in its main implementation checkout. Its
locked Full Windows Release build passes with 761 warnings and zero errors;
this is not a clean analyzer result. Test-only `358eff1d` retains all original
uniform cases and allows two float32 ULP at one for interpolated color. The
final Full test build has 42 warnings and zero errors; all nine WARP pixel cases
pass without skips. Original failures and source hashes remain recorded.

Both original GR2 and saved GLB now render a solid barrel without the rear band
or speckles. The PNGs have SHA-256
`9292AB7F58C4F10F2817A2BB102370CBFB73A6D9D382554BBB1A05258318F5DC`.
[Before/after and animation preview](docs/awe-visual-review-20260930.html#barrel-depth)
are actual native captures; [the receipt](docs/validation/native-blend-depth-20261005.json)
records source/payload hashes and limits. The four-second Reporter video still
uses the previous payload and an explicitly unverified diagnostic GLB.

Remaining rendering work: recover original-game material alpha/depth/cull rules
instead of relying on soft texture alpha. The low-level GR2 reader already
supports typed variants; material inspection currently drops those fields.
Retain bounded material/Maps/ExtendedData before mapping semantics. General
ordering between overlapping soft fragments, broader MSAA/material/lifecycle
coverage and original-game pixel parity remain open. Include an affected real
fixture capture when changing rendering; command success or matching source
and export images alone do not establish correctness.

Preceding conversion-bound checkpoint: `39107d5b` / cleanup `13f5f8fe` implements
bounded native ancestor point contraction. Full Core/Blender checks pass 69/55
selected cases (124 distinct), retaining 197/314 and 103/112 warning baselines
after the one introduced style finding was corrected. Original domain checks,
source values and limits remain intact. Reporter production still exhausts
1,048,576 work items at attempt 12/revision 462; no complete export or new
tiny-window improvement passed. Numerical work is checkpointed, not completed.

All owned builds, GPU tests and captures are terminal. Artifacts reuse the
existing TestOutput folder; 96 intermediate animation PNGs were removed after
MP4 verification. No backups, checkouts, payload copies or WSL invocation.
Peer changes and BMT bundle `8ca8c5e2` are preserved. The exact 16-callable
renderer review and preceding 54-callable bound review are in docs/complexity.
All M1-M6 and TB1-TB6 remain active and incomplete.
**Previous checkpoint: Claude Code, October 3 afternoon, `c4be4a85`.**

Read the [afternoon follow-up](docs/foundation-handoff-2026-10-02.md#follow-up-october-3-afternoon).
All code is committed; no build, test, diagnostic or Blender process is running.

The game's unit scale is unverifiable from game evidence, so choosing a unit is an
owner decision. The installed official Blender 5.1.1 computes matrix-inverse
reciprocals by packet division, and `95841bf8` uses that narrower schedule only
while a write-time lease pins the executable with the measured hash. With exact
singleton arithmetic and the shared-coefficient modifier contraction, the original
Reporter Blender export passes the 2-second window that refused at 2.925 mm, then
stops when the 1,048,576-item persistent work allowance runs out during later
bisection. Whether more work would finish the clip is unknown; measuring work per
window, charging proofs only where needed, or raising the allowance is an owner
decision. GLB is unchanged at 0.544 mm. Neither format has a saved output.

The evidence build passed 240 focused cases at the 103/112 warning baselines. Two
Blender test failures predate this work. AWE remains at `886c49f`, Shared pin
`535f8b87`. All M1-M6 and TB1-TB6 remain incomplete. No backups, checkouts,
payload copies or build trees. [Retention policy](docs/storage-retention.md).

**Completed: shared native timeline caption correction.** Canonical runtime
`d3954a9a` rounds reconstructed ticks before whole-second formatting. Its source
matches BMT's corrected Windows28 input. Full isolated WinUI compilation passes
with 104 existing warnings, zero errors and no changed-file diagnostics; this is
separate from BMT's retained actual playback/seek evidence. No AWE/BMT pin moved.
[Evidence and scoped review](docs/native-timeline-caption-precision.md).

**Completed: native Granny 2 GLB clip conversion.** Shared `d3ea9ec8`, runtime
correction `89fbfa70`, integrates rest and complete original animation clips with
bounded geometry comparisons and native-key refinement. Final factor owners and
version-3 source metadata retain controls, clocks, palettes and independent
original/prepared/final identities. Failure or cancellation preserves existing output.

Full isolated builds retain 197/313 Core and 201/254 Media warnings, zero errors
and no new findings. All **104 Core cases pass**. The broad Media run passed
136/141; five fixture/obsolete-expectation failures were corrected at `f6d95bf1`,
whose 15 affected cases pass against unchanged runtime. Test-only `25d05c88`
clears the remaining analyzer warning; all four candidate-plan cases pass.
Thus 141 distinct Media cases have passing evidence across the recorded runs,
not a second full-suite run. The broad run took 6m02s; about 115 MiB test working
set was observed. Throughput and private-corpus acceptance remain open.
[Implementation and next work](docs/granny2-playback-extent.md) and
[exact attempts and payloads](docs/validation/granny2-complete-clips-20261001.json).

Next: complete independent Blender hierarchy/armature, skin and whole-clip
conversion using the checked candidate and metadata components above. GLB output
is not its input. AWE runtime `b3613aa`, docs `c63e7e7`, pin `056372df`
remain unchanged. No new consumer/GUI/render/release acceptance. Checks terminal,
component claim released; all M1-M6/TB1-TB6 and remaining callable reviews stay open.

Storage: existing build trees reused; logs compressed after decoded-hash checks.
The first attempt's captured compiler excerpts are explicitly incomplete. Five
execution folders total 131,027 bytes; no owned fixture directories remain.
No payload copies, new checkouts or backups. Older storage cleanup remains
unresolved; the blocked removal was not retried. Peer source/staging/pins preserved.

**Cleanup:** the owner reiterated end-of-run cleanup. Four obsolete ignored
ControlGallery bin/obj directories total 502,443,718 bytes; guarded removal was
rejected by automatic approval review with only "blocked by policy" supplied.
Zero bytes removed; no alternate deletion route attempted. The compact
[record](docs/validation/obsolete-gallery-output-cleanup-20261001.json) lists the
candidates. Retain source, private fixtures and current reproductions; routine
full backups and payload copies remain suspended.

**Completed: Granny 2 local, world and palette matrix ranges.** Shared `7c230948`
extends the frame ranges through the qualified native dispatch, x87 reductions
and separately stored SSE operations. Full isolated Core/tests builds pass with
197/313 existing warnings, zero errors or changed-file findings; all 109
focused cases pass without skips. Test-only `18cd4c07` clears one introduced
S3358 while retaining the verified runtime and unchanged expectations.
Retained original DLL matrix/palette captures
match singleton bits; sampled local poses with varying parents remain enclosed.

The ranges enclose successful finite evaluations, not complete source-domain,
hierarchy, vertex/normal or destination conversion proofs. Animated GLB and
Blender admission is unchanged. AWE runtime `b3613aa`, docs `c63e7e7`, pin
`056372df` remain unchanged. No new GUI/render or release acceptance.
[Receipt](docs/validation/granny2-transform-bounds-20261001.json) and
[scoped callable review](docs/complexity/granny2-transform-bounds.json).
Owned runs are terminal; matrix component claim released.

**Completed: Granny 2 curve and local-pose ranges.** Shared runtime `81388284`
preserves native PC24/PC53 operations, original selectors, sign alignment,
explicit stores and both pose-normalization branches. Immutable frame ranges
retain channel-presence flags and distinguish present empty tracks from rest.
Full Core compilation retains 197 warnings and no errors. Test correction
`9c45afe1` removes two introduced constant-array warnings; the Full test build
retains 313 warnings, zero errors and no changed-file findings. All 357 focused
cases pass without skips, including captured native bits and interval containment.
The second run retains the verified runtime; overlapping counts are not additive.

These ranges enclose successful source evaluations. Whole-interval definedness,
source clocks, parent/palette arithmetic, deformation and destination error
still require implementation before animated export admission changes. No new
consumer pin, native process, GUI, visual capture or release result is claimed.
AWE runtime remains `b3613aa`, docs `c63e7e7`, exact Shared pin `056372df`.
[Receipt and limits](docs/validation/granny2-source-bounds-20261001.json) and
[scoped callable review](docs/complexity/granny2-source-bounds.json).
All owned runs are terminal; this component claim is released.

**Completed: explicit rigid palette binding and AWE adoption.** Shared
`334cb538` / `ab58e878` / `056372df` select the exact skin/joint composite for
identity-local rigid nodes before descendants are composed. Composition,
presentation, generated dumps and export carriers preserve the declaration.
AWE `b3613aa` deliberately adopts pin `056372df`, maps original rigid bone
bindings and invalidates its appearance cache with the v6 profile.

Full isolated checks pass 85 Core, 67 Media, 55 Blender-admission and 154 AWE
cases without failures or skips. AWE's complete locked portable dependency graph
builds with 552 dependency warnings and zero application warnings; its tests
retain sixteen warnings. All builds have zero errors, and source/payload
correspondence is recorded. The initial Core harness failure and 4 GiB admission
timeout remain historical attempts; every owned run is terminal.

Static GLB conversion retains exact original palette bindings in version-two
source metadata and checks the candidate's position/normal bounds. Animated raw
Granny 2 and Blender conversion remain explicitly unsupported rather than
discarding clips. Original Box09 CPU matrix bits independently test the binding;
original GPU point/normal arithmetic and pixel parity remain unqualified. No
Windows rebuild, GUI launch or new visual capture is included in this increment.
[Exact receipts and limitations](docs/validation/rigid-skin-binding-20261001.json)
and [scoped callable review](docs/complexity/rigid-skin-binding.json).
Peer source/pins and unrelated working changes remain preserved.

**Previously completed: original Granny 2 placement binding.**
AWE code `f02e3d2` retains the `029b4167` runtime and exact Shared pin `0478fea3`.
Independent model/group placements no longer cause ordinary native sampling to
refuse; matching group controller flags are preserved even with no bound tracks.
Unsupported root-motion modes remain explicit. Full portable app compilation has
zero warnings/errors; Full test compilation has sixteen existing warnings and
zero errors. All 153 focused cases pass without skips. Historical harness, test
compile and obsolete-expectation failures remain recorded; the later production
source differs from the built runtime only by a verified comment change.

Six original-DLL placement cases agree bitwise, corroborated by static control
analysis. The next rigid-attachment step now has eight original native maps and
192 copied vertices, with source/FPU/canary checks preserved. This is matrix/buffer
input evidence, not GPU/pixel parity or finished rigid integration. See
[implementation and limits](../AweMultitool/docs/granny2-native-placement-binding.md),
[exact receipts](docs/validation/granny2-native-placement-binding-20261001.json) and
[scoped callable review](../AweMultitool/docs/complexity/granny2-placement-binding.json).
All owned runs are terminal; Shared runtime/API and peer source/pins are unchanged.

**Previously completed: static Granny 2 conversion adopted and rendered in AWE.**
AWE runtime `ec771637` pins canonical Shared `0478fea3`. The original LCP
trashcan declares zero clips; the actual `mesh convert` command now exports it
and the rebuilt native renderer captures its saved GLB. The corpus check retains
240 vertices, 324 triangles, UVs, embedded texture, source metadata and bounded
positions. No clips were removed, and no original-game pixel parity is claimed.

Source selection metadata distinguishes default/explicit bind pose, own and
external clips, unknown declarations and unselected original clip ordinals.
Shared preserves bounded reader warnings through terminal text results without
changing compact JSON fields. The first real CLI run exposed reflection-only
bone/clip serialization; the correction reuses Shared's generated contracts and
tests now match the application's reflection-disabled setting.

Full Core checks pass 46 cases. Locked AWE portable compilation has zero warnings
or errors; tests have sixteen existing warnings, zero errors and 130 passes with
no skips. Windows compilation and actual native offscreen capture pass. Existing
warnings and historical failures are retained in the
[exact source/payload record](docs/validation/awe-static-granny2-adoption-20261001.json).
[View the rendered output](docs/awe-visual-review-20260930.html#static-granny2).

**Next implementation:** establish whole-domain arithmetic admission and authored-duration mapping,
connect the native hierarchy/deformation ranges through the actual model adapters,
and finish independent animated GLB and Blender conversion with all clips and
explicit position/direction loss bounds. Native rigid attachments and ordinary
parent nodes need their actual composition policies. Other controller modes,
original rigid GPU fidelity, interactive GUI, remaining platforms and every
M1-M6/TB1-TB6 gate remain open.

All owned checks are terminal; this component claim is released. BMT's private
playback diagnostics, peer edits and pins remain untouched. No new backup,
checkout or public publication. Scoped reviews cover only changed callables:
[Shared](docs/complexity/model-source-diagnostics.json) and
[AWE](../AweMultitool/docs/complexity/granny2-source-selection.json).

**Previously checked: Granny 2 source frames integrated in Shared.**
Runtime `612a5ede`, test correction `49444333`, and Media cleanup `914ad884`
retain original translation/quaternion/full scale-shear channels through the
actual pose evaluator. Rest, omitted tracks, present partial/empty tracks,
parent dispatch, source remapping, cancellation and bounded double-buffer
publication remain distinct. Native layers currently admit one full-weight
transform contribution per node; unsupported blending is explicitly refused.

Full Core/tests pass all 420 focused cases (41 new), with 197/313 warnings and
zero errors. The new Core S1244 warning is an intentional exact-one admission
check, documented below; the other 196 Core warnings remain. Media passes 33
cases after removing three new nested-conditional findings (201/254 warnings).
Blender passes 53 cases (109/112 warnings). GLB and Blender independently refuse
unimplemented raw-source conversion before writing; this is boundary protection,
not completion of their Granny 2 export paths.

Granny2TypedPipelineNative03 matches all 756 original local poses (42 bound
bones, nine noncycling sample times, two explicit precisions), including all
12,852 flag/component lanes. The actual evaluator also matches 1,512 local/root
matrices and all 24,192 lanes. These are disconnected-root checks, not original
parented skeleton or skinning parity. Inputs and payload hashes are unchanged.
The earlier 150-channel capture retains eight unbound source tracks separately.

At that checkpoint, the parented hierarchy, skinning, AWE raw adoption and
independent GLB/Blender conversion were outstanding. AWE was clean `12d58cc` /
exact pin `8ecc8b7c`; the current source above supersedes that state. No GUI/render, consumer migration, full
clip/export, benchmark or release completion is claimed. All owned checks are
terminal. [Receipts](docs/validation/granny2-pose-integration-20261001.json)
and [scoped source review](docs/complexity/granny2-pose-integration.json).

**Source-matrix refinement built and tested.** Runtime `aa5c3c2f` plus the
scoped exact-Float32 comparison exception `6646f2bc` compiles at `b844acc0`.
HierarchyNormalizedMatrixMedia04 passes Full isolated Media/test builds with
201/254 existing warnings, zero errors, and no changed-file diagnostics. All
126 selected cases pass, including all 15 new cases; no failures or skips.
Source and retained dependency hashes remain unchanged. Earlier attempts01–03
are historical memory-admission failures, with attempt02 compiling the earlier
runtime before test admission expired. The runner now records explicit stages;
its optional exact-input resume path remains unexecuted.

ReporterWindowCostsNormalizedMatrix01 compares the same nine complete-geometry
domains using the new Media payload, retained Core `ae1999dd` and AWE reader
`9f12960`. Four domains improve; held results and the broad first partition remain
unchanged. Recorded-refusal rigid maximum improves from 0.0004010777541051729 to
0.000340403938632389; skin maximum improves from 0.0006158927663675999 to
0.0005475282260861129, still above unchanged 0.0005. The maximum is node 84 / vertex 215,
confirmed by the follow-up production traversal, not historical vertex 155. No full writer rerun, complete clip,
saved readback, general speedup or AWE consumer adoption is claimed.

ReporterCurrentMaximumTermsNormalizedMatrix01 reproduces the complete maximum
at node 84 / mesh 0 / primitive 0 / vertex 215, sole unchanged unit influence on
palette joint 38 / source node 80. The selected hierarchy-plus-palette-plus-point
path reproduces every published axis exactly. Hierarchy contributions are
[0.000240576374, 0.000260777104, 0.000159044662]; palette and point costs are
recorded separately. Even illustrative removal of point arithmetic leaves
about 0.0005076677991, so point-only work cannot close this case.
ReporterCurrentHierarchyTermsNormalizedMatrix03 exactly reconstructs the
26-node hierarchy and all retained local coefficients. Selected cuts are
X depth 8/node 76, Y depth 0/node 80, Z depth 14/node 46. Y is dominated by node 80's
translation lane 13, 0.0002288818360796086. The selected X prefix is primarily
hand/finger arithmetic; the selected Z prefix is primarily upper-arm/clavicle
conversion. Full-traversal rankings do not decompose discarded matrix tails.
Historical trace01/02 adapter failures are preserved: array argument packing,
then PowerShell Decimal `0d` versus Double exact-zero comparison. Both are fixed;
trace03 completes with unchanged payloads and consumer state. All jobs terminal.

**Retained Granny 2 quaternion sampling implemented and checked.** Runtime
`0dbc4fec` preserves original controls, open boundaries, sign rules and explicit
PC24/PC53 operation precision. It reuses the stored quadratic coefficient
sequence with GR1 while retaining separate knot/normalization policies. Full
Core compilation has 196 existing warnings and zero errors/new findings. All
764 retained native local-curve samples match bitwise: 360 Reporter samples in
each precision plus 44 synthetic boundary/arithmetic cases. The regression run
passes 251 cases and skips one existing explicit fixture. Test-only `fb82ab43`
removes the sole new CA1861 finding; its Full compile has 313 existing warnings
and zero errors, and Tests04 passes all 40 affected cases using unchanged Core.
Earlier invalid-filter, wrapper-return-capture and admission failures remain
recorded, without redundant recompilation after a successful build.

Completed original-DLL comparisons quantify the earlier resampling mismatch:
prepared keys reach a maximum quaternion-component difference of
0.0016395524144172668, versus 1.1920928955078125e-7 for direct original-curve
evaluation. These are local-curve observations, not full mesh error. The game's
D3D8 flags support PC24 configuration; a live game-thread precision capture is
not claimed. Native probes explicitly selected and restored their mode.

The original controlled-pose probe now completes eighteen poses across all
42 bones, with 756 verified single full-weight contributions. Among 702 matching
nonempty rotations, eighteen reverse sign and fifty change further after
diagnostic sign alignment (maximum 5.960464477539063e-8). Original flags include
3, 1 and 7, which select different matrix paths. These are original-DLL results,
not managed controller, world or deformer parity. Runtime `3602aa21` adds
SceneGranny2PoseMath.NormalizeAccumulatedRotation and the shared precision-aware
square root. Twenty original-DLL before/after fixtures cover both branches,
threshold neighbors and signed zeros. Full Core/tests compile with 196/313
existing warnings and zero errors/new findings; all 82 focused cases pass,
including 26 new pose cases, with no skips. The built finalizer reproduces all
702 comparable controlled rotations after diagnostic sign alignment. This
does not implement the sign choice itself.

Follow-up 51da6c0c/824a18ae now implements native sign selection; its current
verification and remaining matrix/controller work are summarized above. Generic
TRS normalizes again, and GrannySrt selects GR1 world composition; neither is a
valid substitute. Earlier 3602aa21 normalization evidence remains historical.
No application pins, full-export repetitions or tolerance changes.
See [exact native evidence and pending work](docs/validation/lcp-native-runtime-20261001.json),
[39-callable review](docs/complexity/granny2-quaternion-sampling.json) and
[sampling findings](docs/granny-numeric-curves.md#retained-granny-2-quaternion-implementation--october-1).
The previous LocalMerge reflection
adapter uses superseded private signatures and must not be repointed unchanged.
The last full export still canceled at 120 seconds near 4.47e-8 of four seconds.

The completed increment changed ModelGltfNormalizedRotationMatrixImages.cs,
ModelGltfHierarchyRotationImages.cs, ModelGltfHierarchyTrsImages.cs,
ModelGltfHierarchyTrsLocals.cs and ModelGltfNormalizedRotationMatrixImageTests.cs.
Its runtime claim is released. [Evidence](docs/validation/hierarchy-normalized-matrix-images-20261001.json)
and [31-callable source review](docs/complexity/hierarchy-normalized-matrix-images.json)
separate implementation, execution and consumer acceptance.

Current checked payloads and exact build receipts:

- Core: `7f75d1d8`, receipt `Granny2SkinMatrixCore01`.
  `Slfx77.Multitool.Core.dll` SHA256 `377BD786D9E045367CACB2900C48443A930C1269D983407804DA0E2A050911E7`.
  `Slfx77.Multitool.Core.Tests.dll` SHA256 `0263940DCDDE404F8E209F0C24CB1CF7167BC5FD3D00DA2F973B5FD88740E63D`.
- Media: `914ad884`, receipt `Granny2PoseMedia02`.
  `Slfx77.Multitool.Media.dll` SHA256 `BECF7EA7F1147F0EF4888D7FF9B6E7FD38A51E27487CCFE15661CF1EB4BBA64B`.
  `Slfx77.Multitool.Media.Tests.dll` SHA256 `ABE09D157D5C77ED22D37386BEF93FF7D6A94F82030CD10AD7C41509C7AC55EB`.
- Blender: `49444333`, receipt `Granny2PoseBlender01`.
  `Slfx77.Multitool.Media.Blender.dll` SHA256 `644064824B65758F609A99109EE00D0BAFECE82DF80990E87D0705F482DEB284`.
  `Slfx77.Multitool.Media.Blender.Tests.dll` SHA256 `40F774E5A76A70E2DC210BCE54CA0BAFE926DD36C4CF3B8B03931524C86F52FC`.

Canonical Core now uses 7f75d1d8. The listed Media/Blender focused receipts
precede that Core change; AWE separately rebuilt its complete portable
dependency graph at exact pin 7f75d1d8 in AweGranny2Source01.
Prior numeric/matrix and hierarchy receipts remain historical evidence for their
recorded payloads; do not run their old binary guards against these new assemblies.

Earlier weighted correlation `f8f1009e` passed 94 cases; test-only `ac3137e8`
passed 14 and removed its two findings. It markedly tightened broad domains,
but left the same tiny-window refusal. Keep that evidence in
[weighted validation](docs/validation/hierarchy-weighted-correlation-20261001.json)
and the full numerical history in [Granny conversion](docs/granny-numeric-curves.md).

AWE is clean `d10b787`, runtime `d10b787`, exact Shared pin `7f75d1d8`.
Portable runtime SHA256 `ECD5FDF950BF15552E1B39B45A2FB9B98A2FE9C5A40CC1A1C37FC0D84A279790`;
receipts `AweGranny2Source01`, `Source02` and `Source03` record the complete
adoption and analyzer follow-up. The appearance failures remain acceptance gaps.
Peer source/staging, backups and publication remain unchanged. BMT's
NativeMediaTimeline correction is now integrated in canonical Shared as recorded
above; its private consumer source and pin remain peer-owned.

The [cross-application adoption map](docs/architecture/cross-application-adoption-map-20260930.md)
records concrete Shared components, application adapters, preserved candidate
work, checkpoint differences and ordered NMT/BMT/OTV adoption slices. NMT/OTV's
nine representative files retain their snapshot hashes; their dirty trees and
staging remain preserved. Independent browser/media adoption does not depend on
this unfinished numerical writer increment. AWE remains the active consumer;
all six milestones and TB1-TB6 remain incomplete.

Continue the existing program after compaction; do not re-answer old feedback.
Provide occasional actual visual evidence tied to its build. Latest actual
captures remain [AWE visual review](docs/awe-visual-review-20260930.html).

Current AWE runtime `9f12960`, records `12d58cc`, adopts fingerprinted text streaming with scoped Shared pin
`8ecc8b7c`. The earlier instance runtime is `9e3bfc2a`, test cleanup `38609b6`,
docs `1c13cbd`, verified at pin `527ee4ad`. The main application checkout is clean.
Canonical Shared `07ebd04a`
owns bounded model reads; the current increment replaces imported GLB mesh sums
with existing Shared scene traversal. Different node placements count separately,
roots shared by declared scenes deduplicate, and unplaced source meshes remain
retained without inflating the count. Four new focused tests preserve source
identity, byte hashes and both original-GLB output cache paths. Changed files:
`ModelPreviewPreparation.cs`, `ModelPreviewInstanceCountTests.cs`; the application
record is `docs/shared-model-instance-counts.md`, with three callable reviews.

`ModelInstancesPortable01` passes the Full portable application build: zero
warnings/errors; its following memory-gated test attempt remains historical.
`ModelInstancesTests02` passes all 19 cases. Test-only `38609b6` removes three
new CA1861 constant-array warnings; `ModelInstancesTests03` passes the same 19
cases, no skips, with 16 existing test warnings. Dependency hashes stay unchanged.
`ModelInstancesWindows01` passes Full Windows Release with zero warnings/errors.
Actual `ModelInstancesGui01` shows 96 triangles for eight placements across seven
stored meshes (old sum 84). Two placements of the same green mesh pick distinct
node/occurrence identities; Back restores the first. Normal closure exits zero,
with no retained graphics leases, owner-release failures or dropped trace events.
The [new actual screenshots](docs/awe-visual-review-20260930.html#model-instances)
cover synthetic instance counting and inspection, not new private-game fidelity.

Earlier bounded-input evidence remains: 55 Shared and 121 AWE cases pass;
`0f63985` corrects two oversized-field cases now passing in the above rerun.
Measured allocation falls about 80% seekable / 60% forward-only, with exact bytes,
hashes and ownership retained. [Component record](docs/shared-bounded-input.md).
Normal compiler admission stays 4 GiB. The actual GUI check is terminal; do not
repeat the unchanged completed component checks. No owner-memory question remains needed.

**Current text-streaming increment:** canonical `5c9ac390` / diagnostic cleanup
`2c36dde5` streams fingerprinted text with fixed 64 KiB raw reads. It preserves
ordinary transcript framing, BOM/replacement semantics and captured file extents,
without retaining a full raw array beside the decoded string. Source-identical
pin `8ecc8b7c` is adopted in AWE `9f12960`. `StreamedTextPortable02` passes all
129 focused cases (201 existing Media / 254 test warnings, no new findings).
`StreamedTextAllocation01` reduces measured allocation about 19.1%, from
21,025,224 to 16,995,432–17,002,336 bytes for 4 MiB + 1 input, preserving exact
text and independently framed hashes. This is allocation, not RSS/time evidence.
`StreamedTextAwePortable01` passes Full Media/app/test compilation (201/0/16
existing warnings); its initial invalid runner filter is corrected without
rebuilding in `StreamedTextAweTests01`: all 132 ASE cases pass, zero skips.
`StreamedTextAweWindows01` passes Full Windows Release with zero warnings/errors.
`StreamedTextAweCapture01` passes native ASE capture, with every pixel identical
to the retained 480x320 baseline. All processes are terminal, normal admission
retained. The single recorded numerical point now passes as recorded above;
do not repeat unchanged input/GUI checks. Broader rendering,
release and all six milestone/TB1-TB6 acceptance gaps remain explicit.

Numerical component: Core `b477c7fb` / order-only `90b82f92` passes 118 cases.
Canonical Core90 remains unchanged, SHA-256 `2192B008DDB2958ABE5D378C1DBEC973335F0D1DA1DEA682F087FB0FB657CAC5`.
Canonical Media has been refreshed by `StreamedTextPortable02` at `2c36dde5`,
SHA-256 `C8D9E245A6FC6FF2CFDF61FD28579DC65352D548E6BEDB60B310BCC2BF19DE72`.
Compared with a59, only SourceFileRead, SourceReadFingerprint and new
SourceTextReadStream differ; numerical writer source is unchanged. The old
Media02 script's one-file/prior-hash guards are obsolete: do not rerun it.
Attribution03 now records the unchanged baseline; Attribution04 confirms the
Standard hierarchy, and Attribution05 passes the same point after normalization
refinement. The complete writer attempt remains canceled before publication.
Metadata-only review of the retained e0de Windows reader finds matching reader/fixture
hashes but WindowsAppSDK and WinRT module initializers. It was not executed as a
portable substitute, and no hosting workaround or new native probe was attempted.
Do not repeat capped traces, lower the 0.0005 bound, or claim complete clips,
Blender readback or writer adoption. [Numerical record](docs/granny-numeric-curves.md).

A bounded live source review confirms Models ASE/OMT/Granny already feed Shared
scenes directly; the historical unlit-only pilot is not the main-path gate.
Skinned authored-front winding remains an explicit synthetic restriction, not a
newly demonstrated AWE game-content blocker. Do not restart completed extraction.
All owned build/test/probe processes are terminal. Continue AWE before NMT;
all six milestones/TB1-TB6 and release gates remain active. No new checkout,
bulk backup, native Granny probe or public publication. Preserve peer source,
index/mailbox/pins and unrelated lock/license edits.

**Completed increment: BMT-derived frame-slot rendering and AWE adoption.**
Implementation and scoped consumer checks are complete; the component claim is
released. Continue the remaining AWE native viewer and actor/portrait work before
NMT; all six milestones, TB1-TB6 and broader acceptance remain open.
Shared runtime `360bd475`, wait policy and native overlap probe `9e8aff2c`,
sample compatibility `965026f1`, and submission diagnostics/fixture repairs `3fb93288`.
Two allocator slots, immediate submission fences, exact pose/selection-bank reads,
and unchanged target/snapshot reuse are implemented. Full retirement still covers
presentation queued after a frame signal. BMT adapter `a7e03df9` / `f317eae1`
pins `9e8aff2c`; its existing unlimited wait policy is explicit.

Locked Full portable compilation passes; all nine focused native recorder cases
pass without skips. Full Windows Gallery compilation and the complete transmission,
multisample and recording suites now pass at `3fb93288`, with normal retirement
and process closure. The 27 new overlap checks and seven captures preserve exact
serial pixels. The earlier budget-fixture failure is corrected by comparing actual
frame submissions, separately from retirement-only signals; its receipt is retained.
Isolated BMT portable compilation and all 36 focused cases pass without skips.
BMT Windows `BmtFrameRecorderWindows01` passes (846 warnings, zero errors).
All BMT frame-recorder checks are terminal.
AWE portable `NativeFrameRecorderAwePortable01` passes (561 warnings, zero errors)
and `NativeFrameRecorderAweTests01` passes all 53 affected cases without skips.
Sample-only `965026f1` preserves its single-descriptor preparation policy.
The first BMT build was deliberately stopped for the wait-policy correction;
no runtime failure is claimed.

After the independent review build and dump-corpus worker ended, all eight BMT
component paths and pin `9e8aff2c` were mirrored into the main checkout for review.
The hunk merge preserves its independent GpuDevice12 sample-count changes, outer
index/staged diff and three local Blender test edits; no running binary was changed.
The whole dirty main checkout is not the tested isolated payload. Receipt:
`BmtFrameRecorderCanonicalMirror01`. BMT component records `3ea47b11` are also
mirrored into main. Canonical AWE adoption is committed as `e54e771` / `3fb93288`;
its combined Windows build and native captures use `b846d9fe`.
`NativeFrameRecorderGrannyAweGui01` now passes at that source (210 warnings, zero
errors). `NativeFrameRecorderAweCapture01` passes all five native capture commands
and six comparisons against independent static poses, with exact pixel equality.
All checks and capture processes are terminal. See
[the component record](docs/native-frame-recording.md) for source boundaries.

Granny 1 quadratic scale/shear is implemented in AWE runtime `4c7a4c1`:
GrnAnimation, GrnModelBuilder, matrix contract comments and focused
GrnScaleShear/GrnQuadratic tests. Local runtime measurements under
`TestOutput/Granny1Abi20260929` cover two/three/four controls, repeated and
nonzero-start knots, and the authored knot span as terminal interval. The adapter
reuses Shared's existing quadratic evaluator, retaining raw signed matrices and
explicit rejection of unqualified higher degrees or invalid spans. Full-analysis
incremental application/test compilation passes using verified unchanged reference
payloads from the full locked portable build. The first focused run found one
frozen-reference diagnostic mismatch; test-only `b846d9fe` repairs that exact
historical lookup without changing the runtime or regenerating the baseline.
`Granny1QuadraticTests02` passes all 35 cases with explicit private fixtures enabled,
zero skips (886 ms). The public runtime's post-clip control removal/last-evaluated
pose behavior is not a universal curve-clamping rule; existing AWE playback-clock
policy remains unchanged. The combined Windows build and native GLB captures pass;
the latter do not establish private Granny-model visual parity or GUI interaction.

Use the coordinator's existing `BuildProjectReferences=false` and `--no-restore`
for subsequent fixture-only development reruns, rebuilding changed projects in
dependency order and recording reused DLL/PDB origins. A commit suffix alone can
otherwise recompile unchanged Core/Media code. This does not replace final full
locked consumer/release gates or permit reuse after dependency-input changes.

**Completed increment: BMT terrain ownership.**
Runtime `1e4e745c`, test cleanup/Windows source `40a7464e`, records `3f38003d`,
unchanged Shared pin `cb597c13`. Terrain blocks/staging delegate to Shared native
buffer ownership; cell admission, publication and retirement use the shared ledger.
Failed uploads, queue transfers and release attempts remain owned and retryable.
Older upload fences cannot release later-evicted cells. Repeated admission pressure
does not evict extra survivors or discard/blacklist completed CPU cells.

Locked portable/Windows Release pass. All 116 affected cases and eight corrected
cache cases pass without skips. Initial test-only array warnings are repaired;
remaining build warnings and actual payload identities are in the
[component record](docs/native-terrain-ownership.md). No changed-file diagnostics
or analyzer exceptions remain. The checks are component evidence, not complete
world/GUI, platform or release acceptance.

All thirteen runtime/test paths and the component record are mirrored into main
BMT, preserving its index and staged diff. The entire dirty canonical tree is not
the tested isolated payload. All checks are terminal; component claim released.
AWE remains at its verified `238c8d2` / pin `b7f27857`. Continue the BMT-derived
programmable renderer adoption in AWE; all six milestones/TB1-TB6 remain open.

**Completed increment: BMT-derived native buffer ownership and AWE adoption.**
Shared runtime `cb597c13` extracts committed buffer creation, persistent UPLOAD
mapping, DEFAULT backing, physical admission and retained release. Scene adapter
`b7f27857` uses it for geometry, indices and texture staging. BMT retains layout,
staging, pending-copy holds and eviction policy; duplicate native creation is gone.

BMT runtime `269e3928`, Windows-reference correction `a1b3a7bc`, records
`12b3dadc`, exact Shared pin `cb597c13`: locked portable/Windows builds and all
49 affected unchanged cases pass without skips. Canonical BMT component/pin and
missing project/portable-lock/distribution graph are mirrored, preserving the
owner's index, staging, analyzer settings and local Blender tests. The entire
dirty canonical checkout is not the tested payload.

AWE runtime `6696699`, records `238c8d2`, exact Shared pin `b7f27857`: locked
Full portable/Windows builds and all 53 affected cases pass. Five real native CLI
captures pass seven pixel comparisons with zero measured channel error. This is
the main checkout's production native renderer, not only a Gallery adoption.

Shared owner tests pass six cases, including WARP upload/DEFAULT/readback.
Native Gallery transmission/multisample probes pass 167/81 checks and 34/18
captures. Fixture-only `a9603f97` replaces stale private-field reflection with
existing internal accessors after cleanup; its rebuilt source-replacement/late-
cleanup probe passes 37 checks/four captures with normal retirement and closure.
The first failed fixture receipt is retained. See [native buffer ownership](docs/native-buffer-blocks.md).

Builds have zero compiler errors/analyzer exceptions; remaining warning counts,
the narrow native-pointer exception, per-buffer metadata overhead and fixture
limits are explicit in that component record. BMT uses Development plus its
existing application analyzers; its builds are not Full release gates. Gallery
and AWE use Full analysis. All checks retain four GiB free-memory admission.

Owner ReSharper cleanup `afb7128b` and tooling `b0462da6` are committed and now
adopted by these BMT/AWE pins; [cleanup records](docs/resharper-cleanup-20260929.md)
retain the earlier repairs and verification. Other consumer pins remain intact.
Checks are terminal and component claims released. Older mailbox/handoff/license
deletion edits remain separate. No new checkout, backup or publication.

**Next implementation:** continue BMT-derived renderer integration into AWE. Native/browser replacement, portraits,
world/GUI fidelity, complexity/analyzer work and platform/release gates remain.
All six milestones and TB1-TB6 stay active and incomplete.

Previous verified component:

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

See [component evidence](docs/animated-transmission-materials.md) and AWE
`docs/native-animated-transmission.md`. Canonical source is committed, checks are
terminal and this component claim is released. Other pins and peer changes remain
untouched. No backups, new checkouts or publication. Full GUI/private-corpus,
portrait, lifecycle/quality/platform/release gates remain open; continue AWE before
NMT with all six milestones and TB1-TB6 active.

Previous verified component:

**AWE retained Granny texture streaming verified — runtime `3c75f6e`, tested
source `4c3449c`, records `4a6e4d2`, unchanged Shared pin `7825bd3`.**
The production Granny1/2 preview/conversion resolver uses Shared snapshots and
first-frame image decoding. Unknown-length sibling inputs spool with bounded
memory. Original PNG and explicit inspection retention, consumed-byte identity,
alpha, precedence and admission remain. Mixed-mode reads open an occurrence once;
snapshot/sibling cleanup remains independent and retryable.

All **103 affected cases pass**, no skips, including thirteen additional cases,
bounded 16/32 MiB input allocation and registered-reader-to-GLB texture/skin
readback. Locked portable Release has 14 existing warnings; Windows GUI Release
has zero warnings/errors, with no changed-file diagnostics. Receipts
`GrannyRetainedStreamAwePortable03`, `Tests02` and `Gui01` retain exact source,
pin and payload hashes. Earlier receipts preserve test-only corrections.
No application launch or private-corpus/native visual/platform/publish claim.

Changed files: GrannyModelSourceTextures, GrannySiblingTextureSource,
LooseImageFile's existing stream entry point, focused texture/companion tests and
AWE `docs/streamed-model-textures.md`. All are committed in canonical AWE.
The component claim is released; no build or test is live. Other pins, Shared
runtime and peer edits remain unchanged. No backups or publication.

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
lifecycle/quality/release gates before NMT. Nonlinear Granny1 animation remains
research-dependent; no assumed Granny2 mapping is added. All six milestones and
TB1-TB6 remain active.

Previous verified component:

**BMT production mesh residency verified — runtime `618ece87`, corrected tests
`77d3473b`, exact Shared pin `a8617ef`.** The real world cache delegates admission,
publication and completed-release accounting to Shared. Batch, skinner and recording
pins retain exact identities; uncertain submission never publishes. Native upload
rollback owns partial ranges, staging and copy holds before fallible work. GPU-retired
entries transfer to cache cleanup without blocking the frame that returns stale pins.

Active source: ReferenceMeshCache12, CachedNifMesh12, ReferenceRenderer12,
ReferenceBatchSet/BatchMeshSnapshot, CpuMeshSkinner12/Entry, GpuCommandRecorder12,
GpuMeshResources12/CandidateRetirement/ResidencyPins, GpuGeometryArena12,
GpuGeometryUploadRetirement12 and GpuGeometryStagingRing12, plus focused tests.
All 28 changed source/test paths and the exact pin are mirrored into canonical BMT;
its index and prior staged changes are unchanged.

**Validation:** all **191 affected cases pass**, no skips, including native WARP
geometry/upload/recorder checks and the new pin/retirement regressions. Locked
portable Release passes at `618ece87`; test-only compiles at `77d3473b` clear the
new path-prefix warning while retaining the identical application DLL. Windows
Release also passes with 88 existing warnings and no changed-file diagnostics.
All checks are terminal; the component claim is released. Shared `a8617ef` passes
Core Release and 25 focused cases, no skips. Receipts `BmtMeshResidencyPortable02`/`04`, `Tests03` and `Gui02`
record exact sources and payloads. Earlier receipts retain the repaired source
assertions and analyzer warning.

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
prerequisite. BMT `docs/shared-mesh-residency-adoption.md` records this component.
AWE stays `7b42197` / `7825bd3`. Physical arena-block admission, retail-world
performance and GUI/fidelity, platform/publish and quality acceptance remain open
alongside all six milestones/TB1-TB6. No new checkout, backup generation or public
publication; peer files and other consumer pins remain preserved.

Previous completed component:

**BMT fixed reference pipelines adopted — `bfd5c059`, unchanged Shared pin
`d455164`.** The actual application factory delegates mandatory opaque/coverage,
shadow/mirror, optional game specializations, grass, eye and skin pipelines to
existing Shared dependent-root families and keyed caches. BMT retains shader
recipes, admission, fallback, aliases and timing. Complete families publish
atomically; grass replacement and runtime retirement retain failed releases.
Rollback attempts independent siblings and reports both creation and cleanup
failures.

All **135 affected cases pass**, without skips, including seven expanded
native cases for the actual one-/four-sample factories, reversed-Z shadow depth,
optional game families, lazy skin/eye reuse and grass-family replacement. Managed
rollback tests cover deduplication, sibling cleanup, retry, commit and forgetting
released owners. Locked portable/Windows Release pass with
697/88 warnings. Receipts `BmtFixedPipeline*` identify exact
source, pin and built payloads. The portable build retains the invocation-only
two-processor bound, analyzers, isolated compiler, eight GiB cap and four GiB
admission.

All ten component source/test files are synchronized into canonical BMT with
its index unchanged. Native checks are synthetic; no GUI/retail-world or injected
COM-release-failure claim. GPU retirement remains caller-owned, and unpublished
constructor/outer-owner retry gaps remain. See BMT
`docs/shared-fixed-reference-pipeline-adoption.md`.

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
AWE migration gates. Checks terminal; fixed-reference claim released. AWE remains
`7b42197` / `7825bd3`; all six milestones/TB1-TB6 remain active. Other pins,
peer edits, storage and publication remain unchanged.

Previous AWE adoption checkpoint:

**AWE rendering foundation adopted — built source `9ec200a`, Shared pin `7825bd3`.**
The canonical AWE checkout now consumes the extracted compiler, programmable
pipelines, declared passes, public recording adapter, submission retirement and
owned descriptor tables through its existing Shared SceneRenderer. Commit
`5694cf3` records the pin/solution and `9ec200a` the generated project lock edges;
no application C# repair or third-party version change was needed. The checkout
branch is `migration/foundation-pin`; this is not a claim that its `main` ref moved.

Locked portable/Windows Release builds pass with 40 existing/zero warnings.
All **138 affected portable cases pass**, without skips. Actual native captures
cover checked-in ASE placements, the Jimmy Neutron OMT door and Reporter idle
portrait; the portrait is byte-identical to the previous verified capture.
The normal WinUI window presents the exact normalized ASE document and closes
normally: source released, zero graphics leases, zero owner failures and no
dropped trace events. PID50752 exits zero and is absent. Shader/lifetime notices
are byte-identical to the pinned source in the built output; SharpGLTF resolves
from the pinned patched Release project. Receipts `RenderingFoundationAwe*`
retain exact source/pin, ten payload hashes and five notice comparisons.

The available resource-residency cache is not production world-streaming adoption.
Actual keyboard/camera/folder-to-archive replacement interaction, broader private
game fidelity, publish/platform and quality gates remain open. No active AWE
process, check or file claim remains. Peer paths and other application pins are
preserved; no backups, extra checkouts or publication. See AWE
`docs/shared-programmable-rendering-adoption.md` and the
[application workflow](docs/application-migration-workflows.md).

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
lifecycle gates. BMT's ReferenceMeshCache12 adapter remains the first production
world-cache boundary, retaining its provider/HDR/frame slots, complete retirement
proof and physical arena accounting. All six milestones and TB1-TB6 remain active.

Previous resource-cache checkpoint:

**Exact-entry resource publication integrated — Shared runtime `d3e162c`.**
Core now owns bounded reservation, candidate publication, pinned borrowing and
retryable retirement for native-resource caches. The byte and entry limits include
pending and retiring owners. An exact accepted candidate can replace the resident;
stale, abandoned and uncertain candidates cannot. Publication invokes no comparer
or disposer. Actual release retains its charge on failure and needs independent
proof covering every prior GPU use. The ordinary thumbnail LRU is unchanged.

**52 portable cases pass**, including 14 new ownership cases, with no skips; locked
Core Release retains 46 existing warnings. Windows gallery Release passes with
five existing gallery warnings emitted by the incremental build and no changed-file
diagnostics. The external sample uses real adapter-aligned constant buffers under
a two-allocation budget. Its **105 GPU checks/six captures** verify old-value
availability during replacement, retained retiring charges, pin reuse and an aborted
replacement leaving the prior red pixels byte-identical. All final cache charges
and graphics leases are zero; PID43132 exited zero. Review corrected the sample's
published-entry pointer before testing. Receipts `ResourceResidency*` identify
source and five actual GPU payload hashes. Every check retained four GiB admission;
all handles are terminal. [Contract and evidence](docs/resource-cache-publication.md).

This sample does not qualify actual BMT world-streaming adoption. No application
source/pin, peer path, backup, checkout or publication changed. Claims released.
**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
retirement/descriptor/cache foundation; BMT ReferenceMeshCache12 remains the first
production streaming adapter, retaining its provider/HDR/frame slots. Key-only
texture completions and physical arena-block accounting need adapter work. All six
milestones, TB1-TB6 and AWE/full application fidelity/release gates remain open.

Previous descriptor checkpoint:

**Owned descriptor residency integrated — Shared `6959576`, runtime `1a82883`.**
Core's bounded contiguous range leases and the native shader descriptor owner
replace raw heap construction and handle arithmetic in the actual scene texture,
material, sampler and opaque-pass tables. Exact allocation identities prevent an
old returned lease from freeing a new owner. The external shader sample uses a
real one-slot constant-buffer table, retired through the existing submission owner.

**50 portable and eight native cases pass**, no skips. Locked Core Release has
46 existing warnings; final incremental native Release has zero. Windows Release
has 31 existing warnings, no changed-file findings. A test-only cancellation
warning was fixed in `6959576`. Actual GPU results are **82 recording/four captures,
81 multisample/18 captures, and 128 transmission/26 captures**, unchanged pixel
expectations and zero final leases. PID19240/57564/35516 exited zero; all handles
are terminal. Receipts `DescriptorResidency*` retain exact source and five GPU
payload hashes, with unchanged four GiB admission. [Contract and evidence](docs/descriptor-residency.md).

No application source or pins changed. Peer paths and existing WORKING-STATE
formatting remain preserved; no backups, checkouts or publication. Claims released.
**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
retiring byte admission, with BMT ReferenceMeshCache12 as the real streaming
consumer. Keep its provider/HDR/frame slots and prior-use retirement proof;
Shared whole-scene replacement is not streaming-cache adoption. All six milestones,
TB1-TB6, actual application adoption and game-world acceptance remain open.

Previous submission publication checkpoint:

**Submission publication integrated — Shared `c6309fa`, runtime `9855609`.**
Core's existing retirement owner now supplies bounded, reference-deduplicated
submission participants with explicit submitted, definitely abandoned and uncertain
outcomes. Shared's device dispatches actual Execute facts before Present; later
callback, presentation or signal failures cannot rewrite a known submission.
The production texture graph now publishes readiness through that callback,
replacing manual post-Present acknowledgment. Staging still requires completion
proof. Callback errors stay visible and independent resources still retire.

**47 portable cases pass**, including 21 new cases; locked Core Release retains
46 existing warnings. Final Windows Release retains 31 existing warnings, with
no changed-file findings. Actual GPU suites pass **79 recording checks/four
captures** and **81 multisample/inspection checks/18 captures**, retaining existing
pixels, staging retirement and zero final leases. Processes 35572/7832 exit zero
and are absent. All checks use the unchanged four GiB default and are terminal.
The first Windows build's stale pipeline-probe call and analyzer finding are
fixed; the first portable filter ran 38 cases, with the nine disposal cases then
run separately. Exact source/payload receipts: `SubmissionOutcome*` under the
existing evidence root. [Contract and evidence](docs/submission-publication.md).

No application source or pin changed. Peer paths and unrelated WORKING-STATE
formatting remain preserved; no backups, checkouts or publication. Claims released.
**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
and residency, then deliberate BMT adapter adoption with its provider/HDR/frame
slots retained. This increment supplies actual Shared texture integration, not a
complete world cache or game-world acceptance. All six milestones/TB1-TB6 remain open.

Previous submission retirement checkpoint:

**Submission resource retirement integrated — Shared `c960c25`, runtime `88f81fa`.**
Core now owns bounded recording/submission/fence retirement bookkeeping, extracted
from BMT donor `8108af41`. Shared's existing Direct3D12Device supplies its actual
execute, signal, completion and abandonment facts. The scoped public
`RetireAfterFrame` API transfers application resources; the production scene
renderer transfers its one-shot texture staging before recording copies. Unknown
submission and failed cleanup retain ownership. Queue cadence, sources, textures,
descriptors and peak admission budgets remain; no frame-count retirement guess.

Locked portable Release and **26 focused cases** pass, without skips. Core build
has 46 existing warnings, no changed-file findings. Final Windows Release has 31
existing warnings including rebuilt dependencies, no changed-file findings. The
first Windows build's repeated nullable probe warning is fixed in c960c25, whose
other change only describes peak budget behavior; tested runtime is unchanged.
Actual public recording passes **66 checks/four captures**; production multisample
passes **81 checks/18 captures**, and transmission **128 checks/26 captures**.
The filtered-texture fixture retains staging after submission and releases
**131,072 aligned upload bytes** at fence 4: resident texture allocation falls
from 262,144 to 131,072 bytes, with a byte-identical later frame. These are retained
native allocation costs, not process working-set measurements. Deliberate cleanup
failure preserves GPU proof and ownership until a later retry; cancellation after
transfer releases definitely unsubmitted resources without advancing a fence.

PIDs2044/53988/28864 exit zero and are absent; all leases retire and all check
handles are terminal. Receipts `SubmissionRetirementCoreBuild01`, `CoreTests01`,
`GalleryBuild01/02`, `RecordingGpu01`, `MultisampleGpu01` and `TransmissionGpu01`
retain exact source/five payload hashes under the existing evidence root. Every
run uses unchanged four GiB admission. [Contract and limits](docs/submission-resource-retirement.md).
No BMT/AWE source or pins, peer paths, backup, checkout or publication changed;
unrelated WORKING-STATE formatting remains unstaged. Resource-retirement claims released.

**Next:** Actual VID1 return/replay regression: Shared **72292476** routes departure reset through its decoded seek coordinator; all **16 native probe checks** pass, Full gallery **921/0**. NMT working pin is deliberately **72292476** and its Windows build is running before real stock-Play acceptance. Changed runtime: NativeMediaPreview.cs, NativeMediaSession.cs; probe: DecodedMediaProbeWindow.cs. Shared **c3e794fe** repairs stale clearcoat test coverage (**18 pass**, Full test build **407/0**). Existing warnings and remaining scanner/export/native/fidelity/quality/platform/release gates remain open. Full M1-M6/TB1-TB6 remains active; no routine backups, payload copies, WSL or publication.
then deliberate application adapter adoption while retaining its existing
provider, HDR and frame slots. This increment is the reusable retirement primitive
and actual Shared scene adoption; it does not finish world streaming, consumer
migration, platform/release acceptance or any entire milestone. All six milestones
and TB1-TB6 remain active.

Previous public recording checkpoint:

**Public native recording integrated — Shared `013e96e` (runtime `5525228`).**
`Direct3D12RenderContext` now lets an application renderer prepare resources and
record its own shaders on Shared's stock native device/surface/fence owners.
Scoped contexts and device-wide guards reject reentry and premature ownership
changes. The existing SceneRenderer uses the same adapter for live/offscreen
drawing. A separate sample assembly demonstrates custom b7/space2 bindings with
no friend access; no replacement viewport or game material ABI was introduced.

Locked Windows Release passes with 31 existing warnings, no changed-file
diagnostics. The external renderer passes **53 GPU checks/four captures**, including
literal pixels, resize, cancellation, callback failure, sibling recovery and
ownership guards. An aborted red frame leaves the previous green pixels identical
and publishes no fence or presentation. Production transmission passes **128
checks/26 captures** and multisample/inspection **76 checks/17 captures**, with
unchanged assertions. All graphics leases retire; PIDs22832/42452/47988 exit zero
and are absent. No separate application or session-managed disposal acceptance
is claimed. [Contract, evidence and limits](docs/native-programmable-recording.md).

Receipts `PublicRecordingRestore01/02`, `GalleryBuild01/02/03`, `Gpu01`,
`TransmissionGpu01` and `MultisampleGpu01` retain the source and actual payloads.
First two Windows builds failed sample PRI tool discovery; the pinned BuildTools
reference repairs it without changing package versions. Restore02 waited for
memory then passed. All checks used unchanged four GiB admission and are terminal.
No consumer source/pin, peer path, backup, checkout or publication changed.
Unrelated existing WORKING-STATE formatting remains unstaged. Adapter claims released.

**Next implementation:** extract BMT's submission-scoped resource retirement,
first releasing Shared's texture upload staging after actual GPU completion.
Preserve definite-abort versus uncertain-submission ownership, retryable failed
release, and BMT's existing provider/HDR/frame-slot policy. World residency,
application adoption and all six milestones/TB1-TB6 remain outstanding.

Previous transmission checkpoint:

**Sharp transmission sample repair verified — `d5cc13b` (runtime `8d0110c`).**
Canonical Shared now retains a bounded original-sample opaque copy alongside its
resolved roughness mips. Only transmissive four-sample draws use sample-frequency
shading. Combined adapter-aligned allocations are admitted before replacement;
the default snapshot cap is 256 MiB, explicit caller budgets remain, and thumbnail
recipe v7 invalidates old pixels. No ordinary material or inspection clock changed.

**73 focused cases pass without skips** at 8d0110c. Native Release has 26 existing
warnings; final Windows gallery Release has 31 including rebuilt dependencies,
with no changed-file diagnostics. Actual transmission passes **128 checks and 26
captures**; the original failing full-glass comparison now has zero differing
pixels. New overlap coverage preserves fixed opaque backing. Adapter allocations
are 262,144 + 4,194,304 bytes: resolved-only refusal leaves fence 36 unchanged;
the exact 4,456,448-byte sum renders identical output. The existing multisample/
inspection suite passes **76 checks and 17 captures**. PID29876 and PID22540
exit zero and are absent, all leases retire, and eight transmission sources are
acquired/released exactly once. The first gallery build's ambiguous enum was
qualified in d5cc13b; portable-tested source is otherwise unchanged.

Receipts: `SharpTransmissionNativeBuild01`, `NativeTests01`, `GalleryBuild01/02`,
`Gpu01` and `MultisampleGpu01`, under the existing archive-waveform evidence root.
All checks retain default four GiB admission and are terminal; GPU receipts retain
four actual payload hashes. No application source/pin, peer path, backup, extra
checkout or publication changed. The repair claim is released. Unrelated existing
WORKING-STATE table formatting remains unstaged alongside the three peer paths.
[Implementation and evidence](docs/native-surface-transmission.md).

**Next implementation:** a guarded public recording adapter to Shared's stock
Direct3D12 device/surface/fence owners, adopting the existing SceneRenderer and an
external BYOS renderer without friendship. NativeViewport and its public provider/
renderer contracts already exist, and BMT already uses them with its own graphics
provider; no replacement host is needed. Preserve its HDR/frame-slot/streaming
policies during subsequent donor adoption. World residency, actual application
adoption, all six milestones and TB1-TB6 remain outstanding.

Previous pass checkpoint (the transmission defect below is now repaired):

**Declared native passes implemented — `67b03cb`; transmission acceptance remains open.** Canonical `Shaders/ShaderPass*` supplies
caller-ordered dependencies, exact subresource transitions, UAV ordering, native
binding admission and mandatory success-only caller rebinding. The real
`SceneOpaqueSnapshot` copy/mip path and `SceneRenderer` now use it. BMT donor
`8108af41` supplied the resource/binding/abort requirements; no BMT source or pin
changed. Focused tests cover dependent compute readback, repeated mip copies,
immutable declarations, alias/device/lifetime rejection and cancellation.
Locked native and Windows gallery builds pass (26 and five existing warnings,
no changed-file diagnostics). **44 focused cases pass, no skips**; multisample
GPU verification passes **76 checks/17 captures**. The broader transmission probe
is **111/113**, with one actual pixel mismatch and the aggregate assertion failing.
At (128,112), three glass-covered samples replace their original red/blue backing
with resolved purple; the remaining blue sample produces RGB165/0/207 instead of
188/0/188. The probe, shader and frame-target code are unchanged from `c2feab5`;
`14ad606` introduced four-sample execution. Source analysis and the exact sample
math attribute this to the earlier resolved-snapshot approximation, not the pass
transition changes. No previous payload was rebuilt to claim a separate baseline
run. Roughness and lifetime checks pass; this is not a full transmission pass.

Next repair: retain a budgeted multisample opaque snapshot and use matching
samples for sharp transmission while keeping resolved mips for roughness.
Do not relax the existing assertion or replace fixed snapshot behavior with
current-destination blending across overlapping sheets. Then continue public
native-host access, world residency and BMT application adoption. Existing device,
queue, source and fence ownership remains. [Contract/evidence](docs/shader-pass-execution.md).
Receipts: `DeclaredPassNativeBuild01`, `NativeTests01`, `GalleryBuild01`,
`TransmissionGpu01` and `MultisampleGpu01`. Both GPU processes exited and released
all leases; all checks are terminal. No consumer pin, peer source, backup or
publication changed. The pass-file claim is released; the program stays active.

**Programmable pipeline ownership verified — Shared `67ca4fe`.** Canonical
changes are `WinUI.Direct3D12.Shaders/ShaderPipelineResources.cs`, that project's
references/locks, `Scenes/ScenePipelineResources.cs`, two native test files and
the shader component document. The default renderer now delegates root/PSO
ownership to a bounded caller-defined graphics/compute owner. Full root layouts,
stages, formats and state pass through; BMT's fixed game ABI stays in its adapter.
**55 focused cases pass, no skips**, including custom b7/space2 graphics, pixel-free
depth pipelines, u3/space5 compute dispatch/readback, cancellation and ownership.
Locked native Release retains 26 existing warnings; Windows gallery Release
retains five, with no changed-file diagnostics. The actual default renderer passes
**76 checks and 17 captures**, with zero retained leases and PID37024 exited/absent.
Gallery/GPU evidence is `c033f70`; `67ca4fe` changes only the integer-target test's
blend state. The first 50/55 run identified Vortice's Opaque preset enabling
One/Zero blending, invalid for R32_UInt; explicit disabled blending repairs the
fixture without changing production or assertions. Receipts: `ProgrammablePipeline*`.

[Construction contract and adoption](docs/shader-infrastructure.md) retain BMT's
device/fence ownership, layouts, shader routes, formats and diagnostics. BMT
source/pins and peer paths are untouched; file claims are released and checks
terminal. Next: extract BMT pass binding/restoration and scheduling, followed by
resource/world residency and actual BMT rendering-path adoption. This advances
construction/ownership and does not complete the BYOS or application migration gate.

**SA-K4 implemented and verified — Shared `303ce00`.** Oversized GLB fidelity
carriers automatically summarize identical morph declarations within exact
mesh/primitive domains. Inclusive sparse ranges retain every target; known error
observations use their maximum and remain separate from unknown observations.
Outcomes, descriptions and accepted bounds cannot merge across differences.
Every original target is validated first. Full operation/CLI reports and small
embedded carriers remain unchanged; the four MiB cap and atomic refusal remain.
Changed files: `Media/Models/ModelGltfCarriers`, new `ModelGltfFidelitySummary`
and `ModelGltfFidelityGroup`, and one focused test file.

Locked portable Release passes with 108 existing warnings and no changed-file
diagnostics; **80 focused cases pass, no skips**, including serialized
19-primitive/70-target output. The initial analyzer warning was fixed; the first
test filter was rejected before execution and its corrected invocation passes.
Receipts: `FidelitySummaryMediaBuild01/02`, `FidelitySummaryMediaTests01/02`.
[Schema and adoption](docs/glb-fidelity-summary.md). BMT owns its application pin
and retail Redguard cover-row update; no consumer source or pin changed. File
claims are released and all checks are terminal. AWE migration and the BMT-first
BYOS extraction below remain the active program; this does not complete them.

**SA-K3 implemented and verified — Shared `77e1f8a`, runtime `73a1fbb`.** GLB
selection omits and reports vector/scalar morph tracks for directly declared,
unselected exclusive members. Selected motion, clip indices, original clock
windows and source data remain intact; a held endpoint prevents shorter playback
when an omitted alternative had the longest track. Other suppression refusals
remain. Changed files are `Media/Models/ModelGltfExclusiveMorph*`, layer/draw
planning, animation admission/lowering/carriers, property animation emission and
two focused test files. **346 cases pass, no skips**; Release builds pass with
108 existing warnings and no changed-file diagnostics. The initial test-helper
typing error and three cubic test-oracle failures are recorded with their fixes;
asserted motion/tolerances and runtime code were not weakened. Receipts:
`ExclusiveMorphMediaBuild02/03`, `ExclusiveMorphMediaTests02`.
[Component details](docs/glb-exclusive-morph-selection.md). BMT owns its Shadowkey
reader switch, pin and retail-corpus checks; no application source or pin changed.
The SA-K3 file claim is released.

**Shared shader extraction verified: `77e1f8a` (runtime `724a319`, test repair `dcb7bad`).**
BMT's compiler/include ownership and exact BMTDXBC1 pack codec now live in the
optional `WinUI.Direct3D12.Shaders` net10.0 project. Applications can supply root
sources and canonical nested includes without WinUI or application singletons.
The existing default scene compiler delegates to it with unchanged flags.
Explicit UTF-8 bytes preserve that scene adapter's encoding; compiler contract v2
records the difference from BMT's ANSI string overload. Existing ASCII BMT shaders
have not been shown to fail. The regression fixture uses ordinary accented and
Japanese text, with no emoji.

All candidate code and affected solution/gallery locks are committed in canonical
Shared. Restore passes, and the locked portable Release build plus **33 focused
tests pass with no skips**, including actual Windows compilation, nested includes,
concurrent callback ownership, UTF-8 input and frozen pack compatibility. The first
test run exposed an invalid MemoryStream-derived fixture; its repaired delegating
stream preserves the original assertions. Test cancellation warnings are fixed.
Final portable build: 26 existing warnings, zero errors, no changed-file diagnostics.
Receipts: `ShaderFoundationRestore03`, `ShaderFoundationNativeBuild02`,
`ShaderFoundationNativeTests02` and `ShaderFoundationGalleryRestore01`.

`ShaderFoundationGalleryBuild02` now passes locked Windows Release at `77e1f8a`,
with five existing gallery warnings and zero errors. `ShaderFoundationGpu01`
exercises actual compilation/rendering: **76 assertions and 17 GPU captures pass**,
including mounted resizing and complete resource retirement. Four payload hashes
include the extracted shader assembly. Probe PID 2024 exited zero and is absent.
The original GalleryBuild01 admission timeout remains historical evidence. All
checks used the unchanged 4 GiB default and are terminal; no new GUI stays open.

Next: BMT's application owner can adopt the verified compiler/pack implementation
and run its real shader inventory and distribution checks. The exact
[adoption notes](docs/shader-infrastructure.md) preserve macro diagnostics, pack
regeneration and bytecode ownership. Game shader selection, compiler caching and
programmable GPU pipeline/pass integration are not extracted yet. The Foundation
releases the shader-file claim; other application pins and the three peer paths
remain untouched. Linux execution and release readiness stay open.
[Shader provenance](src/Slfx77.Multitool.WinUI.Direct3D12.Shaders/NOTICE.md).

**Next rendering work: BMT-first extraction for BYOS.** The owner's September 28
clarification keeps AWE as the UI reference while making BMT the rendering donor
before further AWE renderer migration. Shared's current fixed shader is a default
backend, not a completed programmable shader API. Preserve completed adoption;
extract BMT's reusable pipeline/resource/world machinery and keep game-specific
shaders and interpretation behind adapters. See the revised
[rendering sequence](docs/native-viewer-migration.md#extraction-and-adoption-sequence).

**Current source: AWE `6fd53e5`, built runtime `c6fe736`, unchanged Shared pin `a48c9a3`.**
Models now immediately retires a replaced folder catalog and its previews even
while hidden or when Explore opens an archive. Independent direct-file models
and accepted export jobs retain their lifetimes. Models and Levels use browser
compatibility only for an explicit native capability refusal; execution failures
remain failures against the original source/request. Changed files are AWE
`App/Tabs/ModelsTab.xaml.cs`, `App/Tabs/LevelsTab.xaml.cs` and
`App/Helpers/NativeModelPresenter.cs`; AWE's adopted Shared runtime is unchanged.

Locked Windows Release passes with zero warnings/errors
(`PreviewRetirementAweGuiBuild01`). `PreviewRetirementAweGui01` timed out at the
unchanged 4 GiB admission gate before launching AWE; interaction acceptance is
pending and no legacy failure-injection coverage is claimed. Checks are terminal.
No owned application is running. Remaining browser
retirement, portrait coverage and application lifecycle/quality/release gates
stay open. Other consumer pins and peer paths are unchanged.

**Previous source: AWE `0c036cb`, built runtime `eb8c116`, exact Shared pin `a48c9a3`.**
Native previews and captures now request four samples where supported, including
derivative-smoothed cutouts, linear-light resolves and correct transparent output.
Shared owns targets, sample admission, shaders, budgets and thumbnail invalidation;
AWE adopts the implementation through its existing adapters.

The actual GPU probe passes 75 assertions and 17 captures, including Blend/Add,
transmission, live resize, zero-budget refusal and complete retirement. All 52
affected portable budget/cache/pixel cases pass, no skips; that build has zero
warnings/errors. Gallery and AWE Windows Release pass with 31/26 existing warnings,
no errors or changed-file diagnostics. The rebuilt AWE CLI captures the Reporter
idle portrait with its face framing, hair and headset retained; PID32356 exits
zero and is absent. No new interactive AWE workflow acceptance is claimed.

Receipts: `MultisampleGalleryBuild03`, `MultisampleGpu01`, `MultisampleNativeBuild02`,
`MultisampleNativeTests01`, `MultisampleAweGuiBuild01`, `MultisampleAweNativeCapture01`.
The initial builds corrected two missing/ambiguous namespace imports; one portable
build admission timed out and succeeded after the AWE build finished. No memory
override was used. All owned source is committed in canonical checkouts; claims
are released and checks terminal. Other consumer pins and peer changes remain
untouched. Next: remaining AWE native fidelity/browser retirement and consolidated
workflow lifecycle acceptance. [Component scope](docs/native-scene-multisampling.md).

### AWE completion at a glance

Most common UI, browser, image/media and export-job ownership is integrated.
AWE still has substantial implementation work before NMT becomes the active
consumer; there is no measured completion percentage or completion-date estimate.

| Area                                          | Current position                                   | Remaining completion work                                                      |
| --------------------------------------------- | -------------------------------------------------- | ------------------------------------------------------------------------------ |
| Shell, browsing, images, playback and exports | Most shared implementations adopted                | Consolidated workflow interaction and lifecycle acceptance                     |
| Models, Levels, maps and inspection           | Native viewing and inspection for admitted content | Required rendering/export fidelity, then retirement of remaining browser paths |
| Cached character portraits                    | Supported cases integrated                         | Broader idle-pose and resolved-appearance coverage                             |
| Source replacement and job lifetime           | Shared owners integrated                           | Outstanding picker, cancellation, long-job and shutdown interactions           |
| Quality and release readiness                 | Incremental focused evidence recorded              | Complete quality, publish and applicable platform gates                        |

Recent rendering/export work extends the common foundation AWE needs; it is part
of the accepted migration. A usable GUI and passing focused tests do not close
these remaining gates. The sequence remains AWE, NMT, BMT, then OTV.

**Previous source: AWE `1c963ee`, built runtime `f34af8f`, exact Shared pin `b42af50`.**
Reporter portraits now use the existing native pipeline with measured eyes and
paired mouth-side landmarks, its complete 42-joint hierarchy and indexed facial
influences. Shared's additive `PortraitAnatomyBinding.FromMouthCorners` preserves
the previous lip behavior. AWE reuses its existing Granny admission and engine-idle
resolver for both Biologist and Reporter; game interpretation stays in adapters.
Models and Files select the verified installation-local Reporter idle and retain
explicit clip priority. Recipe changes invalidate older full-body cached artwork.

Shared's 64 focused cases and AWE's 171 affected cases pass, no skips, including
actual corpus executable/scene/animation checks, automatic versus explicit pose,
Models versus Files geometry, source changes, missing/corrupt clips and ambiguous
evidence. Locked portable Release passes with 40 existing warnings and no
changed-file diagnostics; Windows Release has zero warnings/errors. The exact
Windows payload natively captures the face-centered isometric idle portrait with
hair and headset retained; PID28208 exits zero and is absent. No new interactive
gallery acceptance is claimed. Receipts: `PortraitMouthCore*`, `ReporterPortraitAwe*`,
`ReporterNativePortraitCapture01`; AWE `docs/granny-portrait-bindings.md`.

Changed source: Shared `PortraitAnatomyBinding.cs`; AWE `Gr2PortraitBinding.cs`,
`Gr2PortraitProfile.cs`, `Gr2ModelIdleBinding.cs`, `Gr2NpcIdleProfile.cs`, thumbnail
recipes and focused tests. All owned source is committed in canonical checkouts,
claims released and checks terminal. No application remains running, other
consumer pin moved, backup created or public publication performed. Next:
remaining AWE native fidelity/browser retirement and consolidated lifecycle
interactions. Other actor coverage and full quality/platform/release gates remain
open; this completes the measured Reporter increment, not AWE or TB4 as a whole.

**Previous source: AWE `23fd510`, unchanged Shared pin `3c89849`.**
Two Granny metadata paths now preserve texture-layout integers and authored joint
names without implicit JSON reflection. The normal portable application disables
reflection, while the ordinary test host permits it. Before repair, 19 of 21
texture-inspection cases failed under the application's runtime configuration;
the maintained `tools/scripts/test-model-inspection.ps1` now passes all 71 affected
inspection/dump cases with that configuration and unchanged assertions. The actual
LCP NewsReporter model also dumps successfully (exit zero, 448,050 bytes).

Models deactivates its retained browser during native adoption and restores only
current visible fallback presentation. Portable Release passes with fourteen
existing warnings; Windows Release passes with zero warnings/errors. No new GUI
interaction is claimed. Changed implementation: AWE `Gr2TextureInspection.cs`,
`ModelRigPreparation.cs`, `ModelsTab.xaml.cs` and the regression script. Receipts:
`GrannyDumpReflectionBaseline01`, `GrannyMetadataAwe*`, `ReporterPortraitInspection01`.
Shared runtime and other consumer pins are unchanged; all checks are terminal.
Next: measured NewsReporter anatomy/idle admission through the existing portrait
adapters. No new portrait profile is implemented yet. Broader native fidelity,
browser retirement, lifecycle and quality/platform/release gates remain open.

**Previous integrated source: AWE `a216b18`, exact Shared pin `3c89849`.**
Quantized GLBs now use the existing shared importer with strict declaration,
attribute and alignment admission. The implementation remains in canonical Shared
`GlbSourceAdmission.cs` / `GlbMeshQuantizationAdmission.cs`; no renderer, decoder
or application pipeline is duplicated. Shared's 37 focused cases pass. AWE's
54 preparation, thumbnail, capture-admission, source-retention and original-export
cases pass at `e781e13 / 041b0a7`; the final pin adds only corrected Shared test
fixtures, with identical runtime source. The final locked Windows Release passes
with 26 existing dependency warnings and zero errors. The actual forced-native
CLI renders the independently authored quantized triangle at the expected scale
and placement; PID44592 exits zero and is absent. No interactive GUI pass is
claimed. Receipts `QuantizedGlb*`; [scope](docs/native-viewer-migration.md#quantized-glb-geometry).

The first runs corrected reflection-dependent test JSON, an invalid empty scene
node array and three new test analyzer warnings; no production behavior was
relaxed. This closes a known imported-GLB fallback, not a newly discovered
game-reader blocker. Wider source-format fidelity, portraits, browser retirement
and full migration acceptance remain open. Next: remaining AWE game/portrait
adoption and workflow lifetime checks, with unsupported rendering still explicit.
All owned source is committed in canonical checkouts; claims are released and
checks are terminal. No other consumer pin moved. No application window remains;
no backup or public publication was created.

**Previous integrated source: AWE `f918746`, exact Shared pin `09c87a2`.**
Shared runtime `78597ef` implements precise DDS16 decoding and the registered
model writer's DDS16-to-PNG16 path. Its locked Release build and 112 focused
decoder/writer checks pass. AWE's canonical checkout contains the pin adoption
and `AseRgba16DdsConversionTests.cs` / `AseRgba16DdsConversionFixture.cs`, which
exercise the real ASE reader, GUI conversion job and CLI. The portable build and
all thirteen focused cases pass; Windows Release passes with zero warnings/errors. A new test's
unsupported-item versus degraded-feature assertion was corrected to the existing
report contract; production behavior is unchanged.
Higher-precision RGBA8 material rewriting remains unsupported, and this PNG-only
writer still reports omitted lower mips as a loss. See
[conversion scope](docs/native-png16-textures.md#direct-dds16-model-conversion).

**Previous verified source: AWE `f15784a`, exact Shared pin `603b72a`.**
The existing authored-mip DDS writer/importer now preserves RGBA16 samples,
mixed-depth promotion, partial chains and transparent RGB. Original PNG fallbacks
and ordinary RGBA8 output remain unchanged. The shared PNG exporter exposes a
borrowed RGBA16 contract; narrow consumers still reject silent downconversion.
The separate ModelWriter direct-DDS16 recipe remains unsupported.

Locked Shared/AWE portable Release builds pass with 108/40 existing warnings.
All 234 affected Media cases and 22 actual AWE Models/thumbnail preparation and
source-export cases pass, no skips. The first Media run exposed incorrect PNG16
transparent-marker interpretation; exact original-domain comparison fixes it,
with the tests unchanged. Receipts `Rgba16Dds*`; [scope](docs/native-png16-textures.md).
Locked Windows Release also passes with zero warnings/errors. No new GUI/GPU
acceptance is claimed. All changes are committed in canonical checkouts; no
build/test handle or application window remains active. Other consumer pins and
peer work are preserved. Next: remaining native fidelity and browser retirement,
broader portraits, then the outstanding AWE workflow and completion gates.

**Previous integrated runtime: AWE `21a5200`, exact Shared pin `efb7de1`.**
Native previews and captures now preserve sixteen-bit PNG texture channels through
bounded float32 color/data preparation and GPU upload. Windows handles RGB,
grayscale-alpha and RGBA; the existing portable codec preserves exact grayscale
words where Windows rounds them. No new dependency. Changed implementation:
`LinearRgbaImage`, `LinearRgbaMipChain`, `PngGray16Decoder`, `SceneGray16Pixels`,
`ScenePngAdmission`, `SceneTexture*`, focused tests and the PNG16 gallery probe.

Media 57 and AWE 18 focused cases pass. Actual native preparation passes 38 cases,
eight GPU captures and 60 assertions, retiring every graphics lease. The locked
AWE Windows Release has zero warnings/errors. Its native CLI captures the fixture;
the actual GUI renders and inspects it at normal size with export unchecked.
PID18280 closes normally and is absent. Receipts `Png16*` and
[component scope](docs/native-png16-textures.md). Authored sixteen-bit DDS mip export
remains unsupported; this is not a claim of complete native fidelity.

**Current AWE completion work:** most shared shell/browser/media/export ownership
is adopted. Finish remaining native fidelity and browser retirement, broaden
portraits, then close consolidated workflow/lifecycle and quality/platform/publish
gates. Initial black screenshots and `CreateForMonitor 0x80070057` recovered after
reacquiring the capture target, without maximizing or resizing. Normal-size UI
and native rendering are verified; the initial capture cause remains unresolved,
and no application startup defect has been established. Next implementation:
remaining texture/export fidelity before retiring affected browser paths.

Runtime source is committed in canonical checkouts. No build/test handles or
application windows remain active; no other consumer pin moved. Historical
checkpoints below retain their original scope and are not the current work list.
All six milestones and TB1-TB6 remain active. No backups or publication.

**Previous source: AWE `1af373b`, exact Shared pin `b8178f5`.**
The existing source inspector now shows authored camera lenses and scoped metadata.
Capture applies the same GPU material admission to direct and assembled legacy
inputs before acquiring native resources or opening output. Source policies and
execution-failure behavior remain. No legacy union/lit policy expansion was needed
by current eligible inputs, so those proposed changes were omitted.

Core 43 and AWE 43 focused cases pass. AWE locked Windows Release has zero
warnings/errors; portable Release retains 40 existing warnings. The rebuilt CLI
natively captures the two-triangle OMT fixture and exits zero. Actual GUI picking
and Open source show the precise camera fields, preserve the preview and leave
export unchecked. PID61952 closes normally and is absent. Initial underlying/black
capture plus one monitor-capture error recovered after maximizing; normal-size
startup remains unresolved. Receipts: `LegacyCaptureLensCore*`,
`CaptureAdmission*`, `CameraInspectorAweGui01`.

All runtime source is committed in canonical checkouts, claims released and checks
terminal. No running AWE or other consumer pin changes. Next: remaining required
native fidelity and browser retirement, broader portraits, then consolidated
workflow/quality/publish/platform gates. The full six milestones/TB1-TB6 stay open;
AWE continues before NMT. No backups or publication.

**Authored cameras integrated: AWE runtime `c302a11`, exact Shared pin `b428bad`.**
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
[Component scope and evidence](docs/authored-scene-cameras.md). No backups or publication.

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
Models, Audio and Textures now reuse Shared complete-action export owners. Changed
runtime files are Models code-behind/checks and Audio/Textures export/code-behind/
checks. Full picker, processing, result and lease lifetimes are retained; independent
destination actions drain before borrowed controls retire. Selection/catalog updates
cannot reopen busy admission. Textures' decoder cache now transfers to one owner.
Native Audio playback stops promptly during shutdown.

The final locked Windows Release has zero warnings/errors. Its one-line CA2012
cleanup follows actual GUI checks at `60ef66f`: Models preserves the synthetic
triangle and existing prepared-viewer basis; Audio output matches all 128,044 WAVE
bytes; Textures output matches every 64-by-64 RGBA pixel. All report one of one
output and restore commands. PIDs 17456/28536/43092 closed normally and are absent.
Receipts `AssetOwners*`; AWE `docs/shared-asset-export-ownership.md` records initial
capture recovery, the incorrect CLI-oracle comparison and remaining limits.
No new portable tests or repeat GUI pass for the single-line analyzer fix.

All runtime/docs are committed in canonical AWE; claims released, both builds
terminal, no running AWE. Shared runtime and other consumer pins are unchanged.
Next extraction: Files/Archive still has its local `ArchiveExportPickerState` and
export admission controller. Models source-check admission is also still local.
Pending-picker replacement/shutdown, long-job reentry/cancellation, broader
portraits, retained browser/capture retirement and complete interaction, fidelity,
quality and publish/platform acceptance remain. Most shared UI is integrated;
AWE is not migration complete and continues before NMT. No backups or publication.

**Previous Levels/Scenes batch:** AWE runtime `e639aee` passes locked Windows
Release with zero warnings/errors (`MapOwnersAweGuiBuild01`). Complete export and
independent destination actions use Shared ownership. Its actual export and
pending-picker interaction checks remain open. Scripts/Gen4 ordinary exports and
Gen4's unopened format caption retain their earlier passing evidence below.

**Scripts export ownership integrated — AWE runtime `90e1d29`, unchanged Shared pin `2efa1a6`.**
`ScriptsTab.Export.cs`, `ScriptsTab.DialogueExport.cs`, `ScriptsTab.xaml.cs` and
`ScriptsTab.Audio.cs` now use existing `ExclusiveWorkflowOperation` owners for
file/TSV exports, voice exports and independent destination browsing. Local busy
flags and export completion markers are removed. Captured selections and source
revisions remain stable; shutdown cancels first, drains callbacks before disposing
presenters and keeps the pane cancellation source until all consumers retire.

Locked Windows Release passes with zero warnings or errors. Actual Scripts exports
two fixture tables with exact UTF-8 bytes and nested output paths, restores command
availability, and closes normally; PID 46528 is absent. Receipts `ScriptsOwners*`;
AWE `docs/scripts-export-workflow.md`. Pending-picker shutdown/source replacement
and concurrent voice-export interaction remain open. No new portable tests: this
wiring is excluded from the portable application target. All claims released;
checks terminal, no running AWE. Shared runtime and other consumer pins unchanged.

**Verified GLB property animation — AWE `1f1cdaf`, exact Shared pin `2efa1a6`.**
Material color/alpha/emission/specular, UV-transform and visibility import are
preserved through AWE's metadata/matrix adapters. Hidden rest survives composition,
exports and pose evaluation, including scenes without a property bank.

Scoped checks pass: 130 Media C# / 74 Python, nine Core, 116 Native, 42 Blender,
one actual Blender 5.1 integration and 62 AWE consumer cases. The final AWE locked
Windows Release has zero warnings or errors. Actual GUI seeking shows the expected
color/UV changes and hidden interval; Rest pose restores authored appearance.
Normal closure releases all graphics leases with no window-owner failures.
PID 54592 is closed. This is synthetic application evidence, not new engine pixel
parity. Historical failed fixtures, the repaired Core bug and admission timeouts
remain in receipts. [Scope and evidence](docs/node-rest-visibility.md).

**AWE completion boundary:** most visible shared controls are adopted. Ordinary
ASE/OMT Models, Levels and Files already use shared normalized/native paths; the
old unlit-only guard is not a current production blocker. Known Granny refusals
include unverified higher-degree scale/shear curves and unusable inverse-bind
corrections. They require evidence-backed handling, not removal of fidelity checks.
Broader actor portraits, remaining workflow extraction, retained browser/capture
retirement, consolidated GUI/lifecycle/private-game checks, quality and locked
publish/platform acceptance remain. AWE continues before NMT. Earlier checkpoint
sections below retain their historical acceptance states.

**Files verified-idle portraits â€” AWE runtime `e5656f3`, main `b35f909`, unchanged Shared pin `ac42ed0`.**
Files now reuses Modelsâ€™ exact Negatron membership and measured LCP idle evidence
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

**AWE shared waveform adoption and Files portraits â€” runtime `1d941ed`, main `bbe4621`, Shared pin `ac42ed0`.**
Audio, Scripts and Files remove eager PCM preparation and hard-coded waveform
cache overrides, using Sharedâ€™s existing deferred selected-track analysis. Files
uses Modelsâ€™ verified Granny face framing; recipe v2 invalidates prior full-body
artwork while preserving source-default pose/timeline. The obsolete application
PCM factory is deleted; golden prepared-byte/sample checks remain.

Locked portable Release passes with 14 existing warnings; Windows Release has
zero warnings/errors. Focused tests pass 130 cases, with seven explicit corpus
portrait cases not run. Actual Audio PCM playback passes all 17 cache/clock/
navigation/source/window-retirement checks; PID45576 exits zero. Receipts:
`DeferredPcmPortraitAwe*`; details in AWE `docs/media-jobs-and-loose-thumbnails.md`
and `docs/granny-portrait-bindings.md`. Scripts/Files playback interaction, other
PCM formats and visual Files portraits remain open. No active claims or checks;
other consumer pins and peer source unchanged. All six milestones/TB1-TB6 remain
active; AWE continues before NMT. No backups, checkouts, payload copies or pushes.

**Latest implementation: shared destinations throughout AWE exports.**
Canonical Shared `ac42ed0` is adopted by AWE `ead4c9c`. `OutputFolderControl`
owns typed capture and optional picker admission/lifetime checks. Scenes removes
its local picker controller; Audio, Textures, Models, Levels, Scripts, Gen4 and
Files adopt the shared control. Existing source, selection, job and output rules
remain. Changed files are that Shared control, the eight AWE pane adapters/XAML
and the exact submodule pin; portable/CLI code is unchanged.

Locked Windows Release passes with 26 existing warnings, zero errors and no
changed-file diagnostics. Actual AWE verifies Textures' invalid-path message,
direct export with exact 64Ã—64 pixel readback, retained destination/preview and
live common-caption/status localization. Scripts' native field is also observed.
Receipts: `ExportDestinationsAweGui01`. PID47928 closed normally after the sole
launch; System-default language restored. All source claims are released and
checks terminal. Optional picker races and other-pane exports remain interaction
gaps; broader AWE, platform, corpus and quality gates stay open. See AWE
`docs/shared-scene-grid-export.md`. Other consumer source/pins and peer dirty
files remain untouched. No backups, new checkouts, payload copies or publication.

**Latest implementation: asynchronous Textures retirement and shared Audio checks.**
Canonical Shared `50e62f2` is adopted by AWE `5cb0625`. Textures removes synchronous
thumbnail drains and transfers prepared input ownership through the existing
`OwnedPreparation<ThumbnailLoader<CanvasRef>>`; replacement and failed-adoption
workers drain before later preparations proceed. Audio bank headers use Shared's
new callback-backed aggregate checks, removing the local feedback-event guard.
Changed files are Shared `ThumbnailGroup` and focused tests; AWE `TexturesTab`,
`AudioTab`/`AudioTab.Checks`, `AudioContainerRow` and the exact submodule pin.
All runtime code is committed; eight focused cases pass (no skips), and the locked
Core / AWE Windows Release builds pass with 46 / 26 existing warnings, zero errors
and no changed-file diagnostics. Receipts: `TextureOwners*`. No active source
claims or running checks remain. Actual GUI/lifecycle acceptance remains open. No launch,
portable/CLI change, other-consumer migration or publication is part of this pass.
See AWE `docs/shared-workflow-thumbnail-ownership.md`.

Environment addition requested by the owner: all eight `microsoft/win-dev-skills`
skills are installed under `C:/Users/mmc99/.codex/skills`, pinned to upstream
`f94bab12f67f8670567c08b079dfd3179a1d15b4`. Installation provenance and the upstream
license are retained there. This adds skill files, without changing application
dependencies or running machine-setup scripts.

**Current checkpoint: shared workflow admission and thumbnail retirement.**
Shared runtime `72c68a2` is adopted by AWE `e950db2` at that exact pin. Game Setup
and Recovery remove their local exclusive-action controllers in favor of
`Core/Workflows/ExclusiveWorkflowOperation`, retaining their existing job/scan
cancellation and application status policy. Models, Files and Audio transfer
optional producer/source ownership to the existing `ThumbnailLoader`; final
retirement drains worker â†’ decoder â†’ input lease. Failed retirement retains its
owner and unreleased dependencies without retry. AWE's 70-line
`ModelThumbnailSession` is deleted, and combined workflow retirement retains all
failures. Other consumer pins and peer source remain untouched.

Core's 33 focused cases pass at `72c68a2`; test-only cleanup `92ad81b` passes the
11 affected thumbnail-ownership cases. AWE's 61 focused cases pass at `e950db2` /
`72c68a2`; all runs have zero skips. Final portable builds pass with 46 Core and
40 AWE warnings (26 upstream + 14 tests), zero errors and no observed changed-file
warnings. Receipts: `WorkflowOwnersCore*`, `WorkflowOwnersAweBuild01` and
`WorkflowOwnersAweTests01`, under `TestOutput/archive-waveform-20260914/`.
`WorkflowOwnersAweGui01` passes locked Windows Release with zero warnings/errors;
the app was not launched. All source claims are released and build/test handles
are terminal. Actual workflow/gallery/native retirement,
source replacement, window-close/private-corpus and broader release acceptance
remain open. See AWE `docs/shared-workflow-thumbnail-ownership.md`. Earlier
checkpoint text below retains its original acceptance state.

**Latest implementation: editable export destinations and shared status captions.**
Shared `294f34d` supplies the native `Operations/OutputFolderControl`, used by AWE
Scenes `a1ae2fc`; valid absolute paths need no stock-picker interaction. Browse
remains optional. Actual GUI validation confirms inline relative-path rejection,
two exact 4Ã—4 scene-grid PNGs in their relative folders, default-grid skipping,
retained destination/format/preview and live pseudo-localization. System-default
language was restored and PID29484 closed normally after the one announced launch.

The check exposed a raw export-status resource key. Shared runtime `81fd7f9`
repairs catalog routing; AWE runtime `854bb96` pins it exactly, main checkpoint
`cec52f9`. Shared test cleanup
`0211138` changes no runtime code. Core's 13 focused cases pass, then four affected
cases pass after cleanup. Final Core build has 46 existing warnings; final locked
Windows Release has 26 existing warnings, zero errors and no changed-file
diagnostics. Final caption repair is compiled/tested, not relaunched. Receipts:
`OutputFolderAweGui01/02`, `ExportStatusCore*`. The first GUI receipt includes
seven payload hashes, interaction and exact pixel readback; its raw-caption
failure remains recorded. See AWE `docs/shared-scene-grid-export.md`.

Changed files: Shared `OutputFolderControl`, common resources, `ExportStatusText`,
`RecoverableExportStatus`, `TypedExportJobPresenter` and focused caption tests;
AWE's three Scenes pane files and exact submodule pin. All implementation is in
the canonical repos. No active source claim or running build/test; no AWE process
remains. Other consumers and peer dirty paths remain untouched. Continue AWE's
workflow checklist; optional picker integration elsewhere, final visual caption
confirmation, broader lifecycle/private-corpus/callable/platform/release gates
remain open. No additional GUI launch, backups, checkouts, payload copies or push.

**Previous implementation: retained ASE texture inputs.** Shared runtime/pin
`1fac23d`; AWE main checkout `8d3385e`, runtime `f46be31`, verified `24efa31`. Core
`IO/SeekableInputSnapshot` now owns bounded temporary copying and exact hashes.
AWE `AseModelSourceTextures`, `AseSourceTextureInput` and `LooseImageFile` remove
complete non-PNG companion arrays and forward-only OMT memory copies while
preserving byte/pixel limits, PNG bytes, source ownership and precedence. Prepared
PNGs, decoded frames and the separate conversion cache still consume memory.

Shared locked Release/28 cases and AWE locked portable Release/89 cases pass;
the final test-only cleanup passes its 11 affected cases. Final build warnings:
Shared 46, AWE portable 14, none in changed files. Windows Release has zero
warnings/errors. Actual AWE opens nine archive records and renders green
companion-textured `ase/bennywalk.ASE` in the native viewport. PID31420 was left open
in Assets, paused at zero with zero export checks and one existing appearance
warning. Seven payload hashes and recovered capture failure are recorded in
`SeekableSnapshotAweGui01`; other receipts are `SeekableSnapshot*`.

PID31420 closed normally before the newer destination-control check above.
The earlier scene-grid process PID15620 closed before destination selection,
and its historical export folder remains empty. The newer check now completes
synthetic GUI publication. BMT/peer paths and other consumer pins remain untouched.
Continue AWE's remaining workflow checklist, with
private-corpus parity, broader lifecycle/GUI, callable and release gates explicit.
See [implementation, limits and evidence](docs/retained-ase-texture-streaming.md).

**Previous AWE implementation: authored scene-grid export.** Main checkout `9e6c6be`
records runtime `47d6047` / final `0502ac3`, unchanged Shared pin `069452b`.
Scenes and `scene --grid` now execute `map.scene.export-png`; the duplicated CLI
processing is removed. Shared PNG publication and native job/lifetime controls are
reused. Relative outputs, colors, skips, attempt counters and partial successes stay
compatible. Changed files are `Core/Operations/SceneGridExport*`, `SceneExport*`,
`AweOperations`, the Gen4 format guard, `CLI/SceneCommand`, `App/Tabs/ScenesTab*`,
en-US strings and focused tests. All source edits are committed; no file claims.

Locked portable Release and 49 focused cases pass, plus nine affected cases after
cleanup; final portable build retains 14 existing warnings, none in changed files.
Locked Windows Release has zero warnings/errors. Actual AWE starts, opens three
synthetic scenes and selects the new native export format. GUI batch publication
at that checkpoint awaited the owner's folder-picker handoff: PickerHost was
visible but could not be targeted by the desktop tool. PID15620 later closed;
the editable-destination check above completes that synthetic publication gate.
Receipts: `SceneGridAwe*`. Full GUI/localization, private corpus, callable reviews
and the broader program remain open. See AWE `docs/shared-scene-grid-export.md`.

**Latest policy adoption: Bethesda M2.3 allowance reduction.** Canonical Shared
adopts offered policy `940cc1e` exactly after reviewing BMT `b29007b2`. Five repaired
allowance pairs are removed and `ArchiveEntry` is classified as a contract. Four
allowances remain unchanged. The retained peer report has 2,321 classified files,
47,221 judged dependencies and zero unallowed violations; this is reused evidence,
not a fresh inventory/build. Receipt: `LayeringPolicyAdoption01`. Only the tracked
DevTools policy and progress documents changed; no application source/pin moved.
M2.3 and the broader program remain open. See
[current policy and remaining pairs](docs/reader-layering.md#current-bethesda-policy).

**Latest Shared implementation: XnGine SA1 palette provenance, `04ba005`.**
Bounded palette contracts, document/image indices, composition remapping,
texture inspection and exact dumps are committed in canonical main. Both writers
report typed palette omissions explicitly. Blender revision 8 preserves original
palette-native targets, with existing evaluation layouts retained. Changed files
are `Core/Models/ScenePalette*`, `ModelDocument`, image/inspection/composition,
document reconstruction, writer admission/carriers, Blender package/importer,
and focused `*Palette*Tests`. All source claims are released and handles terminal.

Locked builds and focused checks pass: Core 52 plus 21 affected after test cleanup,
Media 19, Blender packages 36, Python helpers 4; no skips. Python uses narrow
owner doubles, not native Blender readback. Three span-related source-generator
diagnostics have an explicit write-only converter exception; other emitted
diagnostics predate this work. Initial incomplete animation-fixture failure and
all receipts remain. No application pin moved. Next acceptance: Bethesda's reader
adoption and private palette corpus; AWE remains the active migration consumer
at its verified texture checkpoint below. Native readback, callable reviews and
the full program remain open. See
[palette contract, compatibility and evidence](docs/xngine-shared-contracts.md#palette-source-data-sa1).

**Current checkpoint: streamed loose model textures.** Canonical Shared `069452b`
is adopted by AWE runtime `69c114a`, main checkout `a4f6a9d`. Non-PNG inputs
decode directly from borrowed streams; exact PNG bytes, complete animation and
alpha behavior remain. Fingerprint cancellation is checked during bounded reads;
non-PNG observed-read keys use a distinct existing schema. Shared/AWE focused
cases pass 60/81 with no skips. Locked portable builds have 105/37 warnings and
zero errors, none in changed files. Windows Release has zero warnings/errors;
actual five-record archive startup and native own.grn rendering pass. Seven
payload hashes and interaction evidence are retained; PID55280 closed normally,
PID18560 remains open. AWE's source is committed and clean. See
[component scope and remaining buffering](docs/streamed-texture-normalization.md).

**Verified Shared follow-up for Bethesda cut 1c:** SA4 integer-pair widening is
committed as `585dd1f`; three actual Blender 5.1 cases pass, including native
INT32_2D readback. SA6 explicit mesh-scoped point-domain identity is committed as
`c674b2a`, with test-only analyzer cleanup at verified commit `cbdbf3d`.
Shared Core build and 60 point-domain/source-geometry/inspection/dump cases pass;
the 11 affected cases pass again after cleanup. Blender build and 25 integer-pair/
geometry-admission cases pass. Final builds have 43 Core / one Blender existing
warnings, zero errors and no changed-file diagnostics. Receipts: `PointDomainCore`
Build02/03 and Tests01/02; `IntegerPairCSharp` Build01/Tests01.
The earlier `PointDomainCoreBuild01` admission timeout is retained. After memory
returned to 12.6 GiB free, the same default 4 GiB gate admitted the builds with no
override. All handles are terminal; source claims released. Bethesda can adopt
`cbdbf3d` and perform its reader/consumer gates. AWE stays at verified `069452b`;
these Shared checks do not establish consumer adoption or rendered corpus parity.
SA1 palette metadata is implemented and checked above; SA2 cycling remains conditional.
SA3 keeps truthful GLB omission rows with a narrowly scoped source-only gate
boundary. BMT owns its reader integration and pin. No source claims are held in
BMT. [Contracts, gate boundary and evidence](docs/xngine-shared-contracts.md).
Broader AWE and all six-milestone/TB1-TB6 acceptance remains open.

**Previous checkpoint: native scene/grid catalog tables.** AWE main checkout
`8145729` records implementation `675eae1` and tooltip corrections `4c723f1` /
tested runtime `f699fee`. Changed files:
`ScenesTab.xaml`, `ScenesTab.xaml.cs`, `ScenesTab.Table.cs`,
`ScenesTab.Chapters.cs`, `Gen4Tab.xaml`, `Gen4Tab.xaml.cs`, `Gen4Tab.Table.cs`
and `Resources/en-US.json`. Both catalogs adopt the existing shared
`FileTableBehavior` for sorting, resizing, copying and one visibility projection,
retaining original occurrence objects, preview focus and complete export order.
No Shared runtime or other consumer changes; exact pin stays `33f64e8`.
Gui01/Gui02/Gui03 Windows Release builds pass with zero warnings/errors. Actual sorting,
filtering, retained previews, exact chapter navigation and horizontal scrolling
pass. The tooltip needs both its source row and an explicit window localization
owner; Gui02 proved the source-row-only correction insufficient. Final Gui03
verifies complete accessible tooltip metadata and live pseudo-localization,
retaining source, Kind order, 95.1% map zoom and 2,100 marked cells. System default
language is restored; PID55280 remains open. Prior AWE PID32520, 35416 and 44592
closed normally. All build handles are terminal; source is committed and released.
Receipts: `TestOutput/archive-waveform-20260914/CatalogTablesAweGui01` through
`Gui03`; application component record: `docs/shared-scene-catalog-tables.md`.
No portable/CLI/test changes or redundant suite reruns. Keyboard sorting/resizing,
copy, DPI variants, large catalogs, in-flight replacement and current callable
reviews remain unverified. Next: continue AWE's remaining shared components and
applicable workflow checklist. Full migration and release gates remain open.

**Previous checkpoint: explicit billboard source-scale retention and admission.**
Canonical Shared runtime `853b6f1`, test-only correction/exact AWE pin `33f64e8`;
AWE tested runtime `ea371ac`, main checkout `3c99644`. Core retains each reader's
signed pre-facing REST WORLD scalar independently of matrices and supplies one
animation-ancestry analysis and fidelity classifier. GLB and Blender preserve the
fact and report unsupported behavior without dropping clips. Native admission
rejects declared nonpositive or unsampled animated source scales before replacing
a working preview. Older adapters with absent declarations keep prior behavior.

Locked builds and **64 Core / 47 Media / 87 Blender / 82 AWE** focused cases pass,
no skips. Core/Media ran at `853b6f1`; Blender/AWE at `33f64e8` (test-only change).
Existing warning counts are 43/82/6/37; no changed-file diagnostics remain.
Windows Release has zero warnings/errors. Actual archive startup/native own.grn
rendering passes with five records, zero export checks and two explicit preview
warnings. PID43552 closed normally; PID32520 is open in Assets. Seven payload
hashes and the recovered monitor-capture error are recorded with the interaction.

Changed files: Core source-scale declaration/analysis/export fidelity, billboard
evaluator/workspace; Media admission/carriers/evidence pool; Blender admission and
package metadata; focused tests. All source changes are committed canonically;
build/test handles are terminal and claims released. BMT source/pin, other
consumers and peer dirty paths remain untouched. BMT must populate SourceScale
from each occurrence's original scalar ancestry. Negative/zero engine behavior,
sampled scale data, private/rendered parity and callable/platform/release gates
remain open. Next: resume AWE's remaining component migration. Receipts:
`TestOutput/archive-waveform-20260914/BillboardSourceScale*`; see
[behavior, schema and adoption](docs/billboard-source-scale.md).

**Previous checkpoint: shared orientation proof and bounded billboard evidence.**
Canonical Shared runtime/pin `a1103ec` (initial `3c30a2f`, corrections `ea3cc9b`
and `a1103ec`); AWE tested runtime `71040de`, main checkout `133a784`.
Core `SceneTransformOrientation.cs` now owns the existing determinant/scale-hull
proof used by both exporters. Blender qualifies reflection-only normal losses
only for proven positive rigid instances; skin/morph, facing and unsupported
curve/source-conversion cases retain explicit limits. GLB carriers intern repeated
long billboard evidence with explicit version-two references and exact source
strings; one-off inline fields and the four-MiB budget remain.

Locked Release and focused cases pass: **46 Media, 12 Core, 91 Blender and
82 AWE**, no skips. No changed-file diagnostics remain; existing warnings are
104/20/1/37 respectively. Windows Release has zero warnings/errors. Actual AWE
startup, the five-record archive and native own.grn preview pass with zero export
checks; PID11596 closed normally and PID43552 is open in Assets. Seven payload
hashes are recorded. The synthetic 200-node carrier falls from 896,730 to 70,120
UTF-8 bytes. Initial constructor and reflection-disabled JSON failures remain
recorded alongside their repairs.

Changed source: Core orientation helper; Media parity wrapper, billboard evidence
table and carriers; Blender admission and normal qualification; focused tests.
All changes are committed in canonical Shared and adopted through AWE's exact
submodule pin. Every build/test handle is terminal; claims are released. BMT
source/pin, other consumers and peer dirty paths remain untouched. Next: negative/
zero billboard-scale reporting and continued AWE migration. Rendered reflection,
BMT corpus adoption, current callable reviews and platform/release gates remain
open. See [behavior, schema and receipts](docs/reflection-and-billboard-evidence.md).

**Previous checkpoint: GLB reflected-face lowering and AWE adoption.** Canonical
Shared runtime/pin `6d0b57a`, initial `3a37235`, repaired public index-copy API
`0d52add`. AWE tested runtime `d105ecc`, main checkout `3c24aa5`. Fixed-sign DrawnWinding
placements now use shared index variants, preserving hierarchy, morphs, complete
skins and animations. Source primitives and placement-specific fidelity both
account for winding conversion. All emitted ancestry and scale curves participate;
unproved changes, singular transforms, camera-facing behavior and AuthoredFront
skin semantics remain explicit. Lit reflected shading retains a separate bound.

Locked Shared Release and **45/45 focused published-writer checks** pass at
`0d52add`; the final **22/22 affected cases** pass at `6d0b57a`, including a new
stable cubic case. Eleven new test-allocation findings are removed; 104 existing
Shared warnings remain. AWE portable Release and **82/82 selected cases** pass,
with 37 existing upstream/test warnings. Windows Release has zero warnings/errors;
actual archive startup and native Granny preview pass with seven payload hashes.
Receipts: `TestOutput/archive-waveform-20260914/GlbReflectionShared*` and
`GlbReflectionAwe*`. Initial failure evidence remains retained. Changed files:
Core `ScenePrimitive.cs`; Media `ModelGltfReflectedFaces.cs`,
`ModelGltfReflectionParity.cs`, `ModelGltfAdmission.cs`, `ModelGltfLowering.cs`,
`ModelGltfCarriers.cs`; focused reflection and extended-billboard tests. Source
changes are committed and released; every build/test handle is terminal. AWE
PID41000 closed normally; rebuilt PID11596 stays open in Assets, no export checks.
BMT source and pin stay peer-owned; its corpus count has not been rerun here.
Next: queued Shared billboard/normal qualification and continued AWE migration.
Dynamic reflection lowering, rendered lighting/corpus evidence, source-hashed
callable reviews and full platform/release gates remain outstanding.
See [component behavior and limits](docs/glb-reflected-face-lowering.md).

**Previous checkpoint: AWE Granny CLI preparation consolidation.** Tested runtime
`b39d65a`, recorded by main-checkout commit `4794821`, retains exact Shared pin
`8b0ff66`. Initial extraction is `e54296d`, fixture correction `c615c03`, and
export repair `4afb2d2`. The CLI invokes registered
model/animation preparation through the existing GrannyModelLoader instead of
its own parser/builder dispatch. Source identity, texture ordering, animation
preflight, relative paths and partial-output behavior remain compatible.

The explicit focused corpus run at `4afb2d2` passes **82/82 cases, no skips**.
It includes the unchanged cross-generation output-identity regression and new
normal-provenance/complete-skin checks. Bink texture expectations now match the
already implemented decoder and assert exact pixels. Export preparation supplies
finite normal placeholders only for explicitly unlit materials, preserving source
bits, triangle indices, complete bindings and a zero unlit-shading error bound;
relighting has no recovered source direction. Native and lit-source admission
remain strict. The old direct parser/builder route reproduced the original failure.

Two new analyzer findings are repaired at `b39d65a`; final portable Release
passes with 14 existing test warnings and no errors. Its nine affected cleanup
cases pass. Windows Release has zero warnings/errors; actual startup, archive
loading and native Granny rendering pass. AWE PID41000 is open in Assets for
review, with zero export checks selected. All build/test handles are terminal.
Changed files are AWE GrannyCommand, GrannyModelLoader, registered preparation
request/operations, AweOperations, capability labels, ModelNeutralSceneAdapter,
AweExportNormalRecovery and their focused tests. PID43936 closed normally.
Receipts: `TestOutput/archive-waveform-20260914/GrannyOperationAwe*`.
Source changes are committed in the canonical AWE checkout. No Shared runtime
or consumer pin changes. Continue the existing AWE checklist; the queued Shared
billboard work below remains owned by Foundation. All six milestones and TB1-TB6
remain open; encoded Granny payload retention, wider fidelity and release gates remain.

**Previous checkpoint: explicit Granny animation sources in AWE Files.** Runtime
`60a9403`, recorded by main-checkout documentation commit `976838d`, uses unchanged
exact canonical Shared pin `8b0ff66`. Initial `3083cb4`
adds bind/own/external source choices; `5d4bc82` adopts Shared latest-only metadata
search and corrects ValueTask cleanup. Search preserves original archive occurrence
identity, including duplicate root paths, and does not open candidate bytes.
Existing Granny readers, portable preparation, native presenter, camera and clip
transport remain the owners. No renderer/player/framework copy was introduced.

Current runtime files: AWE `ArchiveModelAnimationOptions`,
`ArchiveModelAnimationOptionsTests`, `ArchiveAnimationCandidate`,
`ArchiveTab.Animations.cs`, `ArchiveTab.cs`, `ArchiveTab.Models.cs` and the English
catalog. Source choices are contextual beside Preview; guidance is accessible help
and a tooltip. Choices reset on source/focus replacement; same-model changes retain
the camera. Preview options do not alter original export checks or thumbnail recipes.

Portable Release and **59/59 focused cases** pass at `3083cb4`; final Windows
Release at `60a9403` has **zero warnings/errors**. Gui01 verifies own matrix clips,
exact duplicate selection, malformed-clip failure/recovery and visibly distinct
external poses with correct timestamps. Gui02 verifies compact layout, accessible
help, stable IDs and Tab/Up/Enter selection. Data/Assets navigation retains the
chosen source and returns stopped at zero. Initial repaired analyzer findings are
preserved. Receipts: `TestOutput/archive-waveform-20260914/FilesAnimationAwe*`;
launches record seven actual payload hashes. The synthetic cabinet totals 2,628
bytes and has an occurrence/pose/hash manifest. Earlier Files thumbnails and
forward-only persistent-cache acceptance remain in the component record.

AWE PID43936 has closed normally for the current build; PID55000 and the prior
gallery process also closed normally. All build/test handles are terminal. Runtime changes are committed in
the canonical application checkout; Shared runtime was unchanged this increment.
Peer dirty paths, BMT ownership and other consumer pins remain preserved. No backups,
new checkouts, payload copies or publication. Next: continue the AWE checklist;
private-game fidelity, numeric pose/camera parity, in-flight replacement, live
localization, narrow layouts/DPI, current callable reviews and full six-milestone/
TB1-TB6 acceptance remain open. See [component evidence](docs/awe-files-native-models.md).

**Shared follow-ups from Bethesda's September 28 reader integration:** the peer
reports BMT `d572fb94` at Shared pin `0152179` passes 1,287 targeted tests,
billboard engine vectors and cone/ball cells, gates 1a/1b, Blender readback
220/220 and Cycles/EEVEE checks. Receipts are in BMT
`TestOutput/billboards-reader-20260928/`. This supplies reader/corpus evidence for
that checkpoint; it is not a fresh Foundation run or complete Shared acceptance.
Foundation owns the remaining Shared work:

- Fixed-sign DrawnWinding GLB lowering is implemented and adopted by AWE above;
  sign changes, camera-facing behavior and skinned AuthoredFront remain explicit.
  The prior BMT 74/220 `reflected-face-unlowered` count remains historical until
  that consumer adopts and reruns its corpus.
- Narrow the degraded normals report for lit single-sided primitives when
  reflection cannot occur.
- Reduce repeated billboard evidence storage (reported about 23 KB per node)
  without losing provenance or silently exceeding the 4 MiB GLB metadata budget.
- Represent or report negative/zero rest world scale beneath billboards in the
  shared contract/export results; the current diagnostic is reader-side only.

Except for the scoped GLB lowering above, these remain queued implementation items. AWE remains the active
consumer; the Files thumbnail checkpoint above does not complete its migration. Bethesda retains its application and
pin ownership and has released all Shared claims. The three unmerged historical
Shared branches/worktrees named in the mailbox remain preserved pending review.

**Previous checkpoint: compact native preview layout.** Shared `47aac1f` (initial `db89d21`) changes
`NativeSceneDiagnosticControls.cs` and the shared English catalog: warnings retain
a visible summary and move complete selectable text into a native Details flyout.
Source retirement and pane departure dismiss the flyout. AWE `902fc7c` adopts that
exact pin and wraps its retained Files properties in a stock WinUI Expander, with
separate session-only Data/Assets expansion choices. `ArchiveTab.cs` and
`ArchiveTab.Models.cs` contain the wiring; source/preview owners are unchanged.
Final locked Windows Release passes with 23 existing warnings and no errors.
Actual Data/Assets defaults and navigation retention, complete warning wrapping,
Enter/Escape flyout interaction, rasterized OMT picking, automatic source-property
expansion and collapse retaining the selected scene pass. The initial centered
properties/clipped warning findings are repaired; their receipt is retained.
AWE PID56976 remains open in Assets on the second shape with properties collapsed.
Receipts: `CompactSceneAweGui01/02` under `TestOutput/archive-waveform-20260914`.
All handles are terminal. Source changes are committed in canonical checkouts;
other application pins and peer changes are preserved. Narrow layouts/DPI, long
localized warnings and source retirement during an open flyout remain acceptance
gaps. No portable suite repeat for this UI-only change. Next: the existing AWE
ASE/Granny companion and model-thumbnail work; see the component record below.

**Previous checkpoint: companion-aware OMT shapes in AWE Files.** Canonical AWE
main checkout `fc92c26`, tested runtime `1511ba7`, changes `ArchiveTab.cs`, `ArchiveTab.Models.cs`,
`ArchiveModelPreviewRequest/Operation.cs`, `AweOperations.cs`, `OmtAssetSource.cs`
and `OmSceneSource.cs`, with focused operation/source tests and English resources.
The operation reuses Models' existing appearance builder over exact catalog
streams; it does not extract a shape without its material/canvas companions.
`ModelsTab.xaml.cs` also has the separate source-detail catalog selection repair.
Locked portable Release and **56/56** focused cases pass. Windows Release passes
with **zero warnings/errors**. Actual OMT rendering, distinct same-name/same-ID
rasterized picks, localized source properties and independent export checks pass.
PID29616 was left on the second shape with the first checked for export and has
since closed normally for the compact layout build above. The old
PID62504 closed normally. All source edits are committed; all build/test handles
are terminal. Shared runtime/pin remains `d2596c5`; peer changes are preserved.

Files OMT implementation and this scoped consumer check are complete. The compact
warning/viewport work above closes the observed layout defect. ASE/Granny companions, model thumbnails, private-game
parity and broader lifecycle/GUI/platform acceptance remain open. Models' separate
catalog repair compiled but was not exercised by the Files check. Continue the
existing AWE checklist; this does not complete the six-milestone/TB1-TB6 program.
See [exact files, receipts and scope](docs/awe-files-native-models.md).

**Previous checkpoint: native GLB previews in AWE Files (Milestones 3/4).**
AWE main checkout `8fa75ee`, tested runtime `f168087` (implementation `5627cc4`),
uses unchanged exact Shared pin `d2596c5`. Files now executes the existing bounded
GLB importer and Shared native scene/camera/inspection controls. Original archive
occurrences, source snapshots and checked exports remain distinct; no renderer copy.

Portable Release and **53/53** selected preview cases pass, including 15 new model
cases. Final Windows Release has zero warnings/errors. Actual loose/archive models,
occurrence-specific triangle picks, localized source properties, export checks,
Preview/Contents switching and source refresh/reopen pass. GUI sizing/catalog issues
found in the first check are repaired. AWE PID62504 is open on the second archived
GLB; earlier windows closed normally. All source edits are committed in the canonical
application checkout and all build/test handles are terminal.

See [files, receipts and remaining boundaries](docs/awe-files-native-models.md).
The OMT companion work and Models source-detail catalog repair are now implemented
in the current checkpoint above. Continue AWE's existing component checklist.
Model thumbnails, animated/language/mid-decode GUI evidence, wider fidelity,
private fixtures, callable reviews and all remaining six-milestone/TB1-TB6 gates
stay open. Shared runtime and other application pins are unchanged. Peer changes
are preserved; no backup generations, extra checkouts or publication.

**Previous checkpoint: native audio artwork (Milestone 3 / TB2â€“TB3).** Canonical
Shared `d2596c5` supplies bounded Windows artwork through the existing media
thumbnail path and common persistent cache. AWE main `63ad4d6`, tested runtime
`a23bf59`, pins that exact commit. Audio and Files adopt it without separate image
extraction; source leases, duration metadata, note fallbacks and checks remain.

All 44 focused native checks pass. Final AWE Windows Release passes with zero
warnings/errors. Actual Files MP3/WAV artwork, Audio WAV artwork, missing/malformed
fallbacks, durations and check retention through List/Thumbnail switching pass.
Browsing/checking does not select or play audio. AWE PID 43120 is left open in
Audio for review; old PID 44148 closed normally. All source edits are committed
in canonical checkouts and build/test handles are terminal. See
[changed files, exact receipts and remaining scope](docs/native-audio-artwork.md).
Initial native/compile failures and repaired warnings remain recorded. Archive/
live/recovered artwork, mid-extraction replacement, other consumers, current
callable hashes and broader migration/release gates remain open. No backups or
publication; peer Shared/BMT changes are preserved. Continue the existing AWE
component checklist before advancing the consumer order.

**Previous checkpoint: native frustum culling (Milestones 4/6).** Shared runtime
`0f3fd15` skips ordinary draws wholly outside the actual camera clip volume using
cached indexed pose bounds. Sky, billboards and camera-facing skins remain
conservative. Source identities, picking and transparent order remain intact.
AWE main checkout `271c9db` records tested runtime `0841265`, exact Shared `0f3fd15`;
its actual Models viewer renders and picks correctly and is open as PID 44148.
All runtime changes are committed in canonical Shared, adopted through the pin.

Final focused Release build / **45/45** cases pass, no skips (`e45907c`). The
actual GPU run (`e0f2b95`) passes **21 cases / 493 assertions**, submitting **2 of
26** draws with byte-identical output to the independent visible-only reference.
Final gallery compilation passes; AWE locked Windows Release passes with 23
existing warnings and no changed-runtime diagnostic. New test warnings were fixed.
The initial GPU fixture allocation failure remains recorded. All build/test
handles are terminal. See [scope and exact receipts](docs/native-frustum-culling.md).
Private level performance, camera-dependent culling, full migration and release
acceptance remain open. BMT/peer paths are untouched; no backups or publication.

**Previous increment: Textures frame selection (Milestone 3).** AWE runtime
`da84538` extends its existing `TexturePreviewPreparation` adapter to Shared's
bounded frame discovery/decoding and wires the retained `ImagePreviewControl`.
Frames and mips use one latest-only preparation job, source-generation checks,
viewport/channel retention and first-frame/full-resolution export semantics.
Touched files are `TexturesTab.xaml.cs`, `TexturesTab.Details.cs`, the preparation
and details adapters, existing English resources, and focused preparation/details
tests. No Shared runtime change or consumer pin change. Locked portable Release
passes with 14 existing warnings, none in changed files; all **60** focused cases
pass with no skips. Windows Release passes with **zero warnings/errors** and its
actual startup succeeds (PID 49464). Receipts use `TextureFramesAweBuild01`,
`Tests01` and `Gui01` under `TestOutput/archive-waveform-20260914/` (all use the
`TextureFramesAwe` prefix); eight payload hashes identify the GUI. All handles are
terminal. The owner selected the fixture folder in the external picker; actual
Textures interaction passes for red/blue frame switching, one-based details,
100% zoom and Red-channel retention across frame changes, and navigation retention.
The thumbnail stays on the first frame. `Gui01/interaction.json` identifies this
scope. Pan offset, rapid replacement and broader lifecycle acceptance remain open.

The actual GUI exposed a metadata defect: a valid APNG appeared as "Unreadable
header" while its frames decoded. AWE `7366156` limits the existing metadata probe
to the first frame while retaining format metadata (depth, PNG transparency and
palette declarations, TGA alpha). Main checkout `1b3df22` records tested source `e49de8a`, which passes
portable Release (14 existing warnings, none changed) and **19/19** affected
metadata cases, no skips. Receipts use `TextureFramesMetadataAweBuild01/Tests01`.
PID 49464 closed normally; final locked Windows Release passes with **zero
warnings/errors** (`TextureFramesMetadataAweGui01`). Actual startup passes and
the corrected GUI is left open as PID 5432 with no source loaded. Metadata-label
correction passes portable tests; it was not replayed through another folder
picker. All handles are terminal and source edits are committed.
Shared runtime/pin remains `0a5dd2d`; BMT and peer paths remain untouched. Broader
migration and acceptance stay incomplete.

**Previous increment: compressed DDS in native scene import (Milestones 3/4).**
Shared **0a5dd2d** adds `DdsSceneImageDecoder` to the existing GLB image reader.
BC1â€“BC5 UNORM and typed BC7 use the shared tile decoders for every authored mip.
Partial chains, raw samples, independent PNG fallback identity, sampler/UV/material
bindings and source metadata remain. Canonical RGBA8 retains its existing path;
unsupported formats/alpha interpretations remain explicit. No GPU shader or game
rendering policy changed.

AWE tested source **c291db0** pins exact Shared
**0a5dd2df76e24785d57a9be0c0247df243d5bca8**. Its existing Models and thumbnail
routes already call the importer. Actual application tests enter those routes,
check exact mip pixels/native admission and export the retained original GLB
through the registered operation after replacing the source file. No duplicate
application decoder was added.

**Executed:** Shared Release / **72/72** selected import/DDS/mip cases; AWE locked
portable Release / **54/54** consumer cases. No skips. Existing warnings are 104
Shared / 36 AWE; none in changed files. Receipts use `DdsSceneSharedBuild01/Tests01`
and `DdsSceneAweBuild01/Tests01` under `TestOutput/archive-waveform-20260914/`.
See [component scope and evidence](docs/dds-scene-import.md) and AWE's
`docs/shared-dds-scene-adoption.md`. All source changes are committed and every
build/test handle is terminal.

**Current desktop follow-up:** the owner authorized interaction; PID 40592 closed
normally. AWE `45bd444` / Shared `0a5dd2d` now passes locked Windows Release with
zero warnings/errors and starts from its normal output. Actual interaction checks
passed for BC7 mip selection, GIF/APNG frames, keyboard frame choice, live
pseudo-localization retaining the selected frame, native GLB BC7 rendering and
triangle picking. See [current GUI evidence](docs/awt-image-native-gui-20260928.md).

Two small defects found during interaction are repaired in AWE `0f00a94`: its
Preview/Contents selector uses Shared's existing explicit localization binding,
and APNG files enter the existing bounded thumbnail producer. AWE `97b1554` passes
portable Release and 31/31 focused thumbnail/frame checks, then Windows Release
with zero warnings/errors. The final application starts and its unopened/opened
selector captions are visible. Main checkout `cb07310` records the result. AWE
PID 51028 is left running for owner review; Shared runtime/pin is unchanged.
All build/test handles are terminal.

Private game fixtures, broader renderer/lifecycle acceptance, Linux/macOS and
current callable review hashes remain open. BMT and peer dirty paths remain
preserved; no backups or publication. All six milestones and TB1-TB6 remain active.

**Previous increment: Shared BC7 DDS and AWE image adoption (Milestone 3).**
Shared **7a236d0** (implementation **3f95d5a**) uses the existing Bethesda codec
version, BCnEncoder.Net 2.2.0, through bounded block reads. Typed DXGI 98/99 retain
raw samples and sRGB metadata; reserved no-mode blocks follow Direct3D zero output.
Header-only inspection and top-only stream decoding preserve valid top images
when lower mip data is damaged. Existing packed/mip behavior remains. BC6,
typeless BC7 and native GLB texture admission remain separate.

AWE tested source **db8983c** (implementation **44a3c10**) pins exact Shared
**7a236d0734e47e464bcf8e8604c721721d4a1862**. Its actual DDS adapter, Archive,
loose-image and thumbnail probes use Shared; PNG preparation shares the pixels.
Legacy mask arithmetic, metadata, source bytes and stream advancement remain.
All implementation and lock edits are committed in the canonical main checkouts.

**Executed:** locked Shared Release / **162/162** DDS cases and locked AWE portable
Release / **114/114** consumer cases pass, no skips. Shared has 104 existing
warnings and AWE 36, none in changed source. Upstream MIT licenses and scoped
notices are present in both built consumers. The seven Shared and two AWE locks
add only the exact codec and Toolkit dependency versions. Receipt prefix: `Bc7`,
under `TestOutput/archive-waveform-20260914/`. See [component record](docs/dds-bc7-adoption.md)
and AWE `docs/shared-bc7-dds-adoption.md`.

**Follow-up:** the owner authorized normal closure of PID 40592. Current Windows
build/startup, image mip selection and native compressed GLB rendering are recorded
at the top of this file. Export interaction, private BC7 corpus, Linux/macOS and current
callable review hashes remain gaps. All build/test handles are terminal. BMT,
peer dirty files and other application pins are preserved; no backups, payload
copies or publication. All six milestones/TB1-TB6 remain active.

**Previous increment: explicit multi-frame image inspection (Milestone 3).**
Shared **69850e5** passes Release and **76/76** frame/thumbnail cases. Its existing
decoder now reads seekable inputs directly, avoiding ImageSharp's whole-input
staging. Bounded frame discovery/selection covers GIF/APNG/WebP and uniform classic
TIFF; unsupported layouts and count/pixel-storage limits remain explicit. The
existing native image control owns a live-localized frame selector, without
introducing autoplay or another preview owner.

AWE main checkout **8b6bc9f** records runtime **9d9e8b9** with that exact Shared pin. Archive/Files
uses its retained input, serialized frame/mip decode and latest-result publication.
First-frame fallback, DDS mips, zoom/channels, checks and original exports remain.
Its portable Release and all **117** selected consumer cases pass with no skips;
`ImageFramesAweGui01` stops at output copy because running AWE PID 40592 locks
six shared DLLs (MSB3021/MSB3027). That historical failure remains recorded;
the current Windows build/startup now passes. Active source edits are committed. Shared's 106
and AWE's 37 existing build warnings remain, with no changed-file diagnostic.
Receipts use `ImageFramesSharedBuild02/Tests02` and `ImageFramesAweBuild01/Tests01`;
initial repaired failures remain.
The owner subsequently resumed desktop interaction; frame and live-localization
checks are recorded at the top of this file. See [component scope](docs/image-frame-selection.md) and AWE's
`docs/shared-image-frame-selection.md`. BMT and peer dirty paths are preserved;
no backups, payload copies or publication.

**Completed increment: AWE Recovery results table (Milestones 2/5).** Main
**77d3220** records runtime **ff65939**, exact Shared **be912d0**. Recovery adopts
the same shared native table for seven sortable metadata columns, numeric nullable
offsets/lengths and cell copying. Failure rows, original occurrence identity,
selected details and the complete original-order Export All source remain intact.
Files: `RecoveryTab.xaml`, code-behind/table composition, `RecoveryAssetRow.cs`
and three keys in the existing catalog. The old extra filter projection is removed.
No portable processing, CLI or test source changed; no portable suites repeated.

**Executed:** `RecoveryTableAweGui01` passes Windows Release at ff65939 with **zero
warnings/errors** and six payload hashes. The GUI was compiled, not launched;
actual resizing/copy, horizontal scrolling/virtualization, localization, selection,
rescan and shutdown interaction remain open. See AWE
`docs/shared-recovery-results-table.md`. All handles are terminal and source edits
are committed. Continue remaining AWE work across all six milestones/TB1-TB6;
neither these table components nor prior increments complete the application.

**Completed increment: native Scripts table adoption (Milestone 5).** Shared
**be912d0** extends existing `SortedTableView`, `FileTableBehavior` and `TableState`
with guarded publication, a completion callback and explicit borrowed source
replacement. AWE main **ef83bf7** records runtime **fdd85bc**, initial **5c0d38f**,
with that exact pin. Its central list adopts shared sorting, filtering, resizing
and cell copy using schema-specific numeric/text cells. The second item-filter
projection is removed. Original indices, raw text, duplicate rows, reference
navigation, logical selection, dialogue and export order remain intact.

**Executed:** Shared Release (45 existing warnings, none changed) / **35** table
cases pass. Initial AWE Release / **46** projection, presentation, search, export
and dialogue cases pass. Its one new analyzer warning is repaired in fdd85bc;
final portable Release (14 existing warnings, none changed) / **6** affected cases
pass. Windows Release at fdd85bc has **zero warnings/errors**, with six actual DLL
hashes retained. Receipts: `ScriptsTableCoreBuild01`, `CoreTests01`, `AweBuild01/02`,
`AweTests01/02`, `AweGui01` under `TestOutput/archive-waveform-20260914/` (all use the
`ScriptsTable` prefix). All handles terminal. GUI compiled, not launched; actual
sorting/resizing/copy, narrow layout, selection/dialogue retention and localization
remain interaction gates. Callable review fingerprints need refresh. AWE's
`docs/shared-script-item-table.md` records scope and evidence. BMT and peer dirty
paths remain untouched; no backups, payload copies, pushes or releases.

**Completed increment: shared finite PCM loop export (Milestone 3).** Shared
runtime **ccd30fa**, verified/pinned **d45e72f**, owns AWE's exact byte splicing,
common RIFF header, 64 KiB stream copy and source-position restoration through the
existing WAVE exporter. AWE runtime **0745764**, main **1138860**, removes its
copy and retains its game-specific first-loop admission, inclusive endpoints,
preview repeat policy and existing caller ownership. No application regression
tests or CLI behavior changed. Framework source is in canonical Shared only.

Changed Shared files: `Media/Audio/WaveExporter.cs`, `PcmWaveFormat.cs`,
`PcmWaveLoopPlan.cs`, the scoped audio NOTICE and three Core.Tests files. AWE
changes only `Core/Formats/Audio/WaveLoopRenderer.cs`, its exact Shared pin and
`docs/shared-pcm-loop-export.md`.

**Executed:** `SharedWaveLoopCoreBuild02` passes with 45 existing warnings, none
in changed files; CoreTests02 passes all **22** exporter cases. AWE Build01 passes
with 37 existing warnings, none in changed files; AweTests01 passes all **51**
selected cases with no skips, including the unchanged checks of all 50 looped
game sounds. AweGui01 passes Windows Release with **zero warnings/errors** and
six actual DLL hashes. Full receipt prefix is `SharedWaveLoop`, under
`TestOutput/archive-waveform-20260914/`. Initial Core Build01 and Test01 retain the
fixture failure and stopped wait; d45e72f repairs only the test fixture, leaving
production code unchanged. The GUI was compiled, not launched for this increment.

All handles are terminal and this increment's edits are committed. Actual loop
playback, source/pane/window retirement interaction, broader AWE native fidelity
and release/platform acceptance remain open. Old WAVE callable fingerprints do
not certify the changed source; refreshed review coverage remains Milestone 6.
Continue remaining AWE migration within all six milestones and TB1-TB6. BMT source,
pins/worktrees and the three peer dirty paths are preserved; no backups, payload
copies, public pushes or releases.

Completed increment: Shared latest-result scheduling and AWE same-model camera
retention. Shared runtime **b2417dd**, verified checkpoint **38addc6**, passes
Release and **22/22** focused cases. AWE main **d7a62a5** records portable-tested
**aee1f07**, GUI-tested **b3b39f9**, with exact Shared pin **38addc6**.

AWE's duplicate scheduler and its tests have moved to canonical Shared Core.
Archive, Audio, Gen4, Models, Scenes and Textures instantiate that implementation.
Textures uses one preparation slot; superseded queued requests do not decode.
Its source lease is acquired inside admitted preparation and released before the
shared job signals completion. All admitted work drains during shutdown. Other
users retain overlapping/context-bound preparation. Models retains the native
camera/mode through animation, collision and explicit-clip changes for the same
model and source; fresh selections frame normally. Existing export invalidation
and stale fallback guards remain.

Shared changed `Core/Concurrency/LatestOnlyJob.cs`, its scoped NOTICE/project
entry, and two Core.Tests files. AWE changed the six consuming tab classes,
removed the application scheduler/test copy, updated ArchivePreviewMipTests's
import and pinned Shared. No game readers, codecs, source policy or CLI changed.
AWE's `docs/shared-preview-scheduling-and-camera.md` records complete scope.

**Executed:** `SharedLatestJobCoreBuild02` passes (45 existing warnings, none in
changed files); CoreTests01 passes all **22** cases. `SharedLatestJobAweBuild01`
passes (37 existing warnings); AweTests01 passes all **35** selected archive/image/
source cases at aee1f07. `SharedLatestJobAweGui02` passes at b3b39f9 with **zero
warnings/errors**, six actual payload hashes retained. All receipts are under
`TestOutput/archive-waveform-20260914/`. Initial test-array and GUI analyzer
warnings were repaired and their receipts retained. GUI cleanup touched no portable
code, so already-passing portable tests were not repeated.

All handles are terminal; no source edits remain active. The GUI was compiled,
not launched for this increment. Actual option/mip interaction, rapid switching,
source replacement and window-close checks remain open alongside broader AWE
native fidelity and release/platform gates. Continue the remaining AWE migration;
all six milestones and TB1-TB6 remain incomplete. Framework changes are in canonical
Shared, adopted through the immutable submodule. BMT source/pins/worktrees and
peer dirty paths are preserved; no new backups, payload copies, pushes or releases.

| Checkout                                                     | Runtime/adoption checkpoint and pin                                         | Current work                                                                                |
| ------------------------------------------------------------ | --------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------- |
| `C:/dev/Multitool/Multitool.Shared` (`main`)                 | Verified **d45e72f6ecf44bd5fcd509d8a23c037c77f4de07**, runtime ccd30fa      | Shared finite PCM loop writer implemented; 22 exporter cases pass.                          |
| `C:/dev/Multitool/AweMultitool` (`migration/foundation-pin`) | Main **1138860**, GUI/portable-tested **0745764**, exact Shared **d45e72f** | Shared PCM loop writer adopted; 51 consumer/corpus cases and zero-warning GUI Release pass. |

Previous completed increment: native two-sided skins (Milestone 4), AWE Models
format filters and Archive/Files DDS mip selection (Milestone 3). Shared runtime
is **b0bb283**; AWE main **db436ab** records GUI-tested runtime **4f40ced** and
portable-tested **8c322a1**, with that exact Shared pin. Implementation, actual
consumer integration and interactive/release acceptance remain distinct.

Shared Release and all 33 selected native cases pass. The actual GPU payload
passes 19 raster cases plus mounted lifetime, 58 query batches, six independently
checked lighting readbacks and 462 assertions including final retirement. Both
camera sides retain geometric picking and the existing lit/normal-mapped shading.
See [native scope and receipts](docs/native-two-sided-skins.md).

Models now has shared format-checkbox filters that retain preview/check state and
count unopened OMT shapes. Archive/Files exposes authored DDS mips in the existing
shared image control. One decode runs at a time; canceled work drains before the
prepared original and source lease retire. Bad lower chains keep mip 0 with a
diagnostic. The adapter preserves channels/zoom/pan and original-entry exports.
Changed application files are ModelsTab.xaml/code/Filters.cs, ArchiveTab.cs,
ArchivePreviewOperation/Request/Result.cs, ArchiveImagePreviewInput.cs and strings.
AWE's docs/models-filters-and-archive-mips.md records the implementation and limits.

`NativeBrowserAweBuild02` and all **111** cases in `NativeBrowserAweTests01` pass
at 8c322a1; that build reports 14 existing warnings and none in changed files.
`NativeBrowserAweGui02` passes at 4f40ced with **zero warnings/errors** and six
actual payload hashes retained. The latter changes GUI-only annotations and the
explicit cleanup snapshot; portable code is unchanged. Initial Build01's xUnit
overload/analyzer failures and Gui01's corrected warnings remain in the receipts.

All build/test processes are terminal; no source edits remain active. The GUI was
compiled, not launched for this increment. Actual category/mip keyboard, language,
resize and source-replacement interaction, broader engine/corpus fidelity and
publish/platform acceptance remain open. Continue remaining AWE workflow/native
work; other applications retain their pins. No BMT edits, backups or publication.

Last completed component: streamed deferred raw-GLB export (Milestone 3). Changed source
is committed: Shared `Media/Models/GltfExporter.cs` adds the stream API over the
existing Core `StagedStreamExport`; AWE `ModelExportOperation.cs` retains one open
input through publication, and `GlbSourceRead.cs` owns the header check shared with
`ModelPreviewBuilder.cs`. This removes an input-sized byte array from deferred raw
exports. Prepared scene encoders and native preview requests remain independent.
All framework edits are in canonical Shared; AWE consumes the exact submodule
commit. That export component has no active edits; its build/test handles are terminal.

Shared Release at d30f97b passes with 106 existing warnings, none in changed files;
all 38 selected stream/export/fingerprint cases pass. Borrowed offset/nonseekable
inputs, at-most-64-KiB reads, truncation, excess bytes, cancellation, failure cleanup
and overwrite policy pass. AWE Release at f357737 passes with 37 existing warnings,
none in changed files; all 76 selected raw-export, model operation/job, preparation
and capture-command cases pass. Its thirteen new cases include same-file output,
retired handles, malformed-header rejection before directory creation and a 16 MiB
copy generated and checked with fixed buffers. Windows GUI Release has zero
warnings/errors; actual payload hashes retained. Compiled, not launched for this component.
See [scope and receipts](docs/bounded-glb-preparation.md#streamed-deferred-raw-exports).

Remaining native boundaries: single-sided AuthoredFront skin culling,
mesh-level post-skin facing and sky joints remain unsupported. BMT's post-skin
billboard pattern uses a posed-bounds pivot and detected front; it is not
interchangeable with Shared's typed authored-pivot contract. Engine/corpus visual
parity, native UI interaction and previous Blender gaps remain separate gates.

Preceding GLB preparation increment: Shared **3b7bfa0**, AWE **150c111**.
Native preview/thumbnail/capture reads enforce the existing 256 MiB input bound
before allocation, and Shared no longer clones the complete input before import.
Release and 120 Shared / 106 AWE cases passed; GUI Release had zero warnings/errors,
compiled, not launched. The allocation fixture added 8,388,640 allocated bytes for
8,388,604 extra source bytes, consistent with the retained vendor BIN allocation.
Compatibility capture and explicitly retained raw previews still hold their source
buffers; no blanket elimination of all materialization is claimed.

Paused BMT source, worktrees and pins remain preserved. Other consumers retain
previous pins. No backups, clones or public pushes. Full application migration,
quality coverage and release acceptance remain incomplete. OMT concave admission
is not a missing feature: the format requires convex polygons and the existing
ordered-fan restriction is intentional.

Previous component: facing-joint skinning, Shared runtime **f389e25**, verified
**397bfca**, AWE **a4e34c0**. Core 82, Media 56, native 51 and AWE 161 cases passed.
The actual GPU payload passed 16 raster cases plus mounted ownership, 31 query
batches / 256 assertions, normal closure and complete retirement. AWE GUI Release
had zero warnings/errors; compiled, not launched for that component. See
[implementation and boundaries](docs/native-facing-joint-skins.md). Mesh-level
post-skin facing, sky joints and AuthoredFront skin culling remain explicit gaps.
Native DDS GUI interaction and the earlier AuthoredFront Blender render acceptance
also remain pending.

Preceding component: authored DDS mip selection in AWE Textures is implemented
and adopted. Shared owns `Media/Images/DdsImageDecoder`, `DdsMipChainInfo`,
`DdsMipLevelInfo`, `WinUI/Images/ImagePreviewControl`, `ImageMipOption` and
common captions. AWE owns the thin `DdsFile` interpretation adapter,
`TexturePreviewPreparation`, Textures selection and detail presentation.
Selected-level decoding skips other stored payloads and uses bounded buffers.
AWE retains floor-scaled masks, valid top-level fallback with a diagnostic,
channel/zoom preferences and full-resolution export semantics. No generated
mips or new thumbnail recipes. See [behavior and limits](docs/dds-mip-preview.md).

Shared Release passes at **9598265** with 104 existing warnings and none in
changed files. All **175** selected DDS/packed-pixel cases passed at **2ef42eb**;
the **42** mip cases pass again after the analyzer-only cleanup. AWE portable
Release at **93e61f6** passes with 14 existing warnings; all **343** selected
DDS/image/texture-export/model/CLI cases pass. Windows GUI Release has **zero
warnings/errors**, and the built AWE starts with its native workspace tree.
The desktop screenshot did not correspond to the selected AWE window, so no
input was sent and actual mip interaction remains pending. The newly launched
AWE process was retired; this is not normal-close lifecycle evidence. Source,
payload hashes and the startup tree are in `DdsMipAweInteraction01`.

All build/test handles are terminal and source editing is released. Next:
actual native mip/channel/zoom and source-replacement interaction when desktop
capture is usable, then remaining AWE workflow/native gates. No component or
application migration is declared complete from compilation alone.

The preceding Blender reflected-face runtime is **f946409**, with maintained
test repairs through **d621afb**. Version 7 distinguishes per-instance
AuthoredFront/DrawnWinding construction; older packages retain their behavior.
Release and **76 selected portable C# cases pass**. Complete DrawnWinding
export/save/reopen/render passes at **0df522e** (36 geometry and 64 pixel
observations); the existing ten-rule typed-facing test passes again at
**9e37850** (195 observations). All **108 importer methods** are covered by
run 02 plus the eight repaired bind-projection cases in run 03.

AuthoredFront's complete rendered check remains pending. Run 04 refused its
readback start below 5 GiB; run 05 timed out waiting for a 5.5 GiB per-run
admission floor. Earlier driver/test-harness failures are retained. The render
child cap is now 3 GiB plus a 2 GiB reserve; the successful DrawnWinding run
measured a 2.22 GiB peak job footprint. Default build admission remains 4 GiB.
See [implementation and evidence](docs/blender-reflected-face-culling.md).

AWE now adopts these Shared changes at **9598265** with the consumer checks
above; the separately pending AuthoredFront render evidence remains a gap. Missing-material defaults, AuthoredFront skins, reflected
lighting/normal-map fidelity and broader engine/corpus parity remain gaps.
All build/test handles are terminal while source editing proceeds. Peer dirty
paths and paused Bethesda worktrees/pins are preserved.

Version 6 packages construct typed facing with stock Blender constraints and
simple expression drivers. Source actions stay on controllers; descendants
inherit faced placement. Declared cone/near-ball branches, reflection, pivot,
anchor and sampled determinant signs survive save/reopen with automatic script
execution disabled. The real fixture covers all ten constructions, nested and
animated nodes, nonuniform scale and nondefault front axes. Repeated requests
are byte-identical. The comparison is against ideal Core geometry, not engine
Float32 arithmetic. See [implementation and evidence](docs/blender-typed-billboard-presentation.md).

The run repaired Blender's unsigned world-scale driver assumption and a Core
near-ball drift: an unchanged facing result now retains its world and inherited
correction exactly. Existing transform assertions were not relaxed. Native
presentation, culling and picking from the preceding component remain in place;
see [native evidence](docs/native-typed-billboard-presentation.md).

Remaining beyond this component: source-specific reader/engine parity,
camera-affected skinning and remaining AWE native/workflow gates. Oblique
front/up/reflection directions, sheared/singular sampled bases and uncertified
threshold neighborhoods remain explicit limitations. No full migration, rendered
culling parity, clean publish or platform completion is claimed.

Clock Part B retains public tuple APIs, preserves perceptible steps, and reports the
2^-11-second tier separately from value and key-placement error. The first Blender
check exposed four redundant proof-boundary intervals around a continuous ramp.
`7cb72eb` compacts exactly matching affine continuations before key emission without
loosening admission, error bounds or the failing test. Authored knots and real loop
jumps remain. New linear/cubic and segmented/ordinary API cases cover this repair.

PREMUL selection is per portable base-texture use. Actual render-state equations,
alpha tests, explicit source layers, data/non-base and opaque inputs retain packed
channels. Mixed uses share one payload extraction and own separate image datablocks.
The 28 C# routing cases and 90 importer test methods pass; importer tests mock Blender
surfaces and do not establish rendered texel/filtering fidelity. PREMUL fidelity rows
remain Degraded with a 1/255 allowance and unknown observed error.

All checks are terminal and the DDS component is committed in canonical Shared
and AWE main. Default 4 GiB admission, isolated compilation and one node remain;
only the documented Blender run raised its admission floor.
Original Bethesda worktrees, its application checkout/pin and peer dirty paths are
preserved. No backup generations, payload copies, new worktrees or public pushes.

Verified files for the PNG-preparation component: Shared `Png/PngExporter`,
`ImageAlphaAnalyzer`, `ImageAlphaFacts` and focused tests; AWE `LooseImageFile`,
`ITextureSource`, `LooseTextureSource`, `TextureSourceCache`, `GameTextureLibrary`,
`GrannyTextureLibrary` and focused tests. Shared Release and all 23 scoped tests pass. Those earlier component checks remain source-scoped.

Verified runtime files for the preceding decoder component:

- Shared: `Media/Images/ImageFrameDecoder.cs`, `ImageThumbnailDecoder.cs`.
- AWE: `LooseImageFile`, `ITextureSource`, `LooseTextureSource`,
  `TextureSourceCache`, `TexturesTab`, `SceneArtLibrary`,
  `GrannyModelSourceTextures`, `ArchivePreviewOperation`, `TextureExportOperation`.
- Regression details: AWE `docs/bounded-image-thumbnails.md`.

Framework source is edited only in canonical Shared. Consumer submodules adopt
exact committed source; other application pins are not moved implicitly.

## Latest verification

Receipts are under canonical Shared `TestOutput/archive-waveform-20260914/`.

| Receipt                                                     | Scope and result                                                                                                                                                                                                                                                                                                            |
| ----------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `FacingSkinAweBuild01/Tests01/Gui01`                        | a4e34c0, exact pin 397bfca: portable Release (37 existing warnings), all 161 selected cases, Windows GUI Release (zero warnings/errors). GUI payload hashes recorded; not launched in this component.                                                                                                                       |
| `FacingSkinCoreBuild02/Tests01`                             | f3b6e71: Release, 45 existing warnings; all 82 selected geometry/presentation/inspection cases pass. Runtime f389e25 unchanged.                                                                                                                                                                                             |
| `FacingSkinMediaBuild01/Tests01`                            | 397bfca: Release, 83 existing warnings; all 56 selected normal/tangent/sample/cancellation cases pass, including zero allocation normal evaluation.                                                                                                                                                                         |
| `FacingSkinNativeBuild04/Tests03`                           | 397bfca: Release, 25 existing warnings; all 51 selected native policy cases pass. Earlier fixture failures are retained and explained in the component record.                                                                                                                                                              |
| `FacingSkinGalleryBuild01/Gpu01`                            | 397bfca: Windows Release (seven existing warnings); actual matching GPU payload passes 16 raster + one mounted lifecycle case, 31 queries, 256 assertions; no failures, all sources/leases/device released, normal closure. No physical click/drag claim.                                                                   |
| `DdsMipSharedBuild01/Tests01`, `Build02/Tests02`            | Shared **2ef42eb** passes Release and 175 selected cases; cleanup **9598265** passes Release (104 existing warnings, none in changed files) and all 42 mip cases. Two introduced diagnostics were fixed without changing pixel behavior.                                                                                    |
| `DdsMipAweBuild02/Tests02/Gui01`                            | AWE **93e61f6**, pin **9598265**: portable Release (14 existing warnings), 343 selected cases, and Windows GUI Release (zero warnings/errors) pass. Build01 at 17bddf3 exposed three new diagnostics, repaired in 93e61f6. Tests01 rejected an invalid filter and ran no tests.                                             |
| `DdsMipAweInteraction01`                                    | Same built AWE starts and exposes the native workspace tree. Screenshot did not correspond to the selected AWE window; no input sent, mip interaction remains pending. Payload hashes and startup tree retained; only the newly launched app process retired.                                                               |
| `ReflectedFacesBlenderIntegration04`                        | **0df522e**: complete DrawnWinding case passes; AuthoredFront readback refused below 5 GiB. Measured peak job memory 2,382,577,664 bytes.                                                                                                                                                                                   |
| `ReflectedFacesBlenderIntegration03`                        | **9e37850**: existing typed-facing integration passes (195 observations); new reflection cases exposed a test-only JSON logging error repaired in 0df522e.                                                                                                                                                                  |
| `ReflectedFacesBlenderIntegration05`                        | **d621afb**: 5.5 GiB per-run admission timed out; no tests executed. Default floor unchanged.                                                                                                                                                                                                                               |
| `ReflectedFacesPythonTests02/03`                            | 108 methods covered: run 02 passed 107 but exposed an omitted AST test-loader helper; d621afb repairs it and run 03 passes all eight affected cases.                                                                                                                                                                        |
| `ReflectedFacesBlenderBuild02/Tests01`                      | **56c5f3a**: Release succeeds with seven unchanged-file warnings; all **76** selected portable tests pass. Build01 at 9801ea6 exposed the embedded-test quoting error, fixed in 56c5f3a.                                                                                                                                    |
| `ReflectedFacesBlenderIntegration01`                        | **56c5f3a**: three explicit cases did **not pass**; the required Blender process starts were refused below 4 GiB. No new complete-export geometry or pixel acceptance is claimed.                                                                                                                                           |
| `ReflectedFacesPythonTests01`                               | **56c5f3a**: admission timed out; Python tests did not execute.                                                                                                                                                                                                                                                             |
| `ReflectedFaceProbe01` / `ReflectedFaceProbe02/Attempt02`   | Standalone Blender 5.1.1 EEVEE renders establish native handedness; the normal-preserving graph passes 16 saved/reopened observations. DrawnWinding runtime correspondence now passes Integration04; AuthoredFront remains pending.                                                                                         |
| `TypedFacingAweBuild01/Tests01/Gui01`                       | Tested **76d1dc2**, exact Shared **c7bb6e9**: portable Release (37 existing warnings), all **227** selected cases and Windows GUI Release (zero warnings/errors) pass. GUI compiled, not launched; main **5579066** adds the adoption record.                                                                               |
| `TypedFacingBlenderBuild04/Integration04`                   | **c7bb6e9**: Release passes with two existing warnings. Real Blender 5.1.1 saves/reopens all ten constructions; 13 placements Ã— 15 camera/time requests = **195** matrix/geometry observations, exact determinant signs and repeatability, no playback callbacks.                                                          |
| `TypedFacingCoreBuild01/Tests01`                            | **c7bb6e9**: Core Release (45 existing warnings), all **42** focused presentation cases pass; exact unfaced original/inherited correction retained.                                                                                                                                                                         |
| `TypedFacingBlenderTests01`                                 | **805d4c7**, unchanged C# construction/reporting through c7bb6e9: all **102** portable classification/package/animation cases pass.                                                                                                                                                                                         |
| `TypedFacingPythonTests01`                                  | **c7bb6e9**: all **96** importer methods pass with mocked Blender surfaces.                                                                                                                                                                                                                                                 |
| `TypedBillboardAweBuild01/Tests01/Gui01`                    | Tested `761a9a0`, exact Shared `f9b94be`: portable Release (37 existing warnings), all **227** model/CLI/Granny cases, Windows GUI Release (zero warnings/errors) pass. Pinned native renderer compiled/copied by the GUI build; AWE not launched.                                                                          |
| `TypedBillboardCoreBuild02/Tests02`                         | `91cf768`: Release, 45 existing warnings; all **229** selected pose/presentation/inspection cases pass. Initial two compatibility failures were repaired without changing their tests.                                                                                                                                      |
| `TypedBillboardNativeBuild01/Tests01`                       | `f9b94be`: Release, 25 existing warnings; all **109** selected native admission/presentation/inspection cases pass.                                                                                                                                                                                                         |
| `TypedBillboardGalleryBuild01/Gpu01`                        | `f9b94be`: Windows Release passes; five existing code warnings and two NU1900 warnings. Actual matching GPU payload passes **15 raster cases + one mounted lifecycle case**, 27 query batches, 227 final assertions; sources and graphics leases released, normal closure, no failures. No physical click/drag acceptance.  |
| `FacingFoundationAweBuild01/Tests01/Gui01`                  | Tested AWE `257bd4b`, main `74f00b7`, exact Shared `1ce2229`: portable Release passes with 37 existing warnings; all 227 selected model/CLI/Granny cases pass; Windows GUI Release passes with zero warnings/errors. Compiled, not launched.                                                                                |
| `FacingFoundationCoreBuild02/Tests02`                       | Runtime `7cb72eb`: Release passes with 45 existing warnings; all 140 selected clock, billboard, reflected-face and source-node cases pass. Later `1ce2229` changes only a private Blender collection parameter.                                                                                                             |
| `FacingFoundationMediaBuild02/Tests03`                      | `1ce2229`: GLB/Media Release and all 301 selected clock/property/carrier cases pass. Tests01 had an invalid runner filter and executed no cases; corrected Tests02 passed before the clock continuation repair.                                                                                                             |
| `FacingFoundationBlenderBuild03/Tests02`, `Build04/Tests03` | `7cb72eb`: all 194 selected clock/matrix/property/package/billboard/PREMUL cases pass. Final `1ce2229` build passes with two existing warnings and all 28 affected PREMUL cases pass; no changed-file diagnostics. Initial Tests01 had one real clock failure, retained with diagnostic evidence and repaired in `7cb72eb`. |
| `FacingFoundationPythonTests01`                             | Importer source `5ff50b5`, unchanged through `1ce2229`: all 90 Python methods pass, including per-use alpha ownership, schema admission, numeric animation, bind projection, display blending and transmission. Mocked Blender surfaces; no rendered comparison.                                                            |
| `SignedAllowanceAweBuild02`                                 | AWE `f928978`, Shared `e50a1d9`: portable Release passes with 14 existing warnings. `SignedAllowanceAweTests01` timed out before executing tests at the 4 GiB admission floor; GUI check did not start. Build01 was interrupted without a terminal receipt; its partial output is preserved.                                |
| `SignedAllowanceCoreBuild02/Tests02`                        | Shared `e50a1d9`: Release passes with 45 existing warnings, no changed-file diagnostic; all 17 focused cases pass.                                                                                                                                                                                                          |
| `SignedAllowanceMediaBuild01/Tests01`                       | Shared runtime `b4f83c8`: Release passes with 81 recorded warnings, no changed-file diagnostic; all 25 signed-lane cases pass. Later `e50a1d9` changes only Core/Blender test code.                                                                                                                                         |
| `SignedAllowanceBlenderBuild02/Tests02`                     | Shared `e50a1d9`: Release passes with two existing warnings, no changed-file diagnostic; all 62 signed-lane, layer, bind and skin cases pass.                                                                                                                                                                               |
| `ImageChannelsAweBuild02` / `ImageChannelsAweTests01`       | AWE `7575c69`, pin `35fd68f`: portable Release passes with 14 existing warnings and no changed-file diagnostic; all 217 selected cases pass. Windows GUI Release also passes with zero warnings/errors (`ImageChannelsAweGui01`), compiled not launched.                                                                    |
| `ImageChannelsSharedBuild01` / `ImageChannelsSharedTests01` | Shared `35fd68f`: Release passes with 102 existing warnings and no changed-file diagnostic; all 31 channel/pixel cases pass.                                                                                                                                                                                                |
| `ArchiveMediaOmtAweBuild02` / `ArchiveMediaOmtAweTests02`   | AWE `972825a`, pin `96fd21c`: portable Release passes with 14 existing warnings and no changed-file diagnostic; all 189 selected cases pass. Later Windows GUI compilation passes at `7575c69` below.                                                                                                                       |
| `OmtEncodingCoreBuild01` / `OmtEncodingCoreTests01`         | Shared `96fd21c`: Release passes with 45 recorded warnings and no changed-file diagnostic; all 13 binary-reader cases pass.                                                                                                                                                                                                 |
| `TexturePngSharedBuild01` / `TexturePngSharedTests01`       | Shared `df41387`: Release passes with 102 existing warnings and no changed-file diagnostic; all 23 PNG/alpha cases pass.                                                                                                                                                                                                    |
| `TexturePngAweBuild01` / `TexturePngAweTests01`             | AWE `82fa52f`: portable Release passes, 37 existing warnings and no changed-file diagnostic; 170 selected cases pass, seven explicit corpus cases excluded.                                                                                                                                                                 |
| `TexturePngAweGui01`                                        | AWE `82fa52f`, pin `df41387`: Windows GUI Release passes, zero warnings/errors; compiled, not launched.                                                                                                                                                                                                                     |
| `ImageFrameSharedBuild01` / `ImageFrameSharedTests01`       | Shared `d78cacb`: Release passes, 102 existing warnings and no changed-file diagnostic; all 29 decoder tests pass.                                                                                                                                                                                                          |
| `ImageFrameAweBuild02` / `ImageFrameAweTests02`             | AWE `88bae11`, runtime `caaf214`: portable Release passes, 14 existing warnings and no changed-file diagnostic; all 222 selected image, thumbnail, export, scene-map and Granny reader/builder cases pass.                                                                                                                  |
| `ImageFrameAweGui01`                                        | AWE `88bae11`: Windows GUI Release passes with zero warnings/errors; compiled, not launched.                                                                                                                                                                                                                                |
| `FirstFrameAweGui01`                                        | Earlier AWE `23cab48` / Shared `b2ccb51`: Windows GUI Release passes, zero warnings/errors. Ordinary GUI startup subsequently succeeded; folder-picker interaction was stopped with Escape. This is not acceptance of the new source.                                                                                       |

Builds use default 4 GiB admission, isolated compilation, one node and existing
restore assets. No clean restore, publish, Linux/macOS or broad corpus result is
inferred from these checks. No desktop interaction is running.

## Next acceptance and remaining scope

The current tested source/pin, Windows build and focused desktop checks are recorded above.
The earlier `93e61f6 / 9598265` Windows/343-case checkpoint is historical evidence,
not a verification of the current payload. Continue actual AWE native/GUI
acceptance and remaining workflow implementation. Existing AWE
operations already delegate packaging and result formatting to Shared; no version
assumptions or retired blend reason-code dependencies required an application repair.
Typed billboard native scheduling, rigid rendering and reflected-culling integration
now pass focused Core/native/GPU checks. Billboards phase 2 still needs camera-affected
skins, Blender constraints/culling, reader adapters and engine/fixture parity.
The preserved research includes later corrections to the revision-4 proposal; its
numerical emulations do not substitute for real Blender or engine evidence.

The channel control is implemented and adopted in AWE Textures/Archive/Files.
Next native acceptance is actual channel selection, hidden RGB/alpha presentation,
replacement/clear, keyboard, localization, resizing and zoom/pan retention. No
channel-control desktop interaction was attempted for that earlier increment. The 64 MiB media-admission
repair preserves image and archive read bounds; actual native playback above the
former limit remains unverified. Continue
AWE's remaining native/domain and processing integration. Native browser mode/focus,
collapse, source replacement, media lifecycle, localization and DPI interaction
remain open where no actual consumer evidence is recorded. Preserve richer
renderer fallbacks until matching material/animation/inspection parity passes.
Full ownership/complexity/analyzer coverage, clean recursive publish and platform
validation remain outstanding. Advance to the next application only after AWE's
applicable integration gates pass; do not equate this component with migration.

Foundation owns Shared work; Bethesda has resumed its application pass according
to the canonical mailbox. BMT application work/pins remain preserved. Read the
current [coordination file](INTER-SESSION.md) before shared changes.
D1 additive set B is owner-confirmed. Independent GLB/Blender outputs, reported
loss bounds, no dropped clips, retained writer rules and no feature flags remain
requirements. Higher-degree Granny scale/shear and broader corpus/engine fidelity
retain their recorded evidence gaps.

## Plan and historical evidence

- [Completion program](docs/completion-program-2026-09-12.md)
- [Serial migration and accepted revisions](docs/serial-application-migration.md)
- [Application workflows](docs/application-migration-workflows.md)
- [Shared component ledger](docs/shared-foundation.md)
- [Thumbnail and waveform additions](docs/browser-thumbnail-waveform-scope.md)
- [Model-export design and ownership](docs/model-export-coordination.md)
- [Consolidated handoff and original source documents](docs/foundation-handoff-2026-09-22.md)
- [Historical checkpoints and source-scoped receipts](WORKING-HISTORY.md)

Keep this file focused on current source, active files, latest results and the next
action. Update those sections in place. Preserve meaningful superseded evidence
in the history or component record without treating old measurements as new checks.

## Operating constraints

Use ordinary Git checkpoints; routine full backups, new clones/worktrees and
payload copies remain suspended. Keep private corpora external. Do not edit a
repository during its live build/test. Preserve peer-owned mailbox/handoff work
and the preexisting `WinUI.Direct3D12/LICENSE.BMT.txt` deletion. No public pushes,
hosting changes, packages or releases are part of ordinary implementation.
