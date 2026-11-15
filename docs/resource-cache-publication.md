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

## Complete component callable review - November 15, 2026

Reviewer: Codex agent `/root/nmt_mmod_defect_check`. The original source-only review binds
to Shared revision `db860d081a12d039b9caa5e9f26ff8961381648f`; the four files below
are unchanged from the initially reviewed revision `291ba6897aae8f23375be74eadca5d8b61c34d0f`.
That review corrected the cache class's XML cost comment to distinguish retained
capacity from live entries and include disposer costs and hash assumptions. The
November 15 callback-reuse update below extends this review for its changed bodies.

- [ResourceResidencyCache.cs](../src/Slfx77.Multitool.Core/Lifetime/ResourceResidencyCache.cs)
- [ResourceResidencyEntry.cs](../src/Slfx77.Multitool.Core/Lifetime/ResourceResidencyEntry.cs)
- [ResourceResidencyPin.cs](../src/Slfx77.Multitool.Core/Lifetime/ResourceResidencyPin.cs)
- [ResourceResidencySlot.cs](../src/Slfx77.Multitool.Core/Lifetime/ResourceResidencySlot.cs)

The tables cover all 50 authored callables: 31 cache constructors/methods/explicit
getters, the callback-bundle constructor, 13 entry callables, four pin callables
and the slot constructor. Every
ordinary callable has a nonempty XML summary, including property summaries for
explicit getters. The 13 automatic properties on entry/slot/bundle types have no
separate authored accessor bodies; their state contract is covered below. There
are no authored local functions. The two callback lambdas created by `CreatePinCallbacks` share one closure and
are included in that method and the named return/retain targets, not counted again.

### Cost model and shared assumptions

`N` is live entries, including reserved and retiring owners; `K` is current key
slots; `H` is retained collection capacity/high-water traversal extent across the
entry set, resource set and slot dictionary. `N` and `K` are bounded by
`MaximumEntries`; `H` scales with peak entries and need not fall after release.
`T` counts caller-retained entry and pin tokens, including disposed tokens.
`F` is the number of failures collected during one cache disposal, at most `N`.

In the tables, **Map** means expected amortized O(1) managed hash-table work,
worst-case O(H) for collisions or growth. Add **Q**, the total actual cost of
caller key hashing/equality invoked by that operation; a lookup can perform O(K)
comparisons. Reference-identity sets do not invoke `TResource` overrides. **D(r)**
and **S(r)** are the time and temporary space of resource `r`'s disposer. They are
caller-supplied costs, not constant-time native-release claims. Constant rows
have O(1) time and auxiliary space, and no caller/external costs unless stated.
Returned tokens and collection growth are listed separately from scratch space.

