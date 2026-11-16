# Submission-owned native resources

`SubmissionResourceRetirement` in Core extracts the ownership rules used by BMT
`GpuCommandRecorder12` at donor `8108af41`. It supplies bounded, creating-thread
bookkeeping, independent of a device, queue, timer, renderer or frame-slot count.
It reuses `RetiredResourceDisposal` to retain failed releases and their prerequisite
stages. Stages apply within one recording; different batches are independent.

An owner begins a recording and transfers resources whose final use belongs to
that recording. Rejected transfers leave ownership with the caller. The owner
marks submission possible **before** crossing the native execute boundary. Even
an exception from that boundary can leave resources executing, so unfenced
resources remain retained. The caller reports the execute outcome before any new
recording or fence association; [publication participants](submission-publication.md)
receive explicit submitted, abandoned or uncertain facts independently of cleanup.
After a successful queue signal, the caller associates
its actual monotonically increasing fence value with the covered submissions.
Only a verified completion, definite abandonment before execution, or explicit
full idle/device-terminal proof admits release. The device-removal sentinel is
never interpreted as ordinary fence completion.

Empty recordings allocate no batches. The constructor bounds pending resource
registrations; a partially released batch conservatively consumes its original
capacity until its remaining releases succeed. Resource callbacks cannot mutate
the ledger recursively. Failed batches remain available for retry while independent
eligible batches continue. These operations do not create execution safety: the
backend must supply accurate submission and retirement facts.

## Stock Direct3D12 integration

The existing `Direct3D12Device` supplies its real execute/signal/wait/abort facts.
Its serialized recorder and fence cadence are unchanged. An uncertain execute or
failed signal keeps transferred resources owned; a later successful signal can
cover that work. Cleanup failure is separate from GPU proof, is recorded, and
retains ownership for retry. Final device disposal cannot release its native
prerequisites while deferred resource cleanup still fails.

The scoped `Direct3D12FrameContext.RetireAfterFrame` API transfers application
resources while the callback is active. The stock owner admits at most 65,536
pending registrations; an application may group dependent resources into one
retryable disposable bundle. Preparation, prior frames and other queues must no
longer reference the transferred resource. It must not be reused in a later frame.
The device rejects frame, surface, lease and preparation reentry from release
callbacks, as it does during recording callbacks.

`SceneTextureResources` transfers its complete staging bundle before its first
copy command. Until that transfer succeeds, the scene retains cleanup ownership.
Afterward the device alone owns staging retirement. Default textures, descriptors,
source images and output pixels remain unchanged. The original combined aligned
allocation budget still admits peak memory before construction. Internal counters
distinguish the admitted peak, currently retained staging and resident textures;
partial allocation or cleanup failures conservatively retain their whole admitted
count. Successful submission/presentation alone does not reduce these counters.

## Acceptance

Runtime `88f81fa` passes a locked portable Release build and **26 focused cases**
without skips: seventeen new submission cases and nine existing cleanup cases.
They cover definite aborts, possible unfenced execution, covered fences, retryable
cleanup, capacity/thread/reentry rejection and stage prerequisites. The build has
46 existing warnings, with no changed-file diagnostics.

Shared `c960c25` passes the Windows Release build and actual GPU checks. This source
differs only by a probe nullability annotation and a budget-description correction.
The first Windows build reported that annotation twice; the corrected build retains
31 existing warnings, including rebuilt dependencies, and no changed-file findings.

- Public recording/retirement: **66 checks/four captures**. Present retains the
  resource; a real fence permits cleanup, deliberate cleanup failure keeps it
  owned, and later admission retries it. Native ownership reentry is rejected
  from the disposer. Cancellation after transfer releases a definitely unsubmitted
  batch exactly once without advancing a fence.
- Production multisample/inspection: **81 checks/18 captures**. In the filtered
  texture fixture, adapter-aligned committed resource ownership drops from
  **262,144 to 131,072 bytes** after fence 4: all 131,072 upload bytes retire, while
  the default textures remain. The later rendered frame is byte-identical. These
  are retained native allocation costs, not process working-set measurements.
- Production transmission: **128 checks/26 captures**, with unchanged pixel
  assertions and tolerances.

All runs use the unchanged four GiB admission default and terminate normally with
zero retained graphics leases. Receipts `SubmissionRetirementCoreBuild01`,
`CoreTests01`, `GalleryBuild01/02`, `RecordingGpu01`, `MultisampleGpu01` and
`TransmissionGpu01` under `TestOutput/archive-waveform-20260914` record exact source
and five GPU payload hashes. No full application, private-game world residency,
Linux execution, actual device-removal or injected native signal-failure pass is
claimed. Uncertain submission and terminal proof are covered by the portable
ownership tests; native evidence covers ordinary submission, abort and cleanup.

