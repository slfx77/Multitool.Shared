# Retired resource ownership review

`reviews/retired-resource-disposal.json` reviews all 15 authored callables in
the two files below. The isolated quality increment changes XML documentation
only; release, assertion, field, and callback code remains unchanged.

| Source | Authored callables | Raw SHA256 |
| --- | ---: | --- |
| `src/Slfx77.Multitool.Core/Lifetime/RetiredResourceDisposal.cs` | 5 | `40CCD8C1A740DD23463A0164DC4EEE1855093293A1010942D6FA846CAF7A6CE8` |
| `tests/Slfx77.Multitool.Core.Tests/RetiredResourceDisposalTests.cs` | 10 | `1DF4ACEC62624FDCE95DC7FAB05C3B050427011806CA69D174CC72CFC462AB79` |

The complete source-only DevTools inventory is
`TestOutput/pending-native-viewport/core-quality-inventory-v1/inventory.json`,
SHA256 `CF218A4B780F440F5A6F3B211F97DACBDFF54919538BAFB5F440CFD1CCB2D58F`.
It resolves 317 authored callables across the two containing projects; only
the 15 in these exact files are claimed by this ledger. All 15 have XML
summaries and no scoped audit findings. Declaration hashes include their
documentation; changing XML can invalidate a method hash without changing
executable behavior. File hashes and PDB checks never normalize line endings.

The five production callables include the explicit constructor, the
expression-bodied `HasPending` getter, both `Add` overloads and `Dispose`.
The constructor's empty-list and constant field initializers are included in
its cost. The tests contain nine facts and the fake resource's explicit
`Dispose`. There are no authored local functions or primary constructors.
The test class and fake resource have synthesized parameterless constructors;
the fake's `Attempts` getter/private setter are auto-accessors without authored
bodies. They are documented and classified here, not assigned invented method
IDs. Release, reporter, assertion and ordering lambdas are included in their
enclosing authored callables under the maintained inventory policy.

## Ownership and cost model

This is an owner-thread collection, with no thread synchronization, automatic
retry, background task, GPU fence, or execution-retirement proof. The caller
establishes that resources are safe to release and retains the collection while
`HasPending` is true. Callbacks execute synchronously and may reenter the owner;
concurrent calls are outside its contract. A blocking or nonterminating callback
has no finite wall-clock completion bound.

For one ordinary disposal pass, let:

- `N` be the number of queued entries before the snapshot.
- `A` be successful new transfers made by callbacks or reporters during the pass.
- `I <= N` be snapshot actions admitted for execution and `F <= I` their failures.
- `C` be the existing pending-list capacity.
- `D_i` and `R_i` be each admitted release's and invoked reporter's actual cost.
- `S_ext` be the peak external allocations and stack from those callbacks.

Integer comparisons, reference copies and the fixed tuple fields cost O(1).
Labels and captured resource graphs are retained by reference; they are neither
scanned nor copied. Runtime allocation, JIT/GC, exception stacks and imported
library implementation overhead remain distinct from logical collection work.
Bounds assume allocation succeeds; they do not establish catastrophic
out-of-memory recovery. The nine deterministic tests do not inject allocation
failures or native COM errors.

The constructor and getter are O(1). `Add(Action,...)` validates fixed fields,
appends one entry, and updates a minimum-stage watermark. It is amortized O(1),
with O(N+1) work and new backing-array storage when an individual append grows
the list. It does not execute the callback, sort, deduplicate or inspect the
resource graph. `Add(IDisposable,...)` has the same insertion bound plus one
closure/delegate; a null resource returns after constant stage validation.
The deferred `resource.Dispose()` belongs to a later disposal pass's `D_i`.
Rejected transfers remain the caller's responsibility.

An empty or recursive `Dispose()` call returns in O(1). An ordinary call
materializes the current list through stable `OrderBy(stage).ToArray()`, then
clears the original references and walks the snapshot once. With integer keys
and the standard .NET ordered-enumerable sorting model, its bound is:

```text
T_dispose = O(N log(N+1) + A + 1) + sum(D_i) + sum(R_i)
S_dispose = O(N + A + F + 1) + S_ext
```

The space expression counts new logical snapshot, sort, pending-entry and
failure references, including the aggregate's copied failure references.
Preexisting list capacity is not a new allocation. Capacity retained after
the pass is O(max(C,N+A)); transient growth and the old snapshot can coexist.
Callback terms include nested owners and arbitrary reentrant work. Separately
charging known added-entry work is a conservative upper bound when a callback
term already includes those calls; it is not a timing decomposition.

Each admitted snapshot action is attempted once. A failure retains that entry
and blocks later prerequisite stages while independent same-stage siblings
still get their attempt. A callback's new entry is outside the snapshot and
stays owned for a later pass. Its stage watermark blocks later prerequisites
in the current pass; adding a new earlier stage after a prerequisite has begun
is rejected. Recursive disposal never creates a second snapshot. Reporter
failure is contained, while the original release exception remains in the
aggregate. Successful actions can remain referenced by the current snapshot
until the method returns; the reporter target is retained for the lifetime of
the collection, even after a successful drain.

There is no result cache. Every later pass snapshots and sorts its remaining
queue again. Across `P` finite retries, sum the per-pass bounds using each
`N_p/A_p/F_p` and callback cost. A permanently failing action or a callback
that keeps adding work prevents a finite bound based only on the number of
distinct original resources. `HasPending == false` reports drained ownership,
not a sealed collection: later independent transfers remain allowed.

## Test review and validation scope

All nine fixtures use fixed small lists, scalar flags and fake exceptions.
Their literal sizes make their collection work O(1); the ledger still lists
each actual disposal composition and names xUnit assertion/exception-check
costs `X_t/X_s`. Sequence assertions inspect the complete fixed expected and
actual histories. Assertion failure formatting remains external. The tests
exercise actual collection behavior rather than source-string assertions.

The cases independently require live prerequisites across a failed child,
same-stage sibling progress, only failed-action retry, deferred callback-added
children, rejection of too-late earlier stages, exactly-once recursive disposal,
reporter containment, and retention of the exact IDisposable instance. A test
which intentionally leaves a failed fake action pending owns no real native
resource. No test uses wall-clock waits, hardware, a native release failure,
or a garbage-collection timing assumption.

The unchanged executable bodies previously passed the nine helper cases in
Windows Core 168 passes plus one existing symlink-privilege skip, and in the
actual Linux Core 169 passes. The isolated XML-only files have a separate
non-documentation-line equivalence receipt at
`TestOutput/pending-native-viewport/core-quality-inventory-v1/documentation-only-proof.json`.
Those executions remain attributed to their exact prior sources; this quality
increment's validation is fresh source inventory and ledger matching, not a
relabeled binary or PDB proof. Other native host, renderer and donor methods
are outside this 15-callable quality review.
