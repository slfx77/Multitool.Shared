# Current implementation work

Updated October 20, 2026. All six milestones, original requirement identifiers,
TB1-TB6 and accepted additions remain in scope. Implementation, consumer adoption
and acceptance are separate; no milestone is complete across all four applications.

Canonical Shared is Git-tracked at `C:/dev/Multitool/Multitool.Shared`.
Applications consume their recorded submodule commits. Use this file for current
work and [INTER-SESSION.md](INTER-SESSION.md) for live ownership and build scheduling.

## Current work

Latest results (October 20): Xbox prepared-byte bounded PCM passes focused
portable qualification at executed source `794157b6`, implementation
`0e783c27`, exact Shared `15d3458e`. Full runtime: 315 warnings / 0 errors in 153.98 s and
tests: 632 warnings / 0 errors in 111.95 s have zero component findings; all 65 cases / 34 methods pass with
0 failures / 0 skips in 2.396 s. Seven documents/nine source occurrences and actual
producer/deployed payload binding pass all component gates. This adds no
Windows/native/listening, corpus/platform or release acceptance.
[Source-bound results](docs/validation/nmt-xbox-pcm-qualification-20261020.json).

NMT's controlled Audio 9 remains 9 / 9 with normal exit/settled cleanup; its two
reflection findings and broader playback remain open. Prepared-SND R2 remains
60 / 60 cases / 30 methods with source binding and a passing warmed allocation assertion,
retaining the accepted R1 runtime. Their previous failures remain historical.

AWE `b5e394bc`, exact Shared `3f35ea72`, commits the independent
image-preview cancellation/owner failure repair. Its three new controlled cases
are UNBUILT/UNEXECUTED; older R2 (52 / 52 cases) and Windows (256 warnings / 0 errors) are not promoted to this
source. [Scope](../AweMultitool/docs/archive-image-retirement-failures-20261020.md).

OTA prepared-byte synthesis at 697368c61d8b565b53495a263494ae9efaed76ec is a separate committed source-only checkpoint, unbuilt/unexecuted. The producer working-buffer estimate is 64 KiB instead of the previous 26,460,000-byte full PCM buffer; public array-returning APIs remain. The focused inventory declares 25 cases / 17 methods, all unrun.

Foundation's Xbox workload is terminal and RETURNED 08:37 CDT. Bethesda reports
cycle 26 `f33894739`/`8cc1ac444`; DESKTOP RESERVED 08:37 CDT for S1/S2
ControlGallery builds/probes in its own worktree. Its 26 Shared paths remain
protected. Fresh Foundation SDK/native admission waits for explicit release.
Bitmap 13 is sealed but deferred/unexecuted. The committed image probe
`794157b6` is unbuilt; snapshot-cleanup failure remains OPEN and full/overall
ten-item acceptance remains false. No unchanged app, Core 33, SND 60, VAB/KAT 154,
Video 26 or Audio 9 rerun is implied. Retained Windows app`caacf744`/exact
`15d3458e` and newer portable products keep separate identities. Broader
fidelity, GUI, quality, licensing and platform/release gates remain open.