The retained-capacity qualification follows the [.NET 10 `HashSet.CopyTo`
implementation](https://github.com/dotnet/runtime/blob/v10.0.0/src/libraries/System.Private.CoreLib/src/System/Collections/Generic/HashSet.cs#L1064-L1089):
it walks the occupied-storage high-water extent while skipping freed entries.
Removal does not make that traversal proportional only to the current live count.
Expected/amortized bounds assume well-distributed hashes; they are not collision
worst-case guarantees, including the reference-set removals during disposal.

All mutation and public observations require the creating thread. Keys must keep
stable hashing/equality while retained; declared byte charges must accurately
represent the caller's budget. Resource owners must retain failed cleanup for
retry. These classes neither verify GPU completion nor schedule it. Ordinary
managed allocation/GC costs and exception construction remain runtime costs;
there is no allocation-failure injection or latency measurement in this review.
Total retained bookkeeping is O(H + T), excluding resources and key payloads.
Disposed tokens can still hold managed references; disposal is not a promise of
immediate garbage collection.

### Cache callables

Each grouped name below has the stated bound individually. Evidence is the
complete source bodies at the revision above plus the discriminating test groups
listed after the tables; this is a derivation, not a new test result.

| Callable | Time / auxiliary space | Ownership, failure and callback contract |
| --- | --- | --- |
| Constructor | Constant; O(1) empty collection objects | Validates positive byte/entry limits. Retains the comparer without invoking it; allocates no resource. |
| `MaximumBytes.get`, `MaximumEntries.get`, `EntryCount.get`, `ReservedBytes.get`, `ResidentBytes.get`, `RetiringBytes.get`, `PinnedBytes.get`, `TotalBytes.get` | Constant | Thread check then scalar/collection count. Values remain observable after closure; pinned charge is a subset, not an addition to total charge. |
| `Reserve` | Map + Q; O(1) new entry/optional slot, up to O(H) collection-growth allocation | Limits and generation exhaustion are checked before changing current ownership. Capacity preparation and key insertion precede candidate supersession and charge publication. Existing residents stay current; the prior pending entry becomes retiring. No resource is allocated or disposed. Rejected logical admission leaves the old candidate and charges unchanged; capacity may grow before a later failure. |
| `TryAcquire` | Map + Q; O(1) returned pin; first pin also creates O(1) entry callbacks on success | Only current resident lookup is eligible. Missing keys return false/null; pending and retired entries are not discovered. Pin allocation precedes counters. |
| `AcquirePreparedPin` | Constant; O(1) returned pin; first pin also creates O(1) entry callbacks | Requires an attached, exact current prepared candidate and an open cache. Does not publish or call key comparers. |
| `CreatePin` | Constant; O(1) returned pin; first pin also creates O(1) entry callbacks | Rejects `int.MaxValue` pin count before allocation/mutation. Lazily creates the complete callback bundle before allocating the independent pin and changing counters. Charges pinned bytes only on the first active pin; callbacks remain reusable after all pins return. |
| `CreatePinCallbacks` | Constant; O(1) bundle, closure and delegates once per pinned entry | Cold helper captures the exact cache/entry, never a particular pin. Separating it from `CreatePin` avoids allocating a capture on warmed calls. Construction invokes no callbacks. |
| `PinCallbacks` constructor | Constant; O(1) bundle | Stores verify/return/retain delegates before publication; each returned pin still owns independent disposal state. |
| `RetainPin` | Constant; O(1) returned pin; first pin also creates O(1) entry callbacks | Requires an existing live pin and attached resource. Permitted after replacement, removal or closure; never looks up a newer key owner. |
| `Remove` | Map + Q; O(1) scratch | Detaches the exact slot, then retires at most its pending and resident entries. Returns no byte or entry capacity and invokes no disposer. |
| `Attach` | Map, without Q; O(1) scratch, up to O(H) resource-set growth | Checks a current unattached reservation and unique resource reference before transfer. Rejection leaves the supplied resource caller-owned. Successful attachment precedes the caller's fallible initialization. |
| `MarkPrepared` | Constant | Requires current reserved identity and an attached resource; changes readiness only. No publication or external callback. |
| `RequireCandidate` | Constant | Rejects released, non-reserved, detached or superseded exact identities. Uses references, not key comparison. |
| `RequirePreparedCandidate` | Constant | Additionally requires prepared state, unresolved publication and attachment. Invalid operations do not consume a valid later decision. |
| `PublishPrepared` | Constant | Validates first, records the one publication decision, then delegates to `PublishPreparedCore`. Requires caller-established synchronous readiness. |
| `PublishPreparedCore` | Constant | Retires at most one old resident, installs the prepared entry and moves its charge between categories. No allocation, key callback, disposal or fence inference. |
| `Report` | Constant | Validates the outcome and one-shot decision. Only submitted/current/prepared/open entries publish; all other valid outcomes retire the exact entry. Closed caches cannot be resurrected. No comparer or disposer runs. |
| `Borrow` | Constant | Allows attached reserved/prepared/resident entries; rejects retiring/released ones. A bare resource reference transfers no ownership and does not replace a pin or completion proof. |
| `ReturnPin` | Constant | Returns one borrow; the last return removes only pinned-byte attribution. Does not dispose or free the entry's total charge. |
| `Retire` | Constant | Idempotently moves a live charge to retiring and clears matching slot references. Total and pinned charges remain unchanged. |
| `Release` | Bound of `ReleaseCore`, plus constant guard work | Runs the exact release under the mutation guard, including retries after closure. Resets the guard in `finally`. |
| `ReleaseCore` | Map + Q + D(r) when attached; O(1) scratch + S(r) | Released entries return immediately; pinned entries reject before disposal. Retires first. A throwing disposer keeps its resource and full charge. After successful disposal, clears the resource reference before fallible key removal; bookkeeping failure retains the charge and token, so retry does not dispose that resource again. Only completed bookkeeping removes the live entry and its charge. |
| `Dispose` | Expected O(H + N) + sum D(r); conservative collision bound O(H + N*H) + sum D(r). O(N + F) scratch plus maximum S(r) | Snapshots live entries, closes admission, invalidates/clears slots, retires all entries, then attempts independent releases and aggregates failures. No caller key comparer runs after slots become noncurrent. Pinned/failed entries remain for retry. Snapshot allocation precedes closure. Retained hash-table traversal/clearing can cost O(H) even after live counts shrink; the corrected class XML includes this retained-capacity cost under the stated hash assumption. |
| `BeginMutation` | Constant | Checks thread, reentry and optional closed state before setting the guard. Nested failures cannot clear an outer guard. Closure still permits exact return/release/late-outcome paths. |
| `VerifyAccess` | Constant | Compares the current managed thread ID; does not acquire a lock or marshal work. |

### Entry, pin and slot callables

| Type and callable | Time / auxiliary space | Ownership and forwarding contract |
| --- | --- | --- |
| Entry constructor | Constant; O(1) token | Captures exact owner/slot/key/generation/charge before reservation publication. Internal construction trusts the cache's validated inputs. |
| Entry `Key.get`, `Generation.get`, `AllocationBytes.get`, `State.get` | Constant | Calls owner thread validation; immutable identity/charge remain readable after release. |
| Entry `Resource` expression getter | Constant | Forwards to `Borrow`; does not dispose or pin the resource. |
| Entry `Attach` | Cache `Attach` bound | Sole transfer path; rejected incoming resource remains with its caller. |
| Entry `MarkPrepared` | Constant | Forwards this exact token to the cache; no independent state machine. |
| Entry `AcquirePreparedPin` | Constant; O(1) returned pin; first pin also creates O(1) entry callbacks | Uses the cache's exact prepared-identity checks and single pinned-charge accounting. |
| Entry `PublishPrepared` | Constant | Forwards the synchronous-ready decision without fabricating submission or retirement. |
| Entry `OnSubmissionOutcome` | Constant | Forwards the actual outcome to `Report`; preserves one-shot, stale and closed-state handling. |
| Entry `ReleaseAfterRetirement`, `Dispose` | Cache `ReleaseCore` bound individually | Both require caller-proven retirement of all users. Neither ordinary scope exit nor an abandoned replacement proves retirement of earlier uses. |
| Pin constructor | Constant; O(1) token | Captures the resource and cache-owned verify/release/retain delegates; invokes none. |
| Pin `Resource.get` | Constant | Verifies thread and this pin's disposal state. The same resource stays borrowable through key replacement/removal/cache closure. |
| Pin `Dispose` | Constant | Verifies thread even on repeated disposal; calls the exact return delegate before marking itself disposed. A rejected return leaves the pin retryable. No resource disposal. |
| Pin `Retain` | Constant; O(1) returned pin; first pin also creates O(1) entry callbacks | Checks this pin, then invokes exact-entry retention. A disposed source cannot borrow through another live pin. No key lookup or disposer. |
| Slot constructor | Constant; O(1) slot | Stores the key; `IsCurrent` starts true before insertion. Does not hash, publish or acquire a resource. |

Entry automatic properties `Slot`, `CurrentState`, `AttachedResource`, `PinCount`
`CachedPinCallbacks` and `PublicationResolved`, slot automatic properties `Key`,
`IsCurrent`, `Pending` and `Resident`, and callback-bundle getters `VerifyAccess`,
`Release` and `Retain`, are constant-time field accessors without their own
guards. Their internal callers own thread, identity and mutation validation.
External callers cannot set this bookkeeping through the public token API.

### Evidence and limits

The following existing test sources were read in full, including helpers. Their
historical execution results above remain tied to their original checkpoints;
this review did not execute them or claim a new pass.

| Source | Discriminators supporting this review |
| --- | --- |
| [ResourceResidencyCacheTests](../tests/Slfx77.Multitool.Core.Tests/Lifetime/ResourceResidencyCacheTests.cs) | Rejected replacement preserves admitted work; zero-byte entry limits; pinned old-resource identity; abandoned/uncertain submission; late attachment and recreated-key refusal; duplicate resource identity; throwing release retains charge; independent shutdown retries; publication avoids comparers/disposal; reentry and foreign-thread rejection. |
| [ResourceResidencyPreparedEntryTests](../tests/Slfx77.Multitool.Core.Tests/Lifetime/ResourceResidencyPreparedEntryTests.cs) | Private prepared pins, zero-byte accounting, synchronous replacement, rejected unprepared/stale requests, all three outcomes, closure, comparer/disposer exclusion and foreign-thread refusal. |
| [ResourceResidencyPinRetainTests](../tests/Slfx77.Multitool.Core.Tests/Lifetime/ResourceResidencyPinRetainTests.cs) | Prepared/resident and removed/current permutations; retention after closure; returned-pin refusal; no key lookup/disposal; comparer/disposer reentry rejection; wrong-thread retention and explicit pin-count exhaustion. |
| [ResourceResidencyTestResource](../tests/Slfx77.Multitool.Core.Tests/Lifetime/ResourceResidencyTestResource.cs) | Separates attempted disposal from successful release and preserves the injected exception path. |

Source inspection additionally establishes guard reset on exceptions, allocation
before pin accounting, and the resource-cleared/charge-retained retry path after
successful disposal but failed bookkeeping. The listed tests do not directly
inject allocation exhaustion, generation exhaustion or a key-comparer failure
specifically after successful native release. No new coverage is inferred.

No concrete ownership defect was found under the stated caller contracts. This
completes the named four-file documentation/callable-cost review, not the whole
review ledger, evaluated dependency/call graphs, resource implementation review,
native retirement proof or real-game memory/pacing acceptance. No build or test
was needed for this documentation-only addition.

### Callback reuse - November 15, 2026

Repeated exact-entry retention previously allocated a closure and delegates for
every independent pin. The entry now lazily retains one callback bundle, while
every borrow still allocates its own pin token. Unpinned entries allocate no
bundle. The bundle captures no individual pin and adds O(1) retained metadata per
entry, within the existing O(H + T) bookkeeping bound. Pin exhaustion is rejected
before callback allocation; a later allocation failure changes no pin counters.
Supersession, cache closure, thread/reentry checks and retirement rules are unchanged.

Focused coverage adds lazy initialization, first-pin exhaustion, reacquisition
after all pins return, and warmed prepared/resident retention loops using the
current thread allocation counter. Each loop retains 4,096 escaping, independent
pins and allows 96 bytes per pin plus 4 KiB, enough for the pin but below the old
callback churn. This is an allocation regression gate, not a frame-time benchmark
or proof that all viewer stutter is resolved.

Runtime `6beb44c2` passes the locked Full Core/test build (485.60 seconds) and all
41 focused ownership/allocation cases (zero failures or skips). Test-only
`53ca2211` documents cache ownership for three CA2000 false positives; its Full
test-project-only build passes (164.97 seconds) with no new-code diagnostics.
Existing warning debt remains. All four consumers pin `53ca2211`; application
qualification and actual frame pacing remain separate gates.
