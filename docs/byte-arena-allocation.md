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

Implementation and consumer-adoption checks are pending. The first production
consumers are BMT mesh and terrain arenas. They retain native upload, copy and
retirement behavior while the duplicate portable allocator is removed only after
the shared implementation passes its affected cases. Existing cleanup from another
session remains uncommitted and must not be confused with verified committed source.
