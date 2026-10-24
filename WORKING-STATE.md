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
| AWE common workflows and portrait orientation | Current Shared adoption and nine scalar JSON metadata repairs pass; capture-era oracle lookup is restored without changing the 67 frozen GLBs. | Canonical main `904ae0b6` adds only the committed common-workflow handoff to qualified runtime `d96115d8`, consuming exact recorded and working Shared `a8c1b056685f29e8dfcc7379baa23f87bd3bae6d`. All 16 compatibility runtime blobs are preserved. | Current Full runtime 11 warnings / 0 errors, Windows 42/0 and Tests 23/0; 287 scoped case executions pass, with 18 source/product bindings and 3,375 physical PDB documents qualified. Two current 512-square native production frames pass actual pixel review: default viewer front/image-left and cold full-model rest portrait front/image-right, 69,179 PNG bytes total; all owners/logs/lease retired. No anatomy/gaze/idle claim. Actual current AWE mono waveform centering/halfseek/navigation and BFBB default-viewer/gallery facing now pass named GUI/pixel checks; three PNGs total 612,255 bytes and all three temporary app processes close normally. Multichannel routes beyond the named OTV stereo acceptance, cache provenance, restored cameras, fidelity, remaining routes, quality, platforms and release readiness remain open. [Qualification](docs/validation/awe-shared-refresh-qualification-20261023.json). [Current native evidence](docs/validation/awe-current-native-20261023.json). [Named GUI evidence](docs/validation/awe-current-gui-20261023.json). |
| Shared Windows codec fallback | Failed Win32 operational HRESULTs preserve the original error; capability refusal retains fallback. Committed 37fc4476. | No consumer pin changed for this repair alone. | All 71 cases / 20 methods and source binding pass. WinUI Full 107 warnings / 0 errors, Core.Tests Full 324/0; zero changed-source warnings. Installed-codec/native/GUI and consumer acceptance remain open. |
| Shared normalized RGBA8 PNG encoding | Initial runtime `707bdc88` replaces the borrowed `DecodedImage` writer and its existing delegates with a bounded managed Paeth/Optimal encoder. Exact pixels, transparent RGB, default physical density, cancellation and existing staged publication are preserved. | Canonical source is committed; RGB24 subsequently advances in the row below. ImageSharp 3.1.12, complete Image, RGBA16, normalization/decoding and all consumer pins remain. | Initial two portable Full builds pass with 206/291 warnings, zero errors and zero changed-hunk findings; all 61 cases / 39 methods pass with source/PDB/normal deployment/notice bindings. R1's 14 new analyzer findings remain recorded and were repaired before the passing follow-up; 61 distinct cases had 122 total passing executions. Five synthetic size comparisons range from minus12 to plus181 bytes; no throughput or total-process-memory claim. All owners/readers/leases/HOLD returned normally at19:09:16UTC. Current shared-kernel regression evidence is recorded below; wider dependency/consumer/platform/release gates stay open. [Handoff](docs/rgba8-png-encoder.md). |
| Shared RGB24 PNG encoding | Runtime `8ff08964` routes the existing RGB24 prefix through the same private raw8 kernel, with stride3/color2 and no alpha expansion. Validation order, synchronous worker boundary, staged overwrite, borrowed pixels and RGBA8 policy are preserved; the internal helper is now Raw8PngEncoder. | Canonical main contains the four logical code/test/notice changes including the internal rename. NMT runtimecaa536d9 now consumes exact8ff through its existing BitmapFile RGB route and ImageWriter RGBA delegates. No package changed; other consumers remain at their own pins. | R1 Media Full206/0/current source binding and 61 unchanged passing cases compose with R2 Tests Full291/0/no affected or changed-hunk findings and four fresh RGB cases. Current scope is 65 distinct cases/41methods across69executions; rawR1false for one test CA1861 and rawR2consumerQualified=false remain preserved. All owners/readers/leases/HOLD returned normally19:39:21UTC. Three exact old/new byte sizes are1366/1171,1071542/1071362 and571/619; pixel/default-metadata parity passes, no speed/size-superiority claim. Consumer/native/GUI, remaining ImageSharp removal, quality/platform/release remain open. [Qualification](docs/validation/rgb8-png-encoder-20261023.json). |
| Shared ordinary-array RGBA16 PNG encoding | Runtime `9594ac43` emits exact 16-bit PNG samples through bounded row buffers for ordinary arrays and slices. Every memory-manager input retains its byte-exact copy-before-output fallback, including later-row faults and cancellation. | Canonical code, tests and notice are committed; the internal helper is now RawPngEncoder. NMT's separately committed exact `8ff08964` adoption excludes this change. ImageSharp 3.1.12 remains required. | Two portable Full builds pass with 206/291 warnings, zero errors and zero changed-hunk findings; all 71 cases / 43 methods pass. Current source/PDB bindings cover 428/422 files and 16 normal deployment/notice counterparts. All owners, readers, leases and matching HOLD returned normally at 20:05:54 UTC. No 16-bit performance, total-memory, consumer, native/GUI, package-removal or release claim. [Qualification](docs/validation/rgba16-array-png-encoder-20261023.json). |
| Shared Xbox ADPCM and Xenos APIs | 15 scoped implementation/test/provenance/cost/result paths committed as bab1bf0b8888cc498b9f6fd77d560c5d998a7fbf. Bounded codec/source/provider, corrected stereo word ordering, explicit Xbox short-data parsing and element-unit tiled addressing/untile are implemented. Ordinary WAVE stays strict; application format/endian/mip policy stays outside the layout kernel. | APIs are available at an exact canonical commit. Canonical dirty-built binaries are not copied into consumers. | Media Full 206 warnings / 0 errors, Media.Tests Full 291/0; all 122 cases / 55 methods pass with zero affected-source warnings. Portable API qualification only; real-game oracle/listening/native/GUI/corpus/platform/release acceptance remains open. |
| Shared Xbox encoded-range source | Committed in canonical 55aa9d7e: checked absolute stream range reuses the existing bounded decoder, seeks and retryable lifetime. RIFF APIs unchanged. | Available at an exact Shared commit; NMT committed playback checkpoint5725b5c7 consumes it at exact55aa9d7e. | Range 25 cases / 11 methods passed within 118 cases / 47 methods; Full Media 206 warnings / 0 errors and Tests 291/0, zero affected findings, source/PDB/deployment match. Application/GUI/platform acceptance remains open. |
| Shared ASF audio base metadata | Committed in canonical 55aa9d7e. FirstAudioStream exposes original flags, number and six unsigned base fields from the existing admission walk. | BMT runtime `c994a2709` now records exact Shared `4821b836` and replaces the duplicate first-audio walk. Its eight focused ASF cases pass in the 197-case adoption batch; later private extensions remain application-owned. | Existing and new ASF regressions: 72 cases / 22 methods pass within the same 118/47 run. First-header order, read bounds and later validation retained; private extensions and codec availability remain outside this metadata. |
| NMT Shared raw8 pin adoption | Runtime `caa536d9` commits exact Shared8ff08964 and accurate memory remarks. Existing PNG/bitmap callers adopt bounded raw8 encoding; no parallel adapter or package is introduced. | Recorded and clean working pins match. All227 inherited entries and README/guidance remain; TestsFull includes37 inherited modified Csharp files. | Three Full targets847/644/499warnings,0errors;35cases/22methods pass with16producer binding occurrences/43normal deployments. Root/peer reviewed two required exact-comparison S1244 rows; rawpassedfalse/consumerfalse/pendingtrue preserved. Allowners/HOLD returned20:33:18UTC. No clean-head Tests, native/GUI/fidelity/performance/platform/release acceptance. [Qualification](../NeversoftMultitool/docs/validation/raw8-shared-adoption-20261023.json). |
| NMT loose NDS discovery | Runtime `67282c8d` routes SWAV/STRM/HWAS discovery through existing header-only metadata probing, preserving labels, cancellation and retirement owners. | Main `2c03125a`, exact clean Shared `8ff08964`; four scoped source/test paths plus existing handoff/validation, all 227 inherited entries preserved. | Current 50 cases / 18 methods combine 47 retained and three fresh cases, with the original fixture failure retained. Runtime Full builds report 313/293 warnings and Tests Full reports 644, with zero errors or affected findings. Three bindings / 43 normal deployment paths match. Metadata admission does not qualify unread payloads, PCM, GUI/listening, performance or release. [Qualification](../NeversoftMultitool/docs/validation/nds-audio-discovery-20261023.json). |
| NMT Zodiac retained extraction | Runtime `52874667` connects the existing retained input, staged output and retryable cleanup owners to GUI and CLI Zodiac extraction. Grammar, reporting and original cancellation boundaries remain. | Main `ed7c6496`, exact clean Shared `8ff08964`; separate P8 test checkpoint `a8ac01fb`. All 226 other inherited entries remain preserved. | All 57 cases / 32 methods pass. Current portable/Tests/Windows Full builds report 313/642/293 warnings, zero errors and zero affected-file findings; three bindings / 43 deployments match. The original fixture crash and seven test warnings remain historical. GUI, real corpus, clean-HEAD Tests, performance and release acceptance remain open. [Qualification](../NeversoftMultitool/docs/validation/zodiac-retained-extraction-20261023.json). |
| NMT DTRZ CLI retained extraction | Committed `b46c60b2`: the CLI retains the original input, accepted listing and cleanup owner through extraction and retry. Parser, decoder and GUI behavior remain unchanged. | Main `b46c60b2`, exact clean Shared `8ff08964`; four source/test files and the existing handoff are committed. All 226 inherited entries remain. | All 60 cases / 42 methods pass, including nine new CLI cases. Portable/Tests/Windows Full: 313/642/293 warnings, zero errors and no affected-file findings. Three bindings / 43 deployments match. Execution returned normally at 23:58:50 UTC. Working-tree scope includes 36 unrelated dirty test inputs; GUI, corpus, platform and release remain open. |
| NMT remaining mobile CLI routes | Committed `764dc844`: JAR, J2ME RAW and JAMDAT reuse retained inputs and retryable cleanup. JAR keeps output-before-snapshot-before-source ordering in both callers. Original probe/reporting/cancellation and parser/copy policies remain. | Main `764dc844`, exact clean Shared `8ff08964`; five source/test paths and the existing handoff committed. All 226 inherited entries, README and outside index preserved. | Current 87 distinct cases / 44 methods combine 78 retained passes with nine fresh repaired-fixture variants, 96 historical passing executions. Portable/Tests/Windows Full: 313/642/293 warnings, zero errors and no current affected-file findings; raw R1 S6966 hold remains historical. Three bindings / 43 deployments match. R2 owners returned normally00:36:33UTC. Working-tree Tests includes36 unrelated dirty sources; GUI/corpus/platform/release remain open. |
| NMT script-export ownership | Committed `c01b10e2`: marked unfinished cleanup reaches existing GUI and CLI owners; cancellation stays registered across retry and fences new source admission. Ordinary per-item errors and completed counts remain. | Four source/test paths plus the existing handoff committed at exact clean Shared `8ff08964`; all226 inherited entries/index/README preserved. | All51cases/40methods pass. Current portable/Tests/Windows Full313/642/293warnings, zero errors and no affected findings; three bindings cover5535physical/12selected sources and43normal deployments. Windows-only R2 retained R1 portable/Tests; original420second timeout/rawfalse and separate ownership recovery stay historical. All owners returned normally01:18:39UTC; root idle proof01:22:52UTC. GUI cancellation/source replacement, inherited dirty Tests, corpus/platform/release remain open. |
| NMT legacy Xbox playback adapter | Committed in canonical NMT 5725b5c7: legacy RIFF reader feeds Shared range/PCM decoder; default codec-chain registration and original PCM staging connect playback and waveform thumbnails. | Initial playback checkpoint used exact55aa9d7e; prior waveform/PVR checkpointee9e03bd uses exact clean4d4f00b4. README, four prior staged deletions and unrelated changes are preserved. | Runtime Full313/0, Tests Full644/0 and Windows Full496/0 pass with zero affected findings and source/PDB/deployment binding. All50 ordinary cases /29methods plus one explicit original CarBrakeSqueal PCM oracle pass. Actual one-file GUI waveform and Play-to-Pause-to-Play observation pass; owner rejected above-waveform seek alignment. Named current mono centered pixels and independent halfseek now pass under the waveform row below. Listening, multichannel and broader GUI/release gates remain open. |
| Shared waveform seekbar alignment | Canonical Shared4d4f00b4 commits stock-slider centering over the waveform and its scoped cost record. The old above-waveform capture remains rejected. | Committed NMTcb95e97f records exact clean Shared4d4f00b4; actual deployed WinUI matches. | Shared Full539warnings/0errors,0changed-constructor findings; NMT app-only Full293/0,7required source occurrences/two producers plus8retained dependency pairs pass. R1 timeout remains failed. Current AWE mono centered pixels, halfseek and paused navigation now pass at d96115d8/a8c1b056; NMT R5 now passes actual mono centered pixels, sharedhalfseek500 corroborated by independentnativefraction0.5, and selected pausednavigationreturn0; two PNGs286228bytes and normal app/CLI/reader/lease/HOLD retirement. Earlier zero-check selector attempt remains historical. Multichannel/listening/broader interaction remain open. [Current GUI evidence](docs/validation/nmt-current-gui-20261023.json). |
| NMT BON material-count admission | Committed ee9e03bd: impossible v1/v3/v4 counts fail before list allocation, output or callbacks; valid grammar stays intact. | Canonical NMTee9e03bd/exact clean Shared4d4f00b4; source/PDB and deployed portable products match. | Fresh portable Full313/0 and Tests Full644/0; all98cases/73methods pass, including17new BON cases/5methods. Source-identical Windows gate retained without rebuild. GUI/corpus/release acceptance remains open. |
| NMT PVR VQ decoder workspace | Committed ee9e03bd: reused stack scratch and a flat codebook remove per-block/jagged arrays without changing pixel/mip/read policy. | Exact Shared4d4f00b4; source/PDB and executed deployment match. README/four inherited staged deletions preserved. | All98cases/73methods pass, including6new PVR cases/3methods. Measured256-square base:131096bytes allocated/131072output (24overhead); full mip:177232/174760 (2472overhead). Full surfaces/PNG workspace remain; GUI/corpus/platform/release gates stay open. |
| NMT texture scan live localization | Committed c2e9757c: six complete scan messages retain resource keys and original source-name/count/error arguments through the existing scoped status owner. Scanners, authority, cancellation and retirement are unchanged. | Canonical NMT main c2e9757c8e7a85bd6a82fde46641e581ad49dacd / exact clean Shared4d4f00b4; four scoped paths committed, README/four inherited staged deletions and unrelated work preserved. | Portable/Windows Full313/293warnings,0errors,0changed-file findings; current PDBs1978/2123physical documents and exact48488byte embedded catalogs match. All four phase callers and519.63sec outer retired normally. No tests repeated; live language changes during scans, native/GUI and wider application/quality/platform/release remain open. [Qualification](../NeversoftMultitool/docs/validation/texture-scan-localization-20261023.json). |
| NMT Video live status localization | Committed `5718b657`: four complete messages retain resource keys and original filename/count/raw-error arguments through captured Shared workflow authority. | Video checkpoint `5718b657` uses exact Shared `4d4f00b4`; text-publication checkpoint `75184f53` documents qualified runtime `8fc33865` below; the current Python-tools checkpoint is `3534e797`. README, four inherited staged deletions and unrelated work are preserved. | Two app-only Full builds portable313/Windows293warnings,0errors/changed-hunk findings; current PDBs1978/2123physical documents and exact48744byte embedded catalogs match. No tests repeated for this presentation change. Five pre-existing Video warnings remain debt. Named actual mono centered-waveform/halfseek/navigation acceptance now passes separately; live localization and broader fidelity/platform/release remain open. [Qualification](../NeversoftMultitool/docs/validation/video-status-localization-20261023.json). |
| NMT transactional text publication | Runtime 8fc33865 commits twelve source/test paths using existing Shared staging and cleanup owners. Strict UTF-8, both source checks, cancellation, bounded encoding and retry before input remain explicit. | Document checkpoint 75184f53 follows runtime 8fc33865 at exact recorded/working Shared 4d4f00b4. The later 3534e797 Python checkpoint changes none of those runtime files; README and four staged deletions stay preserved. | Current portable/Tests/Windows Full 313/644/293 warnings, 0 errors and no changed-hunk findings; 24 source occurrences and normal deployed pairs qualify. All 34 distinct cases / 28 methods pass via 32 retained plus two fresh cases, 36 actual executions. Historical R1 S6966/645 warnings/passed=false remains. Both owner/log/lease/HOLD windows returned normally. No new GUI/corpus/fidelity/platform/release acceptance. [Qualification](../NeversoftMultitool/docs/validation/text-publication-shared-20261023.json). |
| NMT previous common implementation | Deck/palettes 1cc1b19c, streamed JAMDAT b46f05ac, bounded physical audio 7abf83ca and ordered video retirement 4f91cc84 are committed. | Canonical main e0504108d429a96e17310e57e34fd0b5f96339c2 is the handoff; qualified runtime 4f91cc84 used exact Shared e98f885c. | Runtime/Tests/Windows Full 313/644/293 warnings, 0 errors and 0 findings in 24 changed files. 26 fresh cases / 11 methods plus 455 source-matched retained cases / 224 methods form 481/235 aggregate, not one fresh run. Actual native THPS3 GBA deck image passes. GUI/cache, listening, animation/export and release gates remain open. |
| NMT console-kernel adoption | Shared Xenos address and Xbox ADPCM delegates, corrected stereo fixtures and adapter-policy tests committed in a31bf5ea70c35e6206aea048cbff63c7c1d4eeed. Superseded local kernel/address implementations removed after parity. | Committed checkpoint a31bf5ea used exact bab1bf0b; the newer playback checkpoint above pins 55aa9d7e. Four prior staged deletions and README7084c361 remain unchanged; all unrelated work is preserved. | Fresh Tests Full644/0, all212ordinarycases/120methods pass, WindowsFull496/0, zero affected diagnostics and source/PDB/deployment binding. Normal853.7second closure, no timeout/kill/cleanup failure. Original R1 remains failed/historical. The later playback checkpoint above adds Xbox registration; broader GUI, corpus, listening and release stay open. |
| OTV final conversion publication | Runtime `4dccdefd` uses existing Shared sibling staging for ordinary final files and supplemental manifests, with bounded cancellation and output-before-input cleanup. TEMP preparation, codecs, result ordering and overwrite policy remain. | Canonical main `4dccdefd`, exact clean Shared `22a374b7`; only three source/test paths and the existing handoff committed. All 179 inherited entries/README preserved. | All 20 cases / 13 methods pass; three app-only Full builds report 5/6/20 warnings, zero errors and no owned-file findings. Three bindings / 329 physical / four selected sources / 35 deployments match. All owners/readers/leases/HOLD returned normally at 02:14:11 UTC. Adds an output-sized copy and prepared-group plus destination temporary disk; per-file publication only. Physical output-close faults, whole transactions, GUI/corpus/performance/platform/release remain open. |
| NMT PSX source palette | Reviewed four-path candidate is applied: same physical record/parser/first matching CLUT returns immutable palette metadata through existing Shared inspection. Rendered/exported pixels and native transparency interpretation remain. | Uncommitted on main `c01b10e2`, exact clean Shared `8ff08964`; all 226 inherited entries/index/README preserved. | R1 portable wrapper reached its360second watchdog before a successful build or binding; rawqualificationac12ecec remains failed/safe=false, no XML and zero case credit. Additive ownership recoveryacb62ac4 at02:38:59UTC retires only the three recorded owners/readers/HOLD; it is not qualification. Fresh three-build retry and34cases17methods remain pending separate admission. Current inspector exposes colours/transparent-index descriptions; raw16/STP/location/rule evidence and GUI/source-replacement/wider acceptance remain open. |
| OTV original-DLS cache fingerprint | Committed `76ccc31c`: the parsed original supplies length/time metadata, and Shared final validation refuses known source replacement before publication. | Runtime `76ccc31c` is retained unchanged in current main `4dccdefd`, exact clean Shared `22a374b7`; all 179 inherited entries and README preserved. | All 12 cases / 9 methods pass. Three app-only Full builds report 5/6/20 warnings, zero errors and no affected findings; 329 physical / 9 selected source occurrences and 35 normal deployment paths match. Owners, readers, leases and matching HOLD returned normally at 02:00:07 UTC. Length/time collisions, post-validation race, separate SF2/metadata publication and application acceptance remain open. |
| OTV SF2 metadata cancellation | Runtime `85dace72` adds cancellation checks during existing metadata preparation; complete buffers, original ASCII/layout and PCM ownership are preserved. | Main `03debab6`, exact clean Shared `22a374b7`; two source/test paths and existing handoff/validation, 179 inherited entries preserved. | All 15 cases / six methods and four predecessor byte goldens pass; the private rename required no rerun. Runtime Full builds report 5/20 warnings with zero errors or writer findings. Retain compiled Tests Full six warnings and its unchanged PE/PDB. Three bindings / 35 deployments and normal retirement pass. Internal scratch cancellation is observed; public token wiring is source-reviewed. GUI/listening/performance/release remain open. [Qualification](../OTWINRe/docs/validation/sf2-metadata-cancellation-20261023.json). |
| OTV cache-admission cancellation | Runtime `a3a80215` preserves the existing cache/conversion/publication body and allows a waiting caller to cancel independently of the producer. Four new cases cover contention and cross-thread retry. | Two source/test paths are committed; original179 dirty entries/README and exact Shared22a374b7 remain. This is preserved-working-tree component qualification. | Three Full targets5/6/20warnings,0errors/affected/changed-hunk findings;8cases/6methods pass,3bindings/30deployments. Allowners/HOLD returned20:42:47UTC, rawconsumerfalse preserved. No measured latency/fairness, complete SF2+metadata transaction, cleanwholeHEAD, GUI/listening/performance/platform/release claim. [Qualification and cost](../OTWINRe/docs/validation/soundfont-cache-admission-20261023.json). |
| OTV NE audit metadata | Committed19e489a: bounded metadata streams reuse the existing NE resource grammar; whole-image audit buffering and duplicate resource/name parser removed. | Canonical OTVmain19e489a/exact clean Shared5fe04772; seven code/test paths, cost record and qualification receipt committed. README and other inherited work preserved. | Full portable/audit/Tests/Windows5/5/6/20warnings,0errors,0affected findings. All99cases/62methods pass, including24newcases/15methods; source/PDB/deployment and five retained dependency pairs match. Original-input lifetime now qualifies at6f04b40 below; GUI/corpus/platform/release gates remain open. |
| OTV audit original-input lifetime | Committed6f04b40: one admitted original feeds existing metadata/capture and borrowed exports; original read errors survive close failures and multiple failed owners retain ordered retries. | Canonical OTVmain6f04b403a322edc2f552bd4ce08d1c6034bf0356/exactcleanShared5fe04772; eight code/test paths, cost and qualification receipt committed. README/other inherited work preserved. | All160cases/103methods pass,29new/16methods. Full portable/audit/Tests/Windows5/5/6/20warnings,0errors/affected findings; nine bindings, executed deployment and retained products match. SDK RETURNED22:39CDT; GUI/corpus/platform/quality/release gates stay open. |
| OTV Shared failure-retirement integration | Committed `1ee5d012`: staged output/prepared storage retires before original cursor, group directory and source leases, including wrapped failures, early OpenRead errors and cancellation. | Canonical OTVmain `2c34a4e7` adds only the common-workflow handoff to runtime `1ee5d012`, recording exact clean Shared `22a374b7c464490f2f3b8395f37a1b083f869485`; ten source/test paths, cost, qualification and gitlink committed. README/five inherited files preserved. | Four Full targets437/5/6/121warnings,0errors/changed-hunk findings; corrected Tests-onlyFull6/0. All142distinctcases/95methods qualify through141retainedpasses+2freshvariants-1overlap. Original fixture failure and refused unstarted successor retained;144total executions include1historicalfailure. Nine current bindings and16retained producer files match. No broad rerun. GUI/listening/corpus/platform/quality/release remain open. [Qualification](../OTWINRe/docs/validation/retirement-adapters-qualification-20261023.json). Actual mono centered waveform/halfseek and Assets deselection navigation pass separately; native picker replacement/defaultchecks and actual stereo visible centering/approximate-half state now pass within their named scopes. Historical R3 UIA observation failure remains. R4 now passes the two open checks: shared and independent native half fractions0.5, caption0:09/0:19, plus direct read-only exclusive open of the old original while replacement stereo preview remains active. Root viewed the135806-byte actual PNG and accepts named stereo placement; one app/nine CLI owners/readers/lease/HOLD returned normally at 18:04:58 UTC. No listening/internal order/full GUI or release claim. [Prior partial evidence](docs/validation/otv-current-gui-20261023.json). [Two-gap acceptance](docs/validation/otv-open-checks-gui-20261023.json). |
| BMT DMP whole-job terminal status | Six source/test files and cost record committed unchanged by Bethesda as 2b15ac0fd. Captions wait for conversion plus optional packing; typed cancellation and busy/stale-progress repairs retained. | Peer cycle28 consumer integration is committed. Owner reports Bethesda stopped; the observed cycle30 test groups finished naturally. Preserve its controller, checkout, pin and outputs. | Peer reports cycle28 Full/default suite34273pass and Bucket-B/capture gates pass; root verified the exact seven-path DMP commit. Actual success/cancel/failure/optional-packing converter UI acceptance stays open. |
| BMT NIF/LAND/disc/export adoption and ASF adapter | Five coherent groups are committed: captured/selected terrain provenance and culling, bounded disc extents, authored NIF anisotropy, Shared export staging/retirement, and Shared first-audio metadata. | The original qualified runtime c994a2709 used exact Shared 4821b836; current main 373180c2 documents the later HMI/actor/catalog stack at exact recorded and clean working Shared 8647b296. All original 61 runtime/test paths and the gitlink are committed. README/CLAUDE/AGENTS remain preserved. | The original five Full builds passed 547/1991/859/16/17 warnings and zero errors; all 197 cases / 155 methods passed with no changed-hunk findings. Their source/PDB/deployment, PRI and shader proofs remain scoped to that snapshot. Current HMI/actor qualification is recorded separately below. Actual GUI, retail/corpus, music comparison, wider fidelity/platform/quality/release remain open. [BMT handoff](../BethesdaMultitool/docs/foundation-adoption-handoff-20261023.md). |
| BMT HMI publication and actor inventory provenance | Runtime commits 62d202862 and afc2b8af9 adopt existing Shared staging/retirement for music exports and preserve independent actor-source/item-defining/item-winning plugin provenance. Synthesis, inventory order, seeds and draws remain unchanged. | Canonical main 373180c2 retains the handoff for all 18 qualified HMI/actor source/test paths and exact recorded/working Shared 8647b296. All unrelated guidance is preserved. | Three app-only Full targets passed 547/1994/760 warnings, zero errors and no changed-hunk findings. All 105 cases / 75 methods passed; current source/PDB/deployments, PRI and shaders match. Every phase/reader/lease returned normally at 17:06:14 UTC. Raw R1 failure and raw R2 consumerQualified=false remain intact; accepted scope is code integration. Actor GUI, standalone defining-owner evidence, music listening, fidelity, quality/platform/release remain open. [Handoff](../BethesdaMultitool/docs/hmi-publication-actor-provenance-20261023.md). |
| BMT dialogue catalog publication | Runtime3c117102 commits the four qualified source/test paths: Shared generated Move/source-last cleanup replaces incomplete final-file writes; strict CSV encoding, original JSON platform newline and owner-aware settled cancellation are preserved. | Canonical main373180c2 adds the handoff to runtime3c117102 at exact recorded/working Shared8647b296. All39 source/guidance hashes remained exact through the runtime checkpoint; unrelated guidance and empty index preserved. | R1 portable/Windows Full546/759warnings0errors/current bindings/deployments retained; R2 Tests-only Full1994/0 with0changed-hunk findings and all22cases/11methods passing. All owners/readers/leases/HOLD returned normally18:17:08UTC. Raw R1false/20pass2newline-oracle failures and raw R2consumerQualified=false remain unchanged;44case executions include2historical failures. Scope is code integration, no stdout-byte/physical-close-fault/real voices/listening/GUI/fidelity/quality/platform/release acceptance. [Handoff](../BethesdaMultitool/docs/dialogue-catalog-publication-20261023.md). |
| Shared authored anisotropy and thumbnail identity | Committed canonical `4821b836`: existing sampler/native path, independent GLB/Blender bounded-loss reports and source metadata; thumbnail v9 includes display filtering, normal policy and successful optional-mip budget identity. | BMT runtime c994a2709 qualified these adapters at Shared4821; current HMI/actor stack now records exact Shared8647b296. Its four NIF adapter files and the LAND/export/ASF groups are committed; other consumer pins remain unchanged. | Current192distinct cases/56methods pass by composed R1/R2 receipts (279total executions). R3 rebuilt only three affected shader/deployment producers; strict native gate36checks/0failures passes. Two64pxPNGs,988bytes each, are byte-identical and independently viewed. All owners/readers/leases/HOLD returned normally; prior native compiler failure and raw warning debt remain recorded. All-role materials, world/frame cost, custom-point route, export appearance, consumers/platform/release remain open. [Qualification](docs/validation/authored-anisotropy-20261023.json). |
| Shared world-view controls overlay | Runtime 8647b296 commits six paths placing the actual world presenter inside the existing overlay stage and deriving help from active camera/selection mode. The BAR map route previously bypassed it. | BMT now records exact Shared 8647b296 in committed HMI/actor stack afc2b8af9; current source and deployed products passed the three consumer builds below. | Four canonical Full targets passed 187/324/57/108 warnings, zero errors and no changed-hunk findings; 66 cases / 18 methods passed. Separate actual BAR GUI pixels accept bottom-viewport placement, no legacy Notes pane, and Overlays hide/restore. One owned launch returned normally; two identical PNGs are one distinct visible state. Expanded help, themes, focus, picking, source replacement and whole-consumer/fidelity/release acceptance remain open. [BAR evidence](docs/validation/bmt-world-controls-overlay-gui-20261023.json). |
| Shared display filtering and ordinary texture views (D1) | Coherent36delivery paths plus3native coexistence repairs, including four approved catalog edits, original-component views and joint descriptor/byte admission. | Canonical source/native component checkpoint; no application pin changed. Generic preparation remains Declared; presenter/consumer interaction remains open. | Core/portableTests/renderer/Gallery Full187/57/107/288warnings,0errors; all91cases/37methods pass. Native worker1173checks/0failures,35PNGs7813bytes; eight-panel and independent255/188/225readbacks pass. Raw outer34count rejection retained; independent result reconciliation accepts worker/retirement. GUI, growth/fault coverage, consumers and wider gates remain open. |
| OTV owned-code 0BSD and canonical main | Root0BSD license committed1a04fea, preserving recorded third-party obligations and removing an unverified complete-inventory claim. | Main fast-forwarded59commits from94cd669d to1a04fea and switched at the same tree; reconciliation7513482 is retained by current runtime checkpoint6f04b40. | All33protected input/control hashes,10retained PE/PDB products and local changes preserved. No59-commit blanket acceptance, rebuild, GUI, public push or release claim. Third-party/dependency distribution gates remain open. |
| NMT owned-code 0BSD policy | Committed d998b3ac: existing0BSD root license proposal landed; project-owned Blender importer SPDX and local notice reconciled. | Canonical NMTd998b3ac follows qualified runtimeee9e03bd; exact Shared4d4f00b4 unchanged. Python AST is identical and no C# changes occurred. | Root working-license bytes, complete Blender GPL notice tail and3vendor-license/notice files preserved. No build/test/Blender repeat for comment/license changes. Imported/dependency/distribution clearance and platform/release gates remain open. |
| Dependency license source evidence | Committed673911d4 records Pfim0.11.2 MIT at its exact publisher release commit and the current Microsoft SDK EULA reference for both captured BuildTools versions. | Source/docs only; consumer pins, runtime code and notices unchanged. | All4captured nuspecs and retained evidence hashes match. Win2D exact binary terms, historical mutable URL terms, notice/payload eligibility and actual publish acceptance remain open;0application distribution gates cleared. |
| Managed project declaration graph | New read-only graph tool captures literal includes, conditions/branches, metadata edits and exact XML hashes. | Five canonical roots plus reachable pinned copies:83project files,113literal Include targets, one metadata edit; current consumer pins recorded. No app or pin changes. | Six Python semantic tests pass; independent System.Xml confirms114declarations/113Includes. Every literal target resolves. Conditions/imports/evaluated graphs, callable graphs and wider M6/release gates remain open. |
| NMT standalone sample-generator retirement | Committed125bb0d6 removes the21 already-deleted unused standalone project paths after source supersession review; six selected documentation/config paths preserve qualified history and current CorpusTool ownership. | Exact Shared4d4f00b4 and active app source are unchanged. The four prior staged deletions are deliberately included; all248 other inherited working entries remain exact, with only two reviewed documentation corrections. README and unrelated mixed hunks are preserved. | Source/reference retirement only; 227 inherited status entries remain, index is empty. Existing archive/unpack/chk-rename routes were already in HEAD. No corpus regeneration, payload integrity, complete old/new behavior equivalence, decoder/build/test/GUI/release qualification. |
| NMT inherited sample-path migration | Canonical commit 3534e797 reconciles 64 reviewed research locator/profile/CLI/import paths. Defaults resolve only when selected; explicit ROM/catalog roots retain authority, and validator report guards keep their selected source. | Exact Shared 4d4f00b4 is unchanged. All 64 qualified working-source bytes, 250 remaining status entries, README and the exact four staged deletions survive the explicit checkpoint. The mixed thps2_sprites locator/opcode file remains uncommitted; static HEAD/import comparison proves the checkpoint does not depend on that hunk. | One root-owned run passed all 22 synthetic methods in 0.706 seconds, no skips; frozen sources unchanged and temporary fixtures removed. Process/readers/lease/HOLD returned normally at 17:19:30 UTC. This is canonical working-source evidence plus a HEAD dependency comparison, not a separate clean-checkout or decoder/C#/GUI/corpus qualification. Mixed/golden/assertion/removal cohorts and whole M1 remain open. [Handoff](../NeversoftMultitool/docs/sample-path-locator-checkpoint-20261023.md). |
| Foundation worktree retirement | Ten completed merged working copies retired from canonical Shared .worktrees; source branches and Git history retained. | Current checkouts, pins, pending source, index and active input hashes preserved. Registered Shared worktrees reduced from 66 to 56. | 69.31 MiB of logical source/cache files removed; physical disk recovery not measured. Peer, external and evidence-bearing worktrees excluded. No SDK/test/GUI work was part of this cleanup. |
| Rendering/conversion and rollout | Existing rendering, animation, export and review work retained. Bethesda remains the rendering reference; AWE remains the visual-design reference. | Advanced fidelity proceeds independently of unrelated migration. OTV and unrelated consumer pins stay unchanged in this slice. | Reporter bounds, remaining fidelity, GUI/platform/publish checks, diagnostics, callable reviews, graphs, measured bottlenecks, duplicate retirement and licensing obligations remain open as recorded in the plan. |