BMT application source, pins, multiple frame slots, HDR targets, cache publication
and world-streaming policies are unchanged. Its application adoption and broader
world residency remain separate work in the existing completion program.

## Callable and cost review - November 15, 2026

This review covers the current
[SubmissionResourceRetirement](../src/Slfx77.Multitool.Core/Lifetime/SubmissionResourceRetirement.cs),
[SubmissionResourceBatch](../src/Slfx77.Multitool.Core/Lifetime/SubmissionResourceBatch.cs)
and [ISubmissionParticipant](../src/Slfx77.Multitool.Core/Lifetime/ISubmissionParticipant.cs)
contract. There are 19 authored callable bodies: the retirement constructor,
three explicit getters, fourteen methods, and the batch's `Retain` method.
Each has an XML summary; the getter contracts are documented on their properties.
The interface's `OnSubmissionOutcome` declaration has documentation but no body.
There are no authored lambdas or local functions in these three files. Batch
construction and auto-accessors are classified separately below. Historical
validation above retains its original scope; this review adds no execution result.

### Cost model

Let B be retained batches, R their original registration counts summed together,
K registrations in the current batch, and P participants in the current recording.
A partly released batch still contributes its original count to R. B is at most R;
R and P have separate configured positive limits. Participant identity uses runtime
reference equality and identity hashing, never user equality/hash overrides.
Hash operations have expected O(1) lookup and conservative O(P + 1) collision cost.

Let C_B be retained batch-list capacity, C_R the sum of retained resource-list
capacities in those batches, C_P participant-list capacity, and H participant
hash-set capacity. Metadata occupies O(C_B + C_R + C_P + H + 1), plus resource,
label and participant objects retained by reference. Lists and the hash set keep
their capacity after clearing; drained batches and their disposal owners become
unreferenced. This bounds registrations, not bytes inside a resource or participant.

For a release pass, n_i is the remaining action count in ready batch i, E is the
number of failed ready batches, and F is the total number of failed release actions.
The delegated [retired-resource disposal review](reviews-retired-resource-disposal.md)
supplies stable stage sorting, O(n_i log(n_i + 1) + 1) bookkeeping per ready batch,
and O(n_i + 1) temporary sorting storage. Let D be total time in attempted disposers
and U total time in participant callbacks; neither duration is bounded here.
The bounds below exclude runtime GC/exception construction and allocations made
inside callbacks. They include collection growth and stored failure references.

### Retirement-owner callables

