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