## Active files and next actions

- **SDK ownership:** PSX R1 portable wrapper timed out at360seconds;
  raw qualification/outer safe=false flags and zero build/binding/test credit
  remain unchanged. Additive root recovery `acb62ac4` at02:38:59UTC verifies
  the three terminal/closed owners, completed readers, disposed controller/tasks,
  cleared root globals/leases and exact matching HOLD removal. This proves
  ownership retirement only. A fresh retry needs its own coordination/admission:
  Normal/two slots/1GiBphysical/4GiB CURRENT commit, unchanged60/240/120/30
  margins and SDK/app owner guards. The owner allows background builds with
  memory limits; no desktop interaction. No new SDK grant is implied here.
- **NMT:** canonical main `c01b10e2` commits script-export retirement through
  existing GUI/global CLI ownership, following mobile `764dc844`, DTRZ `b46c60b2`
  and Zodiac `52874667`. Exact recorded/clean working Shared `8ff08964` remains.
  Script scope passes51cases/40methods with Full313/642/293warnings, zero errors
  and no affected findings. Three current bindings cover5535physical/12selected
  sources and43normal deployments; independent `302f3c25`, root `82759d1d`.
  R1 Windows timeout/rawfalse and successful ownership recovery are preserved;
  R2 Windows-only continuation retained the two valid earlier producers.
  Prior mobile87distinctcases/44methods remain source-scoped evidence, not new
  script executions. All226 inherited entries/index/README remain;36 unrelated
  dirty compiled Tests prevent a clean-HEAD whole-consumer claim.
  GUI script cancellation/source replacement remains open. Historical R5 mono
  waveform centering/halfseek/navigation stays accepted at its recorded source.
  OTV default-bank fingerprint integration is now committed and qualified below.
  NMT's four-path PSX palette candidate remains applied (`c34e5862`),
  source-reviewed by `9beb903b` but not build/test-qualified. R1 hit the portable
  wrapper360second watchdog; no producer binding or XML/test credit exists.
  Original rawfailed/safe=false records remain; additive recovery `acb62ac4`
  proves returned ownership only. Fresh retry keeps34cases17methods,
  three app-only Full caps900/600/900 within a new2100..2400second window;
  source/cases/exact8ff and all226/index/README remain unchanged. No retry is
  assumed started or passed. Raw16/STP/location/rules remain retained data;
  GUI/source-replacement/fidelity/platform/release and M1/M6 stay open.
  Preserve the separate untracked, ownership-unconfirmed SafeDisc receiver cohort.