| Callable (each listed member has this bound) | Cost and ownership contract |
| --- | --- |
| Constructor | O(1) time/storage. Rejects nonpositive limits; records the creating thread and owns an initially empty batch list. No device or resource is acquired. |
| `HasPending.get`, `PendingResourceCount.get`, `HasRecording.get` | O(1) time/scratch. Check the creating thread. The first two describe resource registrations only: participant-only or unresolved empty submissions can exist while `HasPending` is false. Getters remain callable during guarded callbacks. |
| `BeginRecording` | O(1) time/scratch. Rejects an existing recording or unresolved outcome before setting the recording flag. Does not allocate a batch or acquire resources. |
| `Enlist` | Expected amortized O(1); O(P + 1) worst-case time and growth storage for collision traversal or table/list expansion. Validates recording and capacity; duplicate identity is a no-op even at capacity. Prepares both capacities before inserting the identity and ordered participant. Retains a reference for notification, not disposal ownership. |
| `Retain` | Amortized O(1); O(B + K + 1) worst-case time and allocation from batch-list or action-list growth. Validates thread, state, arguments and registration limit first. A new batch is published only after its first action is retained; counts advance only after acceptance. Rejection leaves resource ownership with the caller. Each accepted registration retains a release delegate and label; duplicate resource ownership is not deduplicated and must not be transferred twice. |
| `MarkSubmissionPossible` | O(1) time/scratch. Changes an existing recording batch to Unfenced, closes recording and requires an outcome report, including for an empty recording. No callback or release; it must precede the native execute attempt. |
| `ReportSubmission` | O(P + H + 1) bookkeeping plus U; O(f + 1) failure-reference storage for f failed callbacks. Accepts only Submitted or SubmissionUncertain while an outcome is pending. Clears the pending flag before notification; a callback failure cannot undo the outcome or authorize a repeated report. Resources remain unfenced. |
| `AssociateUnfenced` | O(B + 1) time, O(1) scratch. Rejects unresolved outcomes and zero, sentinel or nonincreasing fences before mutation. Associates every Unfenced batch, excluding current Recording batches, and advances the last associated value even with no matching batches. The caller supplies actual ordered signal proof; this method releases nothing. |
| `AbandonRecording` | O(P + H + 1) bookkeeping plus U; O(f + 1) failure-reference storage. Requires an active recording, marks its batch Ready and closes recording before notifying DefinitelyAbandoned. No disposer runs. After submission becomes possible there is no active recording to abandon. |
| `ReleaseCompleted` | O(B + 1) classification plus `ReleaseReady` below; O(1) additional scratch. Rejects the device-removal sentinel. Marks only Fenced batches covered by the observed completion Ready; existing Ready batches can drain even at zero. Recording and Unfenced batches stay owned. |
| `ReleaseAllAfterRetirement` | O(B + P + H + 1) bookkeeping plus U and the `ReleaseReady` cost; notification failure storage plus the release-pass storage below. Requires external full-retirement proof. Resolves a current recording as abandoned or an unresolved possible submission as uncertain, closes both states, and marks every batch Ready. Notification and release are attempted independently; the outer aggregate retains at most their two caught exceptions. |
| `NotifyParticipants` | O(1) if no participant list exists; otherwise O(P + H + 1) plus U, with O(f + 1) failure-reference storage. Detaches the list/set, invokes each participant once in enlistment order under the mutation guard, then clears and reuses both collections. Hash-set clearing can visit retained bucket capacity H from an earlier larger recording. Failed participants are detached, not retried; independent callbacks still run. |
| `ReleaseReady` | O(B + 1 + sum_i(n_i log(n_i + 1) + 1)) bookkeeping plus D. Peak temporary storage is O(max_i(n_i) + F + E + 1): batches sort sequentially, while failure aggregates accumulate. Scans once, attempts each Ready batch, compacts survivors in place and clears the removed tail without shrinking capacity. Only completely drained batches return their original registration count. Failed actions and blocked later stages remain owned for another explicit pass; independent batches continue. |
| `RequireRecording` | O(1) time/scratch. Throws when no recording is active; no state mutation. |
| `VerifyMutation` | O(1) time/scratch. Checks creating thread and both release/notification guards before any mutation. Callback attempts to mutate this ledger fail synchronously. |
| `VerifyAccess` | O(1) time/scratch. Compares current managed thread identity; provides confinement, not a lock or cross-thread snapshot. |

### Batch and participant boundary

| Member or generated operation | Cost and contract |
| --- | --- |
| `SubmissionResourceBatch.Retain` | Amortized O(1), O(K + 1) time/storage when the action list grows. Delegates to `RetiredResourceDisposal.Add`, then increments the original registration count. It is internal and relies on the enclosing owner to enforce limits and thread/state rules. No disposer executes during transfer. |
| Implicit batch constructor and property initializers | O(1) time/storage: allocate an empty disposal owner, initialize Recording state and zero-valued counters/fence. No resource transfer. |
| `Resources.get`, `State.get/set`, `Fence.get/set`, `RegistrationCount.get/private set` | Generated O(1) field accessors with no independent validation. Only the enclosing owner and batch implementation mutate this internal state; reading a state or fence is not external execution proof. |
| `ISubmissionParticipant.OnSubmissionOutcome` | Interface declaration, not an authored implementation. Callback time/storage is supplied by its implementer. One invocation per enlistment period, synchronously on the creating thread, after recording closes. It may publish or invalidate provisional state but grants no resource-retirement proof. A failed callback must preserve its own invariants; the owner does not retry it. |

The [publication contract](submission-publication.md) supplies the three outcome
meanings. A successful outcome, presentation or elapsed frame count never makes
a resource releasable here. Conversely, a failed publication callback does not
invalidate an already established abandonment or full-retirement proof. Dependency
stages constrain releases within each batch, not across independent batches.
The owner has no finalizer, timer or automatic retry loop: callers must retain it
and retry failed cleanup after supplying the appropriate proof.

No concrete runtime correction was required by this bounded source review. The
callable table makes retained-capacity costs and the distinction between one-shot
notifications and retryable disposal explicit. It closes this named documentation
review only; native proof supplied by consumers, measured viewer pacing and the
remaining repository-wide callable/complexity obligations are outside its scope.