| Component | Implementation and integration | Acceptance and next action |
| --- | --- | --- |
| NMT SFX cue and VAB metadata input | Qualified source `cfa4b084`; exact Shared `15d3458e` unchanged. | Portable runtime/test builds, 88 cases and 9-document/11-occurrence binding pass. R11 controlled Audio9 now passes 9/9 with normal exit/cleanup; real decoding/listening and broader playback remain open. [Evidence](docs/nmt-sfx-streaming-qualification-20261020.md). |
| NMT prepared-SND bounded PCM | `a4f3884c` removes the full decoded PCM array from prepared-byte conversion through the existing bounded writer. Public decoder/source routes and exact Shared pin remain. | R2 test-only Full632/0 has zero component findings; 60/60 cases/30 methods and 5-document/6-occurrence binding pass. The warmed allocation assertion passes, without an exact allocation value or whole-process memory claim. Accepted R1 runtime Full315/0 is reused unchanged; original R1 test-quality failure stays historical. [Scope](../NeversoftMultitool/docs/snd-prepared-bounded-pcm-20261020.md). |
| NMT prepared-Xbox bounded PCM | Implementation `0e783c27`, executed source `794157b6`, exact Shared `15d3458e`; metadata checkpoint `fa67adf8`. Existing bounded writer, full-header validation/public Decode/input-array behavior remain. | Full runtime: 315 warnings / 0 errors in 153.98 s, tests: 632 warnings / 0 errors in 111.95 s, zero component findings;65 / 65 cases / 34 methods, 0 failures / 0 skips, in 2.396 s and7 documents / 9 source occurrences in binding pass all component gates. The source estimate of 149,504 bytes of live working buffers is not a measured process-memory bound. Native, corpus/platform and release gates remain open. [Evidence](docs/validation/nmt-xbox-pcm-qualification-20261020.json). |
| NMT bounded selected-VAB/KAT PCM | VABdfcfeb40 and KAT49c6b7fb retain bounded PCM windows, public decoders, names/rates, skip/preflight/direct-output policies and source ownership. Runtime hashes are unchanged by test repairfd882258. | R3 test-only Full632/0 clears all30 affected findings;154/154cases/76methods and13document/17occurrence source binding pass at2d683fa3. Accepted R2runtime315/0 and its original evidence are retained, not rebuilt. Mutable reread/partial-output, native playback and release limits remain explicit. [VAB scope](../NeversoftMultitool/docs/vab-bounded-pcm-20261020.md), [KAT scope](../NeversoftMultitool/docs/kat-bounded-pcm-20261020.md). |
| Shared native codec fallback classification | Reuses existing operational type/HRESULT exclusions across category, track-status and contextual profile factories. Public APIs, provider order and top-level error policy remain. No consumer pin change. | R3 Full322/0, zero changed-source findings; all33cases/8methods pass with zero skips/failures and3document source/payload binding. Qualified0a6ab053/d624a831; consumer adoption and actual native fallback remain open. [Scope](docs/native-media-operational-fallback-20261020.md). |
| Shared vertex attributes and workflow controls | Qualified code commit `04ba9b19`. Typed GLB accessors/import, compact diagnostic counts and retained native path editor/action slots are implemented. Application pins are unchanged. | All 252 selected tests, portable builds and Windows ControlGallery build pass. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployment comparisons match. Consumer adoption, native interaction, real-game fidelity and M6/release gates remain open. |
| Shared nested range cancellation | Canonical main `646e7c1c` repairs cleanup of canceled nested borrowed cursors; genuine disposal/physical-restoration failures stay observable. AWE compatibility pin `d1f72e69` contains exactly the same three source/test blobs. | Full Core test-project build 766/0, all 9 range cases pass (2 new), zero owned diagnostics; normal process/lease closed. Original AWE cancellation assertion now passes unchanged. |
| Shared observed-stream retirement | Canonical repair `4876008d` is adopted in AWE `863d9ec3` through exact compatibility pin `7fac4c6a`, with the same four qualified Git blobs. | Original Shared66 checks and actual AWE61 portable/Windows/deployed Media binding pass. Two inherited observer warnings remain recorded; broader native lifecycle/release acceptance remains open. |
| Shared gallery mode restoration | Source checkpoint `b64bd553` extends the existing viewport-qualified observer to mode returns. A follow-up preserves a pending mode/reset request's viewport and cancellation authority through immutable publication; three composition observations supplement the earlier three. Original trace labels, prior checks and actual11 tolerance remain. | Unbuilt/unexecuted and not adopted by AWE. Static review is clear; the prior AWE List-return failure remains open, and its cause is not established by this correction. A source-hashed addendum covers the changed callables and reuses only byte-identical prior bodies. [Scope](docs/gallery-mode-scroll-restoration-20261019.md). |
| Shared original-export input retirement | Runtime `a4f4a914` uses bounded staging and ordered input/output ownership; AWE adopts exact compatibility pin `3f35ea72`. | Core Original35 pass within retained 144/144. Current AWE Original30 pass within R2 52/52; Windows and actual deployed source binding pass. Native, analyzer and release gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| AWE original-export source retirement | Runtime `6b213993` is retained in qualified `3fa18acc`, exact recorded/working Shared `3f35ea72`. GUI and CLI retain original errors and failed cursors before their source. | R2 passes all 30 Cabinet/CLI cases within 52/52, test-project build 22/0 and Windows 256/0. Actual producer/deployed source binding passes. GUI lifecycle, CLI-seam analyzer and published CLI acceptance remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared passive failed-input transfer | `RetainFailed` from `66674d10` is included in `a4f4a914` and adopted through AWE exact `3f35ea72`; passive registration reuses existing identity and retry behavior. | All 20 collection cases pass within retained Core144; actual AWE Windows integration/binding now passes. Native behavior and quality/release gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared prepared-media storage retirement | Committed `a4f4a914` reuses staged export in all three preparation paths; failed output, exact temporary, nested storage and original source retain ordered retry ownership. | Retained Core Full 759/0, 144/144 cases and three PE/PDB pairs remain valid. AWE R2 52/52, Windows and seven actual producer/deployed pairs pass. Native/GUI lifecycle and recorded analyzer findings remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| Shared staged-output test fixture base disposal | Source-only correction adds the two required base-disposal awaits in `StagedOutputTestStorage.cs`. Failed closes still throw before base cleanup; successful close/retry counters and all test assertions are unchanged. Production source and consumer pins are unchanged. | Actual CA2215 clearance is unverified. A future protected-runtime test-only build and the six existing fixture-using methods / ten cases remain pending. Older Core144 receipts stay attached to their original test source. [Scoped correction](docs/staged-output-fixture-base-disposal-20261019.md). |
| AWE Files preview input retirement | `3fa18acc`, exact recorded/working Shared `3f35ea72`, adopts pre-return storage markers before cursor/source. Its successor change only guards test teardown after successful directory removal. | All 22 preview cases pass within R2 52/52; Windows 256/0 and actual source binding pass. R1 51/52 failure remains historical. Native retry/cancel/replacement/shutdown and analyzer gates remain open. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| AWE image-preview retirement failures | Source b5e394bc / exact Shared 3f35ea72 preserves sole failures and aggregates independent cancellation/owner originals through ordinary await; drain, prepublished reentry task, source-last and explicit retry remain. | Three new controlled cases/class: 9 cases / 6 methods are UNBUILT/UNEXECUTED. Original five tests/six cases and historical qualification remain unchanged; no GUI/payload acceptance follows. [Scope](../AweMultitool/docs/archive-image-retirement-failures-20261020.md). |
| NMT map input retirement | `dfbf76283de8f76f2081507ce34a3f22c957470c`, unchanged exact `0a2093e6`, uses pinned Shared retirement. Concurrent clears share a prepublished task; all tile siblings retire before encompassing source leases. | R2 Full Windows build 293/0 in 3m55s; the actual LevelsTab document matches its Windows PE/PDB pair. Eight bounded native observations remain unexecuted. No new portable/test or complete dependency-binding claim. [R2 evidence](docs/prepared-input-retirement-r2-20261019.md). |
| NMT prepared playback storage retirement | Runtime785fd9c8, test cleanup e9a023cf, qualified current source935bf2f7/exact15d3458e. Four audio/input adapters retain failed storage before source retirement. | R3 protected-runtime test-only632/0 and112/112cases66methods pass, clearing seven changed-test findings. One new testPE/PDB/four docs matches execution; the prior13-pair runtime proof remains historical. Windows293/0 and four new UI driver bindings pass separately. Native playback and broad acceptance remain open. [Evidence](docs/foundation-source-qualification-20261020.md). |
| NMT Audio root-source retirement | Runtime485f5389 uses pinned Shared retirement;2d683fa3 adds detached localization and real probe context. R9 binds currentcaacf744/exact15d Windows app2 and probe4 documents. | Retained app Full293/0 has zero changed-driver findings. R11 probe Full23/0 and four-document binding pass; native73800 passes 9/9, normal exit0/processAbsent/leaseReleased/cleanupFailures0. Every observed synchronous callback joins the published task; callback count is not logged. Two S3011 reflection findings and broader playback remain open. R9/R10 failures remain historical. [Scope](../NeversoftMultitool/docs/audio-source-retirement-20261019.md), [current evidence](docs/foundation-probe-fallback-qualification-20261020.md). |
| NMT Texture/Scripts/mesh scan root-source retirement | Texture0a52eaa4; Scripts and shared Mesh/Levels scan935bf2f7/exact15d. Pinned Shared retains/retries failed roots. Scripts preserves projection barriers and independent export leases; Mesh excludes active preparations from retirement. | Windows293/0 and actual PE/PDB bindings for all three sources pass with no source warning. Actual callbacks, held readers/exports, reentrant/interrupted preparation and replacement/shutdown remain open; Audio's controlled passing probe does not qualify these other tabs. [Evidence](docs/foundation-source-qualification-20261020.md). |
| NMT physical VAB cue metadata | Source621d973b, exact15d3458e, replaces the active physical whole-bank metadata array with a borrowed-stream prefix capped at67,616bytes and actual EOF length. Raw tone mapping and byte-bank precedence remain. | Its24 cases pass in retained SFX88 at cfa4b084; source/payload binding passes. GUI/archive bank arrays remain. The metadata read intentionally cannot observe unused tail-I/O failures. The later selected-waveform writer is now qualified within R3's154cases as recorded above; native playback is separate. [Scope](../NeversoftMultitool/docs/sfx-vab-tone-prefix-20261020.md). |
| NMT physical SFX cue-table streaming | Sourcecfa4b084, exact15d, removes physical whole-file cue arrays and makes existing byte/N64 entry points use the same grammar. Parser scratch is fixed4112bytes; retained rows remain O(cues). Complete tail validation, exact errors and late-I/O precedence remain. | Its24 new cases pass within actual SFX88/46 at cfa4b084 with source/payload binding; the cohort includes the earlier prefix24, public compatibility, termination and synthetic layout checks. Ten corpus methods are explicitly omitted. [Scope](../NeversoftMultitool/docs/sfx-cue-streaming-20261020.md). |
| Shared original-filename media staging | Canonical `7882515f` adds `CreateWithFileNameAsync` to the existing bounded copier/storage/retirement owner, preserving decoder-significant leaf spelling and earlier API defaults. | Source `0d0d0b53` passes Media291/0 and81cases, including37additions, zero component findings. NMT `de0a682a` adopts exact compatibility `0a2093e6` with26focused cases, Windows293/0 and actual binding; native codec/sharing/playback acceptance remains open. [Evidence](docs/shared-original-input-qualification-20261019.md). |
| Shared immutable browser tiles | Canonical repair `f8d6795d`, adopted by AWE `cfe84f8` through exact `2ab6abe0`, retains publication targets during provisional extent contraction. | Windows 788 warnings/0 errors and 16 current bindings pass. Default-off actual batch: 4 pass, 1 fail, 6 unreached. Outfit List scroll now stays 100%; returning from thumbnails to List resets to 0%. That separate mode-restoration defect remains open. The three new trace S3358 findings are gone; older diagnostic debt remains. [Evidence](../AweMultitool/docs/model-inspector-retention-20261019.md). |
| AWE Recovery cleanup | Committed in `863d9ec3`: failed audio input cleanup retains its original shutdown, independent successful drains permit explicit continuation, and MainWindow includes the source owner in closure. | Corrected Full Windows build43/0 and actual source binding pass, no application diagnostics. Forced native cleanup failure/retry and final GUI closure remain open; portable61 does not execute the Windows-only continuation. |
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
| NMT Bitmap source retirement | `ec574ebc` reuses pinned Shared9dc's failed-source registry; early native failures retain their pending-first-attempt queue. | R2 Windows 292/0 and actual source/PDB binding pass. IDE0011 at line 262 remains actionable and open. The separate Bitmap 13 cohort is sealed but DEFERRED/UNEXECUTED; Xbox qualification did not execute it; Video26 does not qualify Bitmap. Native reset/replacement/failure acceptance remains open. [Source](../NeversoftMultitool/src/NeversoftMultitool/App/Tabs/BitmapConverterTab.xaml.cs). |
| NMT browser retirement | Four browser adapters `fddda032`/`8dab4156` and Video runtime `18425b74` reuse pinned Shared9dc; tool-only `be8bc3e2` supplies current probe codec registration. Evidence checkpoint `71ae0ae0`. | Four-browser Windows289/0 and four actual source documents pass. Video App build292/0 is preserved; probe-only17 NU1900/0 build42.79s and all 26 controlled native observations pass, sixteen qualified payloads unchanged. Real playback and complete outer-tab shutdown remain open. [Result](../NeversoftMultitool/docs/video-thumbnail-retirement-20261019.md). |
| NMT shared texture alpha | Committed `f7b24458` removes the duplicate root-frame alpha scan through pinned Shared, preserving PNG bytes, priority and advisory failure policy. | Portable939/0, five cases, Windows289/0 and ten actual source bindings pass; zero component findings. Native material/GUI/pixel fidelity and broader quality/release gates remain open. |
| OTV MIDI and SF2 admission | Committed `ed3e953` preserves producer failures/success-only flushing and validates SF2 chunk extents before MeltySynth allocation. Missing namespace import repaired; exact Shared `5fe04772` unchanged. | Unbuilt/unexecuted source checkpoint. The old 60-case draft remains historical; a successor is required before execution. Valid banks still allocate decoded samples. [Scope](../OTWINRe/docs/midi-sf2-source-reconciliation-20261020.md). |
| Bethesda | Peer reports cycle 26 committed f33894739 / 8cc1ac444. DESKTOP RESERVED 08:37 CDT for S1/S2-overlay ControlGallery build/probes in its own worktree. | Peer owns BMT and 26 Shared overlay paths; source/pin/process/admission work stays peer-owned. Fresh Foundation SDK/native queue waits for explicit release. No BMT checkout or payload audit is implied by this metadata update. |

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

