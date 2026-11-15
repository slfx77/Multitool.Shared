# Shared byte arena

`Core/Lifetime/ByteArenaAllocator` extracts BMT's growable geometry range allocator
without taking over backing allocation, world policy or GPU retirement. Unlike
the existing fixed-capacity `ResourceRangePool` used by descriptors, this allocator
uses long byte ranges, aligned requests, global best-fit packing, coalescing and
stable reusable block slots. Oversized requests receive larger reusable blocks.

An immutable allocation token carries its exact allocator, block, offset and
monotonic allocation identity. Default, foreign, double and stale returns fail
before mutation, including when additional overlap diagnostics are disabled.
Overflow is rejected before changing live ranges or counts. Mutation and detailed
queries belong to the creating thread; published aggregate counters may be read
from other threads without entering mutable collections.

Returning every range makes a logical block empty. The caller must separately
prove that pending copies and submitted draws have retired before freeing backing.
The allocator does not replace Shared residency, submission retirement or BMT's
device-reported physical-block budget.

Placement search visits historical block slots as well as free intervals: its
bound is O(B + F + 1), including when every block is full and F is zero. Return
uses binary position lookup and O(F_b + 1) list movement within the affected block,
plus live-map lookup. Retained capacity is O(C_free + C_live + B): aggregate
free-list capacity, live-map capacity and historical block slots. Different lists
can retain peaks reached at different times, so the peak simultaneous free-span
count alone is not a storage bound. Detailed costs and failure behavior follow
below; no measured performance improvement is claimed.

BMT mesh and terrain arenas now consume this implementation; the application-local
allocator has been removed. Runtime commit `a4fd3803` pins Shared
`7cea67148743654b6fe8e9d91c906a4ce7f97e68`; BMT records commit `7c6748aa` documents
that tested runtime. Native backing, stream layout, pending-copy holds and
retirement remain application-owned. Terrain cells now transfer one retained free
handle only after queue acceptance, and handles remain retryable after rejected
release. BMT's former diagnostics-off double-free and untracked-liveness tests now
require rejection before corruption and exact liveness.

Validation on September 29, 2026 is tied to these receipts under
`TestOutput/archive-waveform-20260914`:

| Receipt | Source and result |
| --- | --- |
| `ByteArenaCoreBuild03`, `ByteArenaCoreTests02` | Shared `7cea6714`: build passed; **23/23** allocator tests passed, none skipped. The recorded Shared tree included uncommitted cleanup, so these are component results, not clean-checkout acceptance. |
| `BmtByteArenaPortable01` | Clean BMT `a4fd3803`, exact Shared pin above: locked portable Release build passed, 723 emitted warnings. |
| `BmtByteArenaTests01` | Same clean BMT source/pin: **102/102** focused cases passed, none skipped, including actual WARP terrain rejection/retry and existing geometry/upload retirement tests. |
| `BmtByteArenaGui01` | Same clean BMT source/pin: locked Windows Release GUI build passed, 114 emitted warnings; no GUI launch. |
| `BmtByteArenaCanonicalSync01`, `BmtByteArenaCanonicalSync02` | Runtime and subsequent records mirrored into canonical BMT; changed sources match, the index/staged diff remain unchanged, and pre-existing submodule changes are preserved. |

The two BMT builds report no changed-file diagnostics or analyzer exceptions.
All build/test runs retained the four GiB free-memory admission requirement; BMT
builds used serial isolated compilation with an explicit eight GiB compiler
allowance. Payload hashes remain in the test and GUI receipts. The entire dirty
canonical BMT checkout was **not** validated. Shared's newer owner-authorized
cleanup and analyzer changes are not adopted by this BMT pin.

Remaining acceptance includes actual GUI/world interaction and fidelity, direct
cached-cell lifecycle coverage, terrain cache failure retention, partial native
upload ownership, native-release failure injection, and complete platform/publish
checks. The successful extraction and focused tests do not close these gaps.

## Callable and cost review - November 15, 2026

This covers the complete allocator, allocation token, free-span value and liveness
enum at the `61eaa714` runtime, including `PlanAllocation`. The current inherited
formatting edits change no branch or operation; this checkpoint changes comments
and this document only. Historical runs above retain their original scope.

