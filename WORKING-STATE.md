# Current implementation work

Updated October 19, 2026. All six milestones, original requirement identifiers,
TB1â€“TB6 and accepted additions remain in scope. Implementation, consumer adoption
and acceptance are separate; no milestone is complete across all four applications.

Canonical Shared is Git-tracked at `C:/dev/Multitool/Multitool.Shared`.
Applications consume their recorded submodule commits. Use this file for current
work and [INTER-SESSION.md](INTER-SESSION.md) for live ownership and build scheduling.

## Current work

| Component | Implementation and integration | Acceptance and next action |
| --- | --- | --- |
| Shared vertex attributes and workflow controls | Qualified code commit `04ba9b19`. Typed GLB accessors/import, compact diagnostic counts and retained native path editor/action slots are implemented. Application pins are unchanged. | All 252 selected tests, portable builds and Windows ControlGallery build pass. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployment comparisons match. Consumer adoption, native interaction, real-game fidelity and M6/release gates remain open. |
| Shared nested range cancellation | Canonical main `646e7c1c` repairs cleanup of canceled nested borrowed cursors; genuine disposal/physical-restoration failures stay observable. AWE compatibility pin `d1f72e69` contains exactly the same three source/test blobs. | Full Core test-project build 766/0, all 9 range cases pass (2 new), zero owned diagnostics; normal process/lease closed. Original AWE cancellation assertion now passes unchanged. |
| Shared observed-stream retirement | Qualified canonical commit `4876008d` retains owned inputs after failed closure, rejects subsequent IO and allows explicit cleanup retry. AWE working compatibility pin `7fac4c6a` has exactly the same four qualified Git blobs, parent `d1f72e69`. | Full portable build: 724 warnings, 0 errors; all 66 cases pass with no skips; four documents/five actual bindings and exact tested payloads match. Eight narrowly justified synchronous-test diagnostic sites are recorded. AWE recorded gitlink remains `d1f72e69` pending adoption checks. [Evidence](docs/observed-stream-retirement-20261019.md). |
| AWE Recovery cleanup | Three pane files retain the exact failed native session, separate permanent drains and publish retry barriers before callbacks. A later audio-only cleanup retry can finish deferred scan/control release once. MainWindow now invokes Recovery through its existing cleanup callback and includes its source-release predicate in the close gate. | Source-reviewed only; unbuilt and untested. Audio `efe0600f`, Preview `eac3906d`, pane `e698ea83`, MainWindow `674b0d88`. Permanent scan/control/prerequisite failures remain blocking. Next: focused consumer build and forced-failure/retry GUI acceptance. |
| DevTools evaluated reference compatibility | Exact Windows framework names now require compatible evaluated platform identity/API/revision. Explicit incompatible requests stay unresolved; only implicit selection can fall back. Two canonical source/test files changed. | Source-reviewed only: resolver `9b03c682`, tests `28108ffd`; eight new cases. Lean preparation selects 27 cases/17 methods, unsealed and unexecuted. Five affected callable bodies have scoped reviews. Shared observer checks do not qualify this project; current graph artifacts remain open. |
| Session notifications | Canonical relay repair committed as `b4c9f0a1`: one outstanding wake-up, current-SHA read acknowledgement and explicit uncertain-delivery reconciliation. | All 91 focused mocked Python cases pass. Watcher gracefully restarted; current Foundation read acknowledged, both role registrations and delivery modes retained. Existing accepted queue backlog cannot be withdrawn. |
| AWE Models admission | Committed in `d755a64a`; source admission, background parsing and reference-owned publication retain the current source/catalog. Folder admission clears only an obsolete direct-file marker. | UI successor `f1bc2762` passes Windows 43/0 and the updated 58 source/PDB bindings. Actual picker/replacement/shutdown interaction remains open. Portable code and the 79-case cohort were unchanged. |
| AWE Granny 1 companion materials | Committed `d755a64a`, exact Shared pin `d1f72e69`. Exact registration, bounded loose/archive context, lighting switch, provenance and reflection-disabled disclosure are integrated. | All 79 focused cases (45 new) pass; portable 549/0, original Windows 254/0, UI-only Windows 43/0 and 58 source/PDB bindings. Same-camera production EOM capture passes with process/lease closed; inspected change is subtle. Full engine shading/color/canvas/raster, converted-file parity and GUI interaction remain open. |
| AWE BFBB explicit outfits | Committed in canonical AWE `ef9e3e20`, exact Shared pin `d1f72e69`. Native Models, source inspection/export and CLI retain one explicit outfit choice, original source identities, bounded coverage and base-rig dependencies. | R7 `730039a5` passes portable15/0, all189 cases with zero skips/failures, Windows43/0 and66 actual source/PDB bindings. Real same-camera outfit4 capture visibly adds clothing to the base in its source rest pose. Actual selector interaction, startup/aliases, animated/engine and saved-export fidelity remain open. |
| AWE outfit capture recipes | Committed `ef9e3e20`: copied native recipes carry exact outfit/root/animation through the registered reader and owning native capture. Failed cleanup retains its render owner ahead of source retirement. Ordinary capture remains compatible; unsupported web/loose-occurrence requests are explicit. | All20 new capture/lifetime cases pass in the189 cohort. Windows-only NativeCapture binds to the actual payload. Both real captures exit0 with settled streams, absent processes and released owners/lease. GUI copied-command replay and selected-outfit thumbnails remain open. [Evidence](../AweMultitool/docs/bfbb-outfit-and-native-capture-20261019.md). |
| AWE selected-outfit thumbnails | Five runtime files and three tests retain explicit appearance through the existing catalog, reader and native producer. Ordinary recipe keys are unchanged. Working Shared pin `7fac4c6a` supplies the qualified observer repair. | Source-reviewed only. Sealed AWE/Recovery successor `9362f381` selects 61 cases/41 methods, 42 guarded inputs and 24 locks; planned binding covers 12 AWE documents plus the actual Shared Media dependency, 21 occurrences. Build, tests and actual cache interaction have not run. |
| NMT VID1 selection and THPS3 alpha | Qualified code `21e57d96`; subsequent evidence-only checkpoint `500f0674`. Selected-track PCM ownership and binary Mask survive rest/morph adaptation. Qualified runtime source and Windows payload bytes remain unchanged. | Final R3 passes portable/Windows builds, all 85 tests and 29 source/PDB bindings. Fresh same-camera production capture passed: opaque black hair/foot areas are removed; producer/source/session/lease retired. Gallery cache interaction and real FFmpeg soundtrack-switch/listening remain pending. |
| NMT GOB chunk delivery | Committed as `202cc1f4`: streamed reads/sniffing use bounded chunk snapshots and full per-chunk integrity admission. Compatibility arrays and parsed indices remain. | Portable/Windows builds pass937/1,033 warnings and zero errors, no diagnostics in four component files. All 106 synthetic plus seven affected corpus cases pass, zero skips; ten actual PE/PDB occurrences and both executed payload identities match. GUI, allocation benchmarks and platform/publish acceptance remain open. |
| NMT cancellation and texture counts | GUI/CLI tokens reach cue export; PVR counting reads the source stream. GBC/NDS token forwarding is corrected. Qualified R3 committed as `8f35abe6`; exact Shared pin is unchanged. | Actual portable939/0 and Windows289/0 builds pass; all83 cases/62 methods pass with zero failures/skips. Eleven documents/21 actual PE/PDB occurrences and tested payload identities match. Zero diagnostics in component files. Live GUI/CLI cancellation, source replacement, allocation and platform acceptance remain open. |
| OTV MIDI and SF2 admission | Seven uncommitted source/test files preserve original failures and success-only output flushing; header admission checks real RIFF/LIST/leaf extents before MeltySynth allocation. | Source-only. Preparation `bcc4616d` selects 60 cases plus Windows build/binding. Valid sound banks still allocate decoded samples; no complete decoded-memory bound is claimed. |
| Bethesda | Peer cycle23 rebuild/default suite passed at `bd4581b28`/`d07da896`; final separator fix and screen-background extraction remain peer-owned. | Foundation returned its NMT83-only window after successful Windows/binding. No Foundation workload or queue. BMT has started its separator-array rebuild/default/A3 chain and will offer AWE61 a pause before Bucket-B. |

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
evidence and unchanged R7 Windows reuse; it does not replace the current componentâ€™s
native capture, real soundtrack-switch or broader acceptance gates.