## Active files and prepared checks

- **AWE source-only follow-up:** b5e394bc image-preview retirement failure preservation; three new cases remain unbuilt/unexecuted. Exact3f35ea72 is unchanged. Future qualification is separate from Xbox/Bitmap; no SDK/native queue is started.

- **Current NMT work:** Xbox: 65 cases / 34 methods are portable-qualified at 794157b6 / implementation 0e783c27 / exact Shared 15d; fa67adf8 records its scoped results. OTA prepared-byte synthesis at 697368c61d8b565b53495a263494ae9efaed76ec is a separate committed source-only checkpoint, unbuilt/unexecuted. The producer working-buffer estimate is 64 KiB instead of the previous 26,460,000-byte full PCM buffer; public array-returning APIs remain. The focused inventory declares 25 cases / 17 methods, all unrun. Bitmap 13 remains sealed/deferred/unexecuted; image probe 794 is unbuilt and full coverage false. Retained SND 60/Audio 9 and Windows caacf744 keep their separate receipts. No fresh SDK/native queue before peer release. README, 25 locks, four inherited staged deletions and unrelated source stay protected.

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

## Consumer checkpoints

These observed source and pin identities do not refresh older test evidence.
Each receipt remains tied to its actual tested source.

| Consumer | Checkout baseline | Recorded / working Shared pin |
| --- | --- | --- |
| AWE | Current b5e394bc image-preview failure preservation and 3 new cases are source-only/unbuilt/unexecuted. Retained 3fa18acc R2: 52 / 52 cases, test build: 22 warnings / 0 errors, Windows: 256 warnings / 0 errors, and 39 source occurrences remain historical for their exact original source; gallery/List-return and GUI/release gaps stay open. | Recorded / working 3f35ea72f41c3da85a5e177b79feee786f32e930 / same. |
| NMT | Current metadata/source checkpoint 697368c6: Xbox: 65 cases / 34 methods qualified at executed source 794157b6, implementation 0e783c27 / exact Shared 15d, with source binding. OTA prepared-byte synthesis at 697368c61d8b565b53495a263494ae9efaed76ec is a separate committed source-only checkpoint, unbuilt/unexecuted. The producer working-buffer estimate is 64 KiB instead of the previous 26,460,000-byte full PCM buffer; public array-returning APIs remain. The focused inventory declares 25 cases / 17 methods, all unrun. Image probe 794 remains unbuilt/full coverage false; Bitmap 13 sealed/deferred. Windows app caacf744 and prior results keep their original sources. | Recorded / working 15d3458e67a4feb407f10175684ff40049069606 / same. |
| OTV | `ed3e953287ab8f2cd38d1e1c661b8c6507650f14`, source checkpoint only. Six inherited dirty paths and25locks preserved. | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same. |
| Bethesda | Peer-reported cycle 26 commits f33894739 / 8cc1ac444; DESKTOP RESERVED 08:37 CDT for S1/S2 overlay ControlGallery chain in own worktree. | Peer retains pin and 26 Shared-path ownership; no current checkout/pin/payload audit by Foundation. Canonical mailbox controls release. |