- **OTV:** ten source/test retirement adaptations and exact Shared `22a374b7`
  passed four Full targets and 142 distinct cases/95methods by composed results:
  141 retained passing cases plus two corrected method variants, one overlap.
  The original fixture failure and refused unstarted successor remain. Runtime/pin
  checkpoint `1ee5d012` is committed; README and inherited work remain unchanged.
  Doc-only handoff `2c34a4e7` records the applicable common routes and remaining
  adapter/fidelity/acceptance limits.
  Earlier mono centering, independent native halfseek and Assets deselection
  navigation remain accepted. R4 closes the two R3 gaps: structured stereo shared
  and native fractions both 0.5, plus read-only exclusive open of the old source
  while its exact replacement preview is active. Root accepted the 135,806-byte
  stereo PNG; all app/dialog/CLI/readers/lease/HOLD returned normally at 18:04:58 UTC.
  Raw R3 incomplete results remain historical. Listening/themes/accessibility,
  broader source replacement and full application/release acceptance remain open.
  Separate runtimea3a80215 now commits SoundFontCache.cs and its tests: waiting
  on the same monitor honors cancellation without disturbing the active producer.
  Protected hit/miss/conversion/publication body and four earlier facts remain.
  Three Full targets5/6/20warnings,0errors/affected/changed-hunk findings and all
  8cases/6methods pass;3bindings verify95/108/126source files and30normal deployed
  counterparts. All179 inherited dirty entries/README remain outside this twofile
  checkpoint and the index is empty. Exact22a374b7 remains recorded/working clean.
  Allowners/HOLD returned20:42:47UTC; rawconsumerQualified=false stays unchanged.
  This qualifies the preserved working-tree component; no cleanwholeHEAD, measured
  cancellation latency, complete SF2+metadata transaction, native/GUI/listening/
  performance/release claim. Docmain71caae0 updates the existing handoff and scoped qualification/cost review, preserving the earlier dated suffix.
  SF2 metadata cancellation runtime `85dace72` and document main `03debab6`
  commit two source/test paths and the existing handoff/qualification. Original
  request tokens reach INFO/PDTA model traversals, records and bounded scratch
  writes. Complete metadata still precedes public output; full ASCII.GetBytes and
  ToArray allocations, PCM/model ownership and encoding policy stay unchanged.
  R1 passed 15 cases / six methods, including four predecessor byte goldens.
  R2 changes only a private helper identifier; exact reverse reconstruction proves
  unchanged bodies, parameters and all other bytes. No cases rerun. Current runtime
  Full builds report 5/20 warnings with zero errors or findings in the writer.
  The compiled Tests Full six-warning record remains from R1, including inherited
  xUnit1051. Its unchanged PE/PDB had only an incremental five-warning deployment
  pass in R2. Three current bindings cover 329 occurrences and 35 normal deployments.
  The old S4136 rows and raw pass remain historical. All 179 outside entries, index,
  README and exact clean pin22a374 remain; no clean whole HEAD,
  empirical public mid-preparation injection, bounded total metadata memory, measured
  cancellation latency, GUI/listening/performance/platform/release claim.
  [SF2 qualification](../OTWINRe/docs/validation/sf2-metadata-cancellation-20261023.json)
  separates retained tests, fresh producers and unchanged resource seals.
  The two-path original-DLS fingerprint fix is committed as `76ccc31c` with the
  existing handoff. All 12 cases / 9 methods pass; three app-only Full targets
  report 5/6/20 warnings, zero errors and no affected/changed-hunk findings.
  Three bindings cover 329 physical / 9 selected source occurrences and 35 normal
  deployment paths. Raw consumerQualified=false remains unchanged. Independent
  assessment `f43880a9`, root assessment `e6a86aeb`, delivery `e09a6fd1` preserve
  all 179 inherited entries, README/index and exact clean `22a374b7`.
  The original parsed handle supplies length/time through final validation;
  length/time collisions, the post-validation race and separate SF2/metadata
  publication remain limits. No GUI/listening or whole-consumer acceptance.
  Final conversion publication is now committed as `4dccdefd` with the existing
  handoff. All 20 cases / 13 methods pass; portable/Tests/Windows app-only Full
  builds report 5/6/20 warnings, zero errors and no affected findings. Three
  current bindings cover 329 physical / four selected source occurrences and
  35 normal deployments. Independent `307e6007`, root `a9d35dfc`, delivery
  `5c9c5feb`; raw consumerQualified=false remains. All 11 children, outer owners,
  readers, leases and matching HOLD returned normally at 02:14:11 UTC, with
  same-root idle proof `6f537d9f`. All 179 inherited entries and exact clean pin
  remain. Ordinary outputs and supplemental manifests use pinned Shared staging,
  retaining TEMP preparation, partial confirmations and overwrite policy. The
  output-sized copy uses requested 64 KiB scratch plus existing buffers. The
  full prepared group can coexist with published files and one active destination
  sibling; extra transient disk can approach the group total. This is per-file
  publication, with no whole transaction, physical output-close-fault, performance,
  corpus, native/GUI, platform or release acceptance.
