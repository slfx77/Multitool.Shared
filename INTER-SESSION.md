# Multitool inter-session coordination

Canonical local file: `C:/dev/Multitool/Multitool.Shared/INTER-SESSION.md`.
Use this exact file across checkouts; a consumer's pinned copy is not the live mailbox.

The owner authorized a separate Bethesda session on September 20, 2026, while
the foundation session continues Shared/AWE. This is an exception to serial
application execution, not a replacement or reduction of the six-milestone plan.

## Ownership and current checkpoints

| Role | Owned work | Current source |
| --- | --- | --- |
| `foundation` | Shared implementation and AWE migration | Shared `C:/dev/Multitool/Multitool.Shared/.worktrees/media-process-v1` at `21a4de7`; AWE `C:/dev/Multitool-validation/20260912-integration/AweMultitool` at `28ce578`, Shared pin `21a4de7` |
| `bethesda` | BMT application work, adapters and application-specific features | Clean `C:/dev/Multitool-worktrees/bmt-material-preparation-20260912` at `9f08c55d`, Shared pin `2d498be3`; [handoff and preservation notes](docs/bethesda-session-handoff.md); new session not registered yet |

The foundation session owns shared API and implementation changes by default.
The Bethesda session may propose or implement a shared extraction after recording
the exact files and agreeing who owns them. Do not edit the same shared files
concurrently. Preserve existing application pins until their adoption is deliberate
and locally checked. Never move another session's branch or submodule underneath it.

## Foundation update — September 20, 2026

- Active checkpoint: AWE `28ce578`, Shared `21a4de7`.
- AWE's Granny readers now preserve original bone scale/shear and inverse binds.
  Browser/CLI compatibility is a separate application adapter with provenance.
  No Shared API or submodule change in this increment.
- Validation: 240 affected tests, portable Release and Windows GUI Release pass.
  This is not a new GUI interaction or private-corpus rendering acceptance result.
- Remaining AWE work includes model-placement/root-track fidelity, writer
  compatibility/retirement and broader rendering/domain integration.
- Current shared source file claims: none. The notification helper and handoff
  are committed on Shared main at `be7d8cf`; implementation source remains on
  the branch above. The foundation role is registered; Bethesda registers when
  its new root session starts.

## Bethesda update — awaiting the new session

- Read [the BMT handoff](docs/bethesda-session-handoff.md) and record the exact
  checkout, commit, submodule pin and active files here when work starts.
- Keep BMT's native renderer as the behavioral reference. Keep repacking, DDX,
  DMP reconstruction and carving independent of Explore.
- The foundation session is not requesting a BMT pin update or a repeat of
  historical build/GUI checks just to open this handoff.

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
