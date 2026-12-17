# Owned descriptor residency

`ResourceRangePool` in Core and `ShaderDescriptorHeap` in the optional native
Shaders project extract the reusable allocation responsibility from BMT's
descriptor allocators at donor `8108af41`. Applications keep their own shader
layouts, frame slots, texture identities and world-streaming policy. No new queue,
device, rendering loop or source owner is introduced.

## Allocation and retirement

The portable pool allocates contiguous ranges from a fixed positive capacity.
Each lease has an exact owner, immutable span and monotonically increasing
generation. Live identities are tracked by reference, so an old returned lease
cannot return a later allocation at the same index. Foreign owners, invalid
counts, exhaustion and wrong-thread access fail without evicting current users.
Returned neighboring ranges coalesce; fragmented capacity can refuse a larger
contiguous request. There is no implicit compaction or relocation of live tables.

Metadata scales with allocations/free intervals rather than addressable capacity.
With F free intervals, first-fit allocation is O(F + log F), O(log F) for the
single-slot case, and return is O(log F), with amortized hash-table growth.
Allocated units, live allocations and peak simultaneous units remain distinct.
Clearing a lookup or removing an LRU entry does not return its retained range.

Returning a lease establishes no execution proof. A last-use lease can be passed
to `Direct3D12FrameContext.RetireAfterFrame`, or retained through the same Core
submission owner by another backend. Earlier uses and other queues must already
be retired. A submitted allocation remains unavailable until actual completion;
a definite abort can return it without a fence. No frame-count delay or arbitrary
frame-index reset is treated as completion. Dispose the whole pool/heap only after
all users retire; this invalidates outstanding tokens and makes later same-thread
token disposal harmless.

## Native descriptor ownership

`ShaderDescriptorHeap` borrows an existing D3D12 device, registers cleanup before
initialization, and owns one heap with bounded `ShaderDescriptorRange` leases.
It supports shader-visible CBV/SRV/UAV and sampler heaps, plus CPU-only descriptor
domains. Shader-visible samplers retain the 2,048 cap; other heaps have an explicit
1,000,000-descriptor implementation cap. Driver admission can impose further
limits. CPU-only ranges do not expose GPU handles.

All allocation and handle access is creating-thread-only. Range-relative CPU/GPU
access checks the exact live identity and bounds. Repeated disposal never frees a
new owner. Failed native release remains retryable, with range ownership retained
until the heap release succeeds. Raw COM and descriptor handles are borrowed,
not sandboxed: callers must not save and use them after release or overwrite a
descriptor while submitted work still reads it.

The original BMT allocator returns bare indices. Its free-set detects immediate
double returns but cannot distinguish an old owner after slot reassignment; it
also accepts some indices which were never issued. Shared does not expose raw-index
free or reset operations. This avoids importing the donor's lifetime ambiguity.

## Production integration

`SceneTextureResources` uses the common heap/range implementation for:

- Two-view image blocks, preserving color/data interpretation and source indices.
- Individual/default samplers and deduplicated eight-role sampler tables.
- Eight-role material texture tables and the final 17 opaque-pass descriptors.

Allocation order, shader indices, heap binding, preflight counts, texture memory
budgets and publication/retirement behavior remain unchanged. The scene holds its
ranges for the graph's lifetime; it does not claim a dynamic world cache yet.
Its duplicate raw heap construction, release and handle arithmetic are removed.

The separate public-API shader sample uses one descriptor slot for a real b7/space2
constant-buffer table. Each frame transfers that lease to Shared and a later frame
reuses the slot with a new generation only after retirement. Immutable green/red
constant data and the existing literal pixel checks distinguish actual GPU reads
from mere allocator bookkeeping.

## Scope and verification

Runtime `1a82883`, verified checkpoint `6959576`, passes the locked Core/native
Release builds and Windows gallery Release build. The latter retains 31 existing
warnings; Core retains 46. The final incremental native build has zero warnings.
The only new diagnostic was test cancellation forwarding, corrected in `6959576`.
No production code changed between those two commits.

- **50 portable cases** pass, including 12 new range cases and existing submission
  retirement/publication coverage. Eight native descriptor cases pass without skips.
- **82 recording checks/four captures** pass through the external shader sample.
  Its first descriptor remains live after presentation, is released by capture's
  completion proof, and the same slot receives a new generation on later draws.
  Cancellation returns the unsubmitted range without advancing the fence.
- **81 multisample/inspection checks/18 captures** and **128 transmission checks/
  26 captures** pass through the migrated production tables. Existing pixel
  expectations and tolerances are unchanged. Final lease counts are zero.

Receipts under `TestOutput/archive-waveform-20260914` are
`DescriptorResidencyCoreBuild01`, `CoreTests01`, `NativeBuild01/02`,
`NativeTests01/02`, `GalleryBuild01`, `RecordingGpu01`, `MultisampleGpu01` and
`TransmissionGpu01`, each with the same `DescriptorResidency` prefix. GPU receipts
retain five actual payload hashes; processes 19240, 57564 and 35516 exited zero.
All checks used the existing four GiB admission default. This is committed-source
component evidence with preserved peer documentation/license changes, not a clean
recursive application publish or physical input acceptance.

BMT application source and pins are unchanged. World-cache admission, pinned
versus retiring byte accounting, asynchronous texture replacement, instance
visibility and representative game workloads remain open. The existing managed
thumbnail LRU keeps its synchronized, strict-budget, non-owning behavior; GPU
residency is not substituted for that policy.

The next donor boundary is `ReferenceMeshCache12`'s pending-entry publication and
replacement, retaining exact entry identities and charging resources until their
actual retirement. Its BMT adapter is the first production streaming consumer;
Shared's current whole-scene replacement is not equivalent adoption. An abandoned
new recording does not retire old cached resources used by earlier submissions.
