# Current implementation work

Updated October 13, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

- **NMT codec waveform identity committed:** `65a36ba1` adopts exact canonical
  `8e7fe705`. XA/STR and qualified VID1 audio now enable existing Shared persistent
  waveform caching; unknown dependency evidence remains uncached. Shared owns
  hashing, storage, playback and retirement. Full locked portable/Windows builds
  pass (1,461/522 warnings, zero errors); 121 executed affected tests pass, one
  explicit corpus case is not run. All 16 new cases pass again after test-only
  analyzer corrections; final changed-file diagnostics are zero. Shared's 34
  affected identity tests pass. Existing warnings and native acceptance remain.
  [Receipt](docs/validation/nmt-codec-waveform-identity-20261013.json),
  [adoption](../NeversoftMultitool/docs/codec-waveform-identity-20261013.md).
- **NMT XA allocation committed:** `b62a86a1` retains exact `8e7fe705`.
  The common XA/STR decoder kernel uses fixed stack scratch; exact mono/stereo PCM
  and predictor-history hashes match the actual predecessor. All fourteen bounded
  successor measurements allocate zero scratch bytes versus 1,424 bytes/group.
  Full portable/Windows builds pass (921/311 warnings, zero errors). Corrected
  focused tests pass; the initial runner-thread allocation failure is retained.
  [Receipt](docs/validation/nmt-xa-kernel-allocation-20261013.json),
  [implementation](../NeversoftMultitool/docs/xa-kernel-allocation-20261013.md).
- **NMT inherited test checkpoint committed:** `88c2d655` preserves mobile-layout
  callers and five unchanged golden files, and repairs complete selected-output
  checking and duplicate-reference rejection. Tests no longer overwrite references.
  The combined run passes all191 cases (114 XA/STR, 77 mobile; 18 new), no skips;
  test-only Full build614 warnings/zero errors, no changed-file findings.
  Current52P8/115combined packages are distinct from historical88/164; historical
  oracle parity remains unproven. [Scope](../NeversoftMultitool/docs/mobile-golden-checkpoint-20261013.md).
- **NMT malformed STR streaming committed:** `e7b0ce62` replaces complete
  encoded/PCM fallback buffers with fixed cross-sector raw groups. Synchronous
  staged output preserves source-error order, prior scratch files and the existing
  video-only fallback. All 39 affected tests pass, nine new, no skips. Full locked
  portable/test 921 and Windows 311 warnings, zero errors; no changed-file findings.
  Separate `fbebabf7` captures two inherited GBC fixture-path changes with every
  reference value unchanged. Exact Shared `8e7fe705` and unrelated index remain.
  [Receipt](docs/validation/nmt-str-raw-streaming-20261013.json),
  [implementation](../NeversoftMultitool/docs/str-raw-streaming-20261013.md).
- **Projected native point contraction committed:** canonical `031417f7` retains
  common quaternion dependence through the parent projection before enclosing the
  local defect. Rounding charges, fallback, owners, limits and tolerances remain.
  All 54 affected tests pass, seven new; Full locked build 764 warnings/zero errors,
  none in changed files. [Receipt](docs/validation/native-projected-point-20261013.json),
  [callable review](docs/complexity/projected-native-point.json).
- **In progress:** AWE adoption of exact `031417f7`, followed by one original
  116-time reduced Reporter window. Portable/Windows builds and affected consumer
  tests qualify the pin first. Application code and locks are unchanged; Reporter
  improvement is unproven. No full conversion retry or desktop interaction.
- **NMT direct XA playback committed:** `94114081` keeps exact `2d7a0304`.
  GUI playback uses selected original encoded sectors, then existing Windows-first,
  optional FFmpeg and bounded application decoding. Shared retains the player,
  clock, independent waveform cursors and source retirement. Forty focused tests
  pass; Full locked portable 921 / Windows 311 warnings, zero errors. Three new
  analyzer findings have corrected passing successors; changed files have none.
  No native interaction or actual-corpus codec acceptance is claimed.
  [Adoption](../NeversoftMultitool/docs/xa-streaming-20261013.md),
  [receipt](docs/validation/nmt-xa-playback-20261013.json).
- **AWE signed hierarchy adoption committed:** `60da120` / exact `af51f8d6`.
  Application source and locks unchanged; Full locked portable 550 / Windows 254
  warnings, zero errors; eight affected native conversion tests pass. Existing
  warning debt and native acceptance remain. [Receipt](docs/validation/awe-signed-prefix-adoption-20261013.json).
- **Reporter current result:** the original 116-time reduced window on this
  committed consumer declines at 0.0005443616238551727 against 0.0005, node 42 / primitive 0 /
  vertex 137. Prior 8ca4 result was 0.0005493007181828437. Signed prefix reduces X/Z
  hierarchy terms but does not qualify the export; no complete conversion retry.
  [Receipt](docs/validation/reporter-signed-prefix-20261013.json).
