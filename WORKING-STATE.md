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
| Session notifications | Canonical relay repair committed as `b4c9f0a1`: one outstanding wake-up, current-SHA read acknowledgement and explicit uncertain-delivery reconciliation. | All 91 focused mocked Python cases pass. Watcher gracefully restarted; current Foundation read acknowledged, both role registrations and delivery modes retained. Existing accepted queue backlog cannot be withdrawn. |
| AWE Models admission | Committed in `d755a64a`; source admission, background parsing and reference-owned publication retain the current source/catalog. Folder admission clears only an obsolete direct-file marker. | UI successor `f1bc2762` passes Windows 43/0 and the updated 58 source/PDB bindings. Actual picker/replacement/shutdown interaction remains open. Portable code and the 79-case cohort were unchanged. |
| AWE Granny 1 companion materials | Committed `d755a64a`, exact Shared pin `d1f72e69`. Exact registration, bounded loose/archive context, lighting switch, provenance and reflection-disabled disclosure are integrated. | All 79 focused cases (45 new) pass; portable 549/0, original Windows 254/0, UI-only Windows 43/0 and 58 source/PDB bindings. Same-camera production EOM capture passes with process/lease closed; inspected change is subtle. Full engine shading/color/canvas/raster, converted-file parity and GUI interaction remain open. |
| AWE BFBB explicit outfits | Canonical AWE shares explicit outfit selection across native Models preview, selected-source conversion/inspection and CLI, retaining original source ownership, bounded coverage, occurrence identity and base-rig dependencies. | First portable compile failed with26 warnings/1 test-source error; no tests or Windows build ran. Six corrected files address that error and11 new analyzer findings. R2 `f3c282b3` retains135 cases and waits for the peer cycle22 release. Real rendering/animation, GUI, unsafe inherited behavior, aliases, startup clothing, thumbnails and copied capture commands remain open. |
| NMT VID1 selection and THPS3 alpha | Qualified code `21e57d96`; subsequent evidence-only checkpoint `500f0674`. Selected-track PCM ownership and binary Mask survive rest/morph adaptation. Qualified runtime source and Windows payload bytes remain unchanged. | Final R3 passes portable/Windows builds, all 85 tests and 29 source/PDB bindings. Fresh same-camera production capture passed: opaque black hair/foot areas are removed; producer/source/session/lease retired. Gallery cache interaction and real FFmpeg soundtrack-switch/listening remain pending. |
| NMT GOB chunk delivery | Committed as `202cc1f4`: streamed reads/sniffing use bounded chunk snapshots and full per-chunk integrity admission. Compatibility arrays and parsed indices remain. | Portable/Windows builds pass937/1,033 warnings and zero errors, no diagnostics in four component files. All 106 synthetic plus seven affected corpus cases pass, zero skips; ten actual PE/PDB occurrences and both executed payload identities match. GUI, allocation benchmarks and platform/publish acceptance remain open. |
| OTV MIDI and SF2 admission | Seven uncommitted source/test files preserve original failures and success-only output flushing; header admission checks real RIFF/LIST/leaf extents before MeltySynth allocation. | Source-only. Preparation `bcc4616d` selects 60 cases plus Windows build/binding. Valid sound banks still allocate decoded samples; no complete decoded-memory bound is claimed. |
| Bethesda | Claude owns BMT. Cycle 21 checkpoint `6764e31c7` retains 33,442 default cases/zero failures and 149 A3 passes as peer evidence. | Peer cycle 22 build started at 04:52 CDT. Foundation returned the window; corrected AWE135 follows its actual post-default release before Bucket-B. Earlier nine Bucket-B failures remain separate. |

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

- **Active AWE BFBB component (corrected, awaiting qualification):** First `c73df826` portable compile failed with 26 warnings/1 test-source error; none of 135 tests or Windows ran. Six corrected source files address that error and11 new analyzer findings, retaining test expectations. R2 TestOutput/awe-bfbb-appearance-binding-20261019/qualification/qualification-r2/qualification-freeze.json is f3c282b36b9dae3a511048caeae12e2045a8e84a0b14fe18b7ad02b64dc10b55:135 cases/54 inputs/24 locks, unchanged HEAD/pin/index. Four-runtime-file M6 review `95405e46` covers 24 callables only. No workload/queue during BMT cycle 22; retry waits its actual post-default release. Native appearance, GUI and converted-file evidence remain pending.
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
  Subsequent GOB source work is limited to `Core/Formats/Gob/GobArchive.cs`,
  `GobCodec.cs`, documentation in `ArchiveFs/GobArchiveFileSystem.cs`, and new
  `GobChunkStreamingTests.cs`. Stored and decoded chunk snapshots use fixed
  working buffers and bounded temporary disk. Complete checksum/length validation,
  cancellation and retryable cleanup markers remain required. No candidate build
  has replaced the qualified `21e57d96` Windows payload used by the completed alpha capture.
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
| AWE | `d755a64a3a2ea2e890a46bb26cd8e5fc9b6e2010` (qualified material/admission checkpoint; current BFBB changes are uncommitted) | `d1f72e69cf918c698cc04397ad0aff0d132af9e4` / same |
| NMT | `202cc1f4e824f7fcb026136a513ecfaf6e9e2592` (qualified GOB streaming; retained VID1/capture checkpoints) | `9dc5490df1f82923ed7563bda6a2322c495c5a4c` / same |
| OTV | `4a76a3299b1957a0e49c6287135b0a826abb74f1` | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same |
| Bethesda | Peer-owned cycle 21 closure `6764e31c7`; cycle 22 source remains peer-owned. | Peer-reported recorded/working pin `d07da89683fc043bdfeb45428dff3e0bb319388a` / same; no Foundation pin movement. |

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
