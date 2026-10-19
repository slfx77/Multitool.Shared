# Current implementation work

Updated October 19, 2026. All six milestones, original requirement identifiers,
TB1-TB6 and accepted additions remain in scope. Implementation, consumer adoption
and acceptance are separate; no milestone is complete across all four applications.

Canonical Shared is Git-tracked at `C:/dev/Multitool/Multitool.Shared`.
Applications consume their recorded submodule commits. Use this file for current
work and [INTER-SESSION.md](INTER-SESSION.md) for live ownership and build scheduling.

## Current work

| Component | Implementation and integration | Acceptance and next action |
| --- | --- | --- |
| Shared vertex attributes and workflow controls | Qualified code commit `04ba9b19`. Typed GLB accessors/import, compact diagnostic counts and retained native path editor/action slots are implemented. Application pins are unchanged. | All 252 selected tests, portable builds and Windows ControlGallery build pass. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployment comparisons match. Consumer adoption, native interaction, real-game fidelity and M6/release gates remain open. |
| Shared nested range cancellation | Canonical main `646e7c1c` repairs cleanup of canceled nested borrowed cursors; genuine disposal/physical-restoration failures stay observable. AWE compatibility pin `d1f72e69` contains exactly the same three source/test blobs. | Full Core test-project build 766/0, all 9 range cases pass (2 new), zero owned diagnostics; normal process/lease closed. Original AWE cancellation assertion now passes unchanged. |
| Shared observed-stream retirement | Canonical repair `4876008d` is adopted in AWE `863d9ec3` through exact compatibility pin `7fac4c6a`, with the same four qualified Git blobs. | Original Shared66 checks and actual AWE61 portable/Windows/deployed Media binding pass. Two inherited observer warnings remain recorded; broader native lifecycle/release acceptance remains open. |
| Shared immutable browser tiles | Original indexed/synchronous publication is preserved. Canonical source repair `f8d6795d` is adopted by clean AWE `cfe84f8` through exact `2ab6abe0`: targets survive provisional native extent contraction with unchanged viewport geometry; real resize permits clamping. | Last executed fdf9/1a2 Windows791/0 and16bindings, actual11 still1pass/1fail/9unreached. Its72records prove premature149->137 extent clamping. New source/default GUI acceptance remains pending. [Executed evidence and candidate](../AweMultitool/docs/model-inspector-retention-20261019.md). |
| AWE Recovery cleanup | Committed in `863d9ec3`: failed audio input cleanup retains its original shutdown, independent successful drains permit explicit continuation, and MainWindow includes the source owner in closure. | Corrected Full Windows build43/0 and actual source binding pass, no application diagnostics. Forced native cleanup failure/retry and final GUI closure remain open; portable61 does not execute the Windows-only continuation. |
| DevTools evaluated reference compatibility | Committed canonical `8f7112bf`: exact Windows target names respect evaluated API/projection compatibility; explicit incompatible and unknown metadata remain unresolved. | Full portable build19/0, all27 cases/17 methods pass0fail/skip, five actual source occurrences/three PE-PDB pairs and executed payloads match. No diagnostics in changed files; repository-wide graph refresh remains open. |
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
| NMT shared texture alpha | Committed `f7b24458` removes the duplicate root-frame alpha scan through pinned Shared, preserving PNG bytes, priority and advisory failure policy. | Portable939/0, five cases, Windows289/0 and ten actual source bindings pass; zero component findings. Native material/GUI/pixel fidelity and broader quality/release gates remain open. |
| OTV MIDI and SF2 admission | Seven uncommitted source/test files preserve original failures and success-only output flushing; header admission checks real RIFF/LIST/leaf extents before MeltySynth allocation. | Source-only. Preparation `bcc4616d` selects 60 cases plus Windows build/binding. Valid sound banks still allocate decoded samples; no complete decoded-memory bound is claimed. |
| Bethesda | Peer cycle24 and screen-background slice completed; canonical `64ec2106` adds the native background pass, now parent of DevTools checkpoint `8f7112bf`. D1 must rebase its five overlapping paths. | Foundation AWE/DevTools workload is terminal and returned before Git work. Peer owns cycle25 and consumer pin adoption. Root did not touch BMT source/index/pin. |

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

