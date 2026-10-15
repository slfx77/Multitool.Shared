# Retained workflow operations

`RetainedWorkflowOperation` composes the existing `ExclusiveWorkflowOperation`
and `MediaInputOwner`. It owns admission, the original source lease, complete
action draining, and explicit retry of failed prerequisite cleanup. Applications
retain cancellation, processing, output policy, and presentation callbacks.

The existing `RunAsync` route keeps its reporting contract: busy calls return
immediate completion, live action failures reach the supplied reporter, and
`DisposeAsync` permanently closes admission. Existing consumers can continue
using this route without adopting tracked completion.

Call admission and retirement from the application's serialized context. A
successful admission acquires its source lease synchronously before the action
can yield. Busy or retired owners reject another action without acquiring a
lease. The action includes preparation, processing, and result publication;
blocking work remains the application's responsibility to move to a worker.

For a pane whose caller observes the actual action result, construct the owner
with the overload that omits a default source factory and call
`RunTrackedAsync(acquireSourceLease, action, admitted)`. Supply the exact captured
source factory per action. The `admitted` callback receives the returned task
before source acquisition, refresh callbacks, processing or native row changes
can reenter admission. It can bind the caller's task identity and immutable status
scope. Source acquisition then runs synchronously before the starting refresh
and the action. Legacy starting refresh order remains unchanged.

Tracked busy calls return the same admitted task without invoking a replacement
factory, callback or action. Tracked action, callback and source-release failures
propagate through that task instead of invoking the legacy live reporter. A sole
cancellation produces a canceled task with the original token. Independent
failures retain their original objects in an aggregate. A failed admission
callback does not acquire a source or run the action. Factoryless owners reject
`RunAsync(action)` before admission rather than borrowing a mutable source.

Capture `CaptureInputFailure()` inside the admitted action before moving work to
a worker. The returned receiver stays associated with that action. It accepts
concurrent reports until the action drains, then rejects late reports rather
than attaching them to a replacement action. The immediate projector returns an
existing cleanup prerequisite, without disposing it, and must not throw for a
nonnull failure. Owners are deduplicated by reference in first-observed order.

Use `CreateBatchProjected` when a worker's original marked failure can later be
wrapped in an aggregate carrying additional prerequisites. This explicit route
captures original exception references until the action drains, then projects
the sole failure or one aggregate containing the complete captured graph. The
projector must deduplicate resource identities across that graph, as
`MediaInputRetirement.GetRetirement` does, preserving aggregate-owned markers
and declared cleanup stages. Existing constructors keep immediate per-error
projection. If batch projection itself fails, a deferred prerequisite retains
the frozen graph ahead of its exact source lease for explicit retry. Successful
projection is cached even when its discovered cleanup subsequently fails; a
null projection releases the ordinary source lease without retaining an empty
failure owner. Batch capture uses expected constant-time identity lookup and
O(e) storage for `e` distinct reported exceptions, plus the projector's costs.
Its overload taking `acquireSourceLease` first retains `RunAsync`'s existing
default-source admission and live original-error reporting; the factoryless
overload supports action-local factories through legacy or tracked admission.

`RunAsync(acquireSourceLease, action)` supplies an exact per-action source while
keeping legacy busy rejection, refresh order, and live failure reporting.
`RetryRetainedInputsAsync` can run while idle, inside an action, during source
reset or after retirement. This snapshots only prior retained inputs and neither
cancels nor drains the current action. Public retry reports current cleanup
errors; explicit drains retain the original-plus-retry diagnostic context. All paths join one published
input retry pass, so reentrant cleanup cannot dispose the same owner
concurrently. Await inside an action when subsequent work depends on cleanup;
pending retry fences new admission regardless of the action's lifetime. A drain
joining an earlier pass also visits newly retained terminal owners without
retrying the earlier pass's failed owners twice. Cleanup callbacks may start a
drain or retry but must not await the pass that is currently invoking them.

A direct exception emitted by this owner's public input retry retains its exact
reporting object and current cleanup causes, but is not projected back into the
same owner's replacement action. Its old prerequisites already retain their
original source. Another workflow's retry failure projects normally. This rule
recognizes only the direct emitted exception; callers wrapping or mixing it with
processing failures must capture each processing original before normalization.
The exact `AggregateException` type is retained. Its private namespaced `Data`
marker carries only an opaque per-workflow token; it adds no source reference
or global exception registry.

