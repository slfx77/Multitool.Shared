# Shared disc reading

Disc processing is reusable suite functionality. CorpusTool is a source of
implementations and fixtures even though it has no GUI. This does not add a
CorpusTool GUI or expand its broader redesign scope.

`Slfx77.Multitool.Media.Discs` provides an owning ISO9660 image and bounded,
seekable entry streams. The initial managed extraction comes from AWE's existing
disc reader: cooked 2048-byte sectors and raw 2352-byte data sectors, using the
existing Mode 1/Mode 2 payload offsets. Metadata is read once. Directory buffers
are bounded by sector size and the 32-level recursion limit; each entry uses one
sector cache. Catalog storage still grows with the number and length of names.
Cancellation applies during directory and payload reads. Missing bytes are errors.

AWE retains its command spelling, extension detection, first-readable CUE FILE
and same-stem fallback, path cleanup, depth-first ordering, counts and overwrite
policy. Its registered extraction operation uses the existing Shared sequential
job and staged writer. Verbose disc entries remain catalog observations, avoiding
duplicate completion lines. Successful earlier files remain after a later failure;
failed or canceled staging preserves an existing destination. The legacy public
progress wrapper retains its callback ordering, including cancellation requested
by its final callback.

AWE's Explore adapter now opens ISO/BIN/IMG/CUE sources through this same reader,
feeding its existing native archive browser, preview and selected-export workflow.
It retains the selected CUE and resolved image separately, assigns ordinal record
identities and collision-safe export paths, and keeps the image alive through
browser leases. Its documented logical catalog fingerprint includes input stamps;
it does not claim a raw-image content hash. Display and CLI metadata identify
logical sectors explicitly. The existing 256 MiB interactive entry limit applies.
This consumer integration adds no disc parser to Shared or AWE and does not alter
the independent legacy extraction command. See AWE `docs/formats/archive-explore.md`
for the new JSON fields and scope; actual GUI interaction remains unverified.

## CorpusTool sources inspected

- `src/CorpusTool/Media/DescriptorReader.cs` supplies bounded descriptor probing
  for cooked/raw/CHD layouts. It does not enumerate files.
- `tools/safedisc/iso9660_reader.py` supplies a Mode 1 ISO walker. Its emulator
  contract deliberately zero-fills missing sectors and materializes complete
  directories/files; those policies are unsuitable for exact export streams.
- `tools/securom/optical_media.py` supplies stricter CUE track/index extents,
  source provenance and short-read handling. It currently supports Mode 1 and
  audio tracks, with explicit refusals for unsupported layouts and generated gaps.
- The managed extraction registry delegates to 7-Zip or configured consumer
  commands. Calling CorpusTool from AWE as a decoder could delegate back to AWE.

The managed reader introduces no Python, 7-Zip or CHD dependency. CorpusTool's
existing files and specialized raw-sector/emulator behavior remain intact.
General CUE track/index handling, CHD, UDF, XDVDFS, other ISO extensions and
CorpusTool adoption are not completed by this initial extraction. Their existing
implementations and fixture evidence must guide subsequent consolidation.

The new AWE synthetic disc cases cover this adapter's cooked/raw layouts, CUE
compatibility, nested directories, exact tail bytes, malformed directory records,
cancellation, CLI listing and staged failure behavior. Build/test results and
exact pins belong in `WORKING-STATE.md`; added tests alone are not passing evidence.

## FAT12 floppy images

`Fat12Image.Open(path, cancellationToken)` owns an unpartitioned image with its
BPB at byte zero. Its files-only `Entries` catalog and `OpenEntry` mirror the
ISO reader's lifetime: independent seekable streams borrow the owner and return
exact declared bytes, including fragmented files and empty files. Opening checks
geometry, volume bounds, FAT capacity and copies, all live chains, crosslinks and
directory cycles. Supported clusters are at most 32 KiB, following the FAT 1.03
compatibility limit. Directory depth is limited to 32; metadata uses sector buffers
and bounded FAT12 cluster maps. Catalog storage grows with file names. A valid
overallocated chain is accepted but its slack is never exposed. Trailing bytes
outside the declared volume are ignored. Corrupt metadata or missing bytes fail;
this is not a repair or deleted-file recovery tool.

