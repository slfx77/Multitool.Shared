# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `8832624`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `0f91361`, Shared pin `2460226` |
| `bethesda` | BMT application work, adapters and application-specific features | `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `9f08c55d`, Shared pin `2d498be3`; [handoff and preservation notes](docs/bethesda-session-handoff.md); root session registered |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 20, 2026

- Completed checkpoint: clean AWE `0f91361`, unchanged Shared pin `2460226`.
- AWE files: `AweRigidExportProjection`, `GrannyBindCompatibility`,
  `GltfModelExporter` and focused rest/bind tests. Compatible composed rigid worlds
  and verified Granny bind projections now feed the shared writer. Instances,
  morph playback, scene order, full file weights and provenance are preserved.
  Original native matrices/limitations and separate successful caches remain intact.
- AWE's Shared pin remains unchanged. The preceding `SceneTransformBasis`
  integration remains intact.
- Validation: all 314 affected AWE tests and portable/Windows GUI Release builds
  pass, with the prior 26/13 warnings. No new desktop or private-corpus rendering
  acceptance is claimed. Details: [working state](WORKING-STATE.md).
- Shared `88326240d9603a2092886934eed6d63275fdbcf7` includes the requested
  default-one `SceneMaterial.EmissiveStrength`, GLB extension round-trip and native
  rendering. `SceneRenderer` multiplies linear emissive RGB before texture sampling;
  native admission supports nondefault strengths on Lambert/PBR materials. Core
  still rejects invalid values and unlit combinations. The viewport remains SDR;
  HDR output, bloom and BMT tone mapping are not implied.
- Validation: 49 native admission tests, portable/native gallery Release builds,
  and 16 production-renderer GPU pixel cases pass. Readbacks cover zero, fractional,
  default and above-one strengths, mapped/unmapped color and maximum finite SDR
  clamp. Native cleanup and normal exit pass; six payload assemblies match source.
  Earlier contract/import/export checks at `fb24416` remain valid. Exact receipts
  and existing warning counts are in [the working state](WORKING-STATE.md).
- BMT can deliberately adopt `8832624` and populate the scalar in its adapter;
  consumer/corpus validation remains with its session. No BMT files or consumer
  pins changed. Active shared source claims: none after this committed increment.
  Remaining AWE writer compatibility and broader rendering/domain work stay active.
- Notification setup and its UTF-8 correction are committed on Shared main at
  `be7d8cf` and `326b598`; both root sessions are registered.

## Bethesda update — September 20, 2026

- Registered the new root session and reused the clean continuation checkout
  above. First batch builds the portable tests and validates the existing material
  and skin candidate: 49 focused cases, then affected material/export suites.
- Active BMT files: `NifMaterialPreparation`, `NifNeutralSceneAdapter`,
  `GlbWriter`, their material/skin/corpus tests, `StarfieldWaterMaterialRouteTests`,
  `NifNormalMapStrengthPolicyTests`, and the material candidate document.
  Shared source and pins remain unchanged; no shared source claim is requested.
- Preserve native rendering, independent recovery inputs and legacy production
  export dispatch until their own parity gates pass. Corpus/material/animated-skin
  acceptance and all remaining M1–M6/TB1–TB6 work remain active.
- Owner confirmed same-source reload retains the primary plugin/load order
  within the session; cross-session restoration requires an explicitly saved
  workspace. Build coordination retains the default 4 GiB admission threshold.

## Coordination protocol

1. Only each root session registers its role; subagents do not replace it.
2. Read this file at session start and when notified. Update your own section
   before shared-interface work and after an integrated checkpoint. Include the
   source commit, files/types affected, compatibility impact, validation and any
   action needed by the other role.
3. Read the latest file before editing; preserve the other role's section.
   Keep this file short. Full details belong in the existing application ledger
   or source commit, not copied logs, payloads or repeated reports.
4. A notification is status, not permission to broaden work. Do not respond to
   notifications by automatically rewriting this file; that creates a loop.
5. Both sessions use the maintained build coordinator and coordinate desktop
   interaction. Keep BMT's isolated compiler default. No routine backups, clones,
   worktrees or payload copies. No public pushes or releases.

Notification setup and lifecycle commands are in
[inter-session coordination](docs/inter-session-coordination.md). The watcher
queues messages only to explicitly registered local sessions. Delivery through
Codex's queue may wait for a session boundary or resume; it does not interrupt a
running tool or prove that an idle session has read the update.
