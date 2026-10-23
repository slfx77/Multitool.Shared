# Current implementation work

Updated October 23, 2026. All six milestones, original requirement identifiers,
TB1-TB6 and accepted additions remain in scope. Implementation, consumer integration
and acceptance are separate; no milestone is complete across all four applications.

Canonical Shared is C:/dev/Multitool/Multitool.Shared. Applications consume exact
recorded submodule commits. This file is the current checkpoint; use
[INTER-SESSION.md](INTER-SESSION.md) for ownership and build scheduling and
[the destination map](docs/application-migration-workflows.md) for route traceability.
Original sources remain [application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and
[thumbnail notes](../Feedback/npc_thumbs.txt); later owner corrections take precedence.

## Current work

| Component | Implementation | Consumer integration | Acceptance and next action |
| --- | --- | --- | --- |
| AWE common workflows and portrait orientation | Current Shared adoption and nine scalar JSON metadata repairs pass; capture-era oracle lookup is restored without changing the 67 frozen GLBs. | Canonical main `904ae0b6` adds only the committed common-workflow handoff to qualified runtime `d96115d8`, consuming exact recorded and working Shared `a8c1b056685f29e8dfcc7379baa23f87bd3bae6d`. All 16 compatibility runtime blobs are preserved. | Current Full runtime 11 warnings / 0 errors, Windows 42/0 and Tests 23/0; 287 scoped case executions pass, with 18 source/product bindings and 3,375 physical PDB documents qualified. Two current 512-square native production frames pass actual pixel review: default viewer front/image-left and cold full-model rest portrait front/image-right, 69,179 PNG bytes total; all owners/logs/lease retired. No anatomy/gaze/idle claim. Actual current AWE mono waveform centering/halfseek/navigation and BFBB default-viewer/gallery facing now pass named GUI/pixel checks; three PNGs total 612,255 bytes and all three temporary app processes close normally. Multichannel/OTV waveform, cache provenance, restored cameras, fidelity, remaining routes, quality, platforms and release readiness remain open. [Qualification](docs/validation/awe-shared-refresh-qualification-20261023.json). [Current native evidence](docs/validation/awe-current-native-20261023.json). [Named GUI evidence](docs/validation/awe-current-gui-20261023.json). |
| Shared Windows codec fallback | Failed Win32 operational HRESULTs preserve the original error; capability refusal retains fallback. Committed 37fc4476. | No consumer pin changed for this repair alone. | All 71 cases / 20 methods and source binding pass. WinUI Full 107 warnings / 0 errors, Core.Tests Full 324/0; zero changed-source warnings. Installed-codec/native/GUI and consumer acceptance remain open. |
| Shared Xbox ADPCM and Xenos APIs | 15 scoped implementation/test/provenance/cost/result paths committed as bab1bf0b8888cc498b9f6fd77d560c5d998a7fbf. Bounded codec/source/provider, corrected stereo word ordering, explicit Xbox short-data parsing and element-unit tiled addressing/untile are implemented. Ordinary WAVE stays strict; application format/endian/mip policy stays outside the layout kernel. | APIs are available at an exact canonical commit. Canonical dirty-built binaries are not copied into consumers. | Media Full 206 warnings / 0 errors, Media.Tests Full 291/0; all 122 cases / 55 methods pass with zero affected-source warnings. Portable API qualification only; real-game oracle/listening/native/GUI/corpus/platform/release acceptance remains open. |
| Shared Xbox encoded-range source | Committed in canonical 55aa9d7e: checked absolute stream range reuses the existing bounded decoder, seeks and retryable lifetime. RIFF APIs unchanged. | Available at an exact Shared commit; NMT committed playback checkpoint5725b5c7 consumes it at exact55aa9d7e. | Range 25 cases / 11 methods passed within 118 cases / 47 methods; Full Media 206 warnings / 0 errors and Tests 291/0, zero affected findings, source/PDB/deployment match. Application/GUI/platform acceptance remains open. |
| Shared ASF audio base metadata | Committed in canonical 55aa9d7e. FirstAudioStream exposes original flags, number and six unsigned base fields from the existing admission walk. | No BMT pin or parser removal yet; peer will adopt at a later cycle. | Existing and new ASF regressions: 72 cases / 22 methods pass within the same 118/47 run. First-header order, read bounds and later validation retained; private extensions and codec availability remain outside this metadata. |
| NMT legacy Xbox playback adapter | Committed in canonical NMT 5725b5c7: legacy RIFF reader feeds Shared range/PCM decoder; default codec-chain registration and original PCM staging connect playback and waveform thumbnails. | Initial playback checkpoint used exact55aa9d7e; current waveform/PVR checkpointee9e03bd uses exact clean4d4f00b4. README, four prior staged deletions and unrelated changes are preserved. | Runtime Full313/0, Tests Full644/0 and Windows Full496/0 pass with zero affected findings and source/PDB/deployment binding. All50 ordinary cases /29methods plus one explicit original CarBrakeSqueal PCM oracle pass. Actual one-file GUI waveform and Play-to-Pause-to-Play observation pass; owner rejected above-waveform seek alignment. Centered pixels, seeking/listening and broader GUI/release gates remain open. |
| Shared waveform seekbar alignment | Canonical Shared4d4f00b4 commits stock-slider centering over the waveform and its scoped cost record. The old above-waveform capture remains rejected. | Committed NMTcb95e97f records exact clean Shared4d4f00b4; actual deployed WinUI matches. | Shared Full539warnings/0errors,0changed-constructor findings; NMT app-only Full293/0,7required source occurrences/two producers plus8retained dependency pairs pass. R1 timeout remains failed. Current AWE mono centered pixels, halfseek and paused navigation now pass at d96115d8/a8c1b056; NMT R5 now passes actual mono centered pixels, sharedhalfseek500 corroborated by independentnativefraction0.5, and selected pausednavigationreturn0; two PNGs286228bytes and normal app/CLI/reader/lease/HOLD retirement. Earlier zero-check selector attempt remains historical. Multichannel/listening/broader interaction remain open. [Current GUI evidence](docs/validation/nmt-current-gui-20261023.json). |
| NMT BON material-count admission | Committed ee9e03bd: impossible v1/v3/v4 counts fail before list allocation, output or callbacks; valid grammar stays intact. | Canonical NMTee9e03bd/exact clean Shared4d4f00b4; source/PDB and deployed portable products match. | Fresh portable Full313/0 and Tests Full644/0; all98cases/73methods pass, including17new BON cases/5methods. Source-identical Windows gate retained without rebuild. GUI/corpus/release acceptance remains open. |
| NMT PVR VQ decoder workspace | Committed ee9e03bd: reused stack scratch and a flat codebook remove per-block/jagged arrays without changing pixel/mip/read policy. | Exact Shared4d4f00b4; source/PDB and executed deployment match. README/four inherited staged deletions preserved. | All98cases/73methods pass, including6new PVR cases/3methods. Measured256-square base:131096bytes allocated/131072output (24overhead); full mip:177232/174760 (2472overhead). Full surfaces/PNG workspace remain; GUI/corpus/platform/release gates stay open. |
| NMT texture scan live localization | Committed c2e9757c: six complete scan messages retain resource keys and original source-name/count/error arguments through the existing scoped status owner. Scanners, authority, cancellation and retirement are unchanged. | Canonical NMT main c2e9757c8e7a85bd6a82fde46641e581ad49dacd / exact clean Shared4d4f00b4; four scoped paths committed, README/four inherited staged deletions and unrelated work preserved. | Portable/Windows Full313/293warnings,0errors,0changed-file findings; current PDBs1978/2123physical documents and exact48488byte embedded catalogs match. All four phase callers and519.63sec outer retired normally. No tests repeated; live language changes during scans, native/GUI and wider application/quality/platform/release remain open. [Qualification](../NeversoftMultitool/docs/validation/texture-scan-localization-20261023.json). |
| NMT Video live status localization | Committed `5718b657`: four complete messages retain resource keys and original filename/count/raw-error arguments through captured Shared workflow authority. | Canonical main `b60d5190` adds only the refreshed common-workflow handoff; qualified runtime `5718b657` uses exact recorded/working clean Shared `4d4f00b4`. README, four inherited staged deletions and unrelated work are preserved. | Two app-only Full builds portable313/Windows293warnings,0errors/changed-hunk findings; current PDBs1978/2123physical documents and exact48744byte embedded catalogs match. No tests repeated for this presentation change. Five pre-existing Video warnings remain debt. Named actual mono centered-waveform/halfseek/navigation acceptance now passes separately; live localization and broader fidelity/platform/release remain open. [Qualification](../NeversoftMultitool/docs/validation/video-status-localization-20261023.json). |
| NMT previous common implementation | Deck/palettes 1cc1b19c, streamed JAMDAT b46f05ac, bounded physical audio 7abf83ca and ordered video retirement 4f91cc84 are committed. | Canonical main e0504108d429a96e17310e57e34fd0b5f96339c2 is the handoff; qualified runtime 4f91cc84 used exact Shared e98f885c. | Runtime/Tests/Windows Full 313/644/293 warnings, 0 errors and 0 findings in 24 changed files. 26 fresh cases / 11 methods plus 455 source-matched retained cases / 224 methods form 481/235 aggregate, not one fresh run. Actual native THPS3 GBA deck image passes. GUI/cache, listening, animation/export and release gates remain open. |
| NMT console-kernel adoption | Shared Xenos address and Xbox ADPCM delegates, corrected stereo fixtures and adapter-policy tests committed in a31bf5ea70c35e6206aea048cbff63c7c1d4eeed. Superseded local kernel/address implementations removed after parity. | Committed checkpoint a31bf5ea used exact bab1bf0b; the newer playback checkpoint above pins 55aa9d7e. Four prior staged deletions and README7084c361 remain unchanged; all unrelated work is preserved. | Fresh Tests Full644/0, all212ordinarycases/120methods pass, WindowsFull496/0, zero affected diagnostics and source/PDB/deployment binding. Normal853.7second closure, no timeout/kill/cleanup failure. Original R1 remains failed/historical. The later playback checkpoint above adds Xbox registration; broader GUI, corpus, listening and release stay open. |
| OTV NE audit metadata | Committed19e489a: bounded metadata streams reuse the existing NE resource grammar; whole-image audit buffering and duplicate resource/name parser removed. | Canonical OTVmain19e489a/exact clean Shared5fe04772; seven code/test paths, cost record and qualification receipt committed. README and other inherited work preserved. | Full portable/audit/Tests/Windows5/5/6/20warnings,0errors,0affected findings. All99cases/62methods pass, including24newcases/15methods; source/PDB/deployment and five retained dependency pairs match. Original-input lifetime now qualifies at6f04b40 below; GUI/corpus/platform/release gates remain open. |
| OTV audit original-input lifetime | Committed6f04b40: one admitted original feeds existing metadata/capture and borrowed exports; original read errors survive close failures and multiple failed owners retain ordered retries. | Canonical OTVmain6f04b403a322edc2f552bd4ce08d1c6034bf0356/exactcleanShared5fe04772; eight code/test paths, cost and qualification receipt committed. README/other inherited work preserved. | All160cases/103methods pass,29new/16methods. Full portable/audit/Tests/Windows5/5/6/20warnings,0errors/affected findings; nine bindings, executed deployment and retained products match. SDK RETURNED22:39CDT; GUI/corpus/platform/quality/release gates stay open. |
| OTV Shared failure-retirement integration | Committed `1ee5d012`: staged output/prepared storage retires before original cursor, group directory and source leases, including wrapped failures, early OpenRead errors and cancellation. | Canonical OTVmain `2c34a4e7` adds only the common-workflow handoff to runtime `1ee5d012`, recording exact clean Shared `22a374b7c464490f2f3b8395f37a1b083f869485`; ten source/test paths, cost, qualification and gitlink committed. README/five inherited files preserved. | Four Full targets437/5/6/121warnings,0errors/changed-hunk findings; corrected Tests-onlyFull6/0. All142distinctcases/95methods qualify through141retainedpasses+2freshvariants-1overlap. Original fixture failure and refused unstarted successor retained;144total executions include1historicalfailure. Nine current bindings and16retained producer files match. No broad rerun. GUI/listening/corpus/platform/quality/release remain open. [Qualification](../OTWINRe/docs/validation/retirement-adapters-qualification-20261023.json). Actual mono centered waveform/halfseek and Assets deselection navigation pass separately; native picker replacement/defaultchecks and actual stereo visible centering/approximate-half state now pass within their named scopes. A transient UIA Position query prevented the structured stereo row and old-source handle witness. Normal owners/lease/HOLD returned. [Named partial GUI evidence](docs/validation/otv-current-gui-20261023.json). |
| BMT DMP whole-job terminal status | Six source/test files and cost record committed unchanged by Bethesda as 2b15ac0fd. Captions wait for conversion plus optional packing; typed cancellation and busy/stale-progress repairs retained. | Peer cycle28 consumer integration is committed. Owner reports Bethesda stopped; the observed cycle30 test groups finished naturally. Preserve its controller, checkout, pin and outputs. | Peer reports cycle28 Full/default suite34273pass and Bucket-B/capture gates pass; root verified the exact seven-path DMP commit. Actual success/cancel/failure/optional-packing converter UI acceptance stays open. |
| BMT NIF/LAND/disc/export adoption and ASF adapter | Four inherited/reviewed runtime groups remain in the canonical main checkout. Captured terrain is preserved during PNAM culling, export staging/retirement uses existing Shared owners, NIF retains authored anisotropy, and the ASF adapter now uses admitted Shared first-audio metadata. | Main `5fc308d0`, recorded Shared `bab1bf0b`, deliberate clean working Shared `4821b836`; changes remain uncommitted. Inherited README/CLAUDE/AGENTS and raw index are preserved. | R1 portable Full1086/0 in9:05 and Tests Full1991/0 in4:12 plus source/PDB bindings passed for their recorded source; zero focused cases ran. Windows was incomplete when the20minute outer watchdog interrupted its owned tree; original failure/false flags/missing records remain. Separate actual process/log/reader/slot reconciliation returned ownership and matching HOLD at14:00UTC. Three later source-only NIF/ASF changes invalidate the old application/test products as current proof. R2 fresh197case/155method continuation is ACTIVE through14:57:06UTC; five normal incremental Full targets, with source/control review passed; unchanged dependency evidence remains reusable. GUI/corpus/fidelity/platform/quality/release stay open. |
| Shared authored anisotropy and thumbnail identity | Committed canonical `4821b836`: existing sampler/native path, independent GLB/Blender bounded-loss reports and source metadata; thumbnail v9 includes display filtering, normal policy and successful optional-mip budget identity. | Exact committed API is available; no consumer pin is recorded for this change yet. Four BMT NIF adapter files and its LAND/export candidates await the selected exact4821 adoption batch. | Current192distinct cases/56methods pass by composed R1/R2 receipts (279total executions). R3 rebuilt only three affected shader/deployment producers; strict native gate36checks/0failures passes. Two64pxPNGs,988bytes each, are byte-identical and independently viewed. All owners/readers/leases/HOLD returned normally; prior native compiler failure and raw warning debt remain recorded. All-role materials, world/frame cost, custom-point route, export appearance, consumers/platform/release remain open. [Qualification](docs/validation/authored-anisotropy-20261023.json). |
| Shared display filtering and ordinary texture views (D1) | Coherent36delivery paths plus3native coexistence repairs, including four approved catalog edits, original-component views and joint descriptor/byte admission. | Canonical source/native component checkpoint; no application pin changed. Generic preparation remains Declared; presenter/consumer interaction remains open. | Core/portableTests/renderer/Gallery Full187/57/107/288warnings,0errors; all91cases/37methods pass. Native worker1173checks/0failures,35PNGs7813bytes; eight-panel and independent255/188/225readbacks pass. Raw outer34count rejection retained; independent result reconciliation accepts worker/retirement. GUI, growth/fault coverage, consumers and wider gates remain open. |
| OTV owned-code 0BSD and canonical main | Root0BSD license committed1a04fea, preserving recorded third-party obligations and removing an unverified complete-inventory claim. | Main fast-forwarded59commits from94cd669d to1a04fea and switched at the same tree; reconciliation7513482 is retained by current runtime checkpoint6f04b40. | All33protected input/control hashes,10retained PE/PDB products and local changes preserved. No59-commit blanket acceptance, rebuild, GUI, public push or release claim. Third-party/dependency distribution gates remain open. |
| NMT owned-code 0BSD policy | Committed d998b3ac: existing0BSD root license proposal landed; project-owned Blender importer SPDX and local notice reconciled. | Canonical NMTd998b3ac follows qualified runtimeee9e03bd; exact Shared4d4f00b4 unchanged. Python AST is identical and no C# changes occurred. | Root working-license bytes, complete Blender GPL notice tail and3vendor-license/notice files preserved. No build/test/Blender repeat for comment/license changes. Imported/dependency/distribution clearance and platform/release gates remain open. |
| Dependency license source evidence | Committed673911d4 records Pfim0.11.2 MIT at its exact publisher release commit and the current Microsoft SDK EULA reference for both captured BuildTools versions. | Source/docs only; consumer pins, runtime code and notices unchanged. | All4captured nuspecs and retained evidence hashes match. Win2D exact binary terms, historical mutable URL terms, notice/payload eligibility and actual publish acceptance remain open;0application distribution gates cleared. |
| Managed project declaration graph | New read-only graph tool captures literal includes, conditions/branches, metadata edits and exact XML hashes. | Five canonical roots plus reachable pinned copies:83project files,113literal Include targets, one metadata edit; current consumer pins recorded. No app or pin changes. | Six Python semantic tests pass; independent System.Xml confirms114declarations/113Includes. Every literal target resolves. Conditions/imports/evaluated graphs, callable graphs and wider M6/release gates remain open. |
| Foundation worktree retirement | Ten completed merged working copies retired from canonical Shared .worktrees; source branches and Git history retained. | Current checkouts, pins, pending source, index and active input hashes preserved. Registered Shared worktrees reduced from 66 to 56. | 69.31 MiB of logical source/cache files removed; physical disk recovery not measured. Peer, external and evidence-bearing worktrees excluded. No SDK/test/GUI work was part of this cleanup. |
| Rendering/conversion and rollout | Existing rendering, animation, export and review work retained. Bethesda remains the rendering reference; AWE remains the visual-design reference. | Advanced fidelity proceeds independently of unrelated migration. OTV and unrelated consumer pins stay unchanged in this slice. | Reporter bounds, remaining fidelity, GUI/platform/publish checks, diagnostics, callable reviews, graphs, measured bottlenecks, duplicate retirement and licensing obligations remain open as recorded in the plan. |

## Active files and next actions

- **SDK ownership:** BMT R2 is ACTIVE through2026-10-23T14:57:06.796537UTC.
  Execution plan5f7b1129/root grant75845b83; original persistent root118824,
  managed thread19, terminal session44517. Controls-r2/activation-r2/actual-r2
  own this fresh window; do not restart it or edit frozen BMT source/pins/index.
  Admission8.73GiBphysical/58.90GiBcurrentcommit passed; preflight slot returned
  before per-phase leases. Five normal incremental Full targets and197cases/155
  methods are requested, not yet qualified. No native/GUI/corpus/restore work.
  R1 portable/Tests build proofs remain historical after the three source changes;
  original watchdog failure and separate actual retirement reconciliation remain.
- **NMT:** current main `b60d5190` is documentation over qualified runtime
  `5718b657` / exact Shared `4d4f00b4`. Four retained Video messages are localized;
  portable/Windows Full313/293warnings, zero errors and changed-hunk findings.
  README, four inherited staged deletions and unrelated changes are preserved.
  Fresh R5 actual mono centered pixels, independent native halfseek and selected
  paused navigation return pass; two PNGs286228bytes. All owners/lease/HOLD returned.
  Stereo/listening, other routes and wider acceptance remain open.
- **OTV:** ten source/test retirement adaptations and exact Shared `22a374b7`
  passed four Full targets and 142 distinct cases/95methods by composed results:
  141 retained passing cases plus two corrected method variants, one overlap.
  The original fixture failure and refused unstarted successor remain. Runtime/pin
  checkpoint `1ee5d012` is committed; README and inherited work remain unchanged.
  Doc-only handoff `2c34a4e7` records the applicable common routes and remaining
  adapter/fidelity/acceptance limits.
  Actual mono centered waveform, independent native halfseek and Assets deselection
  navigation pass. R3 native picker replacement/defaultchecks and actual stereo
  visible centering/approximate-half state now pass; two PNGs256233bytes total.
  The R3 transient Position peer query prevented its structured numeric stereo row
  and old-source exclusive-read witness. Both incomplete raw results remain; all
  normal owners/lease/HOLD and persistent hosts returned. No immediate visual retry.
- **Shared:** authored anisotropy/export/cache identity is committed as
  `4821b836a68d686455f34cc1e48e5a06d060213f`:192distinct managed cases/56methods
  compose R1/R2 evidence;279total executions include repeats. The HLSL-only R3
  repaired strict runtime compilation and rebuilt three affected producers only;
  no tests repeated. Native36checks pass and two64pxPNGs match byte-for-byte.
  All owners/readers/leases/HOLD returned normally. Original failure, raw warning
  debt and broader material/world/performance/export-appearance limits remain.
- **Bethesda:** the owner reports its external session stopped for usage. Main
  checkout/index/README/controller/outputs are preserved; exact clean working
  Shared4821 is selected over recordedbab1. Four runtime groups are source-reviewed:
  LAND36files including the five dump-preservation repairs, disc11, NIF4 and export8.
  R1 portable1086/0 and Tests1991/0 builds/PDB checks passed before its window failed;
  these are historical source-specific build proofs, with zero focused tests run.
  Root has since removed the actual NIF nested-conditional diagnostic and applied
  the reviewed two-file ASF metadata adapter with two new regressions. The fresh
  scope is197cases/155methods, including eight ASF cases. Source/asset/control
  review passed; the fresh45minute R2 batch is now active through14:57:06UTC.
  No current consumer qualification or application commit is claimed. Fixed two-slot pool and1physical/4current-commit
  floors remain unchanged. Existing successful dependency work will be retained.
- **Desktop:** the owner window through October23 10:00CDT and persistent away
  authorization remain valid unless revoked. Re-admit a bounded exclusive GUI
  window for the next meaningful batch; the current NMTmono window returned
  normally in20seconds without any build.
- **Report:** prepared evidence and per-item feedback remain preserved; service
  restart is the one pending approval action described below. Continue other work.

## Historical scheduling receipts (superseded by the current matrix)

Canonical Shared 55aa9d7e2b1f9fe9996d15f410e719a2fe53bb26 commits only the nine
range/ASF API, test, cost and qualification paths. All 118 cases / 47 methods
passed; R2 Full Media 206 warnings / 0 errors and Tests 291/0 have zero affected
findings and matching source/PDB/deployed products. Historical R1 S4136 and R2
report-option failures remain recorded. R3 corrected only the test report option
and closed normally in 6.6 seconds; no repeated successful build. That slot was
RETURNED. BMT keeps its checkout/pin and adopts ASF metadata at a later cycle.

NMT runtime 5725b5c76bd97b1d03b58929454fee0b4ab8c637 is retained by GUI-observation docs checkpoint5f00b44a,
with recorded/clean Shared 55aa9d7e. NMT owns legacy RIFF admission; Shared owns
bounded decoding, seeking, timestamps and retirement. GUI route tracing caught
and repaired the PCM staging predicate so both playback and waveform requests
reach original encoded inputs. CLI conversion and fallback order stay unchanged.

All applicable compilation and portable integration gates PASSED: Runtime Full
313 warnings /0 errors (R2), Tests Full644/0 and50 ordinary cases /29 methods plus
one explicit original CarBrakeSqueal PCM oracle (R3), Windows Full496/0 (R4).
Changed-source findings are zero; source/PDB, all six portable producer pairs and
the executed payload match. All30,592 mono44100 frames match the independent PCM
hash, with exact timestamps, EOF/replay and unchanged original input. R3 normal
closure362.2seconds; R4 normal closure686.9seconds at21:50:16 UTC, exit0, no
timeout/kill/cleanup failure. Successful portable/Test gates were not repeated.
Historical failed attempts remain recorded in the source-bound result.

SDK/native boundary RETURNED at17:24CDT, October22. NMT owned PID120076 closed
normally at22:23:52UTC, exit0, no timeout/kill; WinApp workflow yielded. The external
Bethesda watcher is now persistent and watches both foundation row and section.
The relay watcher PID63716 was alive at the last check. BMT may resume cycle29.
No further desktop use after the owner window closes17:30CDT; next recorded owner
window is Friday03:00-10:00CDT, subject to current coordination.

Actual runtime5725b5c7 GUI listed/selected original CarBrakeSqueal.pcm, rendered a
one-channel waveform, enabled transport, changed Play to Pause then returned to
Play after the0.694second clip, and accepted Stop. Initial forward-slash picker
input was rejected; owner completed selection with the Windows backslash path.
Original hash is unchanged. No listening, backend selection, synchronized seeking,
pause/resume or full application acceptance is established by this check.

OWNER LAYOUT FEEDBACK OPEN: the old track/thumb sit above the waveform. The
isolated canonical Shared4d4f00b4 change removes the forced96pixel Slider template
height and centers the stock slider in the same Grid. Shared WinUI Full passed
539warnings/0errors,248source documents bound,0changed-constructor findings.
Four unchanged NativeAudioWaveform warnings remain existing quality debt; the
first reporting helper incorrectly rejected those whole-file findings. Its
failure is retained and scoped qualification used the already successful compiler
and PDB job without repeating it. Record: TestOutput/waveform-seek-center-20261022/
shared-r1/qualification-scoped.json. No native/visual acceptance is implied.

Waveform consumer integration is now committed as NMTcb95e97f4849d969a1ef2c4bfab7ac5b8df1a717
at exact recorded/clean Shared4d4f00b424c1f79152168516f29eab363f6f5585. The
application-only R2 Full build passed293warnings/0errors and closed normally in
650.2seconds, exit0/no timeout/cleanup failure. Seven required source occurrences,
two current PE/PDB producers and the deployed WinUI DLL match; all16retained
PE/PDB hashes from8dependencies remain unchanged. No dependency recompilation or
portable test was repeated. Actual result and limits:
../NeversoftMultitool/docs/validation/waveform-seek-center-20261022.json.

R1 remains FAILED: it rebuilt the dependencies, then its1050second command cap
stopped the application compile at23:06:40UTC. The later app-only job consumed
those8source-bound dependencies (2316physical documents) without rebuilding them.
The historical timeout is not relabeled as a passing whole build. No complete
recursive build, whole-file diagnostic cleanup, platform publish or release is
established by this component qualification.

NMT PVR/BON qualification is PASSED and committed as
ee9e03bdc434195e19abed2276214769834cb6b2 on canonical main, exact Shared4d4f00b4.
All98ordinarycases/73methods pass,0failed/skipped, including23newcases/eightmethods.
Portable Full313warnings/0errors (5:01.17), Tests Full644/0 (4:24.23), zero affected
findings;1978application/1427test source documents and executed deployment match.
Actual PVR base overhead is24bytes; full authored mip overhead2472bytes, both
within4096fixed bytes in addition to required decoded arrays. No old-decoder
benchmark or total-process memory claim. All18retained PE/PDB hashes match;
source-identical Windows qualification is retained without repeating dependencies.
Sealed plan0ad36d79 closed normally at00:48:10Z October23; all five callers exited0,
outputs closed, no timeout/cleanup failure, test lease released. SDK window
RETURNED19:49CDT, October22; NMT source/runtime products remain qualified.

OTV NE metadata is now committed on canonical main19e489a2be5a1922275c284f4f41b156e66a6242,
retaining exact recorded/clean Shared5fe04772. Sealed planc9ff7a9c ran once after
fresh peer release00bb03bb and owner allocation, with maintained1GiB physical/
4GiB current commit headroom admission. It closed normally02:41:38UTC in230.3seconds.
Portable Full5warnings/0errors, audit5/0, Tests6/0 and Windows20/0; zero changed-source
findings. All99ordinarycases/62methods pass,0failed/skipped, including24newcases/
15methods. All14phase callers are terminal with closed output, no timeout/cleanup
failure; test lease released. Nine source/PDB producer bindings, required source
occurrences, actual test deployment and all10retained dependency files match.
No dependency rebuild, GUI/native/corpus job or repeated successful suite.
SDK window RETURNED promptly; no Foundation SDK/native/GUI job remains.

The nine-path OTV checkpoint preserves README, CLAUDE, three other inherited
documentation/script files, root license, locks and package versions. The original
1df9473 source-only packet, prepared75c4f815 plan and source hashes remain historical
evidence. The cost record appends the executed result without relabeling preparation.
Bounded metadata tests use an8GiB logical sparse fixture backed by288header bytes;
512/128byte read-budget assertions pass, not a universal memory/corpus measurement.
The actual CLI fixtures verify resource/segment CSVs and deliberate zero-table/
truncated-header repairs. Later manifest/string/image steps still reopen/capture
the source: complete audit source ownership is the next implementation gap.
Qualification: ../OTWINRe/docs/validation/ne-audit-metadata-qualification-20261022.json.
Broader GUI, real corpus, platform publish, diagnostic, licensing and release
acceptance remain open. No BMT checkout, pin or controller changed.

Actual waveform layout acceptance is still OPEN: no GUI/native process launched
in either SDK batch. The old capture remains rejected. The next recorded owner
window is Friday03:00-10:00CDT; fresh mono/multichannel centered track/thumb images,
keyboard/touch/theme/DPI and source/seek behavior must be reviewed there.

BON and PVR are committed in the seven-path ee9e03bd checkpoint. BON ReadHeader
keeps counts unsigned until they fit signed table capacity and the source extent
(minimum31bytes/material forv1,15forv3/v4). All17new cases pass, including minimum
records, empty archives, trailing bytes, borrowing and failure before output.
Impossible counts deliberately fail with InvalidDataException before allocation;
this is a malformed-input repair, with valid grammar/output policy preserved.

PVR uses eight-byte stack scratch for base VQ and one flat authored-mip codebook.
All six new cases pass, covering measured allocation budgets, literal palette
order at entry255, mip/prefix/cursor continuity and truncated-index failures.
Required decoded arrays and PNG workspace remain. Component cost records retain
original source-only preparation separately from the current executed result:
../NeversoftMultitool/docs/validation/pvr-bon-qualification-20261022.json.
No extra native capture, GUI acceptance or corpus coverage is implied.

The exact10-path commit excludes README and retains all four preexisting staged
deletions. Canonical Shared docs-only a57ebad9 follows API55aa; consumer pin is
the qualified functional commit. No canonical dirty DLL was copied or peer pin
automatically changed. The one owner-review page retains feedback and closed cards:
http://127.0.0.1:8768/#sample-nmt-xbox-shared-cli-20261022 . That sample remains
CLI evidence; the provider oracle and scoped GUI observations are separate. Owner seekbar feedback stays open.
D1 rendering, advanced fidelity, broader acceptance and release remain open.

OTV original-input lifetime is committed on canonical main
6f04b403a322edc2f552bd4ce08d1c6034bf0356 with exact clean Shared5fe04772.
One admitted original feeds existing bounded metadata and compact capture; it
closes before manifest/strings/numeric/named image exports borrow the capture.
Original read errors survive simultaneous close failures, and multiple failed
owners use existing ordered MediaInputOwner retries. Existing sibling palettes
and pre-capture section rows remain. No whole-executable buffer or new framework.

All160ordinarycases/103methods pass, including29newcases/16methods,0failed/skipped.
Actual saved CSV and numeric67x25/named300x177 PNG readback retains original exact
German/English palettes after pathname replacement/deletion. These are authored
fixtures, not new game renders or GUI evidence. Four normal Full targets qualify:
R2 portable/audit5warnings/0errors each retained without repeat; corrected R3
Tests6/0 and Windows20/0, zero changed-source findings. Nine source/PDB bindings,
executed deployment,10retained dependency files and4current producer files match.
R1/R2 analyzer stops remain historical. All18attempt callers are terminal with
closed outputs,0timeouts/cleanupfailures, and the test lease is released.

The fresh22:32CDT peer release was acknowledged; R3 sealed579945466f4f7d3830d1da5ae80e867e7fa75613b166b2a2fe221b51cd8e74e5
closed03:39:31UTC within the original03:48:13 deadline. SDK RETURNED22:39CDT;
Bethesda may resume cycle29 subject to its own admission. No Foundation SDK,
native, GUI or corpus job is running/queued. Ten scoped files are committed;
README/CLAUDE/three other inherited files, locks, pins and all BMT work survive.
Next: finish/review bounded controls for the D1 view/admission candidate below;
fresh SDK/native boundaries must be coordinated. Desktop remains closed
until the recorded Friday03:00-10:00CDT window and current coordination. All six
milestones/TB1-TB6 and wider fidelity/GUI/platform/quality/release gates remain.

D1 is committed as0040d1235c0c6ce395e35dfaac2604afdd1cc4f6 (48scoped paths).
It now has one coherent canonical implementation checkpoint: all36original delivery
paths plus3native coexistence repairs, including the exact four released catalog
edits. Ordinary/material color and data bindings expose the correct declared
mip domain through their SRVs, including unauthored prepared image/sampler pairs.
Optional display chains fit both actual byte footprints and descriptor capacity;
a fitting declared graph is retained. Source pixels, sampler filters/wraps,
UVs, budgets, defaults, production material admission and native owners are unchanged.
The new diagnostic fixture declares Lambert for its occlusion role, preserving the
production refusal of lighting inputs on unlit surfaces.

Current Core/portableTests/renderer/correctedGallery Full builds pass with
187/57/107/288warnings and0errors. All91ordinarycases/37methods pass,13new/sixmethods.
Core's compiled en-US resource equals source74bd35a9. Source/PDB bindings verify
928/152/148/166physical documents respectively (Core365,renderer3,Gallery12virtual).
One exact-unit-alpha S1244 and one fixture-only first-Dispose S3877 remain intentional,
source-bound findings. These are not suppressions or whole-repository debt clearance.
Only corrected Gallery was rebuilt after its actual fixture-admission failure;
successful Core/renderer/portable builds and91tests were retained without repetition.

Actual native R8 worker passes all1173checks,0failures,1176trace rows and returns
35PNGs totaling7813bytes. The new eight-panel witness uses and retires its own live
capture owner before the unchanged52-call helper. Eight exact rawRGBA panel values
and point255/stock188/linear225 were independently read back. Original pixels,
tolerances,120second source token and900second outer ceiling stay unchanged.
Million-texture and anisotropy cases remain skipped. Native/trace/process/log
owners and the live outer lease retired normally, without a kill.

Raw outer/supervisor remain REJECTED: the outer still expected34PNGs after the
sealed plan correctly declared35. The successful worker and all returned files,
trace, loaded/current2364source/374product seals and eleven pixels were independently
reconciled without rerendering. The rejected wrappers are preserved as a reporting
defect. Earlier R7 invalid-unlit fixture rejection and incomplete R1 are historical,
not passes. Current scoped evidence is docs/validation/d1-windows-native-qualification-20261023.json.

SDK/GPU RETURNED03:28CDT, October23. Only Foundation's exact matching temporary
cycle30 boundary HOLD was removed; no running peer process was stopped and no peer
source/pin/output changed. No Foundation SDK/native/GUI/corpus job remains queued.
Next: original presenter/host/Gallery UI, broader constrained-growth/fault/multisample
coverage and deliberate consumer adoption. Advanced animation/export fidelity,
all-platform publishes, licensing and wider M6/release remain open. No complete
cross-application milestone is claimed. Historical receipts and the retained AWE
suffix below keep their original source/failures; they are not competing current plans.

The local review update is PREPARED but not served yet. Its new mip-view feedback
item and125sample aliases preserve all88saved feedback events and the approvedR6
item. The obsoleteR5failure is history-only. Existing review-serverPID88264 now
returns409because its catalog changed. Automatic approval review rejected stopping
that exact Foundation server with "blocked by policy" (no further reason). The
service has no reload endpoint. Explicit restart consent was requested in this
thread and remains pending; do not retry stopping it or replace it with another
client/server as a workaround. Native files/qualification are directly reviewable;
this is a report-service activation gap, not a source/native qualification failure.

## Historical evidence summaries

- [Current D1 Windows/native qualification](docs/validation/d1-windows-native-qualification-20261023.json):
  coherent source packet; current four builds/91cases plus1173native checks/35tinyPNGs.
  Raw wrapper-count rejection, independent reconciliation and remaining gates are explicit.

- [D1 current Core and portable qualification](docs/validation/d1-core-portable-qualification-20261023.json):
  both Full builds, compiled catalog/source equality and91cases/37methods pass.
  No successful build repeated; one exact-unit-alpha S1244 is reviewed, not suppressed.
  The subsequent Windows/native result is above; presenter/consumer/GUI and release stay open.

- [D1 catalog/control preparation](docs/validation/d1-catalog-controls-preparation-20261022.json):
  exact approved four-key edit; bounded Core/portable callers parse and refuse
  unarmed execution at preparation time. Current Core/91tests qualify above;
  current renderer/Gallery/native component evidence is above; wider integration remains open.

- [D1 descriptor-budget source review](docs/complexity/d1-descriptor-budget-admission-20261022.json):
  joint descriptor/byte admission, portable alias charges and13new cases are
  implemented but UNBUILT/UNEXECUTED. No new native/render or consumer acceptance.

- [Managed project declaration graph](docs/validation/project-dependency-graph-20261022.json):
  83source-hashed projects and113literal edges across canonical Shared/AWE/NMT/
  BMT/OTV plus reachable pinned copies. Six tool tests and independent XML counts
  pass. DOT/JSON source artifacts total123658bytes. This is a declaration map;
  framework/import evaluation, callable graphs and broader quality remain open.

- [OTV audit input-lifetime qualification](../OTWINRe/docs/validation/ne-audit-source-lifetime-qualification-20261022.json):
  committed6f04b40, all160cases/103methods pass; four Full targets, zero affected
  findings, nine source bindings, actual saved CSV/PNG oracles and ordered cleanup.
  No GUI, real-game corpus, platform or release acceptance is implied.

- [OTV NE audit metadata qualification](../OTWINRe/docs/validation/ne-audit-metadata-qualification-20261022.json):
  committed19e489a, all99cases/62methods pass; four Full builds, zero affected
  diagnostics, source/PDB/deployment and retained dependency bindings. No GUI or
  complete audit lifetime/release acceptance is implied.

- [Win2D source-license scope](docs/validation/win2d-source-license-scope-20261022.json):
  publisher changelog and MIT source text captured by immutable blob identity.
  Exact binary package declaration/applicability and distribution remain open;
  no package/source/pin or notice change and no application release gate cleared.

- [Foundation worktree retirement](docs/validation/owned-worktree-retirement-20261022.json):
  ten merged source copies removed; branch history retained, current state and
  evidence untouched.66to56registered worktrees; logical bytes are not a physical
  disk-space measurement. Remaining peer/evidence trees need separate review.

- [OTV canonical main reconciliation](../OTWINRe/docs/validation/canonical-main-reconciliation-20261022.json):
  local main fast-forward and same-tree switch, all33input and10product hashes
  preserved; no rebase, reset, public push or expanded acceptance claim.
- [OTV owned-code license checkpoint](../OTWINRe/docs/validation/owned-license-checkpoint-20261022.json):
  original project0BSD policy committed; third-party notices and inherited files
  unchanged, distribution/source-inventory review still open.

- [NMT owned-code license checkpoint](../NeversoftMultitool/docs/validation/owned-license-checkpoint-20261022.json):
  committedd998b3ac; root0BSD and owned helper notices agree, Python AST unchanged,
  Blender GPL/vendor licenses preserved. This does not clear distribution gates.

- [NMT PVR/BON qualified component](../NeversoftMultitool/docs/validation/pvr-bon-qualification-20261022.json):
  committedee9e03bd; all98cases/73methods pass, fresh portable/Tests Full and
  source/deployment binding, measured24/2472byte PVR overhead. Source-identical
  Windows build retained; no GUI/corpus/platform/release acceptance implied.

- [OTV NE audit source review](../OTWINRe/docs/complexity/ne-audit-metadata-20261022.json):
 7production/test source hashes and24newcases/15methods are prepared only; no
 compilation, execution, measured budget, GUI or consumer acceptance is claimed.
 Source scope is ../OTWINRe/TestOutput/ne-audit-metadata-20261022/source-scope.json
 (SHAfac5938fefd880b13ca99c4a0b54d78f41b61a1a7a7726a364a7f4ffd5d86c39).

- [Publisher license-source follow-up](docs/validation/dependency-license-source-followup-20261022.json):
  committed673911d4; one exact release-source license identified, two current SDK
  URL references captured, Win2D binary terms and application distribution open.

- [Committed waveform centering adoption](../NeversoftMultitool/docs/validation/waveform-seek-center-20261022.json):
  Shared4d4f00b4/NMTcb95e97f; Full library539/0 and app-only293/0 with scoped
  source/PDB/deployment checks. R1 timeout remains failed; fresh pixels remain open.

- [Actual NMT audio GUI observations and owner layout rejection](../NeversoftMultitool/docs/validation/xbox-range-playback-gui-20261022.json):
  [Actual waveform capture](../NeversoftMultitool/TestOutput/xbox-range-playback-20261022/gui-r1/01-selected.png).
  One-file runtime5725/exact55aa, waveform/Play transition and normal close observed.
  The seek track is above the waveform; centered overlay is NOT accepted or adopted.

- [NMT streaming Xbox playback qualification](../NeversoftMultitool/docs/validation/xbox-range-playback-20261022.json):
  Committed5725b5c7 / exact55aa9d7e;50 ordinary plus one original-input oracle pass,
  portable/Tests/Windows Full313/644/496warnings,0errors,zero changed-source findings.
  Scoped GUI waveform/Play/Stop observations are recorded separately; centered alignment, seeking/listening and broader acceptance remain open.

- [Console-kernel qualification](docs/validation/shared-console-kernels-20261022.json):
  Media Full 206/0 retained from R2; fresh Tests Full 291/0 in R3; 122 pass, 0 fail/skip.
  Normal 123.9-second closure, output closed, lease released. R1/R2 quality failures
  remain historical. 54 new Shared cases plus 68 ordinary-WAVE regressions qualify
  this API scope, not applications.
- [Windows fallback qualification](docs/validation/native-operational-fallback-20261022.json):
  R6 passes 71/20 with source binding and normal 175.6-second closure. Actual R5
  WinUI compilation retained without repeat; original recorder failure unchanged.
- [NMT common-pass qualification](../NeversoftMultitool/docs/validation/deck-jamdat-physical-audio-qualification-20261022.json):
  481/235 aggregate above, normal process/log/lease closure. Previous timed-out
  runtime diagnostics remain historical; do not repeat them as reassurance.
- [Actual AWE BFBB native frame](TestOutput/awe-registered-portrait-aliases-20261021/review-native/outputs-r4/viewer-left.png):
  512x512, 31,544 bytes, SHA 08a338d9. Root inspected face/front; all owners and
  lease retired. Owner approved this default view. Static base/rest evidence;
  no animation, export, equipped appearance or GUI/cache claim.
- [Actual NMT THPS3 GBA deck frame](TestOutput/nmt-deck-native-20261021/outputs/image/thps3-rider-rest-thumbnail.png):
  384x384, 31,363 bytes, SHA 8e2c7a79, 243 triangles / 14 materials / one image.
  Red deck and white wheels are visible. This is Game Boy Advance; the owner
  withdrew the LOD concern after platform clarification. No LOD follow-up remains.
- NMT [committed console adoption qualification](../NeversoftMultitool/docs/validation/shared-console-kernel-adoption-20261022.json)
  189e0abd and current costbb3a772c bind eight exact adapter/test sources and
  Sharedbab1. Tests644/0,212pass/120methods and Windows496/0 pass with no
  affected findings. Retained six portable PE/PDBproducts c07ea806 were not
  rebuilt. Original source-adoption25ab3c4d and test-only repair addenda remain
  historical inputs; failed R1 is unchanged, not relabeled as a pass.
- [Actual Xbox CLI audio receipt](../NeversoftMultitool/TestOutput/xbox-audio-owner-review-20261022/audio-result.json):
  WAV6fc25997,61,228bytes; PCM1dc19d8d matches independent storedreference.
  Original source unchanged, ordinary CLIexit0/leaseclosed; no listening or GUI claim.
- DMP [apply receipt](../BethesdaMultitool/TestOutput/bmt-dmp-terminal-status-apply-20261022/apply-receipt.json)
  and [callable-cost addendum](../BethesdaMultitool/docs/complexity/dmp-terminal-status-20261022.json).
  No DMP test execution or converter interaction claimed yet.

The [local owner-review page](http://127.0.0.1:8768/) retains 81 items:
48 requirements, 33 sample cards and 123 aliases. 26 completed sample reviews hide
by default; seven active cards remain, with history available. All 37 feedback events
and existing media remain. The new mono Xbox CLI card references its original WAV directly; all80prior
items/answers and120oldaliases are preserved. No forced browser reload, media
copy or feedback write. HTTP200 returns exact61,228-byte WAV6fc25997 and
byte-range delivery returns206; listening acceptance remains the owner's review.

Retained previous AWE checkpoint: `9af9052d` at exact Shared `961d172d` preserves measured +Z facing through retained composition identity and versions the thumbnail recipe as positive-z-v3. Runtime Full11/0, Tests23/0, Windows42/0 and all52cases/22methods pass, including the actual original-file/atlas/final-world fixture; four integration files/six occurrences bind with0ownedfindings. Two actual cold production512-square thumbnails now show the face toward screen-right, including outfit4; no manual camera/cache/window, normal exits and complete native/source/lease retirement. Native pixels are qualified separately from GUI/gallery/cache/default-viewer acceptance. [Current explanation](../AweMultitool/docs/bfbb-positive-front-20261021.md). NMT J2ME/JAMDAT ownership is committed `cea2b42a` / source46230bb6 / exacte98f885c: Full313/644/293 warnings,zero errors;94ordinary cases/53methods pass,24new/14 plus one explicit corpus NotRun. Original312status rows/staging/README stay preserved; one exact S1215 test exception and JAMDAT64MiB buffering remain. Shared winning-cut operand diagnostics are committed `ce35eb01`: current14/11 all pass with9source files/9PDB occurrences and four pairs; Full187/206/324/291 warnings/zero errors. The required S2 integration Core rebuild now passes187/0 with a complete log and clears the four unchanged operand runtime files;925physical/365generated PDB documents bind. The original partial log and14/11 result remain historical. No new reader query; Reporter still declines0.0005241229 versus0.0005. D1 now follows the merged S2 notes; the resource catalog remains peer-owned.

D1 portable test startup remains unresolved. Source review confirms the generated entry point selects ordinary xUnit console with `@@`; earlier `-automated` help attempts selected a separate reporting mode and did not establish ordinary CLI startup. Only the pending, unexecuted launcher was corrected. This does not explain the original MTP timeout or qualify the six-file candidate. Next diagnostic is one externally bounded20second `@@ -?` invocation with current payload binding, arguments/environment and complete process/log/lease retirement, after the game/peer window clears. [Source review](TestOutput/d1-component-sampler-fix-20261021/console-entry-source-review-20261021.json).

D1 distance-filtering integration remains an uncommitted canonical candidate. S2 merged at `994fc31d`; Shared has since advanced to the qualified admission-tool checkpoint `f726ca8d`. All four released overlaps are integrated: 35 of 36 delivery paths plus three native coexistence repairs. Only the peer-owned English catalog and four requested strings remain pending. The world presenter adopts distant filtering through a separate side-panel toggle and publishes completed current-scene limitations through Notes. Its pre-core admission-failure path clears stale notes/background readiness before reporting failure. Generic preparation stays Declared; trilinear filtering is N=1 and anisotropy is unimplemented.

Retained Full Core/WinUI/renderer/Gallery builds pass 187/107/107/291 warnings and zero errors at their recorded integration sources. Actual PE/PDB correspondence binds 925+365, 248+59, 143+3 and 166+12 physical+generated documents; ten runtime dependency copies match. Gallery R1 compiled 310/0 but exposed 20 new probe findings; two probe-only files fix 19, retaining one exact synchronous-disposal test exception beside the two unchanged sampler exceptions. No actionable changed-line finding remained in that qualification. The retained 140 cases / 62 methods were not repeated. Six presenter/host warning-lifecycle assertions are compiled but unexecuted. These results do not qualify the newer component-sampler candidate below.

Native R5 invoked the exact existing sampling helper once and failed at `component-minification-point`: 397 passed checks and two failures, including the enclosing wrapper, across 399 checks / 400 trace rows and 16 actual PNGs. The custom pixel was 225 rather than required 255; the stock filtered pixel was the expected 188. Later linear-control, background-growth and native-retirement cases were not reached. The task is terminal, its trace disposed, processes absent, logs settled and outer lease released without a kill; full native acceptance and native-owner retirement remain unproved. The original 52-call / 34-PNG itinerary, UVs, pixel expectations and limits remain unchanged. Three failed-attempt images remain historical in the local review page; its current counts and 35-event feedback preservation are recorded above. Its overview metadata refresh is separate from implementation qualification.

The four-file R6 component-sampler correction has native helper evidence below; its managed cohort remains unaccepted. Its component views retain a one-level SRV and source filters/wraps while allowing an unbounded sampler MaxLOD; preflight and creation use the same complete descriptor. The corrected Gallery totals are 26 / 38 / 38. Fresh renderer Full 107/0, portable Tests Full 57/0 and Gallery Full 291/0 pass. Gallery elapsed 38:08.80; target timing records two C# calls totaling 948.260 seconds and XAML precompile 732.954 seconds. Three current PE/PDB bindings and 16 deployed DLL/PDB copies pass. Ordinary Declared mixed nonmip bindings still need per-binding level-zero views; no global unclamp, fixture weakening or tolerance change occurred.

The focused 66-case / 23-method managed run timed out at 180 seconds with no XML, so no individual passing or failing case count is inferred. Both bounded help paths also timed out; the blocked frame remains unlocalized. The managed run and console help closed processes/streams/leases; the first apphost help required a later absence check, with normal lease release unproved. Native R6 at plan 8e0d4ad7 now passes the exact helper: 1,157 checks / zero failures / 1,160 trace rows, 34 PNGs totaling 7,615 bytes, and normal native/source/lease retirement without a kill. Independent pixel readback confirms point 225→255, stock 188 unchanged, and the linear control still 225. Million-texture and anisotropy cases remain explicitly skipped. The missing managed result, ordinary Declared mixed nonmip view repair, original GUI and whole-D1/consumer acceptance remain open. The retained 140/62 result is unchanged. The independent memory-admission repair at f726ca8d retains its 28 passing tests and live K32 observation. Presenter/host/Gallery interaction, consumer adoption/pins, native growth/fault/1x4x, platforms and release remain open. [Integration scope](docs/d1-canonical-integration-20261021.md), [frozen R6 follow-up](docs/validation/d1-native-component-followup-20261021.json).

Shared authored-delegate source `62d599e8` now has its original 21-case / 14-method cohort qualified alongside the separately corrected single-target evaluation tests at `0ee07c5d`. Runtime Full 16/0 and current Tests Full 2/0 have zero changed-line findings; actual runtime/test source correspondence binds. Only the new fixture changed between the accepted original21 R1 payload and new3 R3 payload; the other 18 test documents and runtime are unchanged. Prior 180/360-second watchdog attempts and both fixture failures remain historical; no repeated original-cohort run was needed. Existing S4036/S3358 warnings remain open. Repository-wide graphs and whole-program M6 are still unfinished. [Current qualification](docs/devtools-single-target-evaluation-20261021.md), [historical delegate evidence](docs/validation/devtools-delegate-types-20261020.json).

The October 20 local package capture retains 49 working locks / 104 versions: 79 expressions, 21 license-file declarations and four legacy URLs. Local-text classification is now committed at Shared `20e91061`: all 25 nuspec / 21 license hashes match that historical capture, and the 21 files form nine distinct texts. Four package versions support MIT/BSD identifiers, 17 have custom or conditional terms, and four legacy-URL declarations remain unresolved. Source ownership, actual publish contents, incorporated terms and distribution clearance remain open. No SDK, network, package or pin mutation occurred. [Historical capture](docs/validation/dependency-license-declarations-20261020.json), [current local classification](docs/validation/dependency-license-local-classification-20261021.json), [scope](docs/dependency-licenses.md).

NMT startup repair is committed as `e3a6901f`, after palette/cue implementation `e90c444c` and metadata `64b727e0`, at exact Shared `e98f885c`. Shared palette expansion and selected VAB/KAT source previews pass 80 cases / 42 methods; five exact compatibility-overload test exceptions remain explicit. An actual GUI launch exposed an independent Models caption defect. The one-line `Button.ContentProperty` repair passes Windows Full with 293 warnings / 0 errors, no changed-line findings, and 11 source documents / 22 occurrences. Actual native PID 71960 opened the original two-file DSP folder, displayed a waveform, exercised transport/visual seeking and reset on navigation, then closed normally with exit 0 and its lease released. Three actual screenshots are retained. Precise timing, provider selection, listening and complete application acceptance remain open. [Startup and native evidence](../NeversoftMultitool/docs/mesh-localization-startup-20261020.md).

NMT PSS retirement is committed as `99943854`, exact Shared `e98f885c`. The wrapper now uses existing `MediaInputOwner` instead of invoking child cleanup before publishing its private task. Reentrant/concurrent callers join one attempt; failed or canceled cleanup can retry while reads remain closed, and successful cleanup is not repeated. All 19 focused cases / 12 methods pass; retained portable runtime Full 313/0, final Tests Full 643/0 and Windows Full293/0 have zero affected findings. Five portable documents / seven occurrences and two Windows documents / four occurrences bind. Original two analyzer-rejected test compilations remain historical. Actual PSS playback/fidelity and broader acceptance remain open. [Evidence](../NeversoftMultitool/docs/pss-decoder-retirement-20261020.md).

NMT STR/VID1 admission ownership is committed as `030ee670`, with evidence `264d2749` / exact Shared `e98f885c`. Failed cleanup now retains the original STR cursor or VID1 pre-decoder file/range owner through the existing generic Shared contract, preserving original errors and ordered retry. Codec math, options, audio and queue ordering are unchanged. Runtime Full 313/0 and corrected Tests Full 643/0 have zero affected findings; all 40 cases / 26 methods pass with 0 failures/skips and normal process/lease closure. Actual seven-document/nine-occurrence correspondence binds the tested products. The first 35/5 fixture-path failure remains historical; only three fixture path expressions/M6 were repaired, without rebuilding the runtime. Windows rebuild is deferred to the next consolidated NMT GUI batch; native/fidelity/platform/release gates remain open. The next application step is Bethesda ownership coordination. [Evidence](../NeversoftMultitool/docs/provider-admission-retirement-20261020.md).

NMT GAX batch extraction is committed as `7ab151ad` with evidence `4f2eda40`, exact Shared `e98f885c`. Whole-catalog conversion and both GAX CLI commands now use existing Shared `SequentialOperation`; format conversion, borrowed ROM ownership, output order/names/rates, partial success and before/between/final-cue cancellation accounting are preserved. All 19 cases / 12 methods pass in 2.528 seconds, including seven new cases / five methods and the unchanged independent real-title PCM references. Runtime Full 313/0, Tests Full 643/0 and Windows Full293/0 have zero affected findings. Actual portable7 documents13 occurrences and Windows6 documents12 occurrences bind. The four original source files had no inherited content edits. Whole-ROM preparation, per-cue engine costs, GUI, listening, published-binary/platform and release gates remain open. [Evidence](../NeversoftMultitool/docs/gax-batch-operation-20261020.md).

NMT N64 whole-catalog batching is committed as `7e4ca6a3`, with evidence `0d1cacca` / exact Shared `e98f885c`. Existing Shared sequential/recoverable operations preserve output aliases, pending/completed reports, WAV transactions, source/session ownership and the original six recoverable families. R2 runtime Full 313/0, Tests Full 643/0 and Windows Full293/0 have zero affected findings; all34cases/14methods pass0fail/skip in1.261s, with portable7documents/13occurrences and Windows6/12 bound. Qualified source/M6 raw bytes remain stable after checkpoint; R1 S1125 is preserved historical evidence. Native/listening/public-CLI/platform/release and whole-application gates remain open. [Evidence](../NeversoftMultitool/docs/n64-batch-operation-20261020.md).

NMT ROM and cue source streaming is committed as `4d9bea10b03b246868615e012f40fb35015237a4`, exact Shared `e98f885c`. The archived N64 route now reads one required random-access ROM array and retires its original cursor/snapshot before parsing; the mandatory duplicate span copy is removed. Byte-only/compressed fallbacks and parser/carver allocations remain outside this reduction. The joined qualification passes all116cases/75methods, including12newN64cases/9methods and29newSFXcases/9methods, with0fail/skip in2.516s. Retained runtime Full 313/0, corrected Tests Full 643/0 and Windows Full19041 293/0 have zero affected findings; portable27documents/41occurrences and Windows15/30 bind. Actual binaries were qualified against the frozen working snapshot at parent0d1cacca before this ordinary code checkpoint; embedded version metadata is not claimed rebuilt at4d9bea10. [Scope](../NeversoftMultitool/docs/n64-source-rom-input-20261020.md).

NMT SFX VAB/KAT cue export shares the same4d9bea10 qualification. One existing prepared bank capture, parsed sheet metadata and existing stream writers replace required encoded bank/sheet arrays; raw fallback uses the same capture once. Three duplicate GUI conversion helpers were removed, retaining the existing background job and source owner. Marked sheet-cleanup failures stop output and preserve the original error until enclosing cleanup finishes. The first test build compiled647/0 but failed four new test-style findings; that raw receipt remains unchanged. Test85944a9f and incremental M6916394b0 resolve those findings without altering the116/75 cohort. All owned SDK/test processes have exited; no workload remains queued. Native/listening/publicCLI/platform/published-binary/release and complete application acceptance remain open. Next: advance the common-workflow handoff toward Bethesda ownership coordination; batch the pending NMT Windows rebuild with its next GUI check. AWE facing v2 headless qualification has passed; native visual acceptance remains pending. [Scope](../NeversoftMultitool/docs/sfx-source-batch-20261020.md).

OTV metadata `1df9473`, qualified source `0bc801b6` / exact Shared `5fe04772`: MIDI/SF2 passes all 60 cases / 32 methods, Tests Full 6 warnings / 0 errors, Windows Full 21 warnings / 0 errors and 13 executable source occurrences. All original data/assertions remain; valid decoded banks still allocate. One actual public CLI conversion produced an 88,244-byte, 0.5-second stereo PCM16 WAV from an authored two-note MIDI and explicit SF2. Independent readback accepts the CLI-returned output hierarchy; the original helper failure from guessing a different path remains unchanged. No conversion rerun, listening or real-game MIDI claim. [Qualification](../OTWINRe/docs/midi-sf2-qualification-20261020.md), [sample inspection](TestOutput/otv-midi-audible-20261020/sample-inspection.json). GUI/platform/release gates remain open.

AWE BFBB display-facing checkpoint `bf9246a9aaa4c314e6ed00d5842f4843363ed1b1` / exact Shared `961d172d` contains12 committed paths (11 source/test plus scoped M6:42 callables/27 callbacks). R3 input `ba9e4ace` retains R1 runtime Full11/0 unchanged; R3 Tests Full23/0 and Windows Full42/0 have zero affected findings. All46cases/20methods pass0fail/skip; portable12documents/18occurrences and Windows9/18 bind. R1 test quality rejected two S3358 findings; R2 ran30pass/16fail on the old reflection fixture; those attempts remain separate from R3 success. [Actual R3](TestOutput/awe-bfbb-display-facing-20261020/qualification-r3/case-result.json), [Windows](TestOutput/awe-bfbb-display-facing-20261020/qualification-r3/windows-build.log.json).

Actual AWE native70748/start639281411516247700 passes the original R7 all11 checks,0fail/0unreached in33.7965499s, then closes normally0/absent/leaseReleased/forcedfalse. Root inspected all three captures:01/02 show the composed-outfit viewer facing front/right, but02 SB thumbnail remains backward and03 base viewer remains backward. The facing fix is NOT complete despite the UIA pass. Earlier R6 7/1/3 and R3/R4/R5/Actual02 remain historical, without combined counts. Already-built physical and registered-reader witnesses preserve the original digest/basis/images: physical v1 admits the incorrect positive-Z facial front, while registered composition rejects v1 because the outer asset identity replaces its internal selection identity. Its negative-Z fallback matches the face-visible composed captures. The legacy-fields repair was never implemented and is withdrawn. A four-file v2 source candidate now uses the exact sample's negative-Z facial direction, retains internal composition authority after outer asset reidentification and versions qualified cache keys. V2 inputd2347827 now passes runtime Full11/0, Tests Full23/0 and Windows Full26100 42/0 with zero affected findings. Actual51cases/21methods allpass0fail/skip; portable12documents/18occurrences and Windows9/18 bind. Native proof remains unexecuted and visually unverified. The game has exited, but the Windows Computer Use native pipe is unavailable after reset/retry; no v2 app launch or input occurred. Four source files and M602900d83 stay frozen/uncommitted atbf9246/exact961d for the existing native HEAD/index guard. The readyfalse native draft now binds all four actual qualification/apphost hashes and retains the original11checks/3PNGcap. [V2 headless evidence](docs/validation/awe-bfbb-display-facing-v2-headless-20261020.json). Full visual, animation, conversion and application acceptance remain open. [Actual UI result](TestOutput/awe-bfbb-display-facing-20261020/qualification-r3/native/actual-01/result.json), [registered-reader witness](TestOutput/awe-bfbb-display-facing-20261020/registered-reader-witness-r2.json), [normal close](TestOutput/awe-bfbb-display-facing-20261020/qualification-r3/native/launch-01/launch-state.json), [earlier gallery history](docs/validation/awe-gallery-mode-copy-adoption-20261020.json).

Shared PCM decoder/partial-provider retirement qualifies at source3574c19d with retained runtime7fa35696:65cases/36methods pass0fail/skip, five executable documents/eight occurrences bind, and exactly11 source-bound test exceptions leave raw test quality=false/actionable0. Media Full206/0/13.62 s and tests Full291/0/33.16 s are retained. [Scope and evidence](docs/pcm-decoder-retirement-20261020.md).

Retained earlier DSP metadata is32e1a611, qualified sourcec30ef2c7 / exact Sharedf35c58a9, runtimec852. Portable R2 runtime Full 313/0 and R8 tests Full636/0 qualify167cases/81methods, with19documents/29occurrences and four exact test exceptions (raw test quality=false/actionable0). Windows Full293warnings/0errors/222.27 s and15documents/30occurrences pass with zero affected findings. One original fallwater API WAV is85,388bytes/1.935 s and matches the stored independent PCM oracle; this is not CLI, native playback or listening proof. [Scope](../NeversoftMultitool/docs/dsp-direct-playback-20261020.md), [qualification](../NeversoftMultitool/docs/validation/dsp-direct-playback-qualification-20261020.json).

The focused DSP native interactions above are now observed through installed `winapp ui`, despite the earlier Computer Use pipe failure. The old PowerShell UIA worker remains unexecuted. Historical portable DSP and API-WAV evidence stays tied to its recorded source; fine clock, fallback-provider, listening, source replacement and whole-application GUI acceptance remain open.

NMT mono streaming qualifies at source6b4410ed / exact7acd9f2d; the retained portable result is metadatae796e592. The earlier Windows classifier checkpoint026f2d50, adoption source17e13a0f / exact9368ca9e, is historical; current DSP source/pin and qualification are recorded above. Runtime Full 313/0/162.56 s and tests Full632/0/105.54 s have zero affected findings. All103cases/66methods pass0fail/skip (2.666 s);15 executable documents/22 occurrences bind actual producer/deployed/executed products. Prepared output retains encoded input/fixed cursor/checkpoint plus bounded stereo blocks; public arrays remain. Original123 was an arithmetic error; its minimum-count rejection and R2 missing passive hash dependency remain preserved. Binding-only repair required no rebuild/retest. [Result](../NeversoftMultitool/docs/validation/n64-bounded-mono-export-20261020.json).

Retained AWE component result (October 20): image-preview retirement qualifies at d767dfac / exact Shared 3f35ea72: 9 cases / 6 methods pass with 0 failures / 0 skips in 1.078 s; two documents / three source occurrences bind. All four component gates pass under one exact documented S5034 exception: one raw diagnostic, zero actionable diagnostics, one exception. R3 reuses the R1 runtime at b5e394bc and R2 tests at d767dfac; no rebuild or new PE/PDB pair. Raw failed R1/R2 test-quality receipts remain historical.
[AWE source-bound results](docs/validation/awe-image-retirement-qualification-20261020.json).

NMT N64 prepared output now streams both looped and loop-free stereo at source ec09b0a1 / qualified metadata7b931777 / exact Shared7acd9f2d. Media Full204/0/13.19 s and runtime Full 313/0/151.09 s pass with zero affected findings. The retained tests pass37/37 cases /24 methods in2.148 s, with9 NMT documents/16 occurrences plus consumer WaveExporter1 document/2 occurrences bound. No test rebuild occurred. Decoded mono, encoded/catalog storage and public array APIs remain; the prepared sampler-loop stereo array is removed. [Evidence](docs/validation/nmt-n64-sampler-loop-qualification-20261020.json).

Bitmap R6 now passes all 13 unchanged controlled native lifecycle observations at NMT 2c5e1c94 / exact 15d. Fresh seven-document / eight-occurrence binding passes; the probe-only Full build is 21 warnings / zero errors, with zero new findings. Native PID 61832 exits normally, with no timeout/forced termination, empty stderr, no cleanup failure and its lease released. Four inherited probe findings and the existing Bitmap application brace finding keep raw quality/overall acceptance false. R3/R4/R5 failures remain preserved. [Evidence](docs/validation/nmt-bitmap-retirement-native-20261020.json).

Shared sampler-loop block output at3d79c32f retains its43/28 writer qualification and two exact intentional test exceptions. NMT has now adopted the exact compatibility child7acd9f2d and passed its independent consumer integration above. Loop playback and broader fidelity remain open. [Writer evidence](docs/validation/pcm16-loop-block-qualification-20261020.json).

Shared gallery R6 at5b67d735 passes all77 unchanged native predicates, including six scroll-publication checks and Copy after gallery retirement. WinUI Full107/0/43.41 s has zero affected findings; the R5 Gallery host is retained without a rebuild. Two-file deployment and5-document/9-occurrence binding pass; native74992 exits normally0 with its process absent and lease released. R3/R4 quality failures and R5 native76/77 failure remain preserved. [Evidence](docs/validation/gallery-mode-copy-native-qualification-20261020.json). AWE retains exact961d; current bf9246a9 R3builds/binding and original R7native11/11 pass, while inspected SB thumbnail/base-viewer direction remains wrong. Earlier AWE R6 7/1/3 and other failed runs remain historical. Prior OTA, Xbox, SND and Audio results retain their original sources. Image expansion and broader cleanup/acceptance limits remain open. All owned jobs returned01:00UTC; no complete application/platform/release acceptance is claimed.

| Component | Implementation and integration | Acceptance and next action |
| --- | --- | --- |
| NMT J2ME/JAMDAT retained archive inputs | Code `cea2b42a`, source `46230bb6`, exact Shared `e98f885c`; original primary and numeric companion owners persist through listing/extraction and ordered retry. | All94/53 pass, including24new/14; one explicit corpus NotRun. Full313/644/293 warnings, zero errors; one exact S1215 test exception, no actionable owned finding; seven files/11 occurrences bind. All312 inherited rows/staging/README preserved. JAMDAT64MiB buffering and GUI/physical-sharing/corpus/platform/release remain open. [Evidence](../NeversoftMultitool/docs/validation/retained-mobile-archive-20261021.json). |
| D1 distance filtering and background admission | Uncommitted canonical 35/36 delivery paths + three native repairs after merged S2. Four released overlaps applied; only the catalog/four strings remain peer-held. Four-file component-sampler correction implemented; qualification in progress. No consumer pin change. | Retain 140/62 and Full integration 187/107/107/291 at their recorded sources. R5 failed after 397 passing checks/two failures and 16 PNGs; nearest custom pixel 225 versus required 255. Its outer lease/process closure passes, native retirement does not. Affected 66/23 cohort, current renderer/Gallery and unchanged 52-call/34-PNG itinerary remain to qualify; GUI/BMT/platform/release open. [Follow-up](docs/validation/d1-native-component-followup-20261021.json). |
| NMT N64 ordered reference batch | Code `7e4ca6a3`, evidence `0d1cacca`, exact Shared `e98f885c`; original alias/report/WAV/source policy and six recoverable families use existing Shared operations. | R2 all34/14 pass1.261s; runtime313/0, Tests643/0, Windows293/0, zero affected findings; portable7/13 and Windows6/12 bind. Source/M6 bytes stable; R1 S1125 remains historical. No whole-application, native/listening/CLI-process/platform/release completion. [Evidence](../NeversoftMultitool/docs/n64-batch-operation-20261020.md). |
| AWE BFBB source-qualified display facing | Committed `9af9052d` / exact `961d172d`; positive-z-v3 retains the original source/composition authority after outer-identity replacement. Negative-Z v2 is retracted; failed images and earlier receipts remain history. | Full runtime11/0, Tests23/0, Windows42/0 and52/22cases/methods pass,0ownedfindings; four files/six PDB occurrences bind. Actual cold production base/outfit4 thumbnails show the face toward screen-right, owners retired. GUI/gallery/cache/default-viewer, anatomy/idle/gaze and application/release remain open. [CPU](../AweMultitool/docs/validation/bfbb-positive-front-20261021.json), [native visual](../AweMultitool/docs/validation/bfbb-production-thumbnail-20261021.json). |
| NMT GAX ordered cue jobs | Code `7ab151ad`, evidence `4f2eda40`, exact Shared `e98f885c`; three caller loops delegate to existing Shared SequentialOperation with original cancellation/accounting and borrowed inputs. | All19/12 pass; runtime313/0, Tests643/0, Windows293/0 with zero affected findings; portable7/13 and Windows6/12 executable bindings. Whole-ROM preparation, native/published CLI and release acceptance remain open. [Evidence](../NeversoftMultitool/docs/gax-batch-operation-20261020.md). |
| Shared PCM decoder and partial-provider retirement | Source3574c19d, retained runtime7fa35696, reuses Core MediaInputOwner for ordered retry/progress; admission stays closed and generic partial file/cursor owners retire before input. | All65cases/36methods pass0fail/skip; five executable documents/eight occurrences bind. Media Full206/0/13.62 s and tests Full291/0/33.16 s retain exactly11 source-bound test exceptions: raw quality=false/actionable0. PcmStream sticky source failure remains unchanged. [Evidence](docs/pcm-decoder-retirement-20261020.md). |
| NMT direct DSP playback | Original qualified DSP source `c30ef2c7` is retained in current startup repair `e3a6901f` / exact Shared `e98f885c`. Bounded DSP cursor preserves the extensionless occurrence. | Original 167 cases / 81 methods and independent API WAV remain qualified at their source. Current Windows Full 293 warnings / 0 errors binds 11 documents / 22 occurrences. Actual native waveform, transport, visual seek and navigation reset are observed, with normal exit 0. Fine timing, provider route, listening and broader fidelity remain open. [Native evidence](../NeversoftMultitool/docs/mesh-localization-startup-20261020.md). |
| NMT palette and selected cue source adoption | Committed `e90c444c` / exact Shared `e98f885c` delegates indexed expansion to Shared and prepares selected VAB/KAT cues through bounded retained source snapshots. | All 80 cases / 42 methods pass; portable 14 documents / 23 occurrences and original Windows 10 documents / 20 occurrences bind. Five exact intentional compatibility-test exceptions remain explicit. GAX whole-ROM and cue batch buffering remain open. [Scope](../NeversoftMultitool/docs/palette-cue-source-adoption-20261020.md). |
| NMT SFX cue and VAB metadata input | Qualified source `cfa4b084`; exact Shared `15d3458e` unchanged. | Portable runtime/test builds, 88 cases and 9-document/11-occurrence binding pass. R11 controlled Audio9 now passes 9/9 with normal exit/cleanup; real decoding/listening and broader playback remain open. [Evidence](docs/nmt-sfx-streaming-qualification-20261020.md). |
| NMT prepared-SND bounded PCM | `a4f3884c` removes the full decoded PCM array from prepared-byte conversion through the existing bounded writer. Public decoder/source routes and exact Shared pin remain. | R2 test-only Full632/0 has zero component findings; 60/60 cases/30 methods and 5-document/6-occurrence binding pass. The warmed allocation assertion passes, without an exact allocation value or whole-process memory claim. Accepted R1 runtime Full315/0 is reused unchanged; original R1 test-quality failure stays historical. [Scope](../NeversoftMultitool/docs/snd-prepared-bounded-pcm-20261020.md). |
| NMT prepared-Xbox bounded PCM | Implementation `0e783c27`, executed source `794157b6`, exact Shared `15d3458e`; metadata checkpoint `fa67adf8`. Existing bounded writer, full-header validation/public Decode/input-array behavior remain. | Full runtime: 315 warnings / 0 errors in 153.98 s, tests: 632 warnings / 0 errors in 111.95 s, zero component findings;65 / 65 cases / 34 methods, 0 failures / 0 skips, in 2.396 s and7 documents / 9 source occurrences in binding pass all component gates. The source estimate of 149,504 bytes of live working buffers is not a measured process-memory bound. Native, corpus/platform and release gates remain open. [Evidence](docs/validation/nmt-xbox-pcm-qualification-20261020.json). |
| NMT OTA bounded synthesis | Compiled source `697368c6`, exact Shared `15d3458e`; results checkpoint `859f1c32`. Producer PCM buffer at most 64 KiB; input/timeline storage and public array-returning API remain. | Full runtime: 315 warnings / 0 errors in 157.85 s; Full tests: 632 warnings / 0 errors in 132.47 s; zero changed-source findings. All 25 cases / 17 methods pass with 0 failures / 0 skips in 1.680 s; two documents / three occurrences bind to actual payloads. Warmed calling-thread allocation passes below 512 KiB for a 2,540,204-byte WAV; exact allocation was not logged. Component gates pass; native, corpus and release gates remain open. [Evidence](docs/validation/nmt-ota-pcm-qualification-20261020.json). |
| NMT N64 bounded mono cursor | Source6b4410ed, metadatae796e592, exact7acd. Prepared publication removes both complete PCM arrays; encoded input/public array APIs remain. | Portable Full 313/0,test Full632/0,zero affected findings;103cases/66methods and15documents/22occurrences pass. Allocation assertion below256KiB passes without an exact logged value/process-memory claim. Native/listening/Windows/corpus/release open. [Result](../NeversoftMultitool/docs/validation/n64-bounded-mono-export-20261020.json). |
| NMT N64 bounded stereo and sampler-loop export | Sourceec09b0a1, qualified metadata7b931777, exactShared7acd9f2d. Both prepared routes reuse the16 KiB stereo producer; decoded mono, encoded/catalog storage, public arrays and output limits remain. | Media Full204/0/13.19 s; runtime Full 313/0/151.09 s; retained tests37/37 cases/24 methods pass2.148 s, zero affected findings;9/16 NMT plus1/2 consumer Media binding. Windows callsite, listening/full-memory/fidelity/release gates remain open. [Evidence](docs/validation/nmt-n64-sampler-loop-qualification-20261020.json). |
| Shared PCM16 sampler-loop blocks | Canonical 3d79c32f adds declared-frame output and literal smpl metadata through the existing streaming writer; no whole PCM collection. NMT deliberately adopts compatibility child7acd9f2d; other consumer pins remain. | Media Full207/0/13.64 s and tests Full324/0/51.70 s; retained-products R3 passes 43/43 cases / 28 methods, 1.423 s and four documents / five occurrences. Exactly two intentional test exceptions: raw 2 / actionable 0; raw quality=false, quality-with-exceptions/overall=true. NMT portable adoption now passes its separate37/24 gate; loop playback remains open. [Evidence](docs/validation/pcm16-loop-block-qualification-20261020.json). |
| NMT bounded selected-VAB/KAT PCM | VABdfcfeb40 and KAT49c6b7fb retain bounded PCM windows, public decoders, names/rates, skip/preflight/direct-output policies and source ownership. Runtime hashes are unchanged by test repairfd882258. | R3 test-only Full632/0 clears all30 affected findings;154/154cases/76methods and13document/17occurrence source binding pass at2d683fa3. Accepted R2runtime315/0 and its original evidence are retained, not rebuilt. Mutable reread/partial-output, native playback and release limits remain explicit. [VAB scope](../NeversoftMultitool/docs/vab-bounded-pcm-20261020.md), [KAT scope](../NeversoftMultitool/docs/kat-bounded-pcm-20261020.md). |
| Shared native codec fallback classification | Qualified0a6ab053/d624a831; NMT adopts the exact canonical classifier through compatibility9368ca9e at source17e13a0f, metadata026f2d50. Windows remains first; operational failures take precedence over unsupported-codec signals. | Canonical33cases/8methods retain their original proof. NMT own WinUI Full108/0 and Windows Full293/0 pass, with zero classifier findings and13documents/16occurrences bound to actual deployed products. Real native fallback and whole-application acceptance remain open; no unchanged portable tests were repeated. [Consumer result](../NeversoftMultitool/docs/validation/native-codec-fallback-adoption-20261020.json). |
| Shared vertex attributes and workflow controls | Qualified code commit `04ba9b19`. Typed GLB accessors/import, compact diagnostic counts and retained native path editor/action slots are implemented. Application pins are unchanged. | All 252 selected tests, portable builds and Windows ControlGallery build pass. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployment comparisons match. Consumer adoption, native interaction, real-game fidelity and M6/release gates remain open. |
| Shared nested range cancellation | Canonical main `646e7c1c` repairs cleanup of canceled nested borrowed cursors; genuine disposal/physical-restoration failures stay observable. AWE compatibility pin `d1f72e69` contains exactly the same three source/test blobs. | Full Core test-project build 766/0, all 9 range cases pass (2 new), zero owned diagnostics; normal process/lease closed. Original AWE cancellation assertion now passes unchanged. |
| Shared observed-stream retirement | Canonical repair `4876008d` is adopted in AWE `863d9ec3` through exact compatibility pin `7fac4c6a`, with the same four qualified Git blobs. | Original Shared66 checks and actual AWE61 portable/Windows/deployed Media binding pass. Two inherited observer warnings remain recorded; broader native lifecycle/release acceptance remains open. |
| Shared gallery mode restoration and table Copy | Runtime5b67d735 preserves mode/reset publication intent and retains borrowed header schema cells for Copy after gallery disposal. Existing77 predicates remain unchanged. | R6native77/77 and5-document/9-occurrence binding pass; WinUI Full107/0 has zero affected findings, retained R5 Gallery host is not rebuilt. R5 native76/77 and R3/R4 quality failures remain historical. AWE retains exact961d; bf9246a9 R3builds/binding and actual original R7native11/11 now pass. Earlier R6 7/1/3 remains historical; backward SB thumbnail/base viewer keeps visual-facing and application acceptance open. [Evidence](docs/validation/gallery-mode-copy-native-qualification-20261020.json). |
| Shared original-export input retirement | Runtime `a4f4a914` uses bounded staging and ordered input/output ownership; AWE adopts exact compatibility pin `3f35ea72`. | Core Original35 pass within retained 144/144. Current AWE Original30 pass within R2 52/52; Windows and actual deployed source binding pass. Native, analyzer and release gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| AWE original-export source retirement | Runtime `6b213993` is retained in qualified `3fa18acc`, exact recorded/working Shared `3f35ea72`. GUI and CLI retain original errors and failed cursors before their source. | R2 passes all 30 Cabinet/CLI cases within 52/52, test-project build 22/0 and Windows 256/0. Actual producer/deployed source binding passes. GUI lifecycle, CLI-seam analyzer and published CLI acceptance remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared passive failed-input transfer | `RetainFailed` from `66674d10` is included in `a4f4a914` and adopted through AWE exact `3f35ea72`; passive registration reuses existing identity and retry behavior. | All 20 collection cases pass within retained Core144; actual AWE Windows integration/binding now passes. Native behavior and quality/release gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared prepared-media storage retirement | Committed `a4f4a914` reuses staged export in all three preparation paths; failed output, exact temporary, nested storage and original source retain ordered retry ownership. | Retained Core Full 759/0, 144/144 cases and three PE/PDB pairs remain valid. AWE R2 52/52, Windows and seven actual producer/deployed pairs pass. Native/GUI lifecycle and recorded analyzer findings remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared staged-output test fixture base disposal | Source-only correction adds the two required base-disposal awaits in `StagedOutputTestStorage.cs`. Failed closes still throw before base cleanup; successful close/retry counters and all test assertions are unchanged. Production source and consumer pins are unchanged. | Actual CA2215 clearance is unverified. A future protected-runtime test-only build and the six existing fixture-using methods / ten cases remain pending. Older Core144 receipts stay attached to their original test source. [Scoped correction](docs/staged-output-fixture-base-disposal-20261019.md). |
| AWE Files preview input retirement | `3fa18acc`, exact recorded/working Shared `3f35ea72`, adopts pre-return storage markers before cursor/source. Its successor change only guards test teardown after successful directory removal. | All 22 preview cases pass within R2 52/52; Windows 256/0 and actual source binding pass. R1 51/52 failure remains historical. Native retry/cancel/replacement/shutdown and analyzer gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| AWE image-preview retirement failures | Runtime `b5e394bc`, test source `d767dfac`, exact Shared `3f35ea72`; independent failures, drain and explicit retry remain. | R3: 9 cases / 6 methods pass; two documents / three occurrences bind. One exact S5034 exception (raw 1 / actionable 0 / exception 1); all component gates pass. Retained R1 runtime and R2 tests, no rebuild. [Evidence](docs/validation/awe-image-retirement-qualification-20261020.json). |
| NMT map input retirement | `dfbf76283de8f76f2081507ce34a3f22c957470c`, unchanged exact `0a2093e6`, uses pinned Shared retirement. Concurrent clears share a prepublished task; all tile siblings retire before encompassing source leases. | R2 Full Windows build 293/0 in 3m55s; the actual LevelsTab document matches its Windows PE/PDB pair. Eight bounded native observations remain unexecuted. No new portable/test or complete dependency-binding claim. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| NMT prepared playback storage retirement | Runtime785fd9c8, test cleanup e9a023cf, qualified current source935bf2f7/exact15d3458e. Four audio/input adapters retain failed storage before source retirement. | R3 protected-runtime test-only632/0 and112/112cases66methods pass, clearing seven changed-test findings. One new testPE/PDB/four docs matches execution; the prior13-pair runtime proof remains historical. Windows293/0 and four new UI driver bindings pass separately. Native playback and broad acceptance remain open. [Evidence](docs/foundation-source-qualification-20261020.md). |
| NMT Audio root-source retirement | Runtime485f5389 uses pinned Shared retirement;2d683fa3 adds detached localization and real probe context. R9 binds currentcaacf744/exact15d Windows app2 and probe4 documents. | Retained app Full293/0 has zero changed-driver findings. R11 probe Full23/0 and four-document binding pass; native73800 passes 9/9, normal exit0/processAbsent/leaseReleased/cleanupFailures0. Every observed synchronous callback joins the published task; callback count is not logged. Two S3011 reflection findings and broader playback remain open. R9/R10 failures remain historical. [Scope](../NeversoftMultitool/docs/audio-source-retirement-20261019.md), [current evidence](docs/foundation-probe-fallback-qualification-20261020.md). |
| NMT Texture/Scripts/mesh scan root-source retirement | Texture0a52eaa4; Scripts and shared Mesh/Levels scan935bf2f7/exact15d. Pinned Shared retains/retries failed roots. Scripts preserves projection barriers and independent export leases; Mesh excludes active preparations from retirement. | Windows293/0 and actual PE/PDB bindings for all three sources pass with no source warning. Actual callbacks, held readers/exports, reentrant/interrupted preparation and replacement/shutdown remain open; Audio's controlled passing probe does not qualify these other tabs. [Evidence](docs/foundation-source-qualification-20261020.md). |
| NMT physical VAB cue metadata | Source621d973b, exact15d3458e, replaces the active physical whole-bank metadata array with a borrowed-stream prefix capped at67,616bytes and actual EOF length. Raw tone mapping and byte-bank precedence remain. | Its24 cases pass in retained SFX88 at cfa4b084; source/payload binding passes. GUI/archive bank arrays remain. The metadata read intentionally cannot observe unused tail-I/O failures. The later selected-waveform writer is now qualified within R3's154cases as recorded above; native playback is separate. [Scope](../NeversoftMultitool/docs/sfx-vab-tone-prefix-20261020.md). |
| NMT physical SFX cue-table streaming | Sourcecfa4b084, exact15d, removes physical whole-file cue arrays and makes existing byte/N64 entry points use the same grammar. Parser scratch is fixed4112bytes; retained rows remain O(cues). Complete tail validation, exact errors and late-I/O precedence remain. | Its24 new cases pass within actual SFX88/46 at cfa4b084 with source/payload binding; the cohort includes the earlier prefix24, public compatibility, termination and synthetic layout checks. Ten corpus methods are explicitly omitted. [Scope](../NeversoftMultitool/docs/sfx-cue-streaming-20261020.md). |
| Shared original-filename media staging | Canonical `7882515f` adds `CreateWithFileNameAsync` to the existing bounded copier/storage/retirement owner, preserving decoder-significant leaf spelling and earlier API defaults. | Source `0d0d0b53` passes Media291/0 and81cases, including37additions, zero component findings. NMT `de0a682a` adopts exact compatibility `0a2093e6` with26focused cases, Windows293/0 and actual binding; native codec/sharing/playback acceptance remains open. [Evidence](docs/shared-original-input-qualification-20261019.md). |
| Shared immutable browser tiles | Canonical repair `f8d6795d`, adopted by AWE `cfe84f8` through exact `2ab6abe0`, retains publication targets during provisional extent contraction. | Windows 788 warnings/0 errors and 16 current bindings pass. Default-off actual batch: 4 pass, 1 fail, 6 unreached. Outfit List scroll now stays 100%; returning from thumbnails to List resets to 0%. That separate mode-restoration defect remains open. The three new trace S3358 findings are gone; older diagnostic debt remains. [Evidence](../AweMultitool/docs/model-inspector-retention-20261019.md). |
| AWE Recovery cleanup | Committed in `863d9ec3`: failed audio input cleanup retains its original shutdown, independent successful drains permit explicit continuation, and MainWindow includes the source owner in closure. | Corrected Full Windows build43/0 and actual source binding pass, no application diagnostics. Forced native cleanup failure/retry and final GUI closure remain open; portable61 does not execute the Windows-only continuation. |
| NMT retained DTRZ input and localized export pickers | Code `f5b0a2be`, evidence `746c1211`, exact Shared `e98f885c`; existing retained cursor and bounded extractor replace path reopening. | Portable/test/Windows Full 313/643/293 warnings, zero errors/owned findings. 220 cases / 150 methods pass; five explicit corpus cases remain NotRun. Native archive interaction, physical sharing and release remain open. [Scope](../NeversoftMultitool/docs/retained-dtrz-input-20261021.md). |
| Shared winning-cut operand diagnostics | Committed `ce35eb01`; optional value-only four-row/three-axis evidence and terminal internal snapshot fields. Arithmetic, strict winners/ties, tolerance/work and public CLI result schema are unchanged. | Current14cases/11methods pass0fail/skip;9files/9occurrences/four PE-PDB pairs bind, Full187/206/324/291 warnings/zero errors. Core affected diagnostic clearance stays unverified after partial initial capture; no new reader query or fidelity acceptance. [Scope](docs/signed-cut-operands-20261021.md), [qualification](docs/validation/signed-cut-operands-20261021.json). |
| DevTools ordinary single-target evaluation | Committed `0ee07c5d`; initial exact single-target evaluation is reused, declared TargetFrameworks still gets pinned inner queries. | Runtime Full16/0, Tests Full2/0, new3 R3 passes3/2 and retained original21 R1 passes21/14. Source/PDB composition proves only the new fixture changed. Existing warnings, full graphs and M6/release remain open. [Qualification](docs/devtools-single-target-evaluation-20261021.md). |
| DevTools evaluated reference compatibility | Committed canonical `8f7112bf`: exact Windows target names respect evaluated API/projection compatibility; explicit incompatible and unknown metadata remain unresolved. | Full portable build19/0, all27 cases/17 methods pass0fail/skip, five actual source occurrences/three PE-PDB pairs and executed payloads match. No diagnostics in changed files; repository-wide graph refresh remains open. |
| DevTools operator call targets | Runtime0d5268bf records resolved user-defined operators and explicitly unresolved conditional truth targets. Test-onlye624ed9f reuses the expected-name array without changing assertions/cases. | Runtime's prior Full19/0,56/56cases28methods and three-pair source proof remain historical. At Shared eba4e40d the protected-runtime test-only build2/0, both cases in the one changed method and one new testPE/PDB/document pass; OperatorCallTests has no finding. Repository-wide graphs/quality remain open. [Evidence](docs/foundation-source-qualification-20261020.md). |
| Shared build-tool licensing | Canonical `792a87a1` applies owner-authorized root 0BSD to the reviewed coordinator/wrappers and removes only the two superseded application MIT copies. Donor provenance and genuine Blender/dependency obligations remain. | All three runtime script hashes are unchanged. This is a bounded ownership result; packaging/distribution and program-wide licensing remain open. [Scope](docs/owned-source-licensing.md#completed-scope-maintained-build-coordination---october-19-2026). |
| Session notifications | Canonical relay repair committed as `b4c9f0a1`: one outstanding wake-up, current-SHA read acknowledgement and explicit uncertain-delivery reconciliation. | All 91 focused mocked Python cases pass. Watcher gracefully restarted; current Foundation read acknowledged, both role registrations and delivery modes retained. Existing accepted queue backlog cannot be withdrawn. |
| AWE Models admission | Committed in `d755a64a`; source admission, background parsing and reference-owned publication retain the current source/catalog. Folder admission clears only an obsolete direct-file marker. | UI successor `f1bc2762` passes Windows 43/0 and the updated 58 source/PDB bindings. Actual picker/replacement/shutdown interaction remains open. Portable code and the 79-case cohort were unchanged. |
| AWE Granny 1 companion materials | Committed `d755a64a`, exact Shared pin `d1f72e69`. Exact registration, bounded loose/archive context, lighting switch, provenance and reflection-disabled disclosure are integrated. | All 79 focused cases (45 new) pass; portable 549/0, original Windows 254/0, UI-only Windows 43/0 and 58 source/PDB bindings. Same-camera production EOM capture passes with process/lease closed; inspected change is subtle. Full engine shading/color/canvas/raster, converted-file parity and GUI interaction remain open. |
| AWE BFBB explicit outfits | Committed in canonical AWE `ef9e3e20`, exact Shared pin `d1f72e69`. Native Models, source inspection/export and CLI retain one explicit outfit choice, original source identities, bounded coverage and base-rig dependencies. | R7 `730039a5` passes portable15/0, all189 cases with zero skips/failures, Windows43/0 and66 actual source/PDB bindings. Real same-camera outfit4 capture visibly adds clothing to the base in its source rest pose. Actual selector interaction, startup/aliases, animated/engine and saved-export fidelity remain open. |
| AWE outfit capture recipes | Committed `ef9e3e20`: copied native recipes carry exact outfit/root/animation through the registered reader and owning native capture. Failed cleanup retains its render owner ahead of source retirement. Ordinary capture remains compatible; unsupported web/loose-occurrence requests are explicit. | All20 new capture/lifetime cases pass in the189 cohort. Windows-only NativeCapture binds to the actual payload. Both real captures exit0 with settled streams, absent processes and released owners/lease. GUI copied-command replay and selected-outfit thumbnails remain open. [Evidence](../AweMultitool/docs/bfbb-outfit-and-native-capture-20261019.md). |
| AWE selected-outfit thumbnails | Committed `863d9ec3` at exact Shared `7fac4c6a`; selected appearance follows retained catalog/reader/native producer and cache identity. | Portable549/0 and61/61 cases, corrected Windows43/0 and21 actual bindings pass. The actual GUI batch passes its first check, then exposes a list-scroll reset when choosing outfit4. Selection remains retained; three inspected captures show the preview/gallery. Shared repair adoption and a complete check-retention/cache/source-replacement pass remain open. |
| NMT VID1 selection and THPS3 alpha | Qualified code `21e57d96`; subsequent evidence-only checkpoint `500f0674`. Selected-track PCM ownership and binary Mask survive rest/morph adaptation. Qualified runtime source and Windows payload bytes remain unchanged. | Final R3 passes portable/Windows builds, all 85 tests and 29 source/PDB bindings. Fresh same-camera production capture passed: opaque black hair/foot areas are removed; producer/source/session/lease retired. Gallery cache interaction and real FFmpeg soundtrack-switch/listening remain pending. |
| NMT GOB chunk delivery | Committed as `202cc1f4`: streamed reads/sniffing use bounded chunk snapshots and full per-chunk integrity admission. Compatibility arrays and parsed indices remain. | Portable/Windows builds pass937/1,033 warnings and zero errors, no diagnostics in four component files. All 106 synthetic plus seven affected corpus cases pass, zero skips; ten actual PE/PDB occurrences and both executed payload identities match. GUI, allocation benchmarks and platform/publish acceptance remain open. |
| NMT cancellation and texture counts | GUI/CLI tokens reach cue export; PVR counting reads the source stream. GBC/NDS token forwarding is corrected. Qualified R3 committed as `8f35abe6`; exact Shared pin is unchanged. | Actual portable939/0 and Windows289/0 builds pass; all83 cases/62 methods pass with zero failures/skips. Eleven documents/21 actual PE/PDB occurrences and tested payload identities match. Zero diagnostics in component files. Live GUI/CLI cancellation, source replacement, allocation and platform acceptance remain open. |
| NMT audio artwork retirement | Source checkpoint `515b99c6`, metadata follow-up `d250a7bf`, delegates cleanup/retry to pinned Shared and preserves bounded failure admission. No pin or portable source change. | Corrected Full Windows build289/0 and the actual producer's source/PDB binding pass; zero component findings. Native artwork/failure/retry/source-replacement interactions remain open. Unaffected portable tests were not repeated. |
| NMT ordinary image expansion | Existing runtime `2a27be75` has retained R2 Windows/source binding; probe source `794157b6` adds the actual ten-observation mode without changing production decoding. | Probe UNBUILT/UNEXECUTED. Marked read/cursor/cancellation coverage is a subset; snapshot-cleanup failure injection is OPEN and full/overall ten-item acceptance remains false even if measured observations later pass. No native interaction/retry result is claimed. [Harness scope](../NeversoftMultitool/docs/texture-expansion-native-probe-20261020.md). |
| NMT prepared SPU and cancellation | `05c08260` delegates VAG/raw/stereo conversion to the existing bounded converter and forwards prepared-operation cancellation. Public APIs/defaults remain; cleanup retains output, range and cursor in order. | Twelve additions pass in R2's 267-case cohort, with portable/Windows builds and actual source/payload binding. Native running cancellation, forced process cleanup and allocation benchmarks remain open. [Scope](../NeversoftMultitool/docs/prepared-spu-conversion-20261019.md). |
| NMT VAG file input | `d67d3678` removes the public file facade's complete encoded array through the complete-source bounded converter. Full-read admission and codec/rate/stem rules remain; source-alias rejection is an explicit repair. | All nine additions pass in qualified R2 `f59cdfbb`/exact `9dc5490d`; current builds and payload correspondence pass. Concurrent mutable-file behavior, broader lifecycle and allocation benchmarks remain open. [Scope](../NeversoftMultitool/docs/vag-file-streaming-20261019.md). |
| NMT prepared KVAG conversion | `2d40ae78` reuses the bounded converter and Shared transaction, removing whole-PCM allocation and duplicate stage publication. Public Decode and compatibility defaults remain. | Seven additions pass in the 267-case R2 cohort; portable/Windows builds and source/payload binding pass. Native failure/retry and allocation benchmarks remain open. [Scope](../NeversoftMultitool/docs/kvag-prepared-bounded-conversion-20261019.md). |
| NMT streamed thumbnail capture | `34d1f7b3` uses existing Shared copying/snapshots; warm seekable hits avoid capture/decode, misses rekey captured bytes, v1 identities remain and the producer retires before its lease. | Eight additions pass in R2, with current portable/Windows builds and source/payload binding. Actual native cache/replacement interactions and allocation evidence remain open; legacy formats may still buffer. [Scope](../NeversoftMultitool/docs/texture-thumbnail-streaming-20261019.md). |
| NMT standard-image streams | `56da4755` adopts pinned Shared streams/capture/decoding in CLI, preview, discovery, counts and export; `d4dd1f83` also forwards late writer cancellation. Failed input cleanup remains source-last. | All 43 new reader/source/export cases pass within R2's 267/267; portable 943/0, Windows 292/0 and 36 documents/68 occurrences across 13 PE/PDB pairs match. Native replacement, real media, allocation and release checks remain open. [Evidence](../NeversoftMultitool/docs/standard-image-streaming-20261019.md). |
| NMT archive-video named staging | `de0a682a` records the tested Windows correction and adopted exact Shared `0a2093e6`; duplicate copying/storage is removed and preparation/cursor/source retirement stays ordered through existing ownership. | R2 portable943/0 and26/26pass remain under actual `f24b8c10`; Windows-only `3fbfced2` passes293/0,13PE/PDBpairs/7documents/15occurrences and all10executed payloads. No portable/tests repetition. R1/R2failures remain historical. Native decoder sharing, replacement/shutdown, GUI, performance, platforms/release stay open. [Evidence](../NeversoftMultitool/docs/archive-video-named-staging-20261019.md). |
| NMT Bitmap source retirement | R6 probe source 2c5e1c94; retained original R9 application caacf744 / exact15d; app not rebuilt. | All 13 controlled native observations and seven-document / eight-occurrence binding pass. Normal exit0/process absent/lease released/no timeout/forced termination/stderr/cleanup failures. Full probe21/0 has zero new findings; four inherited probe findings plus an existing application brace finding keep raw quality/overall=false. Image decode/export/full-window acceptance remains open. [Evidence](docs/validation/nmt-bitmap-retirement-native-20261020.json). |
| NMT browser retirement | Four browser adapters `fddda032`/`8dab4156` and Video runtime `18425b74` reuse pinned Shared9dc; tool-only `be8bc3e2` supplies current probe codec registration. Evidence checkpoint `71ae0ae0`. | Four-browser Windows289/0 and four actual source documents pass. Video App build292/0 is preserved; probe-only17 NU1900/0 build42.79s and all 26 controlled native observations pass, sixteen qualified payloads unchanged. Real playback and complete outer-tab shutdown remain open. [Result](../NeversoftMultitool/docs/video-thumbnail-retirement-20261019.md). |
| NMT shared texture alpha | Committed `f7b24458` removes the duplicate root-frame alpha scan through pinned Shared, preserving PNG bytes, priority and advisory failure policy. | Portable939/0, five cases, Windows289/0 and ten actual source bindings pass; zero component findings. Native material/GUI/pixel fidelity and broader quality/release gates remain open. |
| OTV MIDI and SF2 admission | Qualified source `0bc801b6`, metadata `1df9473` / exact Shared `5fe04772`; complete-output flush and pre-allocation SF2 extent validation retained. | Tests Full 6/0, all 60 cases / 32 methods pass; Windows Full 21/0 and 13 source occurrences bind. An actual public CLI synthetic two-note/explicit-SF2 sample is available; independent WAV inspection passes. GUI/listening/real-game/platform/release remain open. [Evidence](../OTWINRe/docs/midi-sf2-qualification-20261020.md). |
| Bethesda | Live reservations and ownership remain in canonical INTER-SESSION.md; the S2 headless reservation deferred the AWE launch. | Peer worktree, pins and claimed Shared paths remain peer-owned. No BMT checkout or payload audit is implied. |

Shared component [note](docs/shared-vertex-attributes-and-workflow-controls-20261018.md)
and [receipt](docs/validation/shared-vertex-attributes-and-workflow-controls-20261018.json)
bind exact source commit `04ba9b19a8f37d5cb36201ed9c69aa3ae0f00fbb`, source freeze
`4615e90b`, and actual result `59094148`. All 252 tests passed with zero failures or
skips. Actual incremental build warnings were 212/10/504 with zero errors;
existing diagnostic debt and two narrow synthetic-gallery path exceptions remain.
The original 20-failure R3 result remains preserved; those cases passed unchanged
with the corrected accessor call. No GUI or consumer acceptance follows from this.

NMT's current VID1/THPS3 component commit `21e57d963b5c284fae8098f2479d448d0443d486`
is qualified by final R3 `528112b1`: portable 937 warnings/zero errors, 85/85 tests
with zero skips, Windows 292/zero and 29 actual source/PDB bindings. The eleven
owned files have zero emitted diagnostics and retain their qualified raw bytes
after commit. [Component note](../NeversoftMultitool/docs/vid1-track-selection-and-thps3-alpha-20261019.md),
[receipt](../NeversoftMultitool/docs/validation/vid1-track-selection-and-thps3-alpha-20261019.json).
The native alpha comparison is recorded by evidence-only `500f0674`: actual producer
capture through the retained archive source, same camera/384-pixel recipe, qualified
Windows payload, and clean disposal. Its rest mesh is not an engine idle or resolved
character outfit. The preceding DFF/discovery checkpoint `fec7e08e` retains its separate 148-test/25-binding
evidence and unchanged R7 Windows reuse; it does not replace the current component's
native capture, real soundtrack-switch or broader acceptance gates.

## Historical active-file notes (source-specific, not current actions)

- **Shared:** DevTools `0ee07c5d` closes the single-target evaluation and original21 cohort component gates through separately accepted new3 R3 and original21 R1 phases. No benchmark speedup, current repository graph, whole-program M6 or release claim. D1 follows merged S2; only its catalog strings remain peer-held, with the new sampler qualification recorded above.
- **AWE:** canonical `main` is clean at `6a6b39a7` / exact Shared `961d172d`. Registered Granny aliases share authored-anatomy preparation; fresh BFBB viewer cameras face screen-left while accepted right-facing thumbnails and retained cameras stay unchanged. Runtime / Tests / Windows Full pass with 11 / 23 / 42 warnings, zero errors and no changed-file findings; all 65 cases / 26 methods pass. Twelve source/test files / 18 compiled occurrences bind. Previous right-facing production thumbnails remain their separate visual evidence. The new offscreen viewer capture was excluded before work by active CONTROL; default-viewer, GUI/gallery/cache and broader anatomy/idle/gaze acceptance remain open. [Qualification](../AweMultitool/docs/registered-portraits-viewer-left-20261021.md).
- **NMT current candidate:** the eight-file JAMDAT implementation now compiles in portable and Windows Full builds. All 14 streamed-input cases / 11 methods and 10 captured-source cases / 7 methods pass in the ca3 ordinary group. Exact captured chunk coordinates serve probing, browser/member reads, retained jobs, path extraction and selected-member ReadEntry; only explicit ReadData/byte-array compatibility join. Source f9eb4569 / M6 8096d9fe remain historical; addendum 320f69ee binds the test helper. Canonical main cea2b42a / exact e98f885c and inherited work/index remain. Corpus, GUI and whole-consumer acceptance stay open.
- **NMT physical audio candidate:** SND and Xbox PCM full input snapshots, bounded decoding and direct output now compile cleanly in all three Full builds; all 10 new physical cases / 5 methods pass. Same-path output, preadmission, handles and fixed-allocation assertions pass without changing decoder math. O(input) temporary disk/hash remains explicit. M6 9f7fed0f and the NDS helper successor ebd1e65f retain their separate scopes. [Implementation and costs](../NeversoftMultitool/docs/physical-snd-pcm-streaming-20261021.md).
- **NMT physical XA candidate:** all three Full builds and 11 physical cases / 6 methods pass for bounded physical snapshots, raw/sector decoding and direct per-channel WAV output. Original math, names/order, aliases, malformed fallback and earlier successful outputs remain. Per-channel header rereads, metadata for at most 256 identities and O(input) disk/hash remain explicit; this is not native/listening or whole-application acceptance. [Implementation and costs](../NeversoftMultitool/docs/physical-xa-streaming-20261021.md).
- **NMT physical NDS candidate:** all three Full builds and 17 physical cases / 9 methods pass. Captured input closes before dry SWAV/STRM/HWAS validation and bounded writer replay; HWAS resets the 512-byte data offset. Original decoder math/source output and cap propagation remain; no cap failure selects another codec. NDS ecef2b3d, helper 78f4e12a, test 4f1e1b97 and M6 ebd1e65f keep their source-specific evidence. O(input) disk/hash and two decode passes remain explicit. [Implementation and costs](../NeversoftMultitool/docs/physical-nds-streaming-20261021.md).
- **NMT archive-video retirement:** production c58a079e compiles with no owned findings. All seven failing video rows are in private fixture teardown after normal deletion/owner retirement; the eighth passes. Only the repeated sentinel deletion guard changes, to test 60087322; [the teardown note](../NeversoftMultitool/docs/video-stage-teardown-fix-20261022.md) / M6 beda3ca0 supersede that one helper. Tests-only rebuild and all eight rows remain pending; original result stays failed.
- **NMT diagnostic repairs:** addendum `320f69ee` binds current NDS `ecef2b3d`, XA converter `e08bf38b`, JAMDAT tests `b7c23e9f`, physical XA tests `771de2aa` and video retirement tests `5616935a`. Runtime method/declaration changes reconstruct the prior bytes exactly when reversed; test assertions/cases remain unchanged. Original M6 records stay historical for their source. Runtime and Tests both require fresh Full builds because2+4actual findings were repaired; no retention/skip-analysis exception or previous pass is substituted. The same478/234 cohort remains required.
- **NMT:** committed `cea2b42a`, source `46230bb6`, exact `e98f885c`; Full313/644/293 warnings, zero errors;94ordinary cases/53methods pass, including24new/14, plus one explicit corpus NotRun. Seven files/11occurrences bind;312 inherited rows/original staging/README remain. One exact S1215 test exception and JAMDAT64MiB buffering remain; no SDK/test workload. [Qualification](../NeversoftMultitool/docs/validation/retained-mobile-archive-20261021.json).
- **OTV:** retain `1df9473`, qualified source `0bc801b6` / exact Shared `5fe04772`, including its 60/32 MIDI/SF2 checks and authored CLI sample. Broader GUI, real-title listening, platforms and release remain open.
- **Current Shared/Bethesda step:** S2 is merged; D1 has 35/36 delivery paths plus three repairs, with only the catalog and four strings peer-held. R6 completes its unchanged 1,157-check native sampling itinerary with normal retirement, while the missing managed result remains open. The newer ordinary Declared per-binding view / BYOS seam and waveform candidate still needs its affected builds, 72 cases / 25 methods, separate native witness and consumer acceptance. Retain the earlier 140/62 cohort and exact recorded Full builds without relabeling them. Independent winning-cut diagnostics remain committed `ce35eb01`; Reporter fidelity and whole-program M6 stay open. Peer TileOutset goes second on the two overlapping Gallery paths.

- **Next application step:** the STR/VID1 portable gate has passed. Advance the NMT common-workflow handoff and coordinate Bethesda ownership before touching its files or pin. Preserve its S2/overlay work. Do not begin another generic NMT/video pass without an identified missing implementation. NMT format buffering, archive reopening and domain localization remain implementation work; native/fidelity/platform/release checks remain separate.
- **Current workload and desktop:** no owned SDK/native process or reservation remains. The AWE qualification is complete; its native viewer attempt stopped before capture because CONTROL was active. Continue source-only preparation while the game runs. The live review retains 78 items / 48 requirements / 30 sample cards / 114 aliases and the saved feedback; current metadata refresh is prepared separately from implementation qualification. Historical R5 failures and actual R6 images stay visible. No new viewer-left image exists.
- **Working rules:** the owner’s 11:08 desktop authorization persists until revoked; native work also requires the current game/peer boundary to be free. Preserve pins, inherited staging and unrelated work. No routine payload copies, WSL startup, dependency upgrade or unchanged cohort reruns.

## Historical component receipts

- **Retained qualified checkpoints:** AWE3fa18acc/exact3f35 retains52-case/WindowsR2 and Core144. NMT935's112-case/Windows and DevTools eba's two changed theory cases passed in the [prior completed batch](docs/foundation-source-qualification-20261020.md); DevTools0d retains its historical56-case runtime proof. Their original preparation and failed probe receipts remain intact. SFX88, Core33 and VAB/KAT154 are now separately qualified at their recorded sources; the probe graph/build/binding and controlled Audio9 pass; real playback remains open. No routine repetition, implicit consumer pin update or broad application completion claim follows.

- **Historical AWE Original-export preparation:** `6b213993` / exact `0b1db576` and its unsealed 30-case draft remain preserved; `60ef2e21` / `94be8648` was a later source checkpoint. Current runtime and its actual R2 qualification are recorded above at `3fa18acc` / `3f35ea72`; historical drafts are not relabeled.

- **AWE gallery repair:** canonical runtime `f8d6795d9668ea9912b0e240fbe8a60d0e43cdd7`; clean AWE `cfe84f813b68bbade0e662c46d0f34d1515ec91b`, exact recorded/working Shared `2ab6abe060849a468f33ccc87c3347dddfb3de4e`. Sealed `96083b61` now passes Windows Full Release build (788 warnings/0 errors, 4m51.89s) and 16 actual source/PDB bindings. Unchanged actual11 with diagnostics explicitly OFF passes four checks, fails List-mode return, and leaves six unreached. Outfit replacement retains 100% List scroll without compensation; List-mode return moves 100% to 0% with the same viewport and selected SB offscreen. Actual images were inspected. Owned PID8040 closed normally, exit0/absent/leaseReleased/forcedfalse, zero cleanup failures; zero trace records as intended. Window returned before analysis. The previous72-record diagnosis and all older failures remain historical. A separately released no-build trace run passes two checks but the active-gallery UIA query fails within check3; mode return is not reached, so its73 records do not diagnose that defect. Owned53184 also closes normally0/absent/leaseReleased/forcedfalse/cleanup0. AWE evidence-only `1a1c812` preserves both runs; future diagnostics/acceptance will be batched after the peer sweep/build. [Actual result](TestOutput/awe-gallery-provisional-extent-20261019/actual-01/result.json).

- **NMT browser retirement:** four adapters `fddda032`/`8dab4156` are Windows-qualified (289 warnings/0 errors, four actual source documents); [evidence checkpoint](../NeversoftMultitool/docs/browser-thumbnail-retirement-20261019.md) `7e597d86`. Video runtime `18425b74` retains the reentrant queue/task and failed-batch boundary while using pinned Shared9dc's cleanup registry. Its Full Windows probe-project build passes292/0 with three source occurrences and matching deployed dependencies, but native PID9688 failed before all26 observations because the historical harness omitted current codec registration. That original failure remains. Tool-only checkpoint `be8bc3e2b32af3bcde783fefe4df6696b5342ed0` now supplies the production providers without changing any scenario/assertion/fixture/cleanup bytes. Prepared successor `3d4cb939` rebuilds ONLY the probe with project references disabled and protects sixteen previously qualified application/dependency DLL/PDB files. Its probe-only build now passes17 NU1900 warnings/0 errors in42.79s; one new probe source binding matches. All26 unchanged native observations pass against the sixteen protected payloads. Owned56756 exits normally0/absent/leaseReleased/no timeout/no forced termination/cleanup0. Evidence is committed `71ae0ae0`; real decoder/playback and complete outer-tab shutdown acceptance remain open. No portable tests repeated; all25 locks, README and four inherited staged deletions preserved.

- **Parked AWE mode observation:** `TestOutput/awe-gallery-mode-return-20261019/README.md` and one 9.9 KiB candidate helper reuse the hash-guarded strict checker's existing functions. Source-prepared/parser-only; not executed or accepted. An independent mode round trip precedes the unchanged strict batch in a future combined window, so an unrelated active-gallery UIA query cannot prevent collecting mode evidence. Future qualification must distinguish the actual built source `cfe84f8` from evidence-only HEAD `1a1c812`; do not reset the checkout or relabel historical build output. No window or workload is requested during the peer sequence.

- **Qualified NMT streaming source:** `f59cdfbb69d7322a8c7c8bffc00bf02b867fe054` (runtime correction `d4dd1f83`), exact recorded/working Shared `9dc5490df1f82923ed7563bda6a2322c495c5a4c`. R2 `ada47c30` passes Full Release isolated/node1 locked/no-restore portable 943/0, all 267 cases across 152 methods (188 existing +79 new), Windows 292/0, 13 actual PE/PDB pairs/36 documents/68 occurrences and all ten executed payload identities. Owned test72980 exited normally0/absent/leaseReleased/no timeout. All42 R1 portable findings are cleared; 13 public None-compatibility calls retain narrow per-call xUnit1051 explanations. One Bitmap brace finding and its13 native observations, ten expansion observations, real codecs/GUI/performance/platform/publish remain open. R1 985/0 and266-pass evidence remains historical. No workload/queue; 25locks, README, four inherited staged deletions and exact consumer pins remain protected. [Component record](../NeversoftMultitool/docs/standard-image-streaming-20261019.md).

- **Owner review (October 20):** [checklist and actual samples](http://127.0.0.1:8768/). The [source-status refresh receipt](TestOutput/foundation-owner-review-20261018/prepared-review-sfx-streaming-source-20261020/activation.json) records the next metadata-only update for committed SFX sourcecfa4b084; its unbuilt state remains separate from the actual NMT935/DevTools qualification. All48requirements,22samplecards,70itemhashes,77aliases and13savedfeedback events remain. The26images,4audioexamples and1diagnosticvideo retain their historical source/date; no new media copy, feedback write or forced browser reload. Reporter scalar remains explicitly pre-b984. Earlier activations remain historical.

- **NMT shared alpha extraction committed `f7b24458`:** its former private decode/pixel loop now calls the existing pinned Shared implementation. Freeze `44a89090` passes Full Release portable939/0, all five cases, Windows289/0 and four actual documents/ten occurrences across seven PE-PDB pairs. Both component files have zero findings; executed app/test/Media payloads match. All18 guarded inputs,25locks, README, exact9dc pin and four inherited staged deletions retain their bytes/semantics after the five-path commit. No workload remains. Native material/GUI/corpus/performance/platform acceptance stays open. [Evidence](../NeversoftMultitool/docs/shared-texture-alpha-20261019.md).

- **AWE capture component committed:** canonical `ef9e3e2027aa17d5408502b9fe307dc7c56ce7f7` contains39 implementation/test/documentation files at unchanged exact pin `d1f72e69`. R7 freeze `730039a5e17dd1a722a3546de7d5be26fd908235677887ea107a912578d1d5b9` passes Full/Release/isolated portable15/0,189/189 tests, Windows43/0 and32 component documents/66 actual PE-PDB occurrences. All66 source/helper inputs and24 lock bytes remain unchanged after commit. The two scoped callable records cover25 and27 runtime bodies only (capture addendum `907d85a2`). Actual selector interaction and copied-GUI-command replay are not claimed. No SDK/test/native/decoder/GUI workload remains; the peer window was returned before Git/report work.

- **AWE thumbnails committed `863d9ec3e5cb75a4eb210470e9280cd8a095edc3`:** five runtime paths/three tests retain selected appearance through existing reader, lifetime, native producer and cache. Seventeen new cases pass within the exact61-case cohort. Ordinary v6 keys remain unchanged; explicit appearance uses its existing archive identity. AWE recorded/working Shared pin is now `7fac4c6a`. [Component note](../AweMultitool/docs/bfbb-thumbnail-recovery-20261019.md).

- **Actual AWE interaction batch:** `TestOutput/awe-outfit-thumbnails-and-recovery-20261019/gui-batch/actual-r2-20261019/result.json` passes initial accessibility/default state, then fails the outfit-change check because collection reset scrolls the selected source row offscreen. Later checks remain pending. Separate UIA inspection confirms selection/outfit retention; three screenshots were viewed, including actual gallery pixels. Owned app34196 closes normally with exit0 and its coordinator lease released. This does not prove the remaining checks or Recovery retry. Shared repair `d0d30834` passes34cases; compatibility commit `39bc8542` is adopted by AWE7dbcec49 with a passing788/0 Windows build and twelve actual bindings; fresh GUI acceptance remains open.

- **Qualified NMT audio ownership extraction:** implementation `515b99c6`, current metadata checkpoint `d250a7bf`, final source `ddeb5e79`, unchanged pin `9dc5490d`. Corrected freeze `92c63c2f` passes Full/Release/isolated Windows289/0 and actual one-document PE/PDB correspondence. First291/0 execution is retained; two new brace/type findings are fixed. All32 guarded inputs,25locks,README and four inherited staged deletions are preserved. No portable input changed and no portable suite was repeated. [Component note](../NeversoftMultitool/docs/audio-artwork-retained-ownership-20261019.md). Native retirement/gallery interactions remain open.

- **AWE Recovery committed with thumbnails:** Audio `efe0600f`, Preview `eac3906d`, pane `e698ea83`, MainWindow `674b0d88` connect retained audio-only cleanup continuation to deferred source/window release. Final Windows-only thumbnail correction `ab3e39ba` removes finally throws without changing portable inputs. Original R1 `9362f381` passes portable549/0,61/61cases andWindows256/0 with two actionable findings; corrected R2 `a47e1b1e` passesWindows43/0,0applicationdiagnostics and21sourcebindings. Exact tested portable/test/Media bytes remain unchanged, so those tests were retained. Forced-failure/retry GUI proof remains pending.

- **Qualified canonical Shared stream repair:** commit `4876008db52ae1f427b51747e5a3990d54038b6f` contains four qualified runtime/test paths plus scoped evidence. Freeze `c5eeca61` passes portable724/0 and66/66cases,zero skips/failures;fourdocuments/five actual bindings and test payload identity match. Compatibility `7fac4c6a02e92b754e7f5704b4dc254f781b12f5`, parentd1, has exactly those four Gitblobs. Clean AWE submodule checks it out locally; canonical HEAD/index and other consumer pins were preserved. That adoption now passes the61-case/Windows chain and is recorded in AWE863d9ec3; GUI acceptance remains open. No source was hand-edited in a consumer submodule.

- **Committed NMT cancellation/count component `8f35abe643a6acdfa847c07e3b80fa6aa2c1e6d7`:** R3 `fff822e1a4ab06b622d56032f79448573345ebdc168414690c262f2c07a005a1` passes Full/Release/isolated/node1 locked/no-restore portable939/0 and Windows289/0 builds. All83 cases across62 methods pass,0failures/skips (3.859s). Binding plan `41a886f8` passes11component documents/21actual PE/PDB occurrences and exact tested app/test payloads; zero diagnostics in component paths. Four new regressions and20 existing DS cases supplement the unchanged59. All39 guarded inputs,25locks,original HEAD/pin and inherited index remained exact through qualification. The BMT loan is returned before Git/report work; no workload remains. Scoped v1 is historical, v2 covers corrected/new bodies. [Component note](../NeversoftMultitool/docs/sfx-texture-count-cancellation-20261019.md). Live GUI/CLI cancellation, source replacement and decoder-interruption limits remain open.

- **Actual BFBB visual comparison:** receipt `58f0730de890f8f5ab1e5a7408fe45e63e30c994fa7c99281835c2eb3fbe57f3` accepts two sequential same-camera native captures at qualified R7. Base PNG is45,953 bytes/SHA`03a13a05`; outfit4 is56,164 bytes/SHA`a96953fe`. Root inspected visible spotted clothing/diagonal strap. Both actual processes30000/58832 are absent, streams settled, owners retired and lease released. The artifact folder retains its prepared `native-rest-comparison-r5` name; its actual receipt explicitly binds R7, not failed R5. These are native source-rest images, not idle/engine/GLB/Blender evidence. Review8768 now serves two added per-item feedback cards at process38260/catalog8250bdc8: all66 prior items and 13 saved feedback events remain unchanged; no media copies or forced reload.

- **AWE BFBB qualification history:** R1 `c73df826` portable failed26/1; R2 `f3c282b3` passed16/0 before an analyzer fix. R3 `6c692cc6` portable passed15/0 and135 cases gave132pass/3fail/0skip because pose fixtures invented a typed role absent from the reader. Fixture-only R4 `12344867` was never executed; it retains all numeric/dependency assertions and explicit Joint field checks. R5 `5da17fa3` actually failed portable15/1 (missing ModelMemoryGate import); R6 `c95ca0e0` failed15/2 (ModelOptionBag import). Neither ran tests/Windows/captures. R7 adds both existing namespace imports and passes the full189 cohort/Windows/actual native captures above. Every predecessor remains preserved. Typed-Joint pose admission, real animation and converted-file fidelity are not established by fixture correction.
- **AWE qualified material checkpoint (historical UI bytes):** `src/AweMultitool/App/Tabs/ModelsTab.xaml.cs`, SHA-256
  `f1bc2762e1af676638137f3899f82341172390ac0fb084601873b235b71b0f13`.
  Existing source/selection/camera ownership is retained.
  The earlier [source review](TestOutput/awe-direct-model-admission-20261018/animation-picker-source-callable-addendum.json) remains historical for its prior bytes. The Windows-only folder-admission follow-up passes 43/0 with current source binding; the retained-catalog interaction check remains open.
  Base material qualification: `TestOutput/awe-eom-material-bridge-20261019/candidate.json` (`0165bc9d`). UI-only follow-up: `ui-followup.json` (`f0622984`).
  The committed companion-material component also changes Granny source/preparation/loader
  files, `GrannyModelSourceTextures`, the native appearance and registered reader,
  native level composition, and compatibility diagnostic/native-state forwarding.
  New `GrnOmtMaterialBinding`, `GrnOmtMaterialCatalog` and
  `GrnCompanionMaterialProjection` types keep this game interpretation in AWE.
  Four new test classes contain 45 passing synthetic cases in the 79-case cohort. The appearance
  recipe advances to v3; per-request material reset prevents old same-path data
  from surviving a model reload. The static engine evidence is in
  [the EOM note](TestOutput/awe-eom-material-bridge-20261019/static-evidence.md).
- **NMT:** four VID1 runtime files (`Vid1DecodedMediaDecoder.cs`,
  `Vid1MediaDecoderProvider.cs`, `Vid1PreparedAudio.cs`, new `Vid1AudioTrackOwner.cs`)
  and two new track tests; `GbaThps3RiderGeometryWriter.cs`,
  `GbaMorphSceneAdapter.cs`, `MeshBrowserThumbnailProducer.cs`, new
  `GbaThps3AlphaMaskTests.cs`, and two assertions in `GbaRiderTexturePageTests.cs`.
  [Combined preparation](TestOutput/nmt-vid1-track-selection-20261018/qualification-r3/preparation.json)
  seals final R3 `528112b17421d4f121fb3dca3afcca7a51bc35e2939eaed9a5a2aa6daab48de4`.
  Final R3 is complete and committed as `21e57d96`: portable 937 warnings/zero
  errors; 85/85 tests with zero skips; Windows 292/zero; 29 source/PDB bindings;
  zero diagnostics in all eleven owned files. Qualified raw bytes match after
  commit. Corrected native capture now passes separately at evidence-only
  `500f0674`; actual GUI cache and FFmpeg soundtrack-switch/listening remain
  acceptance work. Earlier R2 evidence is retained; the six-file/66-case
  `84a2d8fc` preparation remains historical and unexecuted, with its loan returned unused.
  The later GOB component is qualified and committed as `202cc1f4`, limited to
  `Core/Formats/Gob/GobArchive.cs`, `GobCodec.cs`, documentation in
  `ArchiveFs/GobArchiveFileSystem.cs`, and new `GobChunkStreamingTests.cs`.
  Stored and decoded chunk snapshots use fixed working buffers and bounded
  temporary disk, retaining complete checksum/length admission, cancellation
  and retryable cleanup markers. Its Windows build has replaced the application
  output; the historical alpha capture still binds its actual `21e57d96` payload.
  The newer cancellation/texture-count component is committed as `8f35abe6` with its qualified R3 portable/Windows/83-case/source-binding evidence.
- **OTV:** `MidiToWavConverter.cs`, `MidiSoundBank.cs`, new
  `Sf2InputValidation.cs`, `BorrowedWriteTestStream.cs`, `MidiStreamingTests.cs`,
  new `Sf2InputValidationTests.cs` and `Sf2HeaderProbeStream.cs`.
  [Preparation](TestOutput/otv-sf2-admission-20261018/qualification/qualification-preparation.json)
  seals `bcc4616d24c13edeca0b6df6e90c7b40539caddf6ac458d85afcf6c33097e141`.
  Header-only checks preserve the borrowed cursor, cancellation and input ownership.

NMT's original 312 status records, four staged deletions, index, README, exact pin
and 25 source locks remain protected. OTV's original six inherited paths, index,
pin and locks remain protected. Routine progress creates no payload copies,
backup generations, clones or worktrees.

## Retained consumer snapshot before the current narrow commits

These observed source and pin identities do not refresh older test evidence.
Each receipt remains tied to its actual tested source.

| Consumer | Checkout baseline | Recorded / working Shared pin |
| --- | --- | --- |
| AWE | Canonical main `904ae0b6` (documentation only; qualified runtime `d96115d8`): Shared adoption, nine export-metadata scalar repairs and the capture-era oracle lookup repair are committed. Full runtime/Tests/Windows builds pass with 11/23/42 warnings and zero errors; 287 scoped case executions, 18 source/product bindings and 3,375 physical PDB documents are qualified. Two current 512-square native production frames pass actual pixel review: default viewer front/image-left and cold full-model rest portrait front/image-right, 69,179 PNG bytes total; all owners/logs/lease retired. No anatomy/gaze/idle claim. Actual current AWE mono waveform centering/halfseek/navigation and BFBB default-viewer/gallery facing now pass named GUI/pixel checks; three PNGs total 612,255 bytes and all three temporary app processes close normally. Multichannel/OTV waveform, cache provenance, restored cameras, fidelity, remaining routes, quality, platforms and release readiness remain open; historical receipts retain their recorded scope. | Recorded / working `a8c1b056685f29e8dfcc7379baa23f87bd3bae6d` / same. |
| NMT | Current main `c2e9757c`: six complete Texture scan messages retain resource keys and source/count/error arguments. Scoped portable/Windows Full313/293warnings,0errors and0changed-file findings; source/PDB and exact48,488-byte embedded catalogs match. No tests repeated. Earlier console, playback, BON/PVR and481/235 aggregate common qualifications retain their separate sources; fresh centered mono GUI, live language switching, broader fidelity/platform/release remain open. Original README/staged deletions and unrelated work are preserved. | Recorded / working `4d4f00b424c1f79152168516f29eab363f6f5585` / same. |
| OTV | Latest qualified checkpoint `6f04b403a322edc2f552bd4ce08d1c6034bf0356`: original-input lifetime/NE audit and owned-code0BSD policy. All160cases/103methods pass,29new/16methods; four Full portable/audit/Tests/Windows targets5/5/6/20warnings,0errors/affected findings, nine bindings and executed deployment match. Earlier60/32 MIDI/SF2 and synthetic CLI WAV evidence retains its original source. Newer adapter work is not yet qualified; inherited work remains preserved. GUI/listening/corpus/platform/release stay open. | Qualified pin `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef`; current recorded pin remains that value, while working `22a374b7` is an unqualified retirement-adapter candidate. No adoption commit yet. |
| Bethesda | External session stopped; no active S1 catalog/task ownership remains. S2 and coherent Shared D1 are committed. Preserve the existing unattended cycle/controller and its source/pin/output until its natural boundary; this table update does not take over or qualify that work. | Retained recorded `bab1bf0b` / working `42bf84b3` observation; no new BMT checkout/payload audit or pin change. |

## Owner review

The refreshed [checklist and item feedback page](http://127.0.0.1:8768/) is prepared
with all 83 prior item baselines preserved plus one new NMT card: 48 requirements
and 36 sample cards, 142 exact sample aliases and 61 inline examples (53 images,
seven audio clips and one video).
Current dispositions are overlays; older answers do not approve newer evidence.
Resolved reviewed items are hidden while their feedback and history remain.
The 88-event feedback ledger is unchanged, SHA-256
`5ac9839675ad1490ab95a5a91a5f1120fbe3dd26e5c6ae6a4cd9078a0f6c3fdf`.

Activation remains pending: the existing server returns HTTP409 because its
startup catalog differs. Automatic approval review rejected its earlier restart;
explicit owner approval is pending. No alternate writer, process stop or feedback
mutation is used. Prepared metadata is not claimed to be a live refreshed page.

Current AWE native and actual GUI captures are linked in the current matrix and
[GUI receipt](docs/validation/awe-current-gui-20261023.json): mono centered waveform,
halfseek, navigation and BFBB front-facing viewer/gallery have named evidence.
The old backward-facing captures and failed attempts retain their historical scope.
NMT's current R5 mono check passes root pixel review and independent native halfseek;
two PNGs286228bytes. Its earlier zero-check selector attempt remains historical.
See the [NMT GUI receipt](docs/validation/nmt-current-gui-20261023.json).
The diagnostic video compares source playback to an unverified GLB approximation;
it does not qualify complete animated GLB or Blender conversion. No milestone is
complete across all applications, and these unequal buckets provide no reliable
completion percentage or ETA.

## Remaining program work

| Milestone | Main unfinished requirements |
| --- | --- |
| M1 preservation/traceability | Remaining inherited-source checkpoints, current ledger reconciliation and retained provenance. |
| M2 builds/shell | Consumer interaction, clean recursive locked builds, Windows publishes and applicable portable-platform checks. |
| M3 browsing/media/operations | Remaining source/codec buffering and lifecycle work, actual listening/playback/export checks and independent recovery integration. |
| M4 scenes/maps/portraits | Material/animation/game-shader fidelity, world rendering, capture/picking/focus parity and remaining adapters. |
| M5 domain presentation | Records/characters/dialogue adoption, synchronized FO3/FNV playback, Skyrim adapters/sidecars and verified game bindings. |
| M6 quality/rollout | Repository-wide diagnostics, callable reviews, graphs, XML documentation, duplication, benchmarks, ownership/distribution audit and final release gates. |

Advanced fidelity remains an independent track. Commit `b984fd01` fixes missing
written-point contraction in the uncertain-parent remainder. The Full portable
Core test-project build passes (766 warnings, zero errors and zero diagnostics in
the two changed files); all 20 focused cases pass, including two new precision
cases. Original tolerances and work limits stay unchanged.
[Component note](docs/shared-written-local-contraction-20261019.md). Reporter's last observed scoped bound predates `b984fd01` and exceeds the unchanged
0.0005 tolerance. The repaired source has not been queried; this historical bound
does not establish its current outcome. Full certified animated conversion remains unaccepted. [Recorded evidence](docs/validation/animation-bound-tightening-20261017.json).
Reporter current-source successor now passes its passive 30-source-occurrence / five-pair composition and Preflight, and its one reduced-window query completes normally with exit0/no timeout. The diagnostic host was repaired for the exact current12-parameter request and built once (0 warnings/0 errors); five physical host documents bind. Current admission still declines at node42/primitive0/vertex137: position bound `0.0005241229090158421` exceeds unchanged `0.0005`, over window0..2.0345054e-7 with436094 source-work units/three attempts. This replaces the missing-host readiness blocker with an actual current result. Prior20/66/189 are retained semantic evidence, not current full-suite passes; current reader changes prevent isolated attribution to b984. No full conversion, threshold/work-limit change or native proof. Next: address the actual bound contribution through a sound dependency-preserving implementation before another query. [Current result](docs/validation/reporter-current-window-20261021.json).
Keep GLB and Blender outputs independent and report conversion loss with bounds.
No count of unequal requirement buckets or commits supports a reliable percentage
or ETA.

## References and working rules

- [Execution model](docs/serial-application-migration.md),
  [component workflows](docs/application-migration-workflows.md),
  [six milestones](docs/completion-program-2026-09-12.md),
  [requirements ledger](docs/program.md),
  [thumbnail additions](docs/browser-thumbnail-waveform-scope.md).
- Original [application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and
  [thumbnail notes](../Feedback/npc_thumbs.txt). Later accepted corrections prevail.
- [AWE handoff](docs/awe-common-implementation-handoff-20261007.md),
  [NMT handoff](../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md),
  [OTV handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md),
  [export coordination](docs/model-export-coordination.md).

Use canonical checkouts and explicit-path commits. Preserve unrelated dirty and
staged source, intentional deletions, private corpora and peer ownership. Use the
maintained coordinator with normal admission and bounded owners. No implicit WSL,
public pushes, releases or hosting changes. The owner's October 18 11:08 AM UI
automation permission remains valid unless revoked; schedule native work separately
from the current build reservation. ImageSharp stays at the owner's existing pin.
Never contact tcrf.net or its subdomains.

The complete preceding record remains in Git at
`git show 96492ac8:WORKING-STATE.md`; earlier history also remains in
[WORKING-HISTORY.md](WORKING-HISTORY.md). Historical receipts remain references,
not competing current plans.
