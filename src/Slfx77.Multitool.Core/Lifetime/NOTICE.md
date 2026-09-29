# Lifetime implementation provenance

The owned resource-residency implementation uses this repository's root 0BSD
license under the owner's approved disposition of eligible tool code. It imports
no recovered game algorithms or third-party cache implementation.

`ResourceResidencyCache`, its entry/pin/state helpers and their tests implement the
publication identity and lifetime responsibilities inspected in BethesdaMultitool
at commit `8108af4121f06f3d5e786e37e5ebda46fa3b1c5b`:

| Donor file | SHA-256 |
| --- | --- |
| `Core/Formats/Nif/Rendering/D3D12/ReferenceMeshCache12.cs` | `cbafca6a710f14acbafa126354b019f49e3b64338b07335560f78a0f9e093e09` |

The portable code has no GPU or application dependency. It retains exact pending
entry identities while adding explicit preallocation admission, retiring charges,
pins and retryable release. Game-specific cache keys, LRU decisions, decoding,
frame slots and GPU-completion proof remain with adapters. The original donor
history and its existing terms are not rewritten by this scoped extraction.