## Active files and prepared checks

- **AWE capture component committed:** canonical `ef9e3e2027aa17d5408502b9fe307dc7c56ce7f7` contains39 implementation/test/documentation files at unchanged exact pin `d1f72e69`. R7 freeze `730039a5e17dd1a722a3546de7d5be26fd908235677887ea107a912578d1d5b9` passes Full/Release/isolated portable15/0,189/189 tests, Windows43/0 and32 component documents/66 actual PE-PDB occurrences. All66 source/helper inputs and24 lock bytes remain unchanged after commit. The two scoped callable records cover25 and27 runtime bodies only (capture addendum `907d85a2`). Actual selector interaction and copied-GUI-command replay are not claimed. No SDK/test/native/decoder/GUI workload remains; the peer window was returned before Git/report work.

- **Active AWE thumbnail successor (unqualified):** five runtime paths (`ModelPreviewRequest`, `ModelPreviewBuilder`, `ArchiveModelThumbnailOperation`, `ModelsTab.xaml.cs`, `ModelThumbnailSource`) now retain explicit outfit choice through the existing catalog/reader/native producer/cache. Three test paths add17 prospective cases/9 methods and replace the old blanket refusal with positive retained-source coverage. The missing-lifetime test stays unchanged. Ordinary cache identity remains byte-identical to the qualified v6 baseline; no unrelated thumbnail regeneration. No build, test or rendering ran. This candidate needs the separately qualified Shared disposal fix before its failure-retirement checks can pass; recorded pin remains `d1f72e69`; working compatibility pin is `7fac4c6a` pending qualification. [Active note](TestOutput/awe-bfbb-appearance-binding-20261019/prepared-source/bfbb-selected-outfit-thumbnails.md).

