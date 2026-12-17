# Owned normalized scene preparation

`NativeSceneInput` carries an exact immutable `ModelDocument`, original scene index and optional
explicit `IAsyncDisposable` source owner. Constructor failure leaves the supplied owner with the
caller. Successful construction owns it until either unclaimed input disposal or one internal
preparation claim. A claimed handle cannot be claimed again; public disposal of that transferred
handle does not release the prepared scene's source. Each internal release attempt publishes its
completion task before any callback. Cleanup errors remain visible and retain the failed source owner.
Public disposal and arbitrary `IAsyncDisposable` owners continue to observe their original failed task.
The internal claimant route can retry a settled failure only when the exact retained source owner is
the existing sealed `MediaInputOwner` or `MediaInputLease` and this exact input was claimed. A failure
observed through public unclaimed disposal does not gain retry authority through a cleanup wrapper.
Their contracts preserve successfully
released prerequisites, ordered source-last release and final-reference authority. Active and
successful attempts remain shared. `PreparedScene.DisposeAsync` uses this route after caller-proven
native retirement; it cannot establish that proof itself.
Release may run on a continuation/thread-pool thread. An owner with thread affinity must marshal its
own cleanup. Synchronous disposal reentry can observe the registered task; awaiting that outer task
from inside its own source cleanup is a dependency cycle and is not a supported completion pattern.

Acquire the source lease **inside the invoked factory**. `OwnedPreparation<T>` can cancel a request
before it invokes the factory and can only dispose results it actually receives. A lease acquired
outside that factory and captured by a closure has no such cleanup guarantee. An adapter that reads
and normalizes a source must release its lease if it fails before successfully constructing the
input. If it constructs an input but fails before returning it, it must dispose that unclaimed input.
No path, source label or scene display name substitutes for the exact owner/document/request identity.

`PreparedScene.CreateAsync` awaits the source factory, claims its input, then prepares the actual
`SceneSampleEvaluator` and two complete pose/normal pairs on the thread pool. It evaluates authored
rest before preparing the actual referenced PNG images. `NativeScenePreparationOptions` supplies
explicit combined sample, per-image encoded and total retained-pixel budgets plus the existing normal
condition policy. The result exposes internal borrowed evaluator/sample/pixel objects to the view's
controller; its initial sample is complete. A singular normal result remains a per-draw diagnostic.

Failure or cancellation after input acquisition awaits its owned source cleanup before returning.
`NativeSceneCleanupException` explicitly retains the exact failed input, original source owner and
cleanup error; if preparation also failed, that original error/cancellation is retained separately.
The same typed failure comes from prepared-result disposal, so stale-result cleanup cannot lose the
source owner merely because it only returns an exception. No partial successful result is published.
Native PNG operations retain their streams and source owner until actual Windows operation
completion; cancellation cannot shorten that lifetime. The passed token is checked again before
return, but it is not a permanent source subscription. The view must also check its exact request
identity before adopting and must observe matching source retirement after adoption.

`OwnedPreparation<T>` suppresses errors thrown by an already-stale factory. Therefore the view's
factory wrapper must catch `NativeSceneCleanupException` **inside the factory**, register/retain the
exception or its `FailedInput`/`SourceOwner` in the view's failed-owner graph, report the failure, then
rethrow. The registration must precede any fallible external report callback. The helper separately
propagates stale-result disposal errors; the caller must retain/report their typed failed owners too.
Retaining such a failure is not proof that cleanup completed and does not authorize calling the
underlying owner a second time. Never dispose `SourceOwner` directly. The claimant must first drain
preparation and prove complete native retirement before retrying the input's internal release route.
`NativeSceneRequest` registers typed failures before stale-factory suppression and keeps one unresolved
entry per exact input. It drains the actual preparation task, including a faulted result, and requires
successful viewport retirement with no native operation, pending cleanup, surface or graphics owner.
When no viewport session acquired the renderer, direct renderer disposal must complete instead.
Only then may explicit disposal retry a settled input failure. A failed native retirement or callback
detachment never becomes a successful proof merely because a later session looks empty.

The request resolves only a successfully released input's typed failure. Ordinary wrappers, empty
aggregates and unrelated cleanup leaves remain blockers. Its controller retains failed requests and
retries their exact owners; its presenter retires controls and drains admitted scene workers once,
then forwards explicit retries through the same view. Historical worker errors remain on the first
operation and its callers' tasks. Completed worker registries and obsolete source-error roots are
cleared only after their actual drain; control failures remain retained. This implements the ownership
path, but consumer adoption and native shutdown/source-replacement acceptance require separate checks.

The prepared result owns no GPU object and cannot prove GPU completion. The view must register it
alongside the partially configured renderer/session before any native callback and retain it through
surface, renderer and graphics retirement. If retirement is uncertain, keep that complete graph
reachable. Only after GPU dependents retire may the view dispose the prepared result/source owner.
`OwnedPreparation<PreparedScene>` can dispose stale, never-adopted results directly because those
results have not created GPU dependents. Adoption must remain a callback-free ownership assignment;
mount/configure/activate afterward under the view's registered ownership graph.

Payload accounting preserves the underlying component exclusions: sample array payload is distinct
from evaluator/source data and object headers, encoded copies are bounded per referenced image, and
retained RGBA bytes are separate from PNG/BCL/native decoder scratch storage. These are not process
or GPU budgets. Subsequent sample evaluation and native use remain serialized by the view. This
component does not implement source cancellation subscriptions, animation clocks, GPU retirement,
window shutdown, browser-session creation or an application adapter.