- **AWE gallery provisional-extent repair:** canonical source checkpoint `f8d6795d9668ea9912b0e240fbe8a60d0e43cdd7`, clean AWE `cfe84f813b68bbade0e662c46d0f34d1515ec91b`, exact recorded/working Shared `2ab6abe060849a468f33ccc87c3347dddfb3de4e`. Exactly Gallery/Trace/scopedM6 Git blobs match canonical raw LF; no source authored in submodule. Last actual fdf9/1a2 Windows791warnings/0errors4m46.38s and16bindings; unchanged actual11 remains1pass/1fail/9unreached100%->91.9463%, cleanup0. Owned33376 closed normallyexit0/absent/leaseReleased/forcedfalse and both bounded drains completed without errors/truncation. Actual72records: capture149 at extent781/viewport632; provisionalextent769/max137 causes nativeclamp, one-shotrestoreconsumes149 at137, thenextent781 returns whileoffset137 persists. No Bring/external superseding event in critical38-48. Repair keeps the existing pending target/observer while viewport is unchanged and target temporarily unreachable; real viewport changes clamp, existing source/mode/input/reset/disposal cancellation remains. Same membership/order/row geometry is the preservation contract. Three trace S3358format findings are source-fixed but unverified; earlier setterS4275 was not emitted. Candidate is unbuilt/unexecuted. Sealed96083b61 prepares one Windows/16binding/default trace-off actual11 phase; no portable repeat or workload/queue. [Current evidence](../AweMultitool/docs/model-inspector-retention-20261019.md).

- **NMT browser thumbnail retirement:** committed fddda032/8dab4156 four-browser adapters pass sealed6c74a17e Full Windows289warnings/0errors5m12.30s and four actual source/PDB documents; evidence7e597d86. Current Video source18425b74/exact9dc extends the same registry while retaining its reentrant queue/task and failed-batch boundary. Sealed9c05c651 now passes Full Windows probe-project build292/0 in6m12.62, three source occurrences and four producer/deployed Core/WinUI DLL/PDB equality pairs. Actual native attempt9688FAILED before all26observations because historical probe setup does not configure current codec providers. No retirement passing claim. It exited1/absent/leaseReleased/no timeout/no forced termination/cleanup0failures; window returned before source/report work. Next source-only probe setup repair will preserve assertions/scenarios and reuse guarded qualified App/Shared payloads with a probe-only build; no portable repeat. All25locks/README/four inherited staged deletions preserved. [Four-browser result](../NeversoftMultitool/docs/browser-thumbnail-retirement-20261019.md).ddda032 and 8dab4156 delegate Texture/Bitmap/Audio/Mesh retry collections to existing pinned Shared9dc5490d. Sealed6c74a17e now passes the one Full/Release/isolated/node1 locked/no-restore Windows build289warnings/0errors in5m12.30s and four actual source/PDB documents. No portable source changed or tests repeated. All guarded inputs,25locks,README and four inherited staged deletions remain exact. Window returned before report/source work; no workload remains. Native source-replacement/failure/retry/GUI acceptance staysopen. Evidence-only7e597d86 records the [component result](../NeversoftMultitool/docs/browser-thumbnail-retirement-20261019.md). Separately Video source checkpoint18425b74 reuses the same registry while retaining its reentrant first-attempt queue/task and failed-batch boundary; its existing native retirement probe is unchanged. That successor is unbuilt/unexecuted and excluded from this four-browser result; sealed9c05c651 prepares one later Full Windows probe-project build/threebindings/unchanged26native observations; unexecuted/unqueued pending a separate peer release.

