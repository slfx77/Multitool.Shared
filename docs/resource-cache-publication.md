# Resource cache publication and retirement

`ResourceResidencyCache<TKey,TResource>` extracts the reusable pending-publication
responsibility from BMT's `ReferenceMeshCache12` at `8108af41`. It owns exact
allocation identities and memory charges, not a world index, LRU policy, device,
queue, frame clock or source snapshot. It is separate from the existing managed
thumbnail `BoundedLruCache`, whose nonowning eviction semantics remain unchanged.

## Preparing and publishing

A cache instance defines an ownership domain. Adapters must include every relevant
source generation, archive occurrence, asset variant and appearance in their keys;
a display name or path alone does not establish those identities. Each reservation
also has an exact object identity and a monotonically increasing generation.

Reserve the measured allocation charge before creating native resources. Attach an
owning resource wrapper before its fallible initialization, then mark it prepared.
Rejected attachment leaves the supplied resource with its caller. The wrapper must
retain partially initialized resources and support retry after partial disposal.

The prepared entry implements the existing `ISubmissionParticipant` contract.
For recorded initialization, register it through the backend's submission owner
before recording references to its resource. Only `Submitted` for the exact
current pending entry publishes it. Definitely abandoned, uncertain and stale
entries do not replace the old resident. Submission proves acceptance and
ordering, not completion.

`AcquirePreparedPin()` borrows the exact prepared candidate without exposing it
through key lookup. Use it only where the caller's ordering makes that candidate
usable, such as draws following its copy commands in the same recording. Its pins
survive publication or retirement and retain their unique allocation charge.

For initialization that requires no pending submission, `PublishPrepared()` is an
explicit synchronous-ready path. It does not fabricate a submission outcome or
prove GPU completion. Publication is one-shot across both paths; stale, unprepared
or closed entries cannot publish. The same pin and accounting implementation
serves both paths.

Publication does not run native disposal, schedule retirement or invoke a caller's
dictionary comparer. It changes preallocated entry/slot identity and accounting.
A newer pending reservation, removal or recreation of the same key prevents an
older asynchronous completion from publishing into that slot.

## Memory and lifetime

The hard byte admission limit covers **reserved + resident + retiring** bytes.
Reserved includes attached resources being prepared. Replacing or removing a
resident changes its category; its charge is retained until disposal succeeds.
The entry-count limit likewise includes pending, current and retired allocations.
Admission failure leaves the current resident and pending entry unchanged.

Pins retain a borrowed resource against release. Pinned bytes count each pinned
allocation once, even with several pins or after it moves to retiring. A pin does
not establish GPU completion. Policies may inspect the counters to avoid evicting
visible content; the cache does not invent an eviction order or exceed its limit
to retain an oversized value.

`ReleaseAfterRetirement` requires the caller to prove that **all** users have
retired. It rejects pinned entries and retains both resource and charge when
disposal fails. Retrying uses the same exact allocation identity. Removing a key
or abandoning the recording of its replacement is not proof for an old value used
by earlier submissions. Cache disposal also requires full retirement; independent
releases are attempted and failed ones remain owned for retry.

The declared byte charge must describe the intended budget. In an arena, a mesh's
suballocation size is not the physical residency of the enclosing arena block.
Adapters must account for blocks separately rather than adding the same physical
allocation for every mesh or freeing its charge while a block remains resident.

The prepared-pin and synchronous-ready additions pass locked Core Release and
36 focused cases (13 new), without skips, at tested source `3b78a36` / runtime
`2002748`. Build retains 46 existing warnings and no changed-file diagnostics.
Receipts `PreparedResidencyCoreBuild01` and `PreparedResidencyCoreTests01` identify
the source and actual Core/test payloads. No application pin changed at that
checkpoint. Production BMT adoption follows below.

## Exact pin retention and production adoption

Canonical Shared `a8617ef` adds `ResourceResidencyPin.Retain()`. It extends an
existing exact resource borrow after replacement, key removal or cache closure,
without querying the current key. Each borrow returns independently; an entry's
pinned byte charge remains counted once. Disposed pins, foreign-thread access,
ownership callback reentry and exhausted counts are rejected before mutation.
Locked Core Release and 25 affected cases pass without skips, including eleven
new retention cases (`ResidencyPinRetainCoreBuild02` / `Tests01`). The initial
Build01 test callback compile failure is retained as historical evidence.

