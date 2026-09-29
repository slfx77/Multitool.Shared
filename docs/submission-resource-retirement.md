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
resources remain retained. After a successful queue signal, the caller associates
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

Implementation is pending focused portable and actual GPU checks. Required evidence
includes definite aborts, possible unfenced execution, covered fences, retryable
cleanup, capacity/thread/reentry rejection and stage prerequisites. Native checks
must show staging retained after submission, released after real completion, and
identical later texture pixels. This document does not yet claim those passes.

BMT application source, pins, multiple frame slots, HDR targets, cache publication
and world-streaming policies are unchanged. Its application adoption and broader
world residency remain separate work in the existing completion program.
