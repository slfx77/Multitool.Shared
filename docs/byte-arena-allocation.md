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

Allocation scans free intervals in O(F) time. Return uses binary position lookup
and O(F_b) list movement within the affected block. Retained metadata capacity is
O(F_peak + L_peak + B), for peak free intervals, peak live identities and historical
block slots. The always-on identity
map adds managed bookkeeping compared with BMT's default diagnostic mode; no
performance improvement is claimed without measurement.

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
