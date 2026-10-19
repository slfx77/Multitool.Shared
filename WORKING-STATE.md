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
| AWE Models admission | One uncommitted `ModelsTab.xaml.cs` candidate runs direct metadata, idle lookup and explicit animation inspection through the existing cancellable worker and stale-result guards. | Source-only. Windows build, direct-file/picker/replacement/shutdown interaction and local checkpoint remain next. |
| NMT VID1 selection and THPS3 alpha | Eleven uncommitted source/test files add selected-track PCM ownership and correct transparent THPS3 page materials to binary Mask, retained through rest/morph adaptation. | Source-only. Combined preparation `0431e3f0` selects 85 cases/58 methods (84 synthetic, one actual ROM writer case), portable/Windows builds and 29 source/PDB occurrences. Prior 66-case loan returned unused; amended normal window requested. Corrected capture remains pending. |
| OTV MIDI and SF2 admission | Seven uncommitted source/test files preserve original failures and success-only output flushing; header admission checks real RIFF/LIST/leaf extents before MeltySynth allocation. | Source-only. Preparation `bcc4616d` selects 60 cases plus Windows build/binding. Valid sound banks still allocate decoded samples; no complete decoded-memory bound is claimed. |
| Bethesda | Application, staging and pins remain peer-owned. Source and retained portable checks pass; the current R6-r6 Windows build failed its physical-memory watchdog. | Actual failure `86817c/1`, receipt `a6dcc3ae`, is closed with owners absent and lease released. No new verifier or 149-case run. Owner feedback on viewport overlays and music loudness is relayed; retry and corrected interaction remain open. |

Shared component [note](docs/shared-vertex-attributes-and-workflow-controls-20261018.md)
and [receipt](docs/validation/shared-vertex-attributes-and-workflow-controls-20261018.json)
bind exact source commit `04ba9b19a8f37d5cb36201ed9c69aa3ae0f00fbb`, source freeze
`4615e90b`, and actual result `59094148`. All 252 tests passed with zero failures or
skips. Actual incremental build warnings were 212/10/504 with zero errors;
existing diagnostic debt and two narrow synthetic-gallery path exceptions remain.
The original 20-failure R3 result remains preserved; those cases passed unchanged
with the corrected accessor call. No GUI or consumer acceptance follows from this.

NMT's preceding DFF/discovery checkpoint `fec7e08e` remains qualified: 148 tests
pass and 25 source/deployment occurrences match, explicitly reusing unchanged R7
Windows output. The new track candidate does not inherit that acceptance.
[Note](../NeversoftMultitool/docs/dff-shared-export-and-video-discovery-20261018.md),
[receipt](../NeversoftMultitool/docs/validation/nmt-dff-shared-export-and-video-discovery-20261018.json).

## Active files and prepared checks

- **AWE:** `src/AweMultitool/App/Tabs/ModelsTab.xaml.cs`, SHA-256
  `30f32ed88224ed5f4a8bca3ea4e991ac82f8e34cda04e1a769c3b5700dde9616`.
  Existing source/selection/camera ownership is retained.
  [Current source review](TestOutput/awe-direct-model-admission-20261018/animation-picker-source-callable-addendum.json).
- **NMT:** four VID1 runtime files (`Vid1DecodedMediaDecoder.cs`,
  `Vid1MediaDecoderProvider.cs`, `Vid1PreparedAudio.cs`, new `Vid1AudioTrackOwner.cs`)
  and two new track tests; `GbaThps3RiderGeometryWriter.cs`,
  `GbaMorphSceneAdapter.cs`, `MeshBrowserThumbnailProducer.cs`, new
  `GbaThps3AlphaMaskTests.cs`, and two assertions in `GbaRiderTexturePageTests.cs`.
  [Combined preparation](TestOutput/nmt-vid1-track-selection-20261018/qualification-r2/preparation.json)
  seals `0431e3f09f5e713ec98ad49bdd61019e84ed4bd18c6d1e2430b3d96aa2228cb6`.
  All 85 cases remain unexecuted. The previous six-file/66-case `84a2d8fc`
  preparation remains historical and unexecuted; its loan was returned unused.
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
| NMT | `fec7e08ef311f64bdf9510b68a42cd9e7a7bf1b8` | `9dc5490df1f82923ed7563bda6a2322c495c5a4c` / same |
| OTV | `4a76a3299b1957a0e49c6287135b0a826abb74f1` | `5fe04772fa18a6a6456fd4b0d5e114654bf9fdef` / same |
| Bethesda | `a2ecd0701cf6d197e664161d6b35e0cc1321d9af` | `8a72ce177b087e3de5b90d95fc0e5a29fac032cf` / deliberately working `d07da89683fc043bdfeb45428dff3e0bb319388a` |

## Owner review

The [October 18 checklist and feedback page](http://127.0.0.1:8768/) is a dated
snapshot with 48 requirement rows, 15 sample cards and 21 image/audio/video
references. It distinguishes historical/native/static/diagnostic evidence.
Feedback saves locally per item. Report source and restart instructions are in
`TestOutput/foundation-owner-review-20261018/`; append-only owner feedback is in
that folder's `TestOutput/owner-review-feedback/feedback.jsonl`.

Service, media ranges and synthetic save/reload checks passed. Edge automation
did not attach, so no refreshed browser-layout or playback acceptance is claimed.
Media is referenced in place. Preserve the running review service and owner answers. The owner has saved 13 review events.
The THPS3 hair alpha defect is corrected in source, pending tests and a new image.
AWE's unlit Granny 1 materials and missing modular-outfit assembly remain concrete
fidelity gaps; the existing samples do not close them. The activated 48-row correction restores R1–R3 while preserving all 60 previous
item objects and all 13 saved answers. The same open page can continue saving; no
browser reload was forced. Local service PID 21704 serves the corrected snapshot.
[Activation record](TestOutput/foundation-owner-review-20261018/prepared-review/activation.json).

## Remaining program work

| Milestone | Main unfinished requirements |
| --- | --- |
| M1 preservation/traceability | Remaining inherited-source checkpoints, current ledger reconciliation and retained provenance. |
| M2 builds/shell | Consumer interaction, clean recursive locked builds, Windows publishes and applicable portable-platform checks. |
| M3 browsing/media/operations | Remaining source/codec buffering and lifecycle work, actual listening/playback/export checks and independent recovery integration. |
| M4 scenes/maps/portraits | Material/animation/game-shader fidelity, world rendering, capture/picking/focus parity and remaining adapters. |
| M5 domain presentation | Records/characters/dialogue adoption, synchronized FO3/FNV playback, Skyrim adapters/sidecars and verified game bindings. |
| M6 quality/rollout | Repository-wide diagnostics, callable reviews, graphs, XML documentation, duplication, benchmarks, ownership/distribution audit and final release gates. |

Advanced fidelity remains an independent track. Reporter's last scoped bound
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