BMT implementation `618ece87` pins these APIs and now delegates real world-mesh
admission, publication and completed release to Shared. The renderer retains
batch, animation and recording pins; initial upload ownership is captured before
fallible native work. Completed recorder/eviction callbacks transfer retiring
entries into cache-owned cleanup instead of blocking a frame on outstanding CPU
pins. Cache maintenance contains release failures until those pins return; cache
shutdown releases this cleanup before the residency cache and arena. Late callbacks
for already-released entries are harmless. Locked portable Release and 191 affected
cases pass without skips at runtime `618ece87` / corrected tests `77d3473b`.
The test-only warning repair retains the same runtime DLL. Windows Release also
passes with 88 existing warnings and no changed-file diagnostics. Receipts
`BmtMeshResidency*` identify the exact sources and payloads. Arena-block physical
budgets and retail-world performance/fidelity remain separate work.

## Physical arena-block adoption

BMT runtime `47501b68`, exception note `2eda7959` and records `f9a447e3` retain
Shared pin `a8617ef`. The real geometry arena now reserves complete device-reported
allocation sizes through existing Shared residency before native creation. Charges
survive partial initialization, pending copies and failed disposal. The world
cache requests one exact eligible victim at a time and waits for that entry's
actual release before retrying fragmented physical admission. Logical mesh charges
and physical block charges remain separate; staging is outside the block ceiling.

All 87 focused cases pass without skips, including actual WARP block/copy cases.
Locked Windows Release passes with 88 existing warnings and no changed-file or
analyzer exceptions. Portable compilation passes, but ILLink out-of-memory warnings
remain an open analyzer gap. Receipts `BmtPhysicalBacking*` identify exact sources
and built payloads. Canonical BMT contains the component with staging and unrelated
cleanup preserved; it is not the entire tested checkout. GUI/world fidelity,
native-release failure injection and full program acceptance remain outstanding.

## Native integration

The separate public-API `CustomTriangleRenderer` is an executable example. It uses
one cache key with two aligned constant-buffer allocations of capacity: the old
color and its replacement. It reserves the adapter-reported D3D12 allocation size,
attaches an owner, prepares immutable data, and enlists the exact candidate before
drawing through the existing descriptor table. Same-color draws pin and reuse the
resident instead of reallocating it.

The stock renderer's `BeginFrame` has already drained earlier submissions before
the sample records a replacement. Its retirement wrapper uses that separate proof
for the old value, and this frame's completion/definite-abort proof for the new
candidate. It frees only entries in the retiring state. Successfully published
resources stay owned by the cache for later draws. No independent GPU clock or
frame-count retirement is added.

## Adoption and verification

Runtime `d3e162c` passes locked Core Release and **52 focused portable cases**, including
14 new ownership cases, without skips. Core retains 46 existing warnings. Windows
gallery Release passes with five existing gallery warnings emitted by this incremental
build and no changed-file diagnostics. No dependency versions or locks changed.

The actual GPU recording suite passes **105 checks/six captures**. It checks the old
resource during replacement, both aligned allocation charges before completion,
readback-triggered release of displaced memory, pinned reuse without reallocation,
and an aborted replacement retaining the old resource and byte-identical red pixels.
Explicit final retirement/disposal returns cache charges and graphics leases to zero.
The sample's current-entry pointer advances after publication, not after enlistment;
review corrected that distinction before the first build.

Receipts `ResourceResidencyCoreBuild01`, `ResourceResidencyCoreTests01`,
`ResourceResidencyGalleryBuild01` and `ResourceResidencyRecordingGpu01` under
`TestOutput/archive-waveform-20260914` retain the exact source; the GPU receipt also
retains five payload hashes. PID43132 exited zero. All checks used the unchanged
four GiB admission default. The existing scene rendering suites were not repeated:
this increment changes only the new portable cache and its external sample consumer.

The native sample is separate from the production BMT adapter described above.
`ReferenceMeshCache12` now delegates reservation, exact publication and completed
release to Shared. Asynchronous decoding, collision recovery, retry debt,
visible-set policy, material interpretation, LRU and frame slots remain
application-owned.

Do not copy two donor shortcuts into a reusable budget: `GpuTextureCache12`
identifies completed work by key rather than exact entry identity, and decrements
its resident byte counter before deferred native disposal. Neither establishes a
safe physical-memory admission rule. The existing BMT recorder's retirement must
be retained until the adapter supplies equivalent proof covering all prior uses.

Full world streaming, source-replacement corpus checks and game-world
performance/fidelity remain requirements of the existing program.