- **Shared:** authored anisotropy/export/cache identity is committed as
  `4821b836a68d686455f34cc1e48e5a06d060213f`:192distinct managed cases/56methods
  compose R1/R2 evidence;279total executions include repeats. The HLSL-only R3
  repaired strict runtime compilation and rebuilt three affected producers only;
  no tests repeated. Native36checks pass and two64pxPNGs match byte-for-byte.
  All owners/readers/leases/HOLD returned normally. Original failure, raw warning
  debt and broader material/world/performance/export-appearance limits remain.
  World-overlay runtime 8647b296 commits the six reviewed paths. Four Full targets
  (187/324/57/108 warnings, zero errors) and actual 66 cases / 18 methods pass with
  normal R3 owner/HOLD return. BMT adoption is committed at exact8647b296 and
  actual BAR pixels accept placement and Overlays hide/restore; expanded help,
  themes, focus, picking, source replacement and wider acceptance remain open.
  Normalized RGBA8 runtime707bdc88 and RGB24 runtime8ff08964 have portable
  qualification; complete Image and decoding remain on existing paths.
  The RGBA16 ordinary-array/slice fast path is committed as runtime9594ac43,
  retaining the byte-exact fallback for every MemoryManager and its later-row
  read failures before output. Two Full builds206/291warnings/zeroerrors and
  all71cases/43methods pass with no changed-hunk findings. Source bindings,
  normal deployments and owner return qualify this portable component only.
  ImageSharp remains required; no16-bit performance or consumer claim follows.
  NMT's recorded/clean8ff pin excludes RGBA16. Reporter remains
  declined at0.0005241229090158421 against0.0005; the October23 diagnostic refuted
  translation dominance and established no tighter bound. A proposed two-edge
  identity cannot be evaluated from retained final boxes without its original
  point/local/reference tuples; it is not a tighter bound. No further query queued.
