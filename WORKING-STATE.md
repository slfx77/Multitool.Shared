# Current implementation work

Updated October 19, 2026. All six milestones, original requirement identifiers,
TB1–TB6 and accepted additions remain in scope. Implementation, consumer adoption
and acceptance are separate; no milestone is complete across all four applications.

Canonical Shared is Git-tracked at `C:/dev/Multitool/Multitool.Shared`.
Applications consume their recorded submodule commits. Use this file for current
work and [INTER-SESSION.md](INTER-SESSION.md) for live ownership and build scheduling.

## Current work

| Component | Implementation and integration | Acceptance and next action |
| --- | --- | --- |
| Shared vertex attributes and workflow controls | Qualified code commit `04ba9b19`. Typed GLB accessors/import, compact diagnostic counts and retained native path editor/action slots are implemented. Application pins are unchanged. | All 252 selected tests, portable builds and Windows ControlGallery build pass. Actual 27 source/PDB occurrences, 11 PE/PDB pairs and 32 deployment comparisons match. Consumer adoption, native interaction, real-game fidelity and M6/release gates remain open. |
| AWE Models admission | One uncommitted `ModelsTab.xaml.cs` candidate runs direct metadata, idle lookup and explicit animation inspection through the existing cancellable worker and stale-result guards. An admission identity prevents the previous catalog’s animation picker from canceling replacement metadata validation. | Source-only. Windows build, direct-file/picker/replacement/shutdown interaction and local checkpoint remain next. |
| NMT VID1 selection and THPS3 alpha | Qualified commit `21e57d96` contains eleven source/test files adding selected-track PCM ownership and binary Mask for transparent THPS3 page materials, retained through rest/morph adaptation. Qualified raw source bytes remain unchanged after commit. | Final R3 `528112b1` passes portable build (937 warnings/zero errors), all 85 tests (zero failures/skips), Windows build (292/zero), and 29 actual source/PDB bindings. No diagnostics occur in the eleven owned files. Corrected native capture and real FFmpeg soundtrack-switch/listening acceptance remain pending; capture waits for Bethesda’s cycle 20 build/test and desktop closure. |
| NMT GOB chunk delivery | Four source/test candidates replace whole encoded/decoded chunk arrays in streamed reads and sniffing with bounded snapshots. Per-chunk integrity still precedes destination publication; compatibility array APIs remain. GFC table parsing was already streamed. | Source-only; 16 synthetic cases are written but unexecuted. Focused format review found no blocking issue. Portable/Windows builds, affected tests and performance evidence remain pending. This does not inherit the VID1 component’s qualification or change its retained capture payload. |
| OTV MIDI and SF2 admission | Seven uncommitted source/test files preserve original failures and success-only output flushing; header admission checks real RIFF/LIST/leaf extents before MeltySynth allocation. | Source-only. Preparation `bcc4616d` selects 60 cases plus Windows build/binding. Valid sound banks still allocate decoded samples; no complete decoded-memory bound is claimed. |
| Bethesda | Claude owns the cycle 20 A3 retry, now active after the final NMT chain closed. The normal Full Windows build precedes its default suite, Bucket-B namespace batches and fresh GUI checks; BMT owns the desktop. | Prior R6-r6 failure `86817c/1`, receipt `a6dcc3ae`, remains closed and unchanged. Current cycle 20 results and corrected interaction are not yet accepted. Foundation native capture waits for BMT’s actual build/test closure and desktop release. Owner viewport-overlay and music-loudness feedback remains relayed. |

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
The preceding DFF/discovery checkpoint `fec7e08e` retains its separate 148-test/25-binding
evidence and unchanged R7 Windows reuse; it does not replace the current component’s
native capture, real soundtrack-switch or broader acceptance gates.

## Active files and prepared checks

- **AWE:** `src/AweMultitool/App/Tabs/ModelsTab.xaml.cs`, SHA-256
  `970e2f8551d40a84709210445093dfc9fd523571544b648f61f93b08d400812c`.
  Existing source/selection/camera ownership is retained.
  The earlier [source review](TestOutput/awe-direct-model-admission-20261018/animation-picker-source-callable-addendum.json) remains historical for its prior bytes. The admission-guard successor needs Windows compilation and the added retained-catalog interaction check.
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
  commit. Corrected native capture and actual FFmpeg soundtrack-switch/listening
  remain acceptance work. Earlier R2 evidence is retained; the six-file/66-case
  `84a2d8fc` preparation remains historical and unexecuted, with its loan returned unused.
  Subsequent GOB source work is limited to `Core/Formats/Gob/GobArchive.cs`,
  `GobCodec.cs`, documentation in `ArchiveFs/GobArchiveFileSystem.cs`, and new
  `GobChunkStreamingTests.cs`. Stored and decoded chunk snapshots use fixed
  working buffers and bounded temporary disk. Complete checksum/length validation,
  cancellation and retryable cleanup markers remain required. No candidate build
  has replaced the qualified `21e57d96` Windows payload used by the pending capture.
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
| AWE | `183665c2583c1474d5b13c2de20836968120c399` | `9ab174108958c8d8df2e62892100dc0f110777af` / same |
| NMT | `21e57d963b5c284fae8098f2479d448d0443d486` | `9dc5490df1f82923ed7563bda6a2322c495c5a4c` / same |
| OTV | `4a76a3299b1957a0e49c6287135b0a826abb74f1` | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same |
| Bethesda | `a2ecd0701cf6d197e664161d6b35e0cc1321d9af` | `8a72ce177b087e3de5b90d95fc0e5a29fac032cf` / deliberately working `d07da89683fc043bdfeb45428dff3e0bb319388a` |

## Owner review

The [October 18 checklist and feedback page](http://127.0.0.1:8768/) is a dated
snapshot with 48 requirement rows, 16 sample cards and 22 image/audio/video
references. It distinguishes historical/native/static/diagnostic evidence.
Feedback saves locally per item. Report source and restart instructions are in
`TestOutput/foundation-owner-review-20261018/`; append-only owner feedback is in
that folder's `TestOutput/owner-review-feedback/feedback.jsonl`.

Service, media ranges and synthetic save/reload checks passed. Edge automation
did not attach, so no refreshed browser-layout or playback acceptance is claimed.
Media is referenced in place. Preserve the running review service and owner answers. The owner has saved 13 review events.
The THPS3 hair alpha defect’s source repair is qualified and committed as `21e57d96`;
all 85 focused tests pass. The same-camera corrected image and gallery-cache
interaction remain pending after BMT’s active build/test and desktop closure.
AWE's unlit Granny 1 materials and missing modular-outfit assembly remain concrete
fidelity gaps; the existing samples do not close them. The current snapshot includes
R1–R3, the qualified NMT checkpoint and a real THPS3 N64 sound-effect sample with its
source record. All 64 item objects and all 13 saved answers are preserved.
The latest service restart used a fresh feedback-session token after its continuity
handoff failed. Previously open pages retain unsaved text but need a reload before
saving again; preserve that text before reloading. No browser reload was forced.
The live process and activation details are recorded in the
[activation record](TestOutput/foundation-owner-review-20261018/prepared-review-nmt-qualified/activation.json).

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