Failed prerequisites are not retried inside the completed action. They retain
the exact source lease as their final cleanup stage. `DisposeAsync()` stops
admission, requests cancellation once, drains the complete action, and then
visits retained cleanup. A failed retirement can be retried. Completed stages
are not replayed, and the action-drain failure is reported only on the first
attempt. A cancellation-dispatch failure remains a cause on subsequent attempts.
Callbacks may start retirement; awaiting this owner's drain from within its own
action would deadlock and is outside the contract.

`CancelAndDrainAsync` provides a reusable boundary for cancel, source reset or
explicit cleanup. It publishes a temporary admission fence before cancellation
can reenter and keeps the fence through worker, terminal callbacks and retained
input cleanup. Concurrent callers share the same attempt. While an action is
active, tracked calls still return its exact task; after it settles, new admission
is rejected until cleanup finishes. Admission then reopens unless permanent
retirement has begun.

After ordered cleanup, the final refresh observes idle state while the published
drain still fences admission. Refresh failure remains part of that attempt's
terminal result; completing the task early would lose this failure. A retained
owner distinguishes an action already captured by the inner drain from a separate
completed action. Independent cancellation-callback and action failures remain
separate even when their cancellation tokens happen to match.

The last tracked task is observed by the first explicit drain even when it
faulted or canceled before that drain began. This observation is cleared only
for the exact captured task. Later drains retry still-owned cleanup without
replaying that historical action failure or rerunning its processing. Cancellation
is requested once per reusable attempt; its failure remains visible in that
attempt, and the next explicit attempt can request cancellation again. A sole
reusable failure propagates directly, including the original cancellation token;
independent drain and cleanup failures are aggregated.

Permanent retirement begun during a reusable attempt closes admission immediately
and joins that same complete cleanup attempt. It does not retry a prerequisite
concurrently or perform a second automatic cleanup attempt. A later explicit
`DisposeAsync` can retry a failed prerequisite. Permanent retirement keeps its
existing aggregate-failure contract and cancellation-dispatch retention policy.

The underlying `ExclusiveWorkflowOperation` supplies the same tracked admission
and reusable `DrainAsync(cancel)` machinery without input ownership. Its drain
captures currently pending continuations; the retained owner adds the one-shot
observation of its latest tracked task and the longer cleanup fence.

For a source-scoped action whose completed result must remain observable at a
later reset, use `ExclusiveWorkflowOperation.RunTrackedUntilRetiredAsync`.
It shares tracked admission and the existing pending set; newly admitted tasks
stay in that set after completion. Ordinary `RunTrackedAsync` still removes
settled tasks. Joining a busy action returns its exact task without changing
the policy under which it was admitted. Both forms invoke the action even when
the caller's cancellation token is already canceled, allowing its existing
action-local cancellation handler to run.

Retained completions are observed by each reusable drain and by cached permanent
retirement. Dispose and discard a source-scoped owner after its dependent work
drains; retaining an owner keeps O(a) task references and diagnostic graphs for
its `a` retained actions. Bitmap scanning uses one action per source owner.
Ordinary failure objects remain in the retirement aggregate; sole unhandled
cancellation keeps its token but can surface as `TaskCanceledException` rather
than the original exception object. The action still owns its cancellation,
reporting, resources and source-last cleanup order. This route does not add a
source owner or change `RetainedWorkflowOperation`'s one-shot observation policy.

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
lookup and O(r) auxiliary storage. With `p` pending continuations, retirement uses
O(p + r) storage and visits them in O(p + r) time plus external cleanup and drain
costs. Deduplicating overlapping joined drain failures can take O(e squared) time
for `e` original aggregate causes; it traverses known aggregates only. Failed cleanup retains
its original owners until a successful explicit retry. This is a scoped callable
description; repository-wide source-hashed reviews remain separate.

Focused tests cover original-source admission, busy rejection, stable failure
receivers, ordered cleanup, reentrant cancellation and retry. They do not
establish native GUI acceptance or release readiness.
