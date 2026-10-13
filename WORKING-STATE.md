# Current implementation work

Updated October 13, 2026. The full M1-M6 program, original requirement IDs and
TB1-TB6 remain active. Common implementation, consumer integration and acceptance
are separate; no milestone is accepted across all four applications.

## Active work

- **OTV conversion cleanup candidate is implemented, not yet qualified.**
  `BatchConverter` preserves execution failures and uses the existing job's input
  owner to retain failed staging cleanup before source retirement, including
  cooperative cancellation. Active files are the converter, two small staging
  adapters, request/operation wiring, `BatchConverterPage.Conversion.cs`, and
  focused staging tests. Qualification waits for NMT's final build; exact OTV
  Shared pin `d7080cce` remains unchanged. No desktop interaction is involved.
- **NMT catalog retirement is committed:** `1d76b6d6`, exact Shared `8e7fe705`.
  Failed nested admission now retires before returned children and parents,
  closing the preceding checkpoint's catalog ownership deferral. All 64 focused
  cases pass, including 13 new; one explicit private-corpus case is not run.
  Full locked portable/test 921 and Windows 311 warnings, zero errors, with no
  scoped diagnostics or new whole-log identities. Seven source/test/doc paths
  committed; inherited staging preserved. CUT/NDS/SDAT preparation and successful
  synchronous catalog disposal retain their documented limitations.
  [Receipt](docs/validation/nmt-catalog-retirement-20261013.json).
- **NMT nested-capture cancellation is committed:** `1ee5ac27`, exact Shared
  `8e7fe705`. Request/source cancellation reaches bounded JAR preparation; nine
  ordinary callers forward their tokens. All 105 affected cases pass, no skips.
  Final Full locked portable and Windows builds each report 311 warnings and zero
  errors; unchanged tests retain their Full 614/0 compilation evidence. Complete
  warning comparison finds no new identities. CUT/NDS/SDAT and three catalogs
  retain legacy admission; catalog failed-admission prerequisite ownership remains
  open, including its existing I/O-failure path. Only Mobile's token hunk was
  committed; inherited working changes and staging remain preserved.
  [Receipt](docs/validation/nmt-nested-cancellation-20261013.json).
- **Centered projected defect and AWE adoption are committed:** Shared `da83f258`,
  AWE adoption `9c4f7a2`, outcome `908407a`. All 54 Shared and eight consumer tests
  pass; Full locked Shared 764 / AWE portable 550 / Windows 254 warnings, zero
  errors and no changed-runtime findings. Existing warning debt remains.
  [Shared receipt](docs/validation/native-centered-point-20261013.json),
  [consumer receipt](docs/validation/awe-centered-point-adoption-20261013.json).
- **NMT nested JAR admission is committed:** `6da042ac`, exact Shared `8e7fe705`.
  Existing Shared snapshot ownership replaces its complete managed package array;
  original identity, size/depth validation, independent child reads and cleanup
  retries remain. All 56 affected tests pass (14 new), no skips. Full locked
  portable/test 921 and Windows 311 warnings, zero errors and no changed-file
  findings. The initial test-helper recursion and two analyzer findings have a
  passing successor. Inherited staging is preserved; native acceptance remains
  open. [Receipt](docs/validation/nmt-nested-jar-20261013.json).
- **NMT STR fallback is committed:** runtime `e7b0ce62`, separate inherited GBC
  fixture-path checkpoint `fbebabf7`, exact Shared `8e7fe705`. Fixed cross-sector
  groups replace complete encoded/PCM buffers; existing valid XA behavior remains.
  All 39 affected tests pass (nine new), no skips. Full locked portable/test 921
  and Windows 311 warnings, zero errors; no changed-file findings. Unrelated index
  preserved. [Receipt](docs/validation/nmt-str-raw-streaming-20261013.json).
- **Reporter improves but remains declined:** the original 116-time reduced
  window decreases from `0.0005443616238551727` to `0.0005242160845453473` (3.70%),
  still above `0.0005`, at node 42 / primitive 0 / vertex 137. This is current
  committed-consumer evidence; no full conversion retry or tolerance change.
  Initial helper compilation included older generated artifacts; its corrected
  exclusion ran successfully on the same payload. Further fidelity work must
  target the remaining bound, independently of application migration.
  [Current result](docs/validation/reporter-centered-point-20261013.json).
- **Shared projection implementation is committed:** `031417f7` keeps quaternion
  correlation through parent projection; all rounding, fallback, source owners,
  tolerances and work limits remain. Full locked build 764 warnings/zero errors;
  54 affected tests pass, seven new, no changed-file findings.
  [Receipt](docs/validation/native-projected-point-20261013.json),
  [callable review](docs/complexity/projected-native-point.json).
- **Bethesda remains peer-owned:** application source/pin, cycle13, comparable
  three-job shutdown observation and desktop. Read the live [mailbox](INTER-SESSION.md).
  No Foundation BMT edits or desktop interaction are active.

## Consumer checkpoints

These are local source/pin observations, not fresh acceptance of each consumer.

| Consumer | Implementation checkpoint and exact Shared pin | Remaining gates |
| --- | --- | --- |
| AWE | `908407a` (adoption `9c4f7a29f0ce7418d103db9bf5962ea7f744af74`) / `da83f2583700f082e2bc29583fec741c03979aca`; nine destinations have applicable common adoption. | Deferred native interaction, additional verified domain bindings, advanced rendering/animation/export fidelity and release readiness. |
| Neversoft | `1d76b6d69cadf8718948c1986a6a282c7501189c` / `8e7fe705633ae390a5d8cc657ba3fdddcb800bf8`; failed catalog admission owns ordered retry prerequisites and forwards cancellation; bounded nested JAR snapshots and malformed STR preparation remain. Preserve inherited staged/deleted/research files. | Successful sync catalog disposal retries, native interaction, remaining codec/buffering and game rendering semantics; licensing, quality and platform readiness. |
| Oregon Trail | Runtime `026b58aaa751f7df53bbfd66148473b32367739c` / `d7080cceff754bc0c04a9a83447a235b52aa6022`; source/check/browser/media/document/job adoption and streamed bank preparation. | Native acceptance; whole DLS/decoded-bank allocations, synchronous boundaries, replay seek, lazy original paths and quality/platform readiness. |
| Bethesda | Last peer-published checkpoint `9314db76` / `206d7629`, October13 06:50; picker and earlier Foundation adoption committed. | Peer-owned cycle13 and shutdown work, richer shared/domain adoption, native checks and program gates. This is the mailbox checkpoint, not a new survey of its working tree. |

## Earlier implementation evidence

Earlier source-bound receipts remain valid for their recorded sources: NMT
[direct XA](docs/validation/nmt-xa-playback-20261013.json),
[waveform identity](docs/validation/nmt-codec-waveform-identity-20261013.json),
[fixed decoder scratch and mobile checkpoint](docs/validation/nmt-xa-kernel-allocation-20261013.json);
OTV [SF2 streaming](docs/validation/otv-sf2-streaming-20261013.json) and
[DLS cancellation/publication](docs/validation/otv-dls-cancellation-20261013.json).
The [OTV handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md)
retains its remaining native batch and processing limitations.

AWE, Shared and NMT catalog qualification jobs are terminal; the NMT catalog retirement checkpoint is committed at `1d76b6d6`.
Closed logs are compressed, except the
small portable log required by the current Reporter provenance chain. No payload
copies, GUI, WSL or publication occurred. ImageSharp remains 3.1.12 under the
owner's no-upgrade decision; existing diagnostics remain quality debt.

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