- **Prepared AWE interaction batch (not executed):** `TestOutput/awe-outfit-thumbnails-and-recovery-20261019/gui-batch/check-ui.ps1` (`b9a16f10`) checks nine Models interactions and three optional native-media transitions, after external qualified-payload/process checks. It is bounded to 120 seconds and three screenshots. Missing hidden-peer/media evidence remains pending, and screenshots still require visual review. It does not replace the sealed 61-case build/test chain or prove shutdown retry.

- **Active AWE Recovery successor (unqualified):** `RecoveryTab.Audio.cs`, `RecoveryTab.Preview.cs`, `RecoveryTab.xaml.cs` and `App/MainWindow.xaml.cs` now connect audio-only input cleanup retry to real deferred window closure. The original failed shutdown is retained; independent successful prerequisite states admit a retry, and final source/control release starts only once. The window close predicate now includes the actual Recovery scan-release state. All four sources are stopped and reviewed; compilation and runtime interaction remain pending. The selected-outfit/Recovery candidate is sealed as `9362f381cf8cc77e336ecc7de72f167fb216935db564bfdcccf004f2c9e9c42f`, binding plan `5a0818a923a0f4bfc12d09e1305ae82cc5c6b0c814cfb158751d7ffe0e0b5226`. Its 61 relevant cases replace a redundant rerun of all 189 previous capture cases; 12 AWE documents/18 bindings plus the actual Shared observer dependency/three bindings are planned. No phase has run.

- **Qualified canonical Shared stream repair:** commit `4876008db52ae1f427b51747e5a3990d54038b6f` contains four qualified runtime/test paths plus scoped evidence. Freeze `c5eeca61` passes portable724/0 and66/66cases,zero skips/failures;fourdocuments/five actual bindings and test payload identity match. Compatibility `7fac4c6a02e92b754e7f5704b4dc254f781b12f5`, parentd1, has exactly those four Gitblobs. Clean AWE submodule checks it out locally; canonical HEAD/index and other consumer pins were preserved. Application adoption is unqualified until the next61case/Windows chain succeeds. No source was hand-edited in a consumer submodule.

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
| AWE | `ef9e3e2027aa17d5408502b9fe307dc7c56ce7f7` (qualified explicit-outfit/native-capture checkpoint; thumbnail/Recovery successor is unqualified) | Recorded `d1f72e69cf918c698cc04397ad0aff0d132af9e4`; working `7fac4c6a02e92b754e7f5704b4dc254f781b12f5` pending adoption checks. |
| NMT | `8f35abe643a6acdfa847c07e3b80fa6aa2c1e6d7` (qualified SFX/count cancellation; retained GOB, VID1/capture checkpoints) | `9dc5490df1f82923ed7563bda6a2322c495c5a4c` / same |
| OTV | `4a76a3299b1957a0e49c6287135b0a826abb74f1` | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same |
| Bethesda | Peer-owned `bd4581b28`; cycle 23 rebuild runs in its application checkout. | Peer-reported recorded/working pin `d07da89683fc043bdfeb45428dff3e0bb319388a` / same; no Foundation pin movement. |

## Owner review

The [checklist and feedback page](http://127.0.0.1:8768/) now has 48 requirement
rows, 18 sample cards and 26 image/audio/video references. The new
[EOM comparison](http://127.0.0.1:8768/#sample-awe-eom-lighting) places the
historical October 6 image beside the actual October 19 production capture.
Its subtle change is explicitly partial companion-lighting projection across
different dated builds, not controlled shader isolation or original-engine parity.
The [THPS3 alpha comparison](http://127.0.0.1:8768/#sample-nmt-rider-alpha)
retains its separate qualified source/rest-capture evidence.

Actual service activation passed at PID 44500, catalog SHA-256
`3bed2d6593cf13def2c4d49158cb8d39b10582f26a3b8a946cae9a084249ffa5`.
All 65 prior item objects/hashes and all 13 saved feedback events remain intact;
their raw feedback SHA-256 remains `1eaf4d9ade8b121b8f7f4ebabd83a7dcf7cf67752bf52d1c6e4e57d67ddf3b8e`.
The existing feedback-session token was retained in memory, no browser reload or
feedback write was forced, and no media was copied. The served current PNG matches
its qualified digest. Browser-layout/playback acceptance was not repeated.

The [activation record](TestOutput/foundation-owner-review-20261018/prepared-review-eom-material/activation.json)
and staged `READY.md` retain exact startup/rollback and evidence details.
The append-only owner log remains in
`TestOutput/foundation-owner-review-20261018/TestOutput/owner-review-feedback/feedback.jsonl`.
Runtime GUI interaction, full engine lighting, resolved BFBB clothing, gallery
cache interaction, soundtrack-switch/listening and complete conversion fidelity
remain explicit gaps. Old item answers do not approve the newly added comparison.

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