## Owner review

The [checklist and feedback page](http://127.0.0.1:8768/) retains 48 requirement
rows,22 sample cards and31 inline references (26 images,4 audio,1 diagnostic
video). Source/results notices include actual R11 Audio9, SND R2 and the unbuilt Xbox/OTV checkpoints. All70 original item objects and13 saved feedback events stay
intact; no new visual, playback or conversion evidence is claimed by this update.
Feedback SHA is `1eaf4d9ade8b121b8f7f4ebabd83a7dcf7cf67752bf52d1c6e4e57d67ddf3b8e`.
The controlled handover retains the token so open pages can keep saving feedback.
A voluntary refresh reveals current notices; no browser reload or media copy.

Current AWE evidence separates outfit List100-to100 success from List-return
100-to0 failure and six unreached checks. The inspected native images show source
rest/bind appearance, five warnings and zero animation clips. They do not establish
portrait/idle, engine-shading or exported-file fidelity. Earlier EOM lighting,
THPS3 alpha, GLB/Blender and audio/video samples retain their own dated coverage.
Existing answers do not approve newly linked evidence.

[Current activation receipt](TestOutput/foundation-owner-review-20261018/prepared-review-r11-snd-qualified-20261020/activation.json)
records the new service identity, exact catalog hash and feedback continuity after activation. Previous activations,
images and receipts remain at their original paths. The append-only feedback log
is `TestOutput/foundation-owner-review-20261018/TestOutput/owner-review-feedback/feedback.jsonl`.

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
Reporter successor `TestOutput/written-local-point-contraction-20261019/reporter-current` passed source review but its passive binding attempt exited1 because the retained host DLL/PDB are absent. Reader/Processing bindings are partial only; no final qualification, game-input read or query occurred. Existing source and receipts remain. Rebuild the small host, seal a successor manifest/binding plan pointing at its new output, then run the one reduced-window query in a coordinated slot. Rebuilding alone leaves the current manifest pointing at the missing historical host; no full conversion or tolerance change is needed for this diagnosis.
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
