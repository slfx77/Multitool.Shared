# Bounded parallel operations

`ParallelOperation<TInput, TResult>` executes an existing `IExecutableOperation`
through the shared operation registry. It is a sibling of `SequentialOperation`;
it borrows inputs and handlers and owns no source, job, cancellation clock or
output policy. The caller retains source leases until every worker has drained.

`ParallelOperationRequest` copies the finite input sequence and requires a positive
`maximumConcurrency`. Equal names or repeated references remain distinct original
occurrences. Synchronous `starting`, `completed` and `progress` observers run on
workers, may overlap, and must not be async-void. Progress notifications may arrive
out of order; the application keeps its existing presentation guards.

The handler's normal return is recorded before `completed`. Processed accounting
advances after `completed` returns and before `progress`. An observer can therefore
fail after an output is confirmed without erasing its result. No post-return token
check discards an already returned output. Format-specific recovery belongs in the
adapter, including whether an expected item failure becomes a returned result.

After every admitted worker drains, `ParallelOperationResult` contains immutable,
original-index-ordered `Results`, `ReturnedCount`, `ProcessedCount` and nullable
`ExecutionFailure`. The latter is the exact exception caught while awaiting the
parallel loop, including its cancellation token. Inspect it after saving the
receipt, then rethrow with `ExceptionDispatchInfo` at the caller's existing error
boundary. A receipt with an execution failure is not a successful batch. Concurrent
secondary unhandled errors retain `Parallel.ForEachAsync` await semantics; this
implementation does not add independent-fault aggregation.

For `n` planned occurrences and concurrency bound `w`, request/result storage is
O(n), with at most O(w) active iterations plus handler-owned memory. Structural
work is O(n), plus the handlers, observers and parallel runtime. An iteration's
external costs and output size remain adapter-specific. Snapshots are immutable
collections; referenced input/result objects are borrowed rather than deep-copied.

Neversoft's Texture route registers `texture.extract.batch.parallel` using this
implementation. Its adapter preserves existing format dispatch and per-item
recovery; the application owns row identities, diagnostics, native progress and
terminal presentation. Source retirement stays in `RetainedWorkflowOperation`.
Implementation, consumer adoption and native interaction acceptance are recorded
separately in the current work record and source-bound receipts.
