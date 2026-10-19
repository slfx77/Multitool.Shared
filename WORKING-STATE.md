# Current implementation work

Updated October 18, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Owner review - October 18, 2026

The refreshed [checklist and feedback page](http://127.0.0.1:8768/) covers all 33
original M* identifiers and TB1-TB6, plus accepted architecture additions:
45 requirement rows, 15 sample cards and 21 image/audio/video references. Each
item has a local Save feedback form. Retained capture dates and source/synthetic/
diagnostic limits are visible; no media payloads were copied. The bounded report
and restart instructions are in `TestOutput/foundation-owner-review-20261018/`.
Feedback is append-only in that folder at
`TestOutput/owner-review-feedback/feedback.jsonl`. Service/range/save/reload and
all media endpoints passed; browser visual checking is unavailable because Edge
automation did not attach. This report is a snapshot, not new application acceptance.

## Active work

| Current component | Implementation | Consumer integration | Acceptance and next action |
| --- | --- | --- | --- |
| Shared vertex attributes, compact notes and path slots | Twenty-one canonical source/test files committed as `04ba9b19`; typed GLB attributes/import and retained native workflow slots are implemented. | R4 passes all 252 cases, Full-profile portable builds and Windows ControlGallery. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployed comparisons match. Consumer pins remain unchanged. | Component implementation is qualified. Actual application adoption and interactive/native fidelity checks remain open; diagnostic debt and the two narrow synthetic-gallery path exceptions are documented. Earlier failed attempts remain preserved. |
| AWE direct model and animation admission | One-file `ModelsTab.xaml.cs` candidate uses the existing cancellable worker and stale-result guards. | Applied in canonical AWE `183665c` / exact Shared `9ab17410`; source-only. | Windows build and direct-file/picker/replacement/shutdown interaction remain open. |
| NMT DFF export and VID1 tracks | DFF/discovery checkpoint `fec7e08e` is qualified. A separate source-only VID1 candidate adds lazy soundtrack selection, one active PCM owner and track-specific waveform identity. | Exact Shared `9dc5490d` remains; existing default track and native transport ownership are preserved. Twenty-six new synthetic cases plus 40 existing controls are prepared (66 total), unexecuted. | Prior R8 remains 148 passes/25 bindings. The new track candidate is unbuilt and untested; real-game switching, GUI and release gates remain open. |
| OTV MIDI failures and SF2 admission | Seven source/test files implemented; source review complete. | Applied in canonical OTV `4a76a32` / exact Shared `5fe04772`; source-only. | Coherent 60-case/Windows qualification is prepared but unexecuted; follows a separate later window. |
| Bethesda peer work | Application, index and pin remain peer-owned. | Current source and reservation follow `INTER-SESSION.md`. | R6 source and retained portable checks pass; its Windows/binding/149-case chain remains peer-owned. Foundation returned the Shared R4 second slot after actual closure. |

Shared component `04ba9b19a8f37d5cb36201ed9c69aa3ae0f00fbb` contains exactly21
qualified source/test paths and two development documents. The [component note](docs/shared-vertex-attributes-and-workflow-controls-20261018.md)
and [tracked receipt](docs/validation/shared-vertex-attributes-and-workflow-controls-20261018.json)
record actual R4 result `59094148`, source freeze `4615e90b`, all252passes and
Windows/binding evidence. Incremental build warnings were212/10/504 withzeroerrors;
this does not clear existing M6 debt. All21raw compiled source hashes are unchanged
by ordinary Git normalization/staging. No application pin was moved or public push made.

NMT's next candidate is six source/test files: `Vid1DecodedMediaDecoder.cs`,
`Vid1MediaDecoderProvider.cs`, `Vid1PreparedAudio.cs`, new `Vid1AudioTrackOwner.cs`,
`Vid1AudioTrackOwnerTests.cs` and `Vid1DecodedMediaTrackSelectionTests.cs`. They add
lazy selected-track PCM with one active soundtrack, ordered retirement, exact format
admission and track-specific waveform identity through existing native playback.
The [prepared66-case qualification](TestOutput/nmt-vid1-track-selection-20261018/qualification/preparation.json)
is sealed `84a2d8fc`; all66cases/Windows/19planned source/PDB bindings remain
unexecuted and need a separate normal window. Original312statuses, staging, README,
HEAD, exactpin and25locks are preserved. No real-game/GUI switching acceptance is claimed.

NMT checkpoint `fec7e08ef311f64bdf9510b68a42cd9e7a7bf1b8` contains all 14
qualified source/test paths and two development documents. The [component note](../NeversoftMultitool/docs/dff-shared-export-and-video-discovery-20261018.md)
and [tracked receipt](../NeversoftMultitool/docs/validation/nmt-dff-shared-export-and-video-discovery-20261018.json)
separate current implementation from remaining real-game, GUI and release gates.
Actual R8 Full portable/test build passes with 628 warnings and zero errors;
all 148 cases pass, with zero failures/skips. Current 17 source/PDB/deployment
occurrences and eight retained R7 Windows occurrences match. The only two introduced
PNG nullable findings are removed; no findings were added. [R8 result](TestOutput/nmt-video-discovery-cancellation-20261018/qualification-r8/qualification-result.json)
is `3f01750da8885937de48757bd0557b3b89870c637b919417f063057186a6523c`.
There was no repeated Windows build. Normal owners/lease closed and the window
was returned to Bethesda before documentation and Git work. Postcommit checking
confirms all 14 qualified raw source hashes, exact pin, 25 locks, original 312
statuses, original four staged deletions and root README remain intact.
Earlier failed attempts and original R7 evidence remain below at their recorded sources.

AWE has one source-only Models workflow candidate in its canonical checkout:
`src/AweMultitool/App/Tabs/ModelsTab.xaml.cs`, SHA-256
`30f32ed88224ed5f4a8bca3ea4e991ac82f8e34cda04e1a769c3b5700dde9616`.
Direct-file metadata and verified idle lookup enter the existing Shared
`LatestOnlyJob` before reading, run off the UI thread with its cancellation token,
and validate before clearing the previous catalog. Explicit animation inspection
now uses that same worker after the native picker returns. Existing preview intent,
active revision, row, catalog and source identities reject stale picker/worker
results without retiring the live preview or canceling a catalog scan merely for
opening/canceling a picker. Invalid generation leaves the prior clip unchanged;
accepted clips retain the existing camera-preserving preview path.
Source review and whitespace checks pass. Compilation and native direct-file,
picker cancellation, replacement, invalid-input and shutdown interaction remain
open. This one-file candidate changes neither Shared/NMT frozen inputs nor pins,
locks, README files or staging. Earlier four-row source review remains historical
at `bd260605`; the animation addendum binds the current source separately: [five current callable rows](TestOutput/awe-direct-model-admission-20261018/animation-picker-source-callable-addendum.json).

OTV has a seven-file source candidate at unchanged `4a76a32` / Shared
`5fe04772`. The earlier success-only MIDI output flush correction remains:
renderer/write/cancellation failures retain their original identity, source disposal
always runs, and successful output still flushes. Four regression cases cover it.

The new SF2 admission pass checks RIFF/LIST/leaf extents and fixed record widths
before the allocating parser runs. It reads only headers into twelve-byte stack
buffers, skips payloads, restores the borrowed cursor and preserves cancellation.
Original SF2, generated DLS-to-SF2 and legacy cache callers now share this entry.
Passive inspection of the actual pinned MeltySynth 2.4.1 DLL confirms that its
sample allocation precedes the payload read; a tiny malformed declared extent
could previously allocate before the stream limit was consulted. [Binary evidence](TestOutput/otv-sf2-admission-20261018/meltysynth-2.4.1-sample-allocation-il.json)
is `8081bca90e480695d148f4a5643e3f0258f46db05f5edce5b7e74adbfbac5576`.
This closes a header-admission gap in source; valid banks still materialize decoded
sample/record data, and no complete decoded-memory bound is claimed.

Active files: `MidiToWavConverter.cs`, `MidiSoundBank.cs`, new
`Sf2InputValidation.cs`, existing `BorrowedWriteTestStream.cs` and
`MidiStreamingTests.cs`, plus new `Sf2InputValidationTests.cs` and
`Sf2HeaderProbeStream.cs`. Independent source review reports no blocking findings.
The 31 new SF2 cases exercise hostile extents without decoder allocation, bounded
header reads, parent bounds, cursor/ownership, I/O identity, cancellation and the
actual loader entry. They remain unexecuted. Original 24-case flush preparation is
preserved as historical and unexecuted; a coherent successor selects those cases,
the 31 new cases and five existing valid-bank/hash/synthesis cases (60 prospective
cases, not yet discovered). The [prepared successor](TestOutput/otv-sf2-admission-20261018/qualification/qualification-preparation.json)
is sealed at `bcc4616d24c13edeca0b6df6e90c7b40539caddf6ac458d85afcf6c33097e141`,
with four normal phases and thirteen planned source/PDB/deployment occurrences.
Source review `1ea4e783` and fifty-four new callable rows plus thirteen unchanged
rebindings (`73c7d794`) are source-only. Root reviewed the narrow reused-helper
delta; no SDK, decoder, native job, guard phase or queue has run. NMT R8 remains the next requested short loan;
Bethesda retains the current normal window. All original six inherited OTV paths,
index, pin and locks remain intact. GUI/platform/fidelity/release acceptance stays open.

NMT's inherited 312-path M1 checkpoint inventory remains exact against R6:
168 modified, 19 unstaged deletions, four staged deletions and 121 untracked paths.
None are application `src/` changes, application locks or a pin move. Path-based
review groups are GBC research/tests/goldens/docs (153), mobile equivalents (82),
SampleGenerator retirement (21), SafeDisc work (17), release/contributor policy (8),
Shared UI/scene docs (2), license (1), root README (1) and other tools/tests/config/
docs (27). These groups are review candidates, not acceptance of every change.
Keep the original four staged SampleGenerator deletions independent of unrelated
commits. The root README's unreleased draft requires separate disposition under
NMT's release policy; do not include it in an ordinary source checkpoint. It may
remain dirty while qualified implementation checkpoints proceed. There is no
additional inherited application runtime migration hidden in this inventory.

Bethesda has deliberately adopted clean working Shared `d07da896` and applied
its independently reviewed 17-file diagnostic severity integration. Full portable
and Windows builds passed with 2,943 and 980 warnings respectively, zero errors.
The combined 67-case cohort passes; native GUI acceptance remains open. The older
200-case result and rejected Notes build remain separate. Current ownership is
in `INTER-SESSION.md`; no consumer commit or after screenshot is claimed here.

Current Shared source work preserves auxiliary vertex channels as real typed
GLB accessors and restores them on import. It extends existing scene validation,
export/lowering and import paths; no new game model or shader interpretation is
introduced. Core admission is source-reviewed, with 18 new cases authored. Media
implementation and independent source review are complete as a candidate;126new
and252affected cases are authored/selected but unexecuted. Nothing in this
increment is built, test-qualified or adopted by a consumer yet. Unsupported representations retain
explicit refusals or existing per-item loss reporting. Active files are the two
Core scene validators, Media scene GLB builder/lowerer/importer and matching
vertex-attribute helpers/tests. Application pins and frozen candidates stay put.

The native diagnostic summary has a separate one-file source correction: existing
localized factual counts become the stock InfoBar title, with an empty message.
Severity, Details, automation and lifecycle stay intact. Source review is clear;
Windows/layout/screen-reader/pseudo-localization and after capture remain open.
No NativeScenePreview or catalog change was needed. The source-only Shared
candidate now contains 20 files: the prior 17 plus `WorkflowPathSelector.cs`,
`GalleryWindow.cs` and `GalleryStrings.cs`. Optional retained native editor/action
slots, stable ID overrides, independent `CanBrowse` and one scrollable gallery
draft/Apply/default example are implemented. OTV source and its exact pin stay put.

[Private Shared qualification preparation](TestOutput/shared-vertex-attributes-20261018/qualification/preparation.json)
records the 20-source candidate and unexecuted 252-case/Windows phases. Exact
[source](TestOutput/shared-vertex-attributes-20261018/source-candidate.json) and
[Core/import](TestOutput/shared-vertex-attributes-20261018/core-import-callable-review.json),
[export](TestOutput/shared-vertex-attributes-20261018/export-callable-review.json),
[native summary](TestOutput/shared-vertex-attributes-20261018/native-summary-callable-review.json)
and [path control/gallery cost reviews](TestOutput/shared-vertex-attributes-20261018/workflow-path-callable-review.json)
remain source-only evidence. No Shared build, GUI acceptance, OTV adoption or
release readiness is claimed for these changes.

The canonical consumer candidates retain separate implementation and acceptance states:

- NMT `fec7e08e` commits the six cancellation/discovery and eight DFF/export/test
  paths. The GUI uses the portable discovery implementation and existing source
  cancellation through VID1 indexing. All 148 affected cases are qualified;
  previous smaller preparations remain historical.
- OTV PCM admission is committed as `4a76a32`, exact clean Shared `5fe04772`.
  All65selected cases pass (36new, zero failures/skips); Full portable6/Windows21
  warnings, zero errors/no changed-source findings. Seven source/PE/PDB bindings
  and actual executed deployment match. All25implementation cost rows match;
  independent review has22hashed rows plus3documented unchanged/initializer
  entries. Earlier summaries conflated these two inventories.
  [Receipt](docs/validation/otv-dls-pcm-admission-20261018.json). All owned phases
  and scoped SDK processes closed; the normal window is returned to Bethesda.
  Original six inherited paths, empty index, all25locks and exact pin remain.
  Real-bank listening, GUI/corpus/platform/release and larger allocation work stay open.

Pins, locks, README files and inherited staging are unchanged. Eight DFF
source/test/helper files are applied in the main NMT checkout:
`DdmNeutralSceneAdapter.cs`, `GltfModelExporter.cs`, `DffBinMeshPrimitiveOrder.cs`,
`GltfExportNormalPolicy.cs`, `DffExportSourceMetadata.cs`,
`SharedDffGltfExporterTests.cs`, `SkinnedDffNativePreviewTests.cs` and
`SkinnedDffFixture.cs`. Together with the six cancellation/discovery files, these
are the 14-source component committed as `fec7e08e`. Fully represented static and rest-skinned
DFF inputs use the existing Shared scene graph builder; other domains retain the
existing exporter. Original per-material sampling is an intentional fidelity
repair, and original BinMesh declarations remain metadata.
The original 147-case cohort gained one fixture-isolation regression. R7 then
passed all 148 cases and both portable and Windows builds with exact source/PDB
bindings. The only current successor change strengthens three test PNG bindings
to clear two introduced nullable warnings; its R8 test-only run is unexecuted.
Original failed R4, R5 and R6 outputs remain preserved. Synthetic GLB regressions
pass within their tested scope; real-game export and GUI acceptance remain open.
The fourteen files are committed as `fec7e08e`; R8 passed the test-only correction gate.
Production decoding and dependency versions stay unchanged. The current one-method fixture review is
[source-bound](TestOutput/nmt-dff-shared-export-20261018/handcrafted-scene-fixture-callable-delta-r7.json).
Earlier unexecuted R2/R3 preparation remains historical.
Current [cancellation callable review](TestOutput/nmt-video-discovery-cancellation-20261018/current-cancellation-callable-review-r5.json)
records 63 source-hashed methods/lambdas: 58 retained assessments plus five
accepted repairs. The original 42-row review was located at its exact saved path;
older unlocated notes remain historical. This closes this source-review delta,
not test acceptance or repository-wide complexity coverage.

Foundation has accepted future canonical integration ownership of Bethesda's
D1 texture/filtering proposal: 34 original files plus the agreed private native
probe helper and callback-scoped value snapshot in `NativeSceneDrawContext.cs`.
The 36-file proposal is not applied: current Shared changes and the A3
prerequisite must be qualified first. Original component bytes and
declared sampling, filtered built-in rendering, caps and native retirement remain
acceptance requirements. Bethesda may finish its private native probe extension;
no consumer pin or canonical D1 source has moved.

Canonical P89 layering policy now contains the two independently reviewed exact
path additions: `IBoundedArchiveBackend.cs` is a contract and the staged static
`ArchiveReader.cs` is dispatch. Policy SHA256 starts `9c133fc2`; all four historical
allowances and every other baseline byte are preserved. Bethesda must adopt this
policy with the P89 source composition, after its currently frozen qualification.
The old live instance-reader facade is not integrated by this policy change.
[Source-only receipt](docs/validation/bethesda-p89-layering-policy-20261018.json).
No semantic-layering inventory or consumer acceptance is claimed.

## Recent implementation evidence

### NMT qualification history

The following detailed attempt history is retained for its recorded source; the
current table above owns the next action.

Current implementation checkpoints: Shared `d07da896`, NMT
`02770af3` / Shared `9dc5490d`, and OTV `4a76a32` / Shared `5fe04772`.
NMT's first R4 portable/test build failed with three test-call compilation errors
(954 warnings); no tests, Windows build or bindings ran. The failed output is
preserved and the build window returned to Bethesda. The narrow source repairs are complete
and source-reviewed. R5 portable passed (937 warnings, zero errors), then its
147-case run reported 123 passed and 24 failed; no Windows build or bindings ran.
The source guards matched and processes/lease closed; the window is returned.
Fixture byte ownership and the glTF default-wrapping oracle are source-corrected.
R6 portable passed (630 warnings, zero errors); its actual test run completed
148 cases: 146 passed, two failed, zero skipped. Windows and binding did not run.
Exact source guards matched; owned processes and lease closed, and the normal
window was returned to Bethesda. Both failures came from a new fixture retaining
its generated scene before adding a handmade authored scene. The test now clears
that inherited scene and additionally requires exactly one default scene; expected
names, hierarchy, geometry, normals and immutability checks remain unchanged.
Production source is unchanged by this repair, independently source-reviewed.
R7 is CLOSED: portable/test build `339a03/0` (630 warnings, zero errors),
all 148 selected cases `58d7fa/0` (zero failures/skips), Full Windows `b4d626/0`
(292 warnings, zero errors), and binding `f81581/0` (25 exact source/PDB
occurrences plus actual executed deployment). Every frozen guard matched; fresh
Win32 observations found all five owned phase/test processes absent. The normal
window was returned to Bethesda before its retry. [Actual R7 result](TestOutput/nmt-video-discovery-cancellation-20261018/qualification-r7/qualification-result.json)
is SHA-256 `661fe065d983b6b78acf815f539f79e63ff8d549cd94024cc3d720e781a2414d`.
Two introduced nullable warnings in the fixture-isolation test prevent a clean
component checkpoint. Its three PNG bindings now use explicit byte-array
assertions, preserving all identity/mutation checks. This is the only R7-to-current
source delta: `SkinnedDffNativePreviewTests.cs`, SHA-256
`48a39319e9d9c678f1bf5126e0287c390126f0b8717a090cc3b6cb775506948d`.
[Test-only R8 preparation](TestOutput/nmt-video-discovery-cancellation-20261018/qualification-preparation-r8.json)
is ready and root-reviewed (`beffba`), external seal
`67c2bf3a04363d73e1a00412ab1d9a1698731af044420b9d2da417f8003f197d`.
Affected test compilation, 148-case execution and updated test-source binding
remain pending a separately explicit short loan. Unchanged Windows source and
qualified binaries will be checked and reused explicitly; no redundant Windows
build is planned. No Foundation SDK/native job is active or queued. Shared252,
AWE Windows and the OTV successor remain separately deferred. Bethesda retains its application,
index, pin and next normal window. Original 312 NMT statuses/staging/README/25 locks
remain intact; prior R4-R6 failures and original R7 evidence stay preserved.

### Earlier committed increments

Current OTV checkpoint `aade7ed` commits the four-file image-language audit
increment on exact clean Shared `5fe04772`. Numeric/named pixels and palettes
retain exact language; sidecars and collision-safe paths preserve variants while
ordinary default output remains. All89affected cases pass,11new,with no skips.
Full portable/tests6warnings andWindows21warnings,zero errors/no changed-source
findings;19source/PDB/deployment bindings match. Initial test-only compilation/
analyzer failure and narrow correction remain recorded.68scoped costs are current.
[Receipt](docs/validation/otv-audit-image-languages-20261018.json).

All owned processes/leases are terminal; normal window is released to Bethesda,
no Foundation active/queued heavyjob. Source/index/inherited files/all25locks and
exact pin remain preserved. Broader GUI/corpus/platform/release gates remain.

OTV CLI display checkpoint `835c2ae` is committed on exact clean Shared
`5fe04772`:15catalog keys through the existing localization implementation;
English/commands/exits/source retirement/machine/JSON output retained. All43
focused cases pass,21new,zero skips/failures. Full portable6/Windows21warnings,
zero errors/no changed findings;11sourcebindings and3embeddedcatalog byte hashes
match.34scoped costs are current. Original design warnings and narrow repair
remain. [Receipt](docs/validation/otv-cli-localization-20261018.json).
All owned processes/leases are terminal; window is released to Bethesda, no
Foundation active/queued heavyjob.25locks/index/sixinheritedpaths retained.

Shared inspector/notes implementation is committed as `d07da896` in canonical
Shared. The fixed 112-pixel card is replaced by a compact row with a bounded
native Details flyout. Explicit Information/Warning/Error counts retain source
evidence, commands and provenance. Legacy producers remain warnings, and the
machine Code/Message JSON shape is unchanged. The six source files and 23 scoped
callable reviews are in the [receipt](docs/validation/shared-native-inspection-notes-20261018.json).

All 13 affected cases pass: 9 new, with no skips or failures. The Full Core/test
build reports 763 warnings; the corrected Windows build reports 106 warnings.
Both have zero errors, with no diagnostics in touched source files. Seven source
bindings and two embedded catalogs match. The initial Windows build and its six
findings remain recorded. Only two UI files changed for that correction; the
unchanged Core/test binaries and 13 passes were reused. Cached references account
for part of the lower warning total, so repository diagnostic debt remains open.
Reentrant-state and packaged-theme exceptions are narrow and documented.

All six owned phases and normal leases are terminal. The window is released to
Bethesda, which owns consumer adoption, its app Notes/Layout correction and the
next build/native recapture. Actual dimensions, keyboard/focus, themes, language,
picking and source-retirement GUI checks remain open. No after screenshot or
application parity is claimed. All 21 locks and inherited changes are preserved.

NMT navigation status is committed as `02770af3` on exact clean Shared `9dc5490d`.
Canonical `src/NeversoftMultitool/App/ExploreWorkspace.cs` now reports lazy scan
failures to the admitted pane/source. Exceptions remain traced. The 155-line
source-opening block, including cleanup and `afterOpen`, is unchanged. The actual
Full Windows build passes with 293 warnings, zero errors and no diagnostics in
ExploreWorkspace. Its compiled source binding matches. Three callable reviews
are current; unchanged portable tests were not repeated.
[Receipt](docs/validation/nmt-explore-status-scope-20261018.json).

Both owned NMT phases are terminal and the loaned window is returned to Bethesda.
No Foundation SDK or native job is active or queued. The original four staged
deletions, index, 312 inherited status records, README and 25 locks are preserved.
The delayed-failure interaction, source replacement/shutdown, status restoration
and live language checks remain open. No NMT pin, CLI contract, package or
playback owner changed.

Desktop authorization: the user reopened UI automation at11:08AM Central on
October18; permission remains valid across compaction/time changes until revoked.
Computer Use still reports the missing native pipe after a fresh kernel
reconnect; no app window was observed, launched or controlled. Keep GUI acceptance open and continue
background work; do not treat the tool failure as revoked permission.


OTV `c207a93` commits the PE metadata/audit integration in canonical `OTWINRe`,
exact clean Shared `5fe04772`. One strict traversal serves captures and audit;
PE audit no longer requires a whole executable array. Primary string CSV keeps
its columns/default once; a language sidecar retains exact variants. Test/audit
locks and the stale otnedump Media graph are repaired without package upgrades.

All78affected cases pass,19new, with zero skips/failures. Normal Full portable/
tests and Windows builds pass6/21warnings,0errors/no changed-source findings.
All17source/PDB/deployment bindings match. Original post-generation policy
failure and exact five-lock line-ending restoration remain recorded; successful
SDK generation was reused. [Receipt](docs/validation/otv-audit-pe-reader-20261018.json).

All owned phase processes and dotnet/csc were absent at terminal closure; the
normal window is released to Bethesda with no Foundation active/queued heavyjob.
Original README, six inherited status paths, staging and exact pin remain.
No desktop, audio, WSL or private corpus was used. GUI permission remains valid;
native pipe is unavailable. NE buffering, image/RCDATA language choices, later
audit path reopening, broader quality/fidelity/platform/release gates stay open.

NMT `83f3ce74` commits GFC borrowed-stream parsing and owned nested-companion
capture in the main application checkout; exact clean Shared `9dc5490d` remains.
Complete extent/EOF verification precedes table allocation, with existing strict
validation, occurrence selection, cancellation and ordered retirement preserved.
No complete encoded GFC array is required by these callers; parsed tables,
temporary capture disk, per-chunk arrays and legacy parent fallbacks remain.

All 92 synthetic cases pass (49 new), plus three existing real-cartridge opening
cases; no skips/failures. Full portable/tests and Windows builds pass with
625/293 existing warnings, zero errors and no changed-file findings. All 17
source/PDB occurrences and test deployment match; 125 scoped cost reviews are
current. Original analyzer findings and the diagnostic-filter correction remain
recorded. [Receipt](docs/validation/nmt-gfc-source-streaming-20261018.json).

All owned wrappers/test processes/compiler and leases closed; the normal window
is released to Bethesda, with no Foundation active or queued heavy workload.
Original status/staging and 26 NMT/four Shared protected hashes remain unchanged.
No desktop, audio or WSL was used. Application runtime/build/dependency/pin
status is clean; the inherited310grouped/312expanded changes are separate
research/tests/goldens/tools/docs/hooks/release/license work. They are not missing
migration runtime. This corrects the previous next-step wording and repeats the
already-recorded October16 reconciliation; preserve them and the four staged
deletions separately. NMT documentation checkpoint `3979614b` records the boundary.
Next: advance applicable consumer implementation and consolidate acceptance.
Remaining format optimizations do not block that; GUI, full reconstruction,
fidelity, platforms and releases remain open.

NMT `2cd4a62b` commits archived DSP source probing in the main application
checkout, retaining exact clean Shared `9dc5490d`. One owned readable cursor
validates extensionless DSP entries; typed metadata supplies row format/duration
without repeated payload reads. FSB3 priority and non-DSP fallback remain.
Cancellation and failed cursor retirement reach the existing scan owner.

All 92 affected cases pass, 27 new, with no skips. Full portable/tests and Windows
builds pass with 625/293 warnings, zero errors and no changed-file diagnostics.
Twenty-five actual source/PDB occurrences and test deployment match. All six
headless checks of the built Windows scanner/row code pass. The first 91/92 run
exposed an empty test fixture that never reached its configured read failure;
only that fixture gained one byte. Runtime code and assertions stayed unchanged,
and the original failure remains recorded. Source review found no blocker and
verified all 28 scoped cost rows. [Current receipt](docs/validation/nmt-dsp-source-probing-20261018.json).

All build/test/probe processes and normal leases closed without intervention.
Foundation released the heavy window and has no active or queued heavy job.
No desktop, audio or WSL was used. Original 310 grouped/312 expanded status
records, staging and 26 NMT/four Shared protected hashes remain unchanged; these
counts describe the same inherited files. GUI, real archives/corpus, asynchronous
replacement/publication, platforms and release readiness remain open.

NMT `f80be922` commits the fourteen-source native-rest/VAG batch and scope/handoff
notes in the main application checkout, retaining exact clean Shared `9dc5490d`.
Full portable/tests and Windows builds pass (625/293 warnings, zero errors and
no changed-file findings); all 77 affected cases pass, 59 new. All 31 source/PDB
occurrences and test deployment match. Six initial test-only findings are fixed;
original source/results and failed authoring attempts remain preserved.

The actual archive-backed thumbnail producer rendered the complete THPS3 rest
model twice. Visual review caught the first back view; corrected source-family
positive-Z front now shows the face/shirt front through unchanged Shared prop
framing. Its v2 recipe invalidates earlier artwork. Both captures closed producer,
source owner/session, compiler, native process and normal lease without cleanup
intervention. Actual before/after report:
`TestOutput/nmt-native-browser-audio-20261018/visual-review.html`.

Current source freeze is `39d0fcca`, consumer qualification `573ad38b`. The camera
repair changed Windows thumbnail code only; portable/test sources and payloads
are identical to the retained actual 77-case result. Original 312 status records,
staging and 26 NMT/four Shared hashes remain exact. The 102-entry, 272,325-byte
evidence archive passed complete readback, then 21 closed logs (1,705,766 bytes)
were retired. No corpus or application payload copies were made. Heavy window
is released; no Foundation heavy job or desktop is active. Native VAG listening,
GUI and wider acceptance remain open. Next work proceeds without desktop use
under the existing NMT application checklist and full M1-M6/TB1-TB6 program.

Checkpoint files (no longer active edits): `GbaMorphSceneAdapter.cs`, `MeshConverterTabFileConverter.cs`,
`MeshBrowserThumbnailProducer.cs`, `GbaThps3NativeRestSceneAdapterTests.cs`,
`VagDecoder.cs`, new `VagPlaybackProfile.cs`, `VagPcmCursor.cs`,
`VagDecodedMediaDecoder.cs`, `VagMediaDecoderProvider.cs`,
`VagDecodedMediaDecoderTests.cs`, `VagPlaybackPreparation.cs`,
`VagPlaybackPreparationTests.cs`, `MainWindow.xaml.cs` and
`AudioConverterTab.xaml.cs`. No Shared API or consumer pin change is required.
Rest thumbnails are not verified idle actor portraits. VAG versions/channels,
native transport/listening, waveform lifecycle and interactive acceptance remain
open until their own checks pass.

Bethesda retains ownership of its live source, index and Shared pin; the canonical
mailbox records current build-window claims. Requested async ZIP validation R2
(`51d18443`) and P91 video-adapter (`742563b5`) source reviews are delivered.
The first validation draft failed guard-order and admission checks; R2 repairs
both. These are source-only reviews, with actual application/build/case/capture
acceptance still owned by Bethesda. No BMT live source or pin was changed here.

| Component | Implementation and integration | Acceptance / next action |
| --- | --- | --- |
| Shared compact inspection and scene notes | Committed `d07da896` in canonical Shared; compact inspector, native Details and explicit severity preserve legacy JSON. Bethesda has deliberately adopted the clean working pin and applied its reviewed severity producers; combined consumer qualification is pending. | 13 passing cases (9 new); Full Core/test and corrected Windows builds: 763/106 warnings, zero errors, no touched-file diagnostics. Seven source bindings, two catalogs and 23 callable reviews. GUI/platform/release acceptance open. [Receipt](docs/validation/shared-native-inspection-notes-20261018.json). Window released. |
| NMT navigation failure status | Committed `02770af3`, exact clean Shared `9dc5490d`; captured pane/source failure scope preserves source-opening behavior. | Full Windows: 293 warnings, zero errors, no touched-file diagnostics; one source binding and three callable reviews. Original staging, inherited changes, README and locks retained. GUI lifecycle acceptance open. [Receipt](docs/validation/nmt-explore-status-scope-20261018.json). Window returned. |
| OTV CLI display localization | Committed `835c2ae`, exact clean Shared `5fe04772`; existing catalog/command pipeline owns15human-message keys and preserved entry points. | 43/43affected cases pass,21new/0skips; Full portable6/Windows21warnings,0errors/no changed findings;11sourcebindings/3embeddedcatalogchecks/34scoped costs. [Receipt](docs/validation/otv-cli-localization-20261018.json). Broader XML/quality, GUI/platform/release remain open; window released. |
| OTV image-language audit | Committed `aade7ed`, exact clean Shared `5fe04772`; matching numeric/named pixels and palettes, variant sidecars and collision-safe paths, partial-failure preservation. | 89/89affected cases pass,11new/0skips; Full portable6/Windows21warnings,0errors/no changed findings;19sourcebindings and68scoped costs current. [Receipt](docs/validation/otv-audit-image-languages-20261018.json). Default classification/cross-binary collisions, GUI/corpus/platform/release remain open; window released. |
| NMT GFC stream admission | Committed `83f3ce74`, exact clean Shared `9dc5490d`; physical/nested callers use borrowed parsing and existing owned capture/retirement. | 92 synthetic passes/49 new plus 3 real-cart opening passes, zero skips; Full625/293warnings,0errors/no scoped findings;17sourcebindings/deployment;125scoped costs. [Receipt](docs/validation/nmt-gfc-source-streaming-20261018.json). Full reconstruction/GUI/corpus/platform/release remain open. Heavy window released. |
| NMT THPS3 rest thumbnails and VAGp native audition | Committed `f80be922` in canonical NMT, exact clean Shared `9dc5490d`. Existing native scene/gallery and Windows-first media ownership are reused; no Shared API/player/pin added. | 77/77 actual passes,59new; Fulltests625/Windows293warnings,0errors/no changed findings;31sourcebindings/deployment match;162scoped cost rows current. Real production rest before/after captures verify source-front repair and ordered retirement.102entry272325byte archive/fullreadback;1705766closedlogbytes retired; original312/index/26+4hashes retained. [Receipt](docs/validation/nmt-native-rest-vag-playback-20261018.json). Native audio/GUI/cache-race/corpus/platform/release gates remain open. Heavy window released. |
| NMT textured THPS3 native morph preview | Committed `83859a5c` in canonical NMT; exact clean Shared `9dc5490d` retained. Existing adapter/presenter now preserve the complete prepared page and morph clip with explicit assumed timing; unsupported content keeps compatibility. | Final18/18passes/eightnew/0skips; Fulltests625/Windows293warnings,0errors/no changed findings; sixsource/PDBoccurrences/testdeployment match;11current callable reviews. Three actual384pixel native images from realclip13, fixedcamera/243triangles/14materials/23targets+keys, visually inspected. Original312statusrecords/staging/26NMT+fourSharedhashes retained.80entry244612byte archive fully read back;1482039closedlogbytes retired. [Receipt](docs/validation/nmt-gba-thps3-native-20261018.json). Engine/runtimeoutfit/nativeGUI/archive/export/platform/release gates remain open. Heavy window released. |
| DevTools Windows source-reference negotiation | Committed `83a40b29` in canonical Shared: evaluated platform API versions select one highest compatible same-runtime Windows source; explicit overrides and unresolved ambiguity remain. | Final50/50cases pass,13new,0skips; Full builds19/2warnings,0errors, no introduced-line findings. Nine required source/PDB occurrences across3bindings and test deployment match;41reviewed scopes current. Initial37/13failed test fixtures retained and corrected without production changes. Actual consumer graphs and full M6 remain open; AWE already has19041 overrides. [Receipt](docs/validation/devtools-windows-target-binding-20261017.json). Heavy window released to Bethesda; no desktop. |
| Bethesda R6 peer qualification retry | Peer source `a2ecd0701`, exact clean Shared `8a72`; initial memory-watchdog failure preserved, reviewed retry397cf329 separately qualified. | Actual63/63focused cases pass,0skips/failures; Full portable2398/Windows782warnings,0errors/no authored-line findings. Final receiptb72d1420 and38source-binding records accepted within bounded source/data reviewfb0b9359; no BMT rerun. UID R2 prerequisite passed three unique cases/six executions and independent saved-data review; its46-file UI/sprite successor is applied but unqualified after d50265/1 historical-guard failure. Recovery source ed28498b and independent review0597f92e are delivered; actual peer-root recovery/build/currentUID gates remain open. Native/lifecycle/release acceptance stays open. Current ownership follows the canonical mailbox. |
| NMT SPU source streaming and bounded stereo detection | Committed `db51b813` in canonical NMT, exact clean Shared `9dc5490d` retained. Seven runtime/four test files reuse the registered conversion and input owners; stream detection uses a 64 KiB window and bounded envelopes. | All159affected cases pass,45new/0skips. Final Full tests/Windows625/293warnings,0errors/no changed-file findings. Two initial test-only CA1861 findings repaired; prior159pass retained. All25source/PE/PDB occurrences and test deployment match;92scoped callable rows current. Measured detector130120managed bytes for4718592encoded; CLI526688bytes for1MiBencoded. Original312records/staging/26hashes/fourSharedhashes retained. Eight closed logs1481658bytes retained in157519bytes/fullreadback. [Receipt](docs/validation/nmt-spu-source-streaming-20261018.json). Native GUI/listening/corpus/platform/release remain open; heavy qualification terminal, no desktop. |
| NMT legacy AT3 and texture status batch | Committed `6c1a75ea` in canonical NMT checkout, exact clean Shared `9dc5490d` retained. Legacy source metadata uses the existing bounded RIFF reader; retained texture statuses/badges/tooltips use the live catalog. | Final Full portable/tests934 and Windows293warnings,0errors/no changed-file findings. All36affected cases pass,11new,0skips;7source/PE/PDB occurrences/deployment match;32callable reviews current. Original312records/staging/26hashes retained. Native localization/selection, real-codec/corpus/platform/release remain open. [Receipt](docs/validation/nmt-at3-legacy-source-and-texture-language-20261017.json). Heavy window released; no Foundation active/queued workload or desktop. |
| NMT deferred AT3 duration | Committed `880b35d2` in main NMT, exact clean Shared `9dc5490d` retained. Existing observed source owner and stream RIFF reader replace complete encoded metadata arrays; physical conversion, byte APIs and CLI remain. | Final Full tests/Windows625/293warnings,0errors/no changed-file findings. All39affected cases pass,18new,0skips; six actual source/PE/PDB bindings/test deployment match. Original312statusrecords/staging/26hashes retained;22callable reviews current. Native UI, archives/corpus/platforms/release remain open. [Receipt](docs/validation/nmt-at3-duration-source-20261017.json). Heavy window released to Bethesda; Foundation source-only work continues. |
| Shared indexed palette expansion | `PixelBuffers.ExpandIndexedRgba` implements the agreed span kernel in canonical Shared: shape/alias/reference validation before writes, straight RGBA/hidden RGB, two bounded-cancellation passes and no working image. Adapter policies and pins remain unchanged. | Release/Full normal-reference build passes with 700 warnings and 0 errors and no new-line findings. All 52 affected cases pass, including 24 new cases; three source/PE/PDB bindings and test deployment match.23 callables reviewed. Consumer adoption, mid-cancel/overflow execution and release gates remain open. [Receipt](docs/validation/shared-indexed-palette-20261017.json). |
| NMT loose Bink audio audition | Committed `cf32e679` in main NMT; exact clean Shared `9dc5490d` retained. DEE/SMO uses the existing bounded physical decoder without complete encoded preparation; a bounded preflight retains initial access failures. Physical AT3 and CLI stay unchanged. | Full Windows build: 293 warnings, 0 errors, no changed-source diagnostics; actual source/PE/PDB matches. Retained pre-fix caller rejects; candidate passes all 6 actual public Windows-caller malformed/missing/cancel checks with no window.312 original status records, staging and 26 hashes retained; 28 callables reviewed. Valid codec/listening/GUI, late-I/O/snapshot equivalence and release remain open. [Receipt](docs/validation/nmt-loose-bink-preview-20261017.json). Heavy window released to Bethesda. |
| Bethesda UI/prose/cleanup validation authoring | Source-only R1 packet in `BethesdaMultitool/TestOutput/codex-ui-prose-cleanup-validation-r1-20261017`; manifest `5707a96c3d01ae79fa696c6dbb3873c72e92348fb9ab36c48f9a39291c4e03de`. Exact 42 source pairs, 222 diagnostic lines and 144 static method declarations retained. | Historical R1 authoring remains preserved, superseded by the qualified R6/actual UID prerequisites and the reviewed46-file UI/sprite successor. Current46files are applied; postguard d50265/1 remains failed, with recovery successor ed28498b/review0597f92e delivered source-only. Actual recovery/build/freshUID/native/layout/lifecycle gates remain separate and peer-root owned. |
| NMT Nintendo DS source routing | Committed `94e6a06e` in the main NMT checkout; exact clean Shared `9dc5490d` retained. GUI batch/audition, deferred duration and renamed CLI output now use existing source decoding/header readers. | All 142 affected cases pass, including 38 new cases. Final Full tests/Windows builds: 625/293 warnings, zero errors and no new scoped findings. Fourteen source/PE/PDB occurrences and test deployment match; 16 actual public Windows-caller checks pass without windows. Measured 172,840 managed bytes for 1 MiB encoded input and 4 MiB PCM. Original 312 records, staging and 26 protected hashes remain. [Receipt](docs/validation/nmt-nds-source-routing-20261017.json). Nine closed logs (1,480,174 bytes) are preserved in a 114,073-byte archive with full readback. Deferred UI, listening, archives, platforms and release gates remain open; heavy window released to Bethesda. |
| NMT textured PSX v6 native preview | Committed `86b82eac` in the main NMT checkout, exact clean Shared `9dc5490d` unchanged. The existing static source-unlit PC/Dreamcast route now owns texture/display modulation and identical color/inspection cutouts through Shared bindings. Gallery uses the same factory and a revised cache recipe. | Final117/117cases pass,35new; Full portable/tests625 andWindows293warnings,0errors/no changed-file findings. Seven PE/PDB source occurrences match. Actual460-byte synthetic producer, two identical native PNGs, repeat/bilinear/cutout pixels, seven identity/depth/picks and source retirement pass.48managed/6HLSL reviews recorded. Real-game/nativeGUI, other effects and release gates remain open. Original312records/index/26hashes retained;2,253,961closed-log bytes retained in81,946bytes/fullreadback. [Receipt](docs/validation/nmt-psx-v6-textured-static-20261017.json). Foundation has no heavy workload; Bethesda owns the next quiet window. |
| Remaining Shared first-party license copies | Six reviewed adaptation scopes now use authorized root 0BSD; nine obsolete application MIT copies are removed. All28implementation files are unchanged. WinUI/Media.Processing declare owned-source0BSD; Media retains imported exceptions and its existing declaration. Root notice text is configured in all three affected projects. | Scoped source/history, XML/inverse-delta and retained-license checks pass. Early AWE working-snapshot limitations remain explicit. Actual distribution, consumer adoption, imported grants and application-wide audits remain open. [Audit](docs/validation/shared-owned-license-reconciliation-20261017.json). No builds started during Bethesda's reserved window. |
| Owned native playback licensing | `NativeMediaSession` and `PreparedMediaInput` now use authorized root 0BSD; the obsolete AWE license copy is removed. WinUI explicitly links the root text into output/publish/package notices. Runtime bytes and consumer pins are unchanged. | Bounded ownership/history review and static notice configuration checks pass. Historical donor working snapshots are not reproduced as clean commits. Other imported/owned scopes retain their terms; actual distribution and consumer adoption remain open. [Audit](docs/validation/native-media-owned-license-audit-20261017.json). Foundation builds remain deferred during Bethesda's claimed heavy window. |
| NMT bounded Ogg input | Source `87dc67ab` adopts exact clean Shared `9dc5490d`; actual discovery/conversion/converted audition use bounded source staging and one Shared validator. Native-first playback, precedence, payload priority and retirement remain. | All220distinct affected cases qualify,30new/3realcodecs; final Full portable/tests625 and Windows503warnings,0errors/no changed-file findings.19source/PDB bindings and test/Windows Shared deployments match. Three stale source-contract checks repaired;312original records/index/26hashes retained. GUI/listening, wider corpus/platform/publish/release remain open. [Receipt](docs/validation/nmt-ogg-streaming-20261017.json). |
| Shared Ogg/Vorbis container input | Canonical Media source `6c8b0cd4` shares NMT's existing structural admission across borrowed span and forward cursors; fixed65,307-byte page storage, no complete encoded copy. NMT adopts it at exact `9dc5490d`; other pins retained. | All94focused cases pass. Locked restore and final Full build268warnings/0errors, no new-file findings;8source/PDB bindings and test deployment match. NMT adoption qualifies above; native GUI and wider codec/release acceptance remain open. [Receipt](docs/validation/shared-ogg-vorbis-20261017.json). Bethesda R3 author packet delivered; independent review/application remain peer-owned. |
| NMT bounded MP3 input | Source `d8bbff4d`: actual discovery, conversion and converted audition use existing Shared snapshot/range/process-input owners. Same-cursor discovery retains exact recovery metadata; source closure precedes decoding. Exact clean Shared `b26448c2` retained. | All101 cases qualify,33new:99unchanged case bodies plus2corrected extent cases. Final Full portable/tests/Windows934/625/293warnings,0errors/no new scoped findings;18source/PDB bindings and test deployment match. Original312records/staging/26hashes retained. GUI/listening/real codecs, other buffered formats and release gates remain open. [Receipt](docs/validation/nmt-mp3-streaming-20261017.json). |
| AWE Windows publish and readable notices | Published source `06ac99b`, Git byte-preservation `183665c`, exact clean Shared `9ab17410`. App single-file publication exposes the resolved notice tree, owned root0BSD and20exact dependency texts plus source catalog; runtime C#/XAML and dependencies unchanged. | Locked restore and two Full normal-reference Windows publishes pass:40warning messages/0errors each. Actual90external files match,67former bundled notice paths are external, all other bundle paths retained;9embedded DLL/producer and9PDB matches,2appsource documents. 215,714,660publish bytes retired. GUI/startup, Win2D/imported grant, platform and full release gates remain OPEN. [Receipt](docs/validation/awe-windows-publish-notices-20261017.json). |
| Animation certificate tightening | Canonical source `40489b0a`: exact complete-interval Float32 store-error radius and dependency-preserving projected remainder. Coarse API, incoming/runtime losses, clocks, tolerances and work limits retained; consumer pins unchanged. | All150 affected portable cases pass/42new; final Full Core331/Media268warnings,0errors/no scoped findings. Eleven source/PDB documents and8deployments match. One current mixed-payload Reporter window query declines at0.0005241229090158776 versus0.0005; full conversion and consumer/native/visual acceptance remain OPEN. [Receipt](docs/validation/animation-bound-tightening-20261017.json). |
| OTV published portable CLI on Windows | Actual `f9fbe859` / clean Shared `5fe04772` published for framework-dependent `net10.0`, `win-x64`, through normal locked Release/Full references. Actual DLL/PDB source and patched Release SharpGLTF deployment match. | Ten actual published-executable commands pass: help/capabilities, scan/selected inspection, exact extraction, independently checked PNG/WAVE conversion, overwrite/force, unknown-ID and partial-success exits. Retired65inventoried generated files/17,335,431bytes; small evidence retained. Windows GUI publish/startup, Linux/macOS runtime, clean-machine and wider release acceptance remain OPEN. [Receipt](docs/validation/otv-published-cli-20261017.json). |
| OTV loose BMP gallery input | Source `f9fbe859`: actual gallery requests use bounded hashing for cache hits and existing Shared snapshots/stream decoding on misses. Exact clean Shared `5fe04772` retained; resource languages, palette preparation, recipe and selection remain. | All20 affected cases pass,12new. A fresh32MiB warm request allocates116,184 managed bytes on its executing thread with no rewind. Full normal-reference Windows/portable+tests21/6warnings,0errors/no changed-source findings;4source/PDB occurrences and test deployment match. Cold misses need at most64MiB temporary disk; GUI and broader acceptance remain open. [Receipt](docs/validation/otv-loose-thumbnail-streaming-20261017.json). |
| NMT bounded AMR input | Source `0da3123b`: GUI conversion/audition and CLI discovery reuse bounded AMR metadata and existing Shared process-input ownership; prepared byte APIs, source leases and the original codec/publication policy remain. Exact clean Shared `b26448c2` retained. | 68 cases qualify: 64 retained passes plus 4 corrected fixture passes; all 24 new cases pass. Full portable/tests/Windows builds: 934/625/293 warnings, 0 errors, no scoped findings. Fifteen source/PDB bindings and test deployment match; inherited 312 records, staging and 26 hashes preserved. GUI, real-codec and wider acceptance remain open. [Receipt](docs/validation/nmt-amr-streaming-20261017.json). |
| Shared application shader source normals | Source `5b82434c`: exact primitive requests evaluate source normals without changing material Unlit. Existing camera-dependent normal owner and two-pose budget are reused. Sample integration is qualified; application pins remain unchanged. | 53 affected cases pass,29 new; Full Media/native-tests/Windows sample469/55/656warnings,0errors/no new scoped diagnostics. Three actual windowless captures and singular refusal pass, with stock draws/materials and retirement retained.12 source/PDB bindings and4 DLL/PDB deployments match. Game lighting, consumer adoption and GUI remain open. [Receipt](docs/validation/shared-source-normal-routes-20261017.json). |
| NMT native model plan maps | Source `ad248753`, exact clean Shared `b26448c2`: ordinary admitted DDM/DFF/PSXv6/GBA presentations now enable the existing Shared Scene/Map control and camera/selection focus bridge. Explicit numeric X/Z frame; no physical/raster registration inferred. | All26 focused cases pass after the basis-provenance repair. Full portable+tests934/0 and Windows293/0; no changed-source findings. Five PE/PDB source bindings/test deployment match;312 inherited records/staging/26 hashes preserved. Native interaction and game appearance remain open. [Receipt](docs/validation/nmt-native-model-map-20261017.json). |
| Owned native renderer licensing | Shared `cf0f43cc`: reviewed Direct3D12 source uses authorized root0BSD; donor provenance remains. The obsolete first-party MIT copy is removed, and the root license is linked into output/publish/package metadata. | Source audit records129C#/HLSL hashes and retained3dependency license copies. Project evaluation resolves0BSD and all four license destinations. No runtime/pin change; actual final distribution and broader ownership audit remain open. [Receipt](docs/validation/native-renderer-license-reconciliation-20261017.json). |
| NMT static PSX thumbnails | Source `011d0ede`, exact clean Shared `b26448c2`: admitted static source-unlit PSX v6 gallery artwork reuses the preview adapter, application shader and existing native thumbnail/cache implementation. DDM/placed/DFF recipes and framing stay unchanged. | Windows Full293 warnings/0 errors/no changed-file findings; actual cold PNG, fresh-producer persistent hit without GPU creation, source-lit diagnostic and admission-only cancellation/replaced-source checks pass. One PE/PDB source binding matches the loaded consumer; all312 inherited expanded status records/staging/26 hashes remain. Real-game/GUI/richer profiles stay open. [Receipt](docs/validation/nmt-psx-static-thumbnails-20261017.json). |
| NMT static PSX v6 native preview | Source `11397c9b`, exact clean Shared `b26448c2`: the actual parser/preview producer sends admitted rigid, opaque, untextured, explicitly source-unlit static v6 geometry directly to an application shader in the shared native host. Existing compatibility, CLI/export and thumbnail admission remain. | All 82 focused cases pass. Final Full portable/tests/Windows 313/625/293 warnings, zero errors/no changed-file findings; six PE/PDB source bindings and loaded-consumer identity match. Two actual synthetic PNG captures match 6,084 interior pixels each; integer inspection retains both original triangles/depths. Three shader owners drain before one source close. Game raster/texture/lighting/GUI and full migration acceptance remain open. [Receipt](docs/validation/nmt-psx-v6-static-native-20261017.json). |
| Shared base-color component access | Source `b1dd4f7f` lets application shaders borrow prepared mip-zero components and the existing sampler without another upload. Ordinary texture graphs and stock material tables retain their prior behavior. | Three synthetic windowless cases pass: sRGB midpoint92, raw-component137, ordinary stock92; following green pixels and source retirement pass. Full renderer/sample110/14warnings, zero errors/new-line findings; seven source/PDB bindings and deployment match. NMT admission and actual game shading remain open. [Receipt](docs/validation/shared-base-color-component-view-20261017.json). |
| NMT PSX v6 source lighting | Source `2e5f0768`, unchanged exact Shared `b26448c2`: owning mesh lighting survives corner batching as internal metadata and an owned typed source attribute. Known false stays distinct from unknown; existing GLB/public JSON stays byte-identical. | 11 new cases and241 unchanged regressions pass, including original PC control.PSX with10,167 corners. Full portable/Windows/tests313/293/625warnings, zero errors/no changed-file findings; nine source/PDB bindings match. Two synthetic GLBs pass pinned Khronos validation. Native shader/material/clock/producer and GUI acceptance remain open. [Receipt](docs/validation/nmt-psx-v6-lighting-attribution-20261017.json). |
| NMT direct PSX v6 scene adaptation | Source `f5693716`, unchanged exact Shared `b26448c2`: shared ordinary copy helpers preserve DDM/DFF; emitted PSX corners, node identities, complete skin palettes/binds and existing linear/step seconds copy directly into Shared. | 17 new cases pass after analyzer cleanup;201 unchanged DDM/DFF regressions retain their passing evidence. Full portable/Windows/tests313/293/625warnings, zero errors/no changed-file findings; seven source/PDB bindings match. App core implementation is built; native producer admission, source lighting/material/clock fidelity, real fixtures and GUI remain open. [Receipt](docs/validation/nmt-psx-v6-scene-adapter-20261017.json). |
| Shared source geometry in presentation | Source `23cb25e0` preserves the pose evaluator’s explicit geometry policy in presentation and independent rest-bound sampling. It repairs the actual NMT custom-route framing failure. |12/12 portable cases pass, six new. Full Core/tests have187/331warnings, zero errors/no introduced source findings; three PDB bindings/two deployments match. NMT adopts this repair at33cee4e4 and its actual preparation/capture probe passes; no new game capability is claimed. [Receipt](docs/validation/shared-source-geometry-presentation-20261017.json). |
| NMT application shader forwarding | Source `33cee4e4`, exact clean Shared `b26448c2`: the same optional route factory follows preview and independently leased PNG inputs; null retains strict admission. | Full portable/Windows/tests847/503/625warnings, zero errors/no changed-file findings. All18existing planning cases and two actual windowless consumer captures pass;17source/PDB bindings match. Root source closes after both real route owners; original failed probe remains separate. Actual GUI, PSX producers/fidelity and complete committed source closure remain open. [Receipt](docs/validation/nmt-native-scene-route-forwarding-20261017.json). |
| OTV retained WAVE publication | Source `66b21e6`, unchanged exact Shared `5fe04772`; retained loose/embedded original-byte copies publish through existing Shared staging after source closure. Ordinary loose File.Copy stays unchanged. |17/17 focused cases pass,nine new; Full portable/tests/Windows have 5/6/20 warnings, zero errors/no changed-line findings. Interrupted copy/cancel/close-failure preserves prior output and retryable source ownership. Initial fixture/style failures remain recorded. Native/private-corpus/platform/release acceptance remains open. [Receipt](docs/validation/otv-retained-wave-publication-20261017.json). |
| Shared posed vertex/material shader bindings | Source `068a5d88` exposes the existing 152-byte posed layout, coherent normal status and borrowed prepared texture/sampler tables. Stock layouts use the same constants; no consumer pin changed. | Nine portable cases and six synthetic windowless GPU cases pass. Opposing Lambert lights produce expected red levels of 255/137; stock unlit green remains 255. Full renderer/sample/tests have 110/14/55 warnings, zero errors/no new scoped findings;15 PDB source bindings/two deployments match. Actual NMT adapters, other material roles/UV filtering, richer fidelity and GUI remain open. [Receipt](docs/validation/shared-scene-material-bindings-20261017.json). |
| Shared application shader draw routes | API `9b859d72` and qualified sample fix `f378210c` implement exact immutable attribute staging, typed application pipelines and playback/capture forwarding in the canonical renderer. No application pin changed. | 17/17 portable cases and four synthetic windowless GPU cases pass: custom red/stock green, original picking at two translated poses, cancellation/query reuse and allocated-init/aborted-record cleanup order. Full renderer/sample/tests 110/14/55 warnings, zero errors/no new scoped findings; 25 PDB source bindings/two deployments match. Richer shaders, game adapters, GUI and arbitrary state-perturbation acceptance remain open; the posed layout/material API is recorded separately above. [API](docs/native-scene-draw-routes.md). [Receipt](docs/validation/shared-native-scene-draw-routes-20261017.json). |
| Shared native map streaming integration | Canonical `d14adee7` preserves both Bethesda commits and all 40 candidate files. NMT adopts it through `7bd758a7`; Bethesda adoption remains deliberate. | Historical merged-source Full builds and 12 focused checks retain their recorded scope. NMT now builds the affected Windows consumer; fresh native interaction remains open. [Integration receipt](docs/validation/shared-s0b-integration-20261017.json). |
| Shared regional tile production | `b2d44340` extends the existing producer with caller-declared tile size, map placement/density, alpha and empty-region results. Original NMT constructor behavior is preserved. | 17/17 cases; Full Core/tests 187/331 warnings, zero errors/no new scoped findings. Two affected PDB bindings/four deployments match. Bethesda owns Arena adoption, source retention and native acceptance; consumer pins are unchanged. [Extension receipt](docs/validation/shared-regional-map-levels-20261017.json). [Original receipt](docs/validation/shared-regional-map-tiles-20261017.json). |
| NMT THPS2 GBA regional art | Source `9a7380a8`, handoff `71ec02de`, unchanged exact clean Shared `7bd758a7`; art uses the same producer without a full RGBA preview allocation. | All 14 cases pass, including original Hangar. Full portable/tests/Windows 313/625/290 warnings, zero errors/no new findings; ten source bindings/18 deployments match. Other GBA families/layers and native interaction retain their separate limits. [Receipt](docs/validation/nmt-gba-map-regions-20261017.json). |
| NMT bounded GBC map production | Source `e4d11748`, handoff `2f22b712`, exact clean Shared `7bd758a7`; THPS1/2/3 art uses Shared tiles with source leases. | All 28 cases pass, including three real-game saved-golden comparisons. Final portable/Windows 313/504 warnings; unchanged tests Full625 then incremental4, zero errors/new findings. 26 PDB bindings/18 deployments match. Native interaction remains open. [Receipt](docs/validation/nmt-gbc-map-tiles-20261017.json). |
| NMT native GBA morph preview | Primary source `c377c660`, handoff `629f4ad6`, exact clean Shared `10a768a0`: complete THPS2 clips feed the existing native scene/player directly, with original-document compatibility fallback. | 9/9 cases pass (eight synthetic, one real Spider-Man/Kickflip). Full portable/test/Windows: 313/625/290 warnings, zero errors/new findings; nine PDB bindings and 24 deployments match. Three actual native poses pass fixed-camera offscreen capture; GUI transport and independent fidelity remain open. [Receipt](docs/validation/nmt-gba-native-animation-20261017.json). |
| NMT encoded-bank operations | Primary source `a8befda4`, handoff `5b43a695`, exact clean Shared `10a768a0`: FSB3/THAW whole and selected conversion execute registered operations, retaining actual helper paths and original DAT identity. | 16/16 cases pass: ten synthetic, two real selected samples and four capability cases. Full portable/test/Windows: 313/625/290 warnings, zero errors/no introduced findings. Twenty PDB bindings, two catalogs and 24 deployments match. Native interaction and independent decoder fidelity remain open. [Receipt](docs/validation/nmt-fsb-xma-operations-20261017.json). |
| NMT selected XA previews | Primary source `f5d8c7a3`, handoff `0363b16f`, exact clean Shared `10a768a0`: selected native XA channels execute the existing operation, preserving source/byte errors and whole-file defaults. | 16/16 focused cases pass, 13 new. Full portable/test/Windows: 313/625/290 warnings, zero errors/no introduced findings. Twelve PDB bindings, two catalogs and 24 deployments match. Native interaction remains open. [Receipt](docs/validation/nmt-selected-xa-20261017.json). |
| NMT selected raw-bank previews | Primary source `5874b6b6`, handoff `78027d0c`, exact clean Shared `10a768a0`: selected VAB/KAT previews execute existing operations with native indices/rates and prepared/source ownership. Cues and whole-bank defaults remain. | 18/18 focused cases pass, 13 new. Full portable/test/Windows: 313/625/290 warnings, zero errors/no introduced findings. Fourteen PDB bindings, two catalogs and 24 deployments match. Native interaction remains open. [Receipt](docs/validation/nmt-selected-bank-20261017.json). |
| NMT SMAF/MIDI CLI operations | Primary source `a2c55445`, handoff `52b8a24e`, exact clean Shared `10a768a0`: dedicated CLI commands execute registered operations with nullable MIDI sequence selection and explicit dependency requirements. | 17/17 focused cases pass, seven new. Full portable/test/Windows app-only: 313/625/290 warnings, zero errors/no introduced findings. Eighteen PDB bindings, two catalogs and 24 deployments match. Native MIDI output remains unrun without its library/bank. [Receipt](docs/validation/nmt-score-cli-20261017.json). |
| NMT bounded GAX synthesis and operations | Primary source `27975df3`, handoff `ed53b5fd`, exact clean Shared `10a768a0`; actual GUI and both CLI routes use reusable PCM blocks and `audio.convert.gax`. | 38/38 cases pass, 16 new. Full portable/test/normal-reference Windows: 313/625/504 warnings, zero errors/no changed-file findings. 33 source/PDB bindings, two catalogs and 24 deployments match. Native playback/listening and broader acceptance remain open. [Receipt](docs/validation/nmt-gax-streaming-20261017.json). |
| Shared exact PCM16 block WAVE | Canonical source `10a768a0` adds bounded signed-PCM blocks to the existing exporter; no float conversion or whole-song buffer. | 23/23 cases pass, including 16 new. Full Media/test builds: 206/331 warnings, zero errors and no changed-file findings. Five source/PDB bindings and four deployments match. NMT GAX adopts this API at `27975df3`. [Receipt](docs/validation/pcm16-wave-blocks-20261017.json). |
| NMT Xbox texture CLI operation | Source `d785ebcb`, exact clean Shared `9ab17410`; CLI invokes the registered Xbox-family operation with its original filename, fallback, companion and output policy. | 61/61 synthetic cases pass, including 18 new. Full portable/test/Windows builds: 313/625/290 warnings, zero errors and no changed-file findings. Eighteen source/PDB bindings, two catalogs and 24 deployments match. [Receipt](docs/validation/nmt-xbox-texture-operation-20261017.json). |
| NMT PNG consolidation | Source `217dd813`, unchanged exact clean Shared `9ab17410`; all31remaining direct encodes delegate the complete borrowed image and original destination to Shared. | Full portable/test/Windows313/625/290warnings, zero errors/no introduced findings;64source/PDB bindings and24deployments match. All45selected cases pass, no skips/failures;13m47s including the3,392-frame export. [Receipt](docs/validation/nmt-shared-png-20261016.json). |
| NMT operations and PNG staging | Source `18f3ac45`, handoff `59185470`, unchanged exact clean Shared `9ab17410`: actual PAK/Disc/NextGen typed registrations, conditional captions and GBC direct-to-stage encoding. | All52cases pass/13new, no skips/failures,10s232ms. Full portable/tests/Windows313/625/290warnings,0errors/no touched findings;13source/PDB bindings,2catalogs and24deployments match. ActualGUI/platform/fidelity/quality/release remain open; the Xbox CLI successor is qualified above. [Receipt](docs/validation/nmt-conditional-operations-20261016.json). |
| NMT media preparation ownership | Source `d127011e`, handoff `e81b2503`, unchanged exact clean Shared `9ab17410`; audio preview, video metadata and video preview use Shared owning admission, preserving video pre-admission and independent staging/native cleanup. | Full Windows application290warnings/0errors/no introduced findings. Six existing touched-file diagnostics match the prior build exactly and remain debt. Three source/PDB bindings and32unchanged payloads match; no portable code/test rerun. Native GUI/retry and broader acceptance remain open. [Receipt](docs/validation/nmt-media-owned-admission-20261016.json). |
| NMT preview input cleanup | Source `e079879e`, handoff `91def7e5`, exact clean Shared `9ab17410`. Existing native presenter/capture use qualified Shared cleanup; Models/Levels delegate failed root retention to Shared and visit independent admitted roots. Textures uses owning retained admission without a duplicate rejected-input list. | 48 affected passes, three new; Full portable/tests/Windows 847/625/504 warnings, zero errors/no changed-file findings. Ten source/PDB bindings and eighteen deployments match. Actual native failure/replacement/close/retry and broader acceptance remain open. [Receipt](docs/validation/nmt-preview-owned-cleanup-20261016.json). |
| NMT direct PSMF playback | Source `6bbb5b27`, handoff `ffc501e9`, unchanged exact clean Shared `5ee33b3c`; actual registry composes source-timed ATRAC and H.264 through Shared with bounded replay and retryable ownership. | 201 affected passes, 84 new; four explicit corpus cases unrun. Full portable/tests/Windows 313/625/290 warnings, zero errors/no touched findings. Fourteen source/PDB bindings and two test deployments match; real movie picture/audio/replay pass. Native player/hardware and broader acceptance remain open. [Receipt](docs/validation/nmt-psmf-playback-20261016.json). |
| Native rejected-input cleanup | Canonical runtime `9ab17410`; AWE `1512cd7` commits that exact clean pin. Existing input factory/presenter retain rejected source cleanup, with later explicit retry after real view drain. | 55 affected passes/seven new; Full canonical native653/portable-tests52/actual Windows consumer788warnings, zero errors/no added-line findings. Eight source/PDB bindings/two deployments match. Actual native shutdown/retry GUI remains open. [Receipt](docs/validation/native-rejected-input-cleanup-20261016.json). |
| NMT bounded NDS conversion | Source `e5a7ccaa`, handoff `b23a6a55`, unchanged exact clean Shared `5ee33b3c`; actual GUI/CLI operation streams SWAV/STRM/HWAS through existing owners and shared codec kernels. | 137 ordinary passes / 70 new, plus three real-cart passes: 335 SWAV effects and 30 STRM tracks match every legacy PCM sample. Final Full portable/test graph 926 and Windows app-only 290 warnings, zero errors / no introduced findings. Nineteen source/PDB bindings and two deployments match. Native/platform/release acceptance remains open. [Receipt](docs/validation/nmt-nitro-streaming-20261016.json). |
| NMT bounded ADX conversion | Source `3b5b0dfb`, handoff `5a640115`, unchanged exact clean Shared `5ee33b3c`; actual GUI/CLI routes share bounded block-group PCM and transactional output. | 63 focused passes/29 new; Full portable 313/focused 6/Windows 290 warnings, zero errors/no touched-file findings. One real Dreamcast WAV is byte-identical at 21,114,924 bytes; 13 source/PDB bindings and 2 deployments match. Native/platform/release acceptance remains open. [Receipt](docs/validation/nmt-adx-streaming-20261016.json). |
| NMT export localization | Source `d8ad1924`, handoff `57d653ba`, unchanged exact clean Shared `5ee33b3c`; Models/Levels use existing Shared bindings for retained choices, conversion captions, picker labels and overwrite dialog. | 124 actual catalog assertions / 26 keys; Full portable 313 / Windows 290 warnings, zero errors/no touched findings. Two Windows source bindings and both embedded resources match. Post-build review passes; native language/selection/dialog/layout acceptance remains open. [Receipt](docs/validation/nmt-export-localization-20261016.json). |
| AWE parity and inspection source cleanup | Primary AWE `95557df` retains exact clean Shared `f7cf9323`; parity startup, Levels story/export and model inspection use existing retained cleanup with original sources last. | 36 affected passes / three new; Full tests graph15, initial Windows47 and final app-only40 warnings, zero errors; introduced finally-throw findings repaired. Nine source/PDB bindings and two deployments match. Native lifecycle interaction and Shared presenter pre-adoption cleanup remain open. [Receipt](docs/validation/awe-parity-inspection-source-20261016.json). |
| AWE model thumbnails and export ownership | Shared `f7cf9323`, primary AWE `b2f0b3a7` at that exact clean pin; failed construction/capture/export cleanup remains owned, with explicit retry and source-last release. | 85 affected passes / six new; Full Shared763/56, combined portable/test549, normal-reference Windows255 and final application-only40 warnings, zero errors; no final added-line findings. Fifteen source/PDB bindings/four deployments match. Native interaction and other parity/capture paths remain open. [Receipt](docs/validation/awe-model-thumbnail-export-ownership-20261016.json). |
| AWE Models retained preparation | Source `610e448b`, unchanged exact clean Shared `5fe04772`; existing retained scheduler owns queued preparation and cancellation. | 21 actual portable preparation cases pass from source-matched output; final Full Windows40warnings/0errors/no introduced scoped findings. Seven total source/PDB bindings/eight deployments match; no native interaction claim. [Receipt](docs/validation/awe-model-retained-preview-20261016.json). |
| Shared owned retained admission | Runtime `026da4fe`; existing scheduler owns valid inputs even on closed admission and exposes retained-input status. Existing rejection contract is preserved. | 28 affected passes, eight new; final test-only Full331warnings/0errors/no introduced scoped findings. Two source/PDB bindings/two deployments match. AWE preparation adoption is recorded separately below. [Receipt](docs/validation/shared-owned-retained-20261016.json). |
| AWE preparation cleanup ownership | Source `a6500ac4`, exact clean Shared `026da4fe`; both panes transfer preparation leases into Shared and expose failed cleanup through the existing window retry hook. | All 24 affected portable cases pass; Full portable/test/Windows builds: 544/15/254 warnings, zero errors and no changed-pane findings. Eleven source/PDB bindings and ten deployments match. Native interaction and auxiliary cleanup remain open. [Receipt](docs/validation/awe-owned-preparation-20261016.json). |
| AWE auxiliary source cleanup | Shared runtime `b1fa7b28` and AWE `f295f1b6` at that exact clean pin integrate four independent native-failure/browser-resume leases and cleanup-only retry. | Shared70affected passes/15new plus3existing consumer lease checks; consumer Full544/15/254warnings,0errors/no scopedfindings.12Shared+8consumer source/PDBbindings and2+12deployments match. Thumbnails/export/parity and native interaction remain OPEN. [Receipt](docs/validation/shared-awe-auxiliary-cleanup-20261016.json). |
| AWE Levels retained preparation | Source `af3978f3`, exact clean Shared `5fe04772`; selection uses existing retained LatestOnlyJob, preserving original source/camera/fallback/error lifetimes. | Ten affected portable cases pass; three changed-class cases repeat, no new tests. Final Full portable/test/Windows builds: 10/15/40 warnings, zero errors and no introduced scoped findings. Six source/PDB bindings/four deployments match. Native races/interaction remain open. [Receipt](docs/validation/awe-level-retained-preview-20261016.json). |
| OTV shared PNG adoption | Source `2b898b2`, exact clean Shared `5fe04772`; all12image writes across7converters now execute Shared while keeping original Image objects and adapters. | 52 affected passes, no new consumer cases; includes2NEicon/cursor smoke checks. Full portable/test/Windows437/6/125warnings, zeroerrors/no introduced scoped findings;15source/PDBbindings/16deployedfiles match. [Receipt](docs/validation/otv-shared-png-20261016.json), [handoff](docs/otv-common-implementation-handoff-20261016.md). |
| Shared complete-image PNG | Runtime `5fe04772`; borrowed complete images reach the existing default PNG encoder without pixel normalization/copy or owner transfer. | 59 affected passes, 16 new; Full MediaTests700warnings/zeroerrors/no introduced scoped findings. Three source/PDB bindings and actual Media test deployment match. OTV adoption is committed in the separate consumer receipt. [Receipt](docs/validation/shared-png-borrowed-image-20261016.json). |
| OTV retained CLI commands | Source `f4728479`, unchanged exact Shared `5ee33b3c`; all source-bearing commands reuse source-owned captures through operations, output and ordered cleanup. | 61 affected passes, 11 new; portable app/tests/Windows 5/6/20 warnings, zero errors/no changed-file findings. Eight source/PDB bindings and actual application test deployment match. CLI compatibility/native/platform/release limits remain recorded. [Receipt](docs/validation/otv-cli-retained-source-20261016.json). |
| OTV MIDI and list metadata | Source `e6de70a8`, exact clean Shared `5ee33b3c`; prepared MIDI no longer gets a complete encoded copy, and native rows reuse shared thumbnail metadata. | 56 affected passes, six new; final portable app/tests/Windows 5/5/20 warnings, zero errors/no changed-file findings. Four source/PDB bindings and 16 deployed files match. Native interaction and wider acceptance remain open. [Receipt](docs/validation/otv-midi-list-metadata-20261016.json). |
| Shared waveform fallback | Committed `b8f7a5a0`; independent PCM analysis can use existing codec providers after clean unsupported Windows admission. Active native playback stays unchanged. | 95 distinct cases pass, 13 new; final test-only cleanup repeats 13. Native WinUI 111warnings/0errors, final CoreTests331/0; no introduced scoped findings. Native COM/installed-codec/GUI checks remain open. [Receipt](docs/validation/native-waveform-decoder-fallback-20261015.json). |
| OTV codec registration | Committed source `6bacdccc`, handoff `59b33263`, exact clean Shared `b8f7a5a0`; Windows-first, optional FFmpeg/default MIDI and explicit SF2/DLS policy execute Shared. |24cases pass,10new; portable app437/test6/Windows125warnings,0errors/no introduced scoped findings.10producer files match26deployments. Native GUI/installed-codec/real-bank/race/platform/release gates remain open. [Receipt](docs/validation/otv-media-codec-composition-20261015.json). |
| Structured properties | Shared `692e6ace` and NMT source `f77048e6` / handoff `13d2d5ec` committed; exact clean Shared692e6ace. Actual TRG arguments/tuples use the native shared tree; complete flat fallback stays. | Shared27distinct cases (10new), NMT15cases (3new) pass. NMT portable845/test617/Windows502warnings, zeroerrors/no scoped findings. Native keyboard/UIA/theme/focus and broader acceptance remain open. [Consumer receipt](docs/validation/nmt-structured-property-tree-20261015.json). |
| NMT nested PAK/PAB | Committed source `36247aac`, handoff `91c4f5ee`, exact Shared `d83bc643`; raw captures and compressed coordinate repair. |43distinct affected passes,22new; builds/payload checks pass. Legacy compatibility arrays and native/corpus/fidelity/quality/licensing/platform/release gaps remain. [Receipt](docs/validation/nmt-nested-pak-staging-20261015.json). |
| Focused test builds | Committed `2305a61b`, exact mobile profile addition `2a0bd56d`; actual NMT project and normal pinned producers. | Script profile: 13.54-second Full build / 15 passes; mobile: 6.86 seconds / 25 passes. Maintained 37 helper cases pass; original nine boundary and four early-target cases retain their scope. Broader profiles/full-suite/platform/quality remain open. [Tool receipt](docs/validation/focused-test-build-20261016.json). |
| NMT nested mobile | Source `ba97dd2d`, handoff `d1db13e4`, unchanged exact Shared `692e6ace`; bounded captures for existing J2ME/Zodiac/DTRZ containers. | All 25 new cases pass. Portable311/native288 warnings, zero errors; actual PDB/source correspondence passes. Focused payload removed; native/corpus and broader acceptance remain open. [Receipt](docs/validation/nmt-nested-mobile-capture-20261016.json). |
| NMT nested Deflate PAK/PAB | Source `1c3274d0`, handoff `ca5c0ce6`, unchanged exact Shared `692e6ace`; original and decoded containers use bounded snapshots. | All21cases pass,17new. Full portable 311/native288 warnings,0errors/no changed-file findings; PDB/source/producer checks pass.171temporary files/72,408,377bytes removed. Physical Deflate is covered below; LZSS is integrated below; wider acceptance remains open. [Receipt](docs/validation/nmt-nested-deflate-capture-20261016.json). |
| NMT physical Deflate PAK/PAB | Source `a8c571aa`, handoff `2751171b`, unchanged exact Shared `692e6ace`; bounded decoded preparation and retained original handles. |46distinct cases pass,21new; portable 311/native288warnings,0errors/no scoped findings.171temporary files/72,597,997bytes removed. LZSS is integrated below; wider acceptance remains open. [Receipt](docs/validation/nmt-physical-deflate-capture-20261016.json). |
| Native camera-control activity | Shared `a8aced2f`, NMT `c740a110` at that exact pin; retained controls follow effective3Dactivity. | Full native and actual Windows consumer builds pass;4source hashes in each checkout and2deployment copies match. Native popup/rapid navigation/language acceptance remains open. [Receipt](docs/validation/native-camera-controls-activity-20261016.json). |
| NMT PSS playback | Source `9173d65f`, exact clean Shared `62b23058`; actual registry/preview route composes MPEG video and qualified private PCM under Shared. Engine framing correction and co-start are implemented; other profiles retain conversion. | 151 distinct NMT passes (53 new); final changed 29 repeat. Portable/Windows/tests 311/288/617 warnings, zero errors/no touched-file findings; 23 executable source bindings and nine deployed producers match. Native GUI, full-length timing and other profiles remain open; PSMF has its own current row. The separate root-retirement repair qualifies its affected checks; NMT adopts the repair at `91b59360`; broader media acceptance remains open. [Receipt](docs/validation/nmt-pss-native-playback-20261016.json). |
| Shared process retirement | Canonical runtime `32fe5bfb` requires actual root-process handle signal before releasing input; NMT adopts it through exact `5ee33b3c` at source `91b59360`. | 36 affected passes; final Full 472 warnings/0 errors/no introduced scoped findings. Complete descendant tracking is open; a disposal-snapshot candidate was withdrawn after observed conhost history. [Receipt](docs/validation/psmf-bounded-extraction-process-retirement-20261016.json). |
| NMT bounded LZSS PAK/PAB | Source `91b59360`, exact clean Shared `5ee33b3c`; physical/nested browsing and companions use retained bounded snapshots. The obsolete physical weak-buffer reload code is removed. | 160 affected checks pass, 41 new; four explicit corpus checks not run. Final portable/Windows/tests 313/290/617 warnings, zero errors and no introduced scoped findings. 22 source/PDB bindings and nine Shared deployments match. Native/corpus/platform/release acceptance remains open. [Receipt](docs/validation/nmt-lzss-capture-20261016.json). |
| NMT Models scan | Source `6720d6be`, unchanged exact Shared `5ee33b3c`; archive routing reuses its complete payload for immediate parsing, and large THAW prefixes retain their proper subtype. | 152 affected passes, six new; five opt-in corpus checks not run. Portable/Windows/tests 313/290/617 warnings, zero errors/no changed-file findings; four source/PDB bindings and actual test deployment match. Native interaction, measured allocation/timing and richer fidelity remain open. [Receipt](docs/validation/nmt-mesh-scan-reuse-20261016.json). |

**Current Shared map checkpoint:** `d14adee7` is locally merged and qualified by
fresh affected builds and 12 focused checks. All 40 candidate Git blobs and prior
canonical changes are preserved. Application adoption and merged native payload
checks remain separate; no GUI slot was used. The earlier private native result
(147 passed, three explicit interaction skips) is retained at its actual source.

**Earlier NMT regional-map checkpoint:** THPS2 GBA regional source `9a7380a8`, handoff
`71ec02de`, unchanged recorded/clean Shared `7bd758a7`. Art now renders requested
regions through the same Shared producer as GBC, preserving painter order,
zero-index behavior, opaque backdrop and transparent padding. Only bounded
palette/metatile/map metadata is cached. Full-image methods stay unchanged;
THPS3/later GBA games, collision and overlays retain their existing paths.

All 14 affected checks pass: 13 synthetic and one original Hangar comparison,
including the real Shared tile bridge. Final Full portable/tests/Windows builds
pass with 313/625/290 warnings, zero errors/no new findings. Ten source bindings
and 18 deployment pairs match; original 310 status records/staging and 26 protected
files remain. Earlier validation-style and fixture-I/O findings were repaired
before final qualification. GBC's separately qualified 28 cases were not repeated.
Actual native map interaction, independent engine fidelity and release readiness
remain open; the original one-MiB LZ77 calls still do not cancel internally.

The prior native GBA morph checkpoint retains its nine cases and three actual
windowless poses. [Visual gallery](TestOutput/nmt-gba-native-animation-20261017/visual-probe/results/index.html).
Its assumed 60 Hz/linear timing and independent engine-fidelity limits remain.

The two-file PSX inspection completed against the qualified portable payload.
`control.PSX` is v6 with one skeleton, 11 skinned primitives and 16 dynamic-lighting
meshes. `items.PSX` is v4, with packet colors/flags, pulses, texture animation and
blending. Neither qualifies a static opaque native route. No PSX adapter was
added. [Inspection receipt](docs/validation/nmt-psx-native-admission-20261017.json).
Choose the next common migration gap separately from these rendering-fidelity
requirements; preserve existing compatibility until the required features qualify.
The full M1-M6/TB1-TB6/fidelity/domain/quality/platform/release program stays active.

The earlier PNG and operation/staging receipts retain their exact source-bound
45- and 52-case evidence. Their expensive cartridge cohort was not repeated.
Native GUI, clean/platform publishes, broader fidelity/domain work, quality,
licensing and all M1-M6/TB1-TB6 acceptance remain open.

**Previous media ownership checkpoint:** Source `d127011e`, handoff `e81b2503`, unchanged
exact clean Shared `9ab17410`. All four preparation callers with owned inputs
now delegate admitted/rejected cleanup to Shared. Video retains its pre-admission
cleanup; independent staging/native-failure roots and original player/clock,
source/generation/autoplay/status authority remain. Later shutdown freshly drains
late rejected inputs before existing explicit retry; pending checks stay current.

The Full Windows app build passes290warnings/0errors with no introduced finding.
Strict runner53041 stopped1 after successful build0 for touched-file review;
all six findings exactly match prior diagnostics on unchanged lines/code/column/
message. They remain debt, without suppression or repeating the passing build.
Three Windows source/PDB bindings match;32qualified portable/test/Shared payloads
are hash-unchanged. No portable sources changed or tests were rerun. Original310
status entries/index/four deletions and26protected README/lock paths remain. The
terminal log is losslessly compressed:215,007 ->8,260bytes. [Receipt](docs/validation/nmt-media-owned-admission-20261016.json).

Earlier preview cleanup `e079879e` retains48cases/3new and its ten/eighteen
bindings/deployments; PSMF `6bbb5b27` retains201cases/84new and four unrun corpus
cases. These are historical results for their exact source, not new counts.
The media qualification jobs are terminal and their claims committed/released.
Native GUI/failure injection remains open. The inherited310entries are not
uncommitted application runtime; see the checkpoint correction below.

Primary AWE source `1512cd7` commits exact clean Shared `9ab17410`.
The presenter delegates source acquisition to the existing NativeSceneInput.
Rejected construction retains failed raw/observed leases in the existing cleanup
collection, while successful native ownership remains unchanged. First disposal
drains the real view without retrying fresh rejected-source failures; later
explicit disposal retries only after actual view shutdown has settled. Incomplete
cleanup remains an attempt-local blocker rather than a permanent control failure.

All55affected cases pass, seven new. Full canonical native653/portable-tests52 and
actual normal-reference AWE Windows788warnings, zeroerrors/no added-line findings.
Eight source/PDB bindings and two deployments match. Four inherited touched-file
findings remain debt. Portable tests exercise the actual factory and preparation;
Windows builds compile the presenter, not a fake UI/renderer. Actual native GUI
failure/close/retry interaction remains open. [Current receipt](docs/validation/native-rejected-input-cleanup-20261016.json).

The preceding parity/inspection `95557df` and thumbnail/export `b2f0b3a7`
checkpoints retain their own36/85cases and receipts, not recounted here.
The primary AWE tree is clean. Native source/test and AWE pin claims are released;
all native qualification jobs are terminal. No other consumer pin changed.

**Checkpoint correction:** At committed NMT `e81b2503`, runtime source, project
configuration and exact Shared `9ab17410` pin had no uncommitted changes. The310
inherited entries are tests/goldens/research/documentation/hooks/release/licensing;
they are preserved separately. The previous next-step wording incorrectly made
them a missing runtime checkpoint. Existing workflow documentation already made
this distinction. Clean test/release qualification remains open; no unrelated
changes are being committed. [Source-bound correction](docs/validation/nmt-runtime-checkpoint-reconciliation-20261016.json).

**Historical next-step correction:** The Xbox texture CLI adapter and subsequent
bounded GAX operation are now committed and qualified in the current matrix above.
SMAF/MIDI CLI and selected VAB/KAT/XA adoption are also qualified; encoded-bank operation patches are being prepared.

The eight-file operation/staging batch is committed and qualified above. PAK,
Disc and NextGen requests use existing executable typed guards; optional/source-
specific companions stay reader-owned and required-dependency fields retain their
invariant meaning. GBC single-layer output removes two application encoded buffers;
the32MiB bound still governs publication. Post-render cancellation can prevent
encoding; failure can leave an empty parent, with no final/stage output. Whole-
batch preparation ordering remains unchanged. No total-memory/speed claim.
[Receipt](docs/validation/nmt-conditional-operations-20261016.json).

Native GUI/failure injection, PSMF playback and all M1-M6/TB1-TB6/domain/fidelity/
quality/licensing/platform/release obligations remain open.

Foundation GUI remains stopped after the owner's Escape. Full M1-M6/TB1-TB6,
fidelity, quality, licensing, platform and release acceptance remain active. Bethesda
has resumed: D-2 is canonical at `8a72ce17`; S0b remains peer-owned and unmerged
after a native allocation failure. Its one desktop slot ended; no further
Foundation GUI permission follows. Preserve original S0b/D1 drafts.

Previous OTV source `2b898b2` / exact Shared `5fe04772` keeps its separate
[common handoff](docs/otv-common-implementation-handoff-20261016.md) and PNG,
CLI and MIDI receipts. Those results do not establish current AWE acceptance.
README, locks and inherited files remain preserved; terminal logs are losslessly
compressed. No routine backup, clone, payload copy, WSL or publication occurred.

NMT timing source `b84b37ac` / handoff `055be12e` retains exact Shared `5ee33b3c`; its Models,
LZSS, PSS and PSMF receipts retain their own source scopes. Complete child tracking,
broader PSMF/native fidelity and complete child-retirement gates remain open.

The existing NMT handoff already permits independent adoption after its connected
common owners. It reconciles ten panes (seven Explore, Archive, Unpack and Hash
Reviewer; Settings separate). Hash Reviewer's Shared scheduling and controls are
implemented; its pending work is native acceptance. The CLI review covered eight
representative commands, not every command or nested option. Remaining NMT
adapter buffering, domain strings, custom codec timing, rendering, native checks
and release gates stay active alongside the next application.

The proposed generic archive prefix API was withdrawn before any runtime edit:
embedded payload and VIF searches can extend beyond its budgets. Its two unbuilt
test proposals are retained outside compilation. The delivered scan reuse keeps
complete archive classification and avoids its second primary read/allocation.
This is a source-path improvement; GUI allocation and timing are not measured.
All Models source/test claims are released after the committed checkpoint.

[Models receipt](docs/validation/nmt-mesh-scan-reuse-20261016.json),
[LZSS receipt](docs/validation/nmt-lzss-capture-20261016.json) and
[Shared seek receipt](docs/validation/actual-ffmpeg-seek-position-20261016.json)
retain their exact scopes and corrections. Terminal logs are losslessly compressed.

No further Foundation GUI input until the owner explicitly reopens access.
The earlier inspector interaction remains unverified after physical Escape.
The earlier mobile receipt retains its portable log-capture limitation. The
Deflate receipt retains its separate fixture/formatting corrections. All broader quality, fidelity,
licensing, platform/publish and application acceptance remains open.

The Reporter reduced bound remains0.0005242160844955159 against0.0005 on its
recorded aa5/ba payload. First factors are identity; the joint-quaternion proposal
is withdrawn. No export/tolerance change or acceptance resulted.
[Reduced evidence](docs/validation/reporter-factor-operands-20261015.json).

Historical BMT checkpoint: reported source `643caa04`, exact pin `1d2b9f18`.
Its October16,05:45 mailbox recorded display mipmapping D1 stacked on unmerged
S0b map tile streaming at `74ad49ba`. The owner now reports BMT is out of usage
with no active task ownership; those drafts, source and pins remain preserved.
The prior S0a 1.4x HighQualityCubic acceptance report is historical, not a fresh
Foundation measurement.
The mailbox watcher is running (PID 34180); Foundation's own publications are
acknowledged through peer routing. Foundation GUI remains stopped after Escape.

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

Latest source/pin observations on October18; these do not refresh build or acceptance evidence. Bethesda is the peer-reported checkpoint. Each component receipt retains its tested source.

| Consumer | Observed checkout HEAD and recorded/working Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `183665c2583c1474d5b13c2de20836968120c399` / `9ab174108958c8d8df2e62892100dc0f110777af` | Native interaction, verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `02770af3475a3bb4970ffbac1b9969b1fa873f4c` / `9dc5490df1f82923ed7563bda6a2322c495c5a4c` | Native workflow/media interaction, richer fidelity, remaining buffers, quality/licensing/platform/release gates. |
| Oregon Trail | `4a76a3299b1957a0e49c6287135b0a826abb74f1` / `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` | Native playback/race/fault checks, installed codecs, real banks and quality/licensing/platform/release readiness. |
| Bethesda | `a2ecd0701cf6d197e664161d6b35e0cc1321d9af` / `d07da89683fc043bdfeb45428dff3e0bb319388a` | Peer-owned Scene7/Arena/domain integration, richer native fidelity and remaining release/program gates. |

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
