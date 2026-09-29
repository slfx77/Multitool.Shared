# Provisional publication and submission outcomes

`SubmissionResourceRetirement` now also coordinates bounded publication
participants. This follows BMT's provisional mesh publication pattern at donor
`8108af41`, within the existing recording owner rather than a second queue or
frame lifecycle.

An owner enlists an `ISubmissionParticipant` during recording. Enlistment uses
reference identity, is idempotent within that recording, and has a separate
positive limit (4,096 by default). Resource transfers retain their independent
limit and cleanup ownership. After `MarkSubmissionPossible`, the backend must
call `ReportSubmission` before starting another recording or associating a fence.
Existing resource-only callers must also report this fact.

| Outcome | Required fact | Publication consequence |
| --- | --- | --- |
| `Submitted` | The native execute call returned normally on the ordered queue. | Later commands on that queue may rely on the recorded upload. This proves neither GPU completion nor successful presentation. |
| `DefinitelyAbandoned` | Execution was never attempted. | Invalidate provisional state; retained resources can retire without a fence. |
| `SubmissionUncertain` | Execution may have occurred, but a normal execute return is unproven. | Do not publish known-good cache state or release potentially executing resources. |

`AbandonRecording` supplies the definite outcome. Full retirement resolves any
still-open recording as abandoned, or an unresolved attempted submission as
uncertain, before releasing resources using the caller's explicit retirement
proof. Participants receive one notification per enlistment period, in order.
Independent failures are aggregated after all notifications. Notification is not
retried: participants must invalidate partial publication on their own failure,
while actual resource ownership remains in the retryable retirement ledger.
Callbacks cannot mutate the ledger recursively. Capacity is reused after dispatch.

## Native integration

The public scoped `Direct3D12FrameContext.Enlist` delegates to that owner. The
stock device reports successful execution before calling Present. A notification,
Present or later signal failure cannot turn that fact into abandonment or
uncertainty. Native callbacks cannot recursively prepare, record, resize, capture
or retire sibling owners. Borrowed native handles remain subject to their existing
scope and lifetime contracts.

The production `SceneTextureResources` enlists the exact prepared texture graph
before recording its copies. It publishes upload readiness from the device's
outcome, replacing `SceneRenderer`'s manual post-Present acknowledgment. Its
staging still retires separately after actual completion. An abandoned or
uncertain graph cannot bind as ready or retry partial uploads. Existing session
retirement disposes that graph; no descriptor slot is reused or overwritten by
this change.

Abandonment callbacks may fail without invalidating the GPU retirement proof.
The device returns the callback error separately from its `Drained` result, and
the public rendering context preserves it alongside the original render error.
Independent resource cleanup still runs. Terminal-device cleanup errors remain
visible in the existing retirement trace.

## Verification

Runtime `9855609`, finalized by `c6309fa`, passes the locked portable Release
build and **47 focused cases** without skips: 21 new participant cases, 17 existing
submission-retirement cases and nine existing disposal cases. The latter ran
separately after correcting their namespace in the class filter; the first run
executed 38 cases. Core retained 46 existing warnings with no changed-file findings.

Windows Release at `c6309fa` passes with 31 existing warnings and no changed-file
findings. Its first build caught a remaining `CompleteUploads` call in the older
pipeline probe and a concrete-return-type analyzer warning; both are corrected.
The portable-tested Core source did not change in that correction.

- The actual public recording suite passes **79 checks/four captures**. It
  observes Submitted before any fence or release, rejects native reentry,
  deduplicates references and reports deliberate notification failures without
  suppressing other participants. Known Execute remains Submitted when a callback
  throws. Canceled commands report DefinitelyAbandoned, preserving both the
  cancellation and callback error while releasing resources without a fence.
- The production multisample/inspection suite passes **81 checks/18 captures**.
  Repeated textured frames retain the existing pixel assertions, and staging
  retires after actual completion with a byte-identical subsequent image.

Both processes (35572 and 7832) exit zero, are absent afterward and release every
graphics lease. Receipts `SubmissionOutcomeCoreBuild01`, `CoreTests01`,
`CleanupTests01`, `GalleryBuild01/02`, `RecordingGpu01` and `MultisampleGpu01` under
`TestOutput/archive-waveform-20260914` identify source and five actual GPU payload
hashes. The four GiB admission default remains unchanged. Actual device removal,
injected native Execute/Signal failures, application adoption and private-world
fidelity were not exercised by this increment; uncertainty is covered portably.

## Donor boundary

The BMT mesh cache validates the exact pending publication, node and current
cache membership before commit. Applications must preserve such identity checks
for asynchronous results; a cache key alone is insufficient after replacement.
This change does not introduce a new game cache, LRU, source owner or renderer.

Two donor behaviors are deliberately not generalized: its submitted participant
callback also runs after ambiguous Execute/Signal failures, and its texture
promotion immediately changes persistent descriptors/residency after recording
a transition without transactional abandonment handling. Shared reports explicit
outcomes instead. Descriptor replacement additionally needs old-slot lifetime
proof; a CPU descriptor overwrite is not rolled back by discarding commands.
Raw device-removal fence sentinels remain invalid completion evidence.

World-cache admission, descriptor-slot retirement, streaming budgets, BMT provider
adoption and game-world fidelity remain subsequent work. Shared implementation
and the verified native paths do not establish complete consumer or release
acceptance.