- **Bethesda:** the external session is stopped for usage. Canonical main373180c2
  documents qualified dialogue runtime3c117102 over HMI62d202862 and actor
  provenanceafc2b8af9, at exact recorded and clean working Shared8647b296.
  The earlier LAND/disc/NIF/export/ASF197case qualification is retained at its
  recorded source; later HMI/actor105cases/75methods and dialogue22cases/11methods
  have separate current bindings and normal owner returns. Raw initial failures,
  warning debt and consumerQualified=false flags remain preserved; scoped code
  integration is accepted. Guidance and inherited controller/outputs are untouched.
  Actor/dialogue GUI, music listening, retail/corpus, wider fidelity/quality/
  platform/release remain open. Gain/sample math and music comparison are unchanged.
- **Desktop:** the specific October 23 10:00 CDT window has expired. The owner
  explicitly allowed UI automation while away at 11:08 and said this authorization
  survives compaction; it remains valid unless revoked. Any run still requires
  fresh bounded admission/coordination. Earlier NMT mono owners returned normally.
- **Report:** the encoding/queue repair and current summaries are live at
  http://127.0.0.1:8768/, review server108216 (01:36:36UTC). All88 feedback
  events/80 latest item answers remain byte-exact;24 encoding-broken matches
  were restored. Existing open-page save token is retained; no forced reload.
  All reviewed samples default to history, including issue notes; genuinely new
  evidence stays queued. The corrected BMT BAR bottom-overlay capture is a new
  review card with its actual older capture epoch and owner acceptance pending.
  No native desktop interaction occurred during this page repair.