Let B be historical block slots, F current free spans across all blocks, F_b free
spans in the affected block, and L current live allocations. C_free is the sum of
retained free-list capacities; C_live is retained dictionary capacity. Dictionary
keys contain only an integer slot and long offset: hash/equality costs are constant,
expected lookup is O(1), and a collision chain is conservatively O(L + 1).
Bounds include managed metadata but exclude runtime GC/exception machinery.

| Callable (each listed member has this bound) | Cost and contract |
| --- | --- |
| Allocator constructor | O(1) time/storage. Validates a positive extent and power-of-two alignment before returning; no native allocation. |
| `StrictValidation.get/set`, `BlockSize.get`, `BlockCount.get`, `AllocatedBytes.get`, `AllocationCount.get`, `PeakAllocatedBytes.get` | O(1). Setter checks the owner thread; the four aggregate counters use volatile reads but do not form an atomic snapshot. `StrictValidation.get` is an ordinary field read, not a freshness guarantee. |
| `BlockSizeOf`, `IsBlockEmpty` | O(1), owner-thread only. Missing slots throw for the first and return false for the second. Logical emptiness grants no native-retirement proof. |
| `PlanAllocation`, `FindBestSpan` | O(B + F + 1) worst-case time, O(1) scratch. Exact fits exit early; equal fits preserve block/offset order. Planning validates alignment but reserves no identity or slot; later mutation invalidates the plan. |
| `Allocate` | Expected amortized O(B + F + 1); one call can cost O(B + F + L + 1) from metadata growth or collisions. Extra allocation is O(B + L + 1) only when global tables grow, otherwise O(1). Checked size/count/identity arithmetic precedes mutation. Capacity preparation and the live-map insertion precede block/span/counter publication; capacity may remain larger after a failed allocation, but no admitted range is published. The returned token is a value. |
| `Free` | Expected O(F_b + 1), conservative O(F_b + L + 1); O(F_b + 1) transient storage if its free list grows, otherwise O(1). Exact owner/identity, arithmetic, optional overlap scan and capacity growth precede mutation. Neighbor coalescing then removes the live identity and updates counts. It neither disposes backing nor infers GPU completion. |
| `QueryLiveness` | Expected O(1), conservative O(L + 1), O(1) scratch. Default is Untracked; foreign owners throw; returned/recycled/live identities stay distinct. Owner-thread only. |
| `FreeBytesInBlock`, `ValidateFreeSpans` | O(F_b + 1), O(1) scratch. The first checks the slot and sums free bytes; the second rejects overlap before a strict-mode return mutates state. |
| `TakeFromSpan` | O(F_b + 1) on exact removal because the list shifts; otherwise O(1). No new metadata allocation; trusts the validated fitting span. |
| `FindInsertionIndex` | O(log(F_b + 1) + 1), O(1) scratch. Binary search preserves sorted free intervals. |
| `AlignUp`, `ValidateOwner`, `ValidateBlockIndex`, `VerifyAccess` | O(1). Checked rounding, exact allocator identity, slot range and creating-thread checks respectively; failure mutates nothing. |
| Allocation-token constructor, five property getters, `BelongsTo` | O(1) value operations. Internal construction trusts the allocator; coordinates remain readable after return. Copies retain identity and the allocator reference, not another range. |
| Generated allocation/free-span record members; free-span constructor/getters | Constant work over a fixed number of primitive/reference fields. Equality/hash compare values; formatting allocates bounded strings. The free-span type adds no validation or ownership. The enum adds no callables. |

The existing `ByteArenaAllocatorTests` source checks nonmutating planning,
dedicated-block reuse, best-fit/tie placement, all-neighbor coalescing, exact owner
and recycled-token rejection, alignment/live-byte overflow, foreign-thread access
and a seeded 1,200-operation partition/conservation workload. Its assertions pin
independent offsets, identities and byte totals rather than only comparing helper
outputs. No new run, timing claim or allocation-failure coverage is implied.
Generation/count exhaustion and forced managed allocation failures are not directly
injected by these tests. Source ordering supports the documented failure contract;
external memory corruption and reflection-forged internal tokens are outside it.

No runtime correction was required by this review. The previous O(F) search and
peak-free-span storage claims were incomplete and are corrected here and in the
class XML. This closes this named callable/cost review; application retirement,
live-viewer pacing and the rest of the repository-wide quality work remain open.