- **Signed hierarchy implementation:** `af51f8d6` retains final-axis signed
  defects across edges/cuts with unchanged rounding, fallback, owners and limits.
  All 68 affected Shared tests pass, including two new cases; Full 198 warnings / zero errors.
  [Receipt](docs/validation/native-signed-prefix-20261013.json).
- **NMT earlier XA conversion/discovery:** `d32968d9` / `10611c6b` retain
  bounded source conversion, channel/duration probing and legacy preview APIs.
  Those historical receipts remain unchanged; the current direct playback removes
  the GUI's completed-WAV prerequisite. Encoded staging, replay seeks, archive
  buffering, public byte/path conversion and per-group allocations remain limits.
- **Shared native point refinement completed:** `SceneHierarchyPointComparison.cs`
  reuses the existing SSE point helper inside the local error calculation. All 66
  affected tests pass; the two new cases reject the predecessor. Full build:
  514 warnings, zero errors, no changed-file diagnostics. Source ownership,
  rounding charges, tolerances and work limits remain unchanged.
  [Receipt](docs/validation/native-local-point-20261013.json).
- **Shared animation regression repaired:** all 20 affected cases pass on the
  current Full portable build (683 warnings, zero errors). The test now checks the
  exact identity-child reset, complete parent timeline and equivalent transforms;
  it retains original ownership checks. Runtime behavior is unchanged. Captured
  compiler output is partially elided; existing diagnostics remain debt.
  [Receipt](docs/validation/granny2-candidate-regression-20261013.json).
- **OTV common handoff:** the existing [route/acceptance handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md)
  separates adopted common components, remaining adapter limits and the native
  acceptance batch. Current processing implementation is committed; OTV handoff commit `045c251` records the remaining native batch.
- **Bethesda:** its session retains application source/pin, cycle13, comparable
  three-job shutdown observation and desktop. Read the live [mailbox](INTER-SESSION.md)
  before coordination. No Foundation desktop interaction or BMT edits are active.

## Consumer checkpoints

These are local source/pin observations, not fresh acceptance of each consumer.

| Consumer | Implementation checkpoint and exact Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `60da120c37aabc4e1b657e809068afe482e74303` / `af51f8d6241dc066c89645387cc69762baa675cb`; nine destinations have applicable common adoption. | Deferred native interaction, additional verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `fbebabf7747ac4deef6222e6db2a87655a4cb4fe` / `8e7fe705633ae390a5d8cc657ba3fdddcb800bf8`; runtime `e7b0ce62` bounds malformed STR scratch preparation; mobile/GBC test checkpoints committed. Preserve remaining inherited staged/deleted/research files. | Native interaction, remaining codec/buffering and game rendering semantics; licensing, quality and platform readiness. |
| Oregon Trail | Runtime `026b58aaa751f7df53bbfd66148473b32367739c` / `d7080cceff754bc0c04a9a83447a235b52aa6022`; source/check/browser/media/document/job adoption and streamed bank preparation. | Native acceptance; whole DLS/decoded-bank allocations, synchronous boundaries, replay seek, lazy original paths and quality/platform readiness. |
| Bethesda | Last peer-published checkpoint `9314db76` / `206d7629`, October13 06:50; picker and earlier Foundation adoption committed. | Peer-owned cycle13 and shutdown work, richer shared/domain adoption, native checks and program gates. This is the mailbox checkpoint, not a new survey of its working tree. |

## Latest verified implementation

OTV `55314ae` streams SF2 generation through existing Shared input ownership,
retaining public byte-array APIs and exact predecessor output hashes. For the
same132264-byte fixture, calling-thread writer allocation fell from929384 to
138320 bytes; streaming serialization allocated5968. This is not peak/total
playback memory. [Receipt](docs/validation/otv-sf2-streaming-20261013.json).

OTV `026b58a` propagates DLS cancellation through model walks and uses Shared
staged output for the default Windows bank cache. All55 affected tests pass,
10new, no skips. Full portable6warnings/0errors and Windows21/0; no changed-file
diagnostics. Original cache paths/fingerprint/errors remain. Failed replacement
preserves prior bank/meta; retry succeeds. Complete DLS/model allocations, cache
lock waiting and separate SF2/meta publication remain limitations.
[Receipt](docs/validation/otv-dls-cancellation-20261013.json).

Completed consumer jobs are terminal and their implementation claims are released.
Its AWE adoption and reduced check remain active as listed above. Closed logs are compressed. Existing diagnostics remain quality debt;
ImageSharp remains3.1.12 under the owner's no-upgrade decision.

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