Historical scheduling, evidence and source-specific active-file notes are retained
in [the October 23 working history](WORKING-HISTORY-20261023.md).

## Owner review

The refreshed [checklist and item feedback page](http://127.0.0.1:8768/) contains
48 requirements and39sample cards,152aliases and66inline examples
(58images, seven audio clips and one video). All86 prior item baselines and
150prior aliases were preserved when adding the actual BMT BAR replacement.
Current progress overlays now match the recorded application checkpoints;
old feedback never approves changed replacement evidence.

The encoding repair restored66display strings and24original feedback matches.
All88 events remain unchanged (SHA-256
`5ac9839675ad1490ab95a5a91a5f1120fbe3dd26e5c6ae6a4cd9078a0f6c3fdf`),
with80current saved item answers and zero orphaned earlier answers. Reviewed
sample cards are hidden by default, including reviewed notes/issues; the history
toggle reveals them. At deployment six new cards awaited review and33sample
cards were in history. Dirty/pending edits remain visible. A compact follow-up
list retains the unfixed BMT music issue and links superseded Notes-pane/NMT
seekbar complaints to their replacement evidence. Owner replacement acceptance
and whole-GUI acceptance remain open.

Only the existing loopback review service was restarted. Feedback was not
submitted, rewritten or replayed; the existing page token and all media source
files were retained. The owner's open tab was not forcibly reloaded.
[Encoding/queue receipt](TestOutput/foundation-owner-review-20261018/encoding-queue-repair-20261023/activation.json).
[Current-summary receipt](TestOutput/foundation-owner-review-20261018/current-summary-repair-20261024/activation.json).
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
[Component note](docs/shared-written-local-contraction-20261019.md). The historical
pre-`b984fd01` bound remains recorded, but the current-source successor below now
supersedes its missing-query status. Full certified animated conversion remains
unaccepted. [Historical evidence](docs/validation/animation-bound-tightening-20261017.json).
The latest reduced Reporter query returned normally on October 23 at 23:24:54 UTC. Its position bound remains `0.0005241229090158421`, above the unchanged `0.0005` tolerance, with the same signed-cut winners at depths 6/2/6 and 436,094 source-work units / three attempts. The joint-edge experiment `dfe092dc` passed 15 focused cases / eight methods and two Full builds (191/324 warnings, zero errors; four structural exact-comparison findings separately reviewed), but demonstrated no real-model improvement. It was withdrawn in `25d33818`; all four source/test files match their pre-experiment bytes. Its built Core/Tests and query bindings are historical experiment evidence, not qualification of the restored canonical source. No full conversion or additional point query ran. The exact nonwinning joint interval/fate remains unknown; the smallest future datum is its depth-2 Y status and two endpoints. Unrelated application migration continues. [Experiment and actual result](TestOutput/reporter-winner-operands-20261023/joint-edge-experiment-summary-r1.json).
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
  [BMT handoff](../BethesdaMultitool/docs/foundation-adoption-handoff-20261023.md),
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