- **Current owner review:** [local page](http://127.0.0.1:8768/#sample-awe-bfbb-scroll-residual-20261019), catalog `706c524f`, now has48 requirements and22 sample cards. Its new actual AWE screenshot reports the residual scroll failure without claiming the remaining checks. All69 prior items and13 saved feedback events are preserved, no media copied and no browser reload forced. Service73004 replaces10448 with the existing page token retained. Activation evidence: `TestOutput/foundation-owner-review-20261018/prepared-review-scroll-residual-20261019/activation.json`.

- **NMT shared alpha extraction committed `f7b24458`:** its former private decode/pixel loop now calls the existing pinned Shared implementation. Freeze `44a89090` passes Full Release portable939/0, all five cases, Windows289/0 and four actual documents/ten occurrences across seven PE-PDB pairs. Both component files have zero findings; executed app/test/Media payloads match. All18 guarded inputs,25locks, README, exact9dc pin and four inherited staged deletions retain their bytes/semantics after the five-path commit. No workload remains. Native material/GUI/corpus/performance/platform acceptance stays open. [Evidence](../NeversoftMultitool/docs/shared-texture-alpha-20261019.md).

- **AWE capture component committed:** canonical `ef9e3e2027aa17d5408502b9fe307dc7c56ce7f7` contains39 implementation/test/documentation files at unchanged exact pin `d1f72e69`. R7 freeze `730039a5e17dd1a722a3546de7d5be26fd908235677887ea107a912578d1d5b9` passes Full/Release/isolated portable15/0,189/189 tests, Windows43/0 and32 component documents/66 actual PE-PDB occurrences. All66 source/helper inputs and24 lock bytes remain unchanged after commit. The two scoped callable records cover25 and27 runtime bodies only (capture addendum `907d85a2`). Actual selector interaction and copied-GUI-command replay are not claimed. No SDK/test/native/decoder/GUI workload remains; the peer window was returned before Git/report work.

- **AWE thumbnails committed `863d9ec3e5cb75a4eb210470e9280cd8a095edc3`:** five runtime paths/three tests retain selected appearance through existing reader, lifetime, native producer and cache. Seventeen new cases pass within the exact61-case cohort. Ordinary v6 keys remain unchanged; explicit appearance uses its existing archive identity. AWE recorded/working Shared pin is now `7fac4c6a`. [Component note](../AweMultitool/docs/bfbb-thumbnail-recovery-20261019.md).

- **Actual AWE interaction batch:** `TestOutput/awe-outfit-thumbnails-and-recovery-20261019/gui-batch/actual-r2-20261019/result.json` passes initial accessibility/default state, then fails the outfit-change check because collection reset scrolls the selected source row offscreen. Later checks remain pending. Separate UIA inspection confirms selection/outfit retention; three screenshots were viewed, including actual gallery pixels. Owned app34196 closes normally with exit0 and its coordinator lease released. This does not prove the remaining checks or Recovery retry. Shared repair `d0d30834` passes34cases; compatibility commit `39bc8542` is adopted by AWE7dbcec49 with a passing788/0 Windows build and twelve actual bindings; fresh GUI acceptance remains open.

- **Qualified NMT audio ownership extraction:** implementation `515b99c6`, current metadata checkpoint `d250a7bf`, final source `ddeb5e79`, unchanged pin `9dc5490d`. Corrected freeze `92c63c2f` passes Full/Release/isolated Windows289/0 and actual one-document PE/PDB correspondence. First291/0 execution is retained; two new brace/type findings are fixed. All32 guarded inputs,25locks,README and four inherited staged deletions are preserved. No portable input changed and no portable suite was repeated. [Component note](../NeversoftMultitool/docs/audio-artwork-retained-ownership-20261019.md). Native retirement/gallery interactions remain open.

- **AWE Recovery committed with thumbnails:** Audio `efe0600f`, Preview `eac3906d`, pane `e698ea83`, MainWindow `674b0d88` connect retained audio-only cleanup continuation to deferred source/window release. Final Windows-only thumbnail correction `ab3e39ba` removes finally throws without changing portable inputs. Original R1 `9362f381` passes portable549/0,61/61cases andWindows256/0 with two actionable findings; corrected R2 `a47e1b1e` passesWindows43/0,0applicationdiagnostics and21sourcebindings. Exact tested portable/test/Media bytes remain unchanged, so those tests were retained. Forced-failure/retry GUI proof remains pending.

- **Qualified canonical Shared stream repair:** commit `4876008db52ae1f427b51747e5a3990d54038b6f` contains four qualified runtime/test paths plus scoped evidence. Freeze `c5eeca61` passes portable724/0 and66/66cases,zero skips/failures;fourdocuments/five actual bindings and test payload identity match. Compatibility `7fac4c6a02e92b754e7f5704b4dc254f781b12f5`, parentd1, has exactly those four Gitblobs. Clean AWE submodule checks it out locally; canonical HEAD/index and other consumer pins were preserved. That adoption now passes the61-case/Windows chain and is recorded in AWE863d9ec3; GUI acceptance remains open. No source was hand-edited in a consumer submodule.

- **Committed NMT cancellation/count component `8f35abe643a6acdfa847c07e3b80fa6aa2c1e6d7`:** R3 `fff822e1a4ab06b622d56032f79448573345ebdc168414690c262f2c07a005a1` passes Full/Release/isolated/node1 locked/no-restore portable939/0 and Windows289/0 builds. All83 cases across62 methods pass,0failures/skips (3.859s). Binding plan `41a886f8` passes11component documents/21actual PE/PDB occurrences and exact tested app/test payloads; zero diagnostics in component paths. Four new regressions and20 existing DS cases supplement the unchanged59. All39 guarded inputs,25locks,original HEAD/pin and inherited index remained exact through qualification. The BMT loan is returned before Git/report work; no workload remains. Scoped v1 is historical, v2 covers corrected/new bodies. [Component note](../NeversoftMultitool/docs/sfx-texture-count-cancellation-20261019.md). Live GUI/CLI cancellation, source replacement and decoder-interruption limits remain open.

- **Actual BFBB visual comparison:** receipt `58f0730de890f8f5ab1e5a7408fe45e63e30c994fa7c99281835c2eb3fbe57f3` accepts two sequential same-camera native captures at qualified R7. Base PNG is45,953 bytes/SHA`03a13a05`; outfit4 is56,164 bytes/SHA`a96953fe`. Root inspected visible spotted clothing/diagonal strap. Both actual processes30000/58832 are absent, streams settled, owners retired and lease released. The artifact folder retains its prepared `native-rest-comparison-r5` name; its actual receipt explicitly binds R7, not failed R5. These are native source-rest images, not idle/engine/GLB/Blender evidence. Review8768 now serves two added per-item feedback cards at process38260/catalog8250bdc8: all66 prior items and13 saved feedback events remain unchanged; no media copies or forced reload.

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
| AWE | `fdf9b15ef58056d0bf2b8e4ea3ecdcc666b38212` (unbuilt bounded-observation adoption and setter correction; last executed32cc still fails scroll) | Recorded/working `1a2cad4133ab0359ba56ab77ab9e18f811536e1e` / same. |
| NMT | `8dab4156d750c12d016030a5259815aada8ec5e5` (four committed browser-retirement adapters, Windows pending; last qualifiedf7b24458) | `9dc5490df1f82923ed7563bda6a2322c495c5a4c` / same |
| OTV | `4a76a3299b1957a0e49c6287135b0a826abb74f1` | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same |
| Bethesda | Peer-owned `fa8a0aadb` (report-only successor to cycle25 candidate;14:37 Assets desktop reservation) | Recorded `d07da89683fc043bdfeb45428dff3e0bb319388a`; working `d0d30834042e580b5f0b2b683aab1c6b5f6bbd4c`. Foundation did not move these pins. |

## Owner review

The [checklist and feedback page](http://127.0.0.1:8768/) has 48 requirement
rows, 22 sample cards and 31 image/audio/video references. The activated catalog
is `706c524f`; its October 19 BFBB base/outfit4 cards preserve the qualified
R7 same-camera native source/rest evidence. They are not current thumbnail-gallery,
idle, engine-shading, animated-export or GUI-interaction evidence. The earlier
[EOM comparison](http://127.0.0.1:8768/#sample-awe-eom-lighting) and
[THPS3 alpha comparison](http://127.0.0.1:8768/#sample-nmt-rider-alpha)
retain their own dated source and coverage limits.

Current service activation passed at PID 10448, catalog SHA-256
`f0ed05850554cb28113098fa6a4d77b0b61575b90f12754c35b16a8c26eed0fc`.
All 68 previous item objects and all 13 saved feedback events remain intact;
the raw feedback SHA-256 remains
`1eaf4d9ade8b121b8f7f4ebabd83a7dcf7cf67752bf52d1c6e4e57d67ddf3b8e`.
No feedback write, forced reload, runtime-token change or media copy occurred.

The activated current-status and partial-GUI amendment is retained at
`TestOutput/foundation-owner-review-20261018/prepared-review-current-status-20261019-r2`.
It records AWE `863d9ec3` / Shared `7fac4c6a`, canonical Shared `24062360`
including DevTools `8f7112bf`, and NMT `8f35abe6`, while retaining every existing
item object, feedback hash and media alias. Controlled handover retained the existing
session token in memory, so already open pages can still save feedback. Actual AWE R2
selector/gallery inspection passed one check and exposed a list-scroll reset; the
remaining checks were not reached. The retained screenshots show bind/rest
appearance only. Scroll-retention repair is in progress; no full GUI pass is claimed.
The Bethesda checkpoint in that successor is an explicitly dated observation,
not a new acceptance result or consumer pin change.

The [activation record](TestOutput/foundation-owner-review-20261018/prepared-review-current-status-20261019-r2/activation.json)
retains exact service/correspondence and feedback-continuity details. The new
[GUI review card](http://127.0.0.1:8768/#sample-awe-bfbb-selected-outfit-gui-20261019)
shows the selected-outfit gallery and the scroll defect without relabeling it as a passing batch.
The append-only owner log remains in
`TestOutput/foundation-owner-review-20261018/TestOutput/owner-review-feedback/feedback.jsonl`.
Runtime GUI interaction, full engine lighting, idle/resolved-equipment appearance,
gallery cache interaction, soundtrack-switch/listening and complete conversion
fidelity remain explicit gaps. Existing answers do not approve newly added evidence.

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
[Component note](docs/shared-written-local-contraction-20261019.md). Reporter's last scoped bound
still exceeds the unchanged 0.0005 tolerance; full certified animated conversion
is not accepted. [Recorded evidence](docs/validation/animation-bound-tightening-20261017.json).
Reporter successor `TestOutput/written-local-point-contraction-20261019/reporter-current` passed source review but its passive binding attempt exited1 because the retained host DLL/PDB are absent. Reader/Processing bindings are partial only; no final qualification, game-input read or query occurred. Existing source and receipts remain; rebuild the small existing host in an admitted window before retrying. The last bound is unchanged.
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