Rules follow Microsoft's [FAT specification](https://download.microsoft.com/download/1/6/1/161ba512-40e2-4cc9-843a-923143f3456c/fatgen103.doc)
and its [FAT specification, sections 3–7](https://academy.cba.mit.edu/classes/networking_communications/SD/FAT.pdf):
FAT type comes from data-cluster count, not the filesystem-label string; FAT12
entries are packed 12-bit links; the fixed root and chained subdirectories contain
32-byte records. Deleted, volume-label and LFN records are skipped. Short aliases
retain authored order and the leading `05`→`E5` escape. No long name is invented.
FAT stores no OEM code-page identifier: CP437 is the documented default, and
`Open(path, shortNameEncoding, cancellationToken)` accepts an explicit encoding
for other OEM names, rejecting invalid sequences. No encoding provider is globally
registered. Host path cleanup, game detection, installers, partitions, FAT16/32,
and LFN reconstruction remain outside this reader.

### FAT12 callable costs and ownership

Source-derived review, not measured performance. Let `C ≤ 4084` be data clusters,
`F` FAT copies, `L ≤ C` clusters in all live chains, `R` visited directory records,
`N` catalog files, and `P` decoded/constructed name and directory-path characters.
Let `S ≤ 4096` be sector bytes and `D ≤ 33` active directory levels including the
root. Hash-table costs below are expected/amortized, not adversarial guarantees.

| Callable group | Time and additional storage | External I/O and lifetime |
| --- | --- | --- |
| `Fat12Image.Open` overloads; `Fat12Catalog.Read` and constructors | Metadata work `O(F·C + R + L + P)`. Peak owned storage `O(C + N + P + D·S)`; one FAT plus one temporary mirror, each at most 6129 bytes. | Opens one read-only file; reads the 512-byte boot header, `F·ceil(3(C+2)/2)` FAT bytes and visited directory sectors. No file payload scan or writes. Failure closes the handle; successful image owns it. Encoding-provider initialization and filesystem latency are external costs. |
| `Walk`, `ReadChain` | `O(R + L + P)` across the entire scan, not per file times the whole FAT. Global cluster claims prevent repeated live-chain expansion. Each active directory has one sector buffer; completed file maps retain `O(L)` cluster indices. | Directory traversal stops at its terminator or allocated extent. Overallocated file tails are validated in memory, without reading their payload. Catalog entries and names remain owned by the image. |
| `GetNextCluster`, `ReadFatEntry`; `DecodeName`, `IsInvalidNameCharacter` | Packed-link lookup is `O(1)`. Alias decoding/validation processes at most 11 input bytes plus its decoded characters; directory-prefix construction is included in `P`. | No I/O; selected encoding conversion remains an external library operation. |
| `Fat12Entry` constructor/accessors/value helpers; `FullName` | Stores references in `O(1)`; record string comparisons/hash/formatting can inspect their character lengths. `FullName` costs `O(path length)` and allocates a joined path when the directory is nonempty. | No I/O or resource ownership; directory strings are shared by sibling file records. |
| `OpenEntry`; `Fat12EntryStream` constructor | Expected `O(1)` identity lookup and `O(1)` new cursor storage; no chain or payload copy. | No I/O. The stream borrows its image and immutable cluster map; foreign record objects are refused. |
| All `Read`/`ReadAsync` overloads, `ReadByte`, `ReadCore`, image `Read`/`ReadExactly` | For `B` returned bytes, `K` touched clusters and `H` physical read attempts: `O(B + K + H)` work, `O(1)` auxiliary storage beyond the caller's buffer. Position-to-cluster lookup is `O(1)`, even after seeking. | Reads only `B` declared bytes through independent-offset `RandomAccess` calls; at least one call per touched cluster, more after short reads. Async wrappers execute these reads synchronously. Both tokens are checked between attempts; no linked token source or whole-file buffer. |
| `Seek`, `Position`, `Length`, capability getters, `Flush`, lifetime/token guards, rejected write/length methods | `O(1)` work/storage; no chain traversal. | No I/O. Reads/seeks reject a disposed owner or cursor, including EOF; write APIs always refuse. |
| Image and stream disposal | `O(1)` managed work; catalog memory becomes collectible with its owner/references. | Image disposal closes its single handle once; stream disposal closes only that cursor. Borrowers must finish before image disposal. OS close latency is external. |

The catalog can contain many empty files despite the cluster-count bound, so its
`N + P` storage is not a fixed-size guarantee. Directory scan bytes are bounded
by the BPB root extent plus live directory allocations; allocation-table padding
and directory sectors after a terminator are not read (its current sector is).
The retained catalog also keeps its
addressable FAT and claimed-cluster set. There is no payload prefetch/cache.

Review binding: exact source-byte SHA-256, relative to
`src/Slfx77.Multitool.Media/Discs/`; production changes require refreshing the
affected row and hash. This table does not certify builds or runtime results.

| Source | SHA-256 |
| --- | --- |
| `Fat12Catalog.cs` | `13534fc444709ed753d6723f56a08362af43b2937727f284e9587270e889e2ca` |
| `Fat12Entry.cs` | `0c1f85c85a7134be5707d59a72dd7fc72e1ab57f478490cfd6d12e28eca98c9c` |
| `Fat12EntryStream.cs` | `27f1c4df0aa9d7d92815b4c9a0dcf8f99357c0bfd6b84bf89c1fd0f908c7be70` |
| `Fat12Image.cs` | `2361892f882579b289df454c02a512ed15da6a4b5b004362677a3a1f500c01aa` |
