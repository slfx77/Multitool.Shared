# Current implementation work

Updated October 13, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

- **Next:** adopt canonical signed hierarchy refinement `af51f8d6` in AWE, build
  its identified portable payload and run the existing reduced Reporter window.
  The existing harness needs no edits; pass the new Shared commit explicitly.
  No full conversion retry until the reduced result qualifies. Native acceptance
  stays queued while Bethesda owns desktop interaction.
- **Signed hierarchy refinement committed:** `af51f8d6` retains final-axis signed
  defects across edges and completed cuts with unchanged separate rounding,
  original fallback, source owners and work/tolerance limits. All 68 affected
  tests pass (two new); final Full build 198 warnings/zero errors, no changed-file
  diagnostics after the private token-order repair. No consumer adoption or new
  Reporter result is claimed. [Receipt](docs/validation/native-signed-prefix-20261013.json).
- **AWE Shared adoption committed:** `09fe818` adopts exact `8ca4cda8` with
  unchanged application source/dependency locks. Full locked portable and Windows
  builds pass (550/358 warnings, zero errors); all 140 affected synthetic tests
  pass without skips. Native interaction and complete export fidelity stay open.
  [Adoption](../AweMultitool/docs/shared-adoption-20261013.md),
  [receipt](docs/validation/awe-shared-adoption-20261013.json).
- **NMT XA discovery/preview committed:** `10611c6b` extends `d32968d9` bounded
  conversion to one source-backed channel/duration probe and parent/selected
  preview preparation. All 73 executed cases pass (21 new); one explicit corpus
  case not run. Full locked portable/Windows builds pass (921/414 warnings, zero
  errors), with no changed-file diagnostics. Exact `2d7a0304` pin and unrelated
  staging stay unchanged. Preview still completes a WAV before playback; direct
  XA BYOC playback, legacy byte/path buffering and native acceptance remain open.
  [Adoption](../NeversoftMultitool/docs/xa-streaming-20261013.md),
  [receipt](docs/validation/nmt-xa-preview-20261013.json).
- **Shared native point refinement completed:** `SceneHierarchyPointComparison.cs`
  reuses the existing SSE point helper inside the local error calculation. All 66
  affected tests pass; the two new cases reject the predecessor. Full build:
  514 warnings, zero errors, no changed-file diagnostics. Source ownership,
  rounding charges, tolerances and work limits remain unchanged.
  [Receipt](docs/validation/native-local-point-20261013.json).
- **Reporter export fidelity remains open:** a current reduced-window check on
  committed AWE `09fe818` / Shared `8ca4cda8` retains the original 116 key times
  and window. It declines with conservative position bound 0.0005493007181828437
  against 0.0005 (node 42, primitive 0, vertex 137). This supersedes the old
  payload's bound as the current observation; intervening changes are not isolated
  to the latest refinement. No full conversion or tolerance change. The signed-prefix successor is committed and locally tested; a fresh actual
  AWE payload and the same reduced window must establish its effect.
  [Receipt](docs/validation/reporter-current-window-20261013.json).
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
| AWE | `09fe81880270fcaf3e89bcb8650774ee23187e0b` / `8ca4cda810833e69aeb63a541ca95ca92c9605e4`; nine destinations have applicable common adoption. | Deferred native interaction, additional verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `10611c6b31323a4d59ad0797910d22ad3bb7353b` / `2d7a030488c7f160999dcb4ad1fb986488a701a2`; common handoff, XA conversion, discovery and staged preview streaming committed. Preserve inherited staged/deleted/research files. | Native interaction, remaining codec/buffering and game rendering semantics; licensing, quality and platform readiness. |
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

All Foundation build/test jobs from those components are terminal and claims are
released. Closed logs are compressed. Existing diagnostics remain quality debt;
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
