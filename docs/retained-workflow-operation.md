# Retained workflow operations

`RetainedWorkflowOperation` composes the existing `ExclusiveWorkflowOperation`
and `MediaInputOwner`. It owns admission, the original source lease, complete
action draining, and explicit retry of failed prerequisite cleanup. Applications
retain cancellation, processing, output policy, and presentation callbacks.

Call admission and retirement from the application's serialized context. A
successful admission acquires its source lease synchronously before the action
can yield. Busy or retired owners reject another action without acquiring a
lease. The action includes preparation, processing, and result publication;
blocking work remains the application's responsibility to move to a worker.

Capture `CaptureInputFailure()` inside the admitted action before moving work to
a worker. The returned receiver stays associated with that action. It accepts
concurrent reports until the action drains, then rejects late reports rather
than attaching them to a replacement action. The supplied projector returns an
existing cleanup prerequisite, without disposing it, and must not throw for a
nonnull failure. Owners are deduplicated by reference in first-observed order.

Failed prerequisites are not retried inside the completed action. They retain
the exact source lease as their final cleanup stage. `DisposeAsync()` stops
admission, requests cancellation once, drains the complete action, and then
visits retained cleanup. A failed retirement can be retried. Completed stages
are not replayed, and the action-drain failure is reported only on the first
attempt. A cancellation-dispatch failure remains a cause on subsequent attempts.
Callbacks may start retirement; awaiting this owner's drain from within its own
action would deadlock and is outside the contract.

Applications supply the seven messages through
`RetainedWorkflowOperationMessages`. NMT's `MeshExportWorkflow` is a thin adapter
which preserves its wording and `DdxCompanionTextureCache` failure projection.
No cache, game type, UI type, or application singleton enters Core.

The runtime is extracted from the owner-authored NMT
`src/NeversoftMultitool/App/Tabs/MeshExportWorkflow.cs` at commit
`5f22297497a7387648aff7455cd79b4bf586372f`, whose committed UTF-8 blob has SHA-256
`2f97bcf967a1de5c2e49b7b36741bb284b1198844756259c96643720c46cefec`.
The lifecycle bodies retain their behavior with injected messages and failure
projection. These authored Shared types and their tests are covered by root
0BSD; no imported library implementation is included in this extraction.

Admission and dispatch have constant overhead apart from the supplied callbacks.
With `r` distinct failed prerequisites, capture uses expected constant-time set
lookup and O(r) auxiliary storage. Retirement visits retained owners in O(r)
time plus their external cleanup and action-drain costs. Failed cleanup retains
its original owners until a successful explicit retry. This is a scoped callable
description; repository-wide source-hashed reviews remain separate.

Focused tests cover original-source admission, busy rejection, stable failure
receivers, ordered cleanup, reentrant cancellation and retry. They do not
establish native GUI acceptance or release readiness.
