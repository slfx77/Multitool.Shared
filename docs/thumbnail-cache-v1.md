# Persistent thumbnail cache candidate

**Checkpoint status: UNVALIDATED. No cache compiler or test execution has passed.**

This is the initial portable implementation for **TB3** in the accepted
[browser additions](browser-thumbnail-waveform-scope.md). It does not complete
List/Thumbnail presentation, application adoption, actor portraits or waveforms.
The shared native thumbnail worker, bounded per-source memory cache and
source-publication checks remain the owners of scheduling and visible results.

## Interface and ownership

`ThumbnailCacheKey` hashes an adapter's copied, bounded complete identity bytes.
Adapters must encode field lengths and recipe versions unambiguously and include
actual primary/companion content, stable source and occurrence identity, requested
pixel dimensions, and applicable resolved appearance inputs. Labels, culture and
runtime browser generations are excluded. The cache does not infer these inputs
from a path, timestamp or application record.

`ThumbnailDiskCache` takes a dedicated per-application directory. `TryRead` returns
newly owned `DecodedImage` pixels or a cache miss. `TryStore` snapshots the caller's
pixels and publishes a complete result; the first valid result for an identical
full key wins. Unsupported/malformed source results are not persisted. Storage
failure leaves ordinary decoding usable, while cancellation propagates. `Clear`
removes only recognized cache-owned files; already published images and source
leases remain independent, and subsequent concurrent requests may repopulate it.

The cache does not own source resources. A persistent hit still requires the
caller's current browser snapshot and realization checks before UI publication.

`ApplicationThumbnailCache` supplies the reusable application owner: construction
validates a stable ASCII application identifier without opening storage, and
`TryOpen` initializes the disk cache lazily on the calling worker. Default paths
follow Windows local application data, macOS Library/Caches, or the Linux XDG
cache convention. A window shares this owner among applicable thumbnail producers;
initialization and clearing failures leave decoding available. Its default limit
is the same 512 MiB application budget, with no game-specific storage wrapper;
the user may set another limit (below). Owners of one folder in one process share
one opened cache, so windows do not count each other's writes as foreign
mutations. `TryGetStoragePath` returns the folder without I/O, `MeasureUsage`
reports bytes, count, full parts and state without creating a missing folder,
`AddCompanion` registers application stores cleared and turned off with the
thumbnails, and `ApplyLimit` and `Clear(progress, token)` return the thumbnail
result and the first companion failure separately. Those two user actions also
retry a retained open failure.

## User-set limit

The limit is the folder's existing 28-byte `MTCFG001` record (magic, i64 bytes,
i32 entries, i32 shards, i32 payload limit). Only the two quota values change:
`ThumbnailCacheLimit` is Off or 16 MiB steps up to 16 GiB, with an entry bound of
one per 32 KiB (16 MiB: 512, 512 MiB: 16,384, 16 GiB: 524,288). Off is recorded
as 0 bytes and 0 entries. `ThumbnailDiskCache.Open` adopts the recorded limit
(writing the default for a new folder) and returns null for Off; the strict
constructor still refuses any other record, exactly as earlier builds do. A
folder at 512 MiB therefore keeps opening in earlier builds; any other limit, Off
included, makes them decode without storage until 512 MiB is set again. Nothing
is corrupted either way. Clear keeps the record; deleting the folder by hand
returns to the default, and Clear replaces an unreadable record with the default.

`ApplyLimit` writes the record first under the root lease, then visits only the
parts whose listing needs a removal, removing the entries used longest ago (Off:
all), with progress and cancellation between files. Leaving Off removes any
entries an interrupted Off left, while the record still says Off, and then
records the new limit, so the cache starts empty.

**Read-side invalidation.** Every read and store re-reads the record before it
touches a part and again under the part's lease, so a change by another instance
or process applies to the next request: a lowered limit is adopted and an
over-quota part is trimmed before it is read (also when the lowering was canceled
before reaching that part), and while the record says Off a read returns a miss
and a store returns `Off` without creating, opening, touching or serving anything,
even entry files a canceled removal left. A clear canceled inside a part leaves it
marked dirty, so every instance rescans it before serving from it; parts it never
reached keep their entries. `TryOpen` returns null while Off; a published cache
re-reads only the record then, so a limit set elsewhere turns it back on. The two
record reads per request are small and unleased (writers replace the record by
atomic rename); they are not measured.

**At the limit.** A thumbnail store into a full part returns
`ThumbnailStoreOutcome.Full` and evicts nothing (`TryStore` returns false), so new
thumbnails are drawn when shown. Waveforms keep eviction and per-hit recency. A
thumbnail hit rewrites its use time at most once a day, so lowering removes the
entries used longest ago at day resolution. Usage reports a part as full when its
free bytes are below its largest entry or it is at its entry bound: all sixteen is
Full, some is Nearly full.

**Memory.** Catalog entries are keyed by the 32-byte digest in a value type, with
no filename string, record object or ordered-set node; use order is sorted only
when entries are removed (estimated 60 to 90 bytes per entry against about 284
before; not measured). Scans read sizes and times from the directory listing.
Since December 7, 2026 the loader keeps positive RGBA results in its session cache
(the rule of October 28, 2026, which kept none, is withdrawn). Every result that
was not canceled is kept there: fitted artwork, negative and declined results and
their diagnostics, within the source's bounded cache (1,024 entries / 32 MiB by
default, per loader; one artwork entry is charged its pixel bytes, and a single
result larger than the whole byte limit is shown but not kept). Publication holds
converted pixels only until the UI accepts or discards them; a realized tile owns
its native bitmap and releases it when it scrolls off. A request after recycle is
served from the session cache without calling the producer. The producer runs
again only for a reference the limits evicted or could not hold, and after the
source is replaced: saved thumbnails may then be read from disk; Off always
regenerates artwork, and Full regenerates artwork that could not be saved while
existing saved entries remain readable. Source retirement releases the session
cache; Clear and Off leave it and realized bitmaps alone, so they do not change a
tile whose thumbnail is still in memory. The session cache is memory only and is
never written to disk. An application that also keeps a disk cache therefore
holds a recently shown thumbnail twice, on disk and in memory, up to its loader's
byte limit.

## Storage and failure behavior

The default limits are 512 MiB and 16,384 entries per application. Sixteen SHA-256
shards receive equal rounded-down shares, reserving 1 KiB for internal metadata.
Unused capacity in another shard is not borrowed. Each entry is limited to 16 MiB
of decoded pixels and must also fit its shard. Entry headers bind revision, full
identity digest and dimensions to a SHA-256 checksum over the header and RGBA
pixels. Reads validate dimensions and lengths before allocation and return fresh
buffers rather than sharing mutable caller memory. This internal cache container
is not an image interchange exporter.

A process-held file lease serializes mutations per shard. A small dirty/clean
mutation token invalidates each instance's bounded LRU catalog after another
instance writes or touches recency. Clean local operations reuse their catalog;
first use and foreign/interrupted mutation scan only that shard. Alternating hits
from different processes can consequently require a scan after each foreign hit.
This is an explicit performance tradeoff to measure during consumer adoption.

Thumbnail writes refuse a full part; waveform writes reserve space by evicting
old entries. Either creates one bounded temporary entry, then renames the complete
file atomically. Canceled or failed temporary writes are removed while the lease
is held, or recovered after process exit. A valid earlier entry for the same
complete key is never replaced. Waveform evictions performed to reserve a canceled
new write are not rolled back.

Metadata temporaries use exclusive creation after unlinking stale files, followed
by atomic replacement. This avoids writing through existing file links and bounds
orphan metadata. Leases reject symbolic links, dangling links and nonempty files;
nonempty lease data is not truncated because it could be an external hard link.
Unavailable or invalid storage is reported through `LastError` or constructor
failure. The file-byte ceiling applies to normally owned metadata and entries;
externally inflated lease files make the cache unavailable rather than permitting
further growth. Filesystem allocation units and directory implementation overhead
are external costs, not logical file bytes.

Existing cache-directory ancestors are checked for filesystem links. Operations
assume a private per-user directory that a hostile process cannot concurrently
rename or replace. Portable path-based APIs do not claim protection against an
attacker changing ancestor directories between those checks and filesystem calls.

## First application hook

AWT's `TexturesTab.PresentSource` supplies a decode-and-fit callback to the existing
`ThumbnailLoader<CanvasRef>`. The first adapter should operate on OMT leaf payloads:
copy one addressed payload from the opened `OmtTextureSource.Container`, hash and
decode those same owned bytes, and key the source path, origin, chunk/offset/name,
recipe version and pixel size using explicit field lengths. `OmCvDecoder` has no
external companion dependency. Cache reads/writes stay on the existing background
worker. The full container must not be copied per thumbnail.

Loose inputs need the same-input guarantee before their adoption: hashing one
path read and reopening the path for decoding can associate changed pixels with
an earlier fingerprint. The existing byte-array overload of `LooseImageFile.Decode`
provides a starting point. This candidate does not claim that loose-source race
is solved or that the AWT adapter is already integrated.

## Complexity derivation and validation boundary

Let `k` be resident entries in one shard (at most the configured entry share),
`p` the image pixel-byte length (at most 16 MiB), `s` the canonical identity length
(at most 64 KiB), `e` the entries evicted by an operation, `n` the files encountered
in a recovery scan, and `d` the cache path character count. The source-derived
bounds below exclude filesystem/device latency, OS lease scheduling, flush costs
and garbage-collector retention. They are not measured response-time guarantees.

| Operation | Managed work and space |
| --- | --- |
| Key construction | O(s) hashing/copying and O(s) transient space; retained digest size is fixed. |
| Key comparison/hash and scalar accessors | O(1) for fixed-length digests/fields. |
| Application owner | Identifier validation is O(a) for a ≤ 64 characters; successful initialized TryOpen is O(1). First open incurs directory/configuration/lease costs below plus platform path discovery. Clear delegates to the cache's bounded traversal. |
| Directory validation | O(d²) cumulative path-copy work in the worst case; O(d) peak strings plus OS metadata calls per segment. |
| Clean local hit | O(p + log k) expected work, O(p) returned pixels plus fixed buffers; O(k + p) worst-case dictionary collisions. |
| Store without recovery | O(p + (e + 1) log k) expected work, O(p) pixel snapshot plus fixed I/O buffers; dictionary collision/resize costs can add O((e + 1)k). A valid existing entry is read and verified instead of overwritten. |
| Recovery | O(n log k) expected managed work and O(k) retained metadata; dictionary collisions can add O(nk). Enumeration is streamed, and entry limits are applied during discovery. |
| Clear | O(n) enumeration/deletion across sixteen shards, O(1) traversal state apart from runtime enumeration buffers; catalog clearing costs O(k) per populated shard. |
| Lease admission | Repeated constant-size attempts for up to two seconds plus the external duration of each OS call; O(1) live managed state. Cancellation is checked between attempts. |
| Entry codec | O(p) copy/hash work and at most O(p) returned/copied pixels; fixed 64 KiB I/O blocks and an 80-byte header. |
| Catalog Set/Remove/Trim | O(log k) expected Set/Remove; O(e log k) expected Trim, with dictionary collision and growth costs stated above. Catalog capacity remains bounded by the configured shard entry count. |

Tests cover independent-instance restart hits, caller/result memory isolation,
source/occurrence/companion/recipe/size/appearance key differences, truncated and
corrupt entries (including same-product dimension changes), interrupted writes,
refusal at both quotas, cross-instance writers, cancellation, metadata links and
clear containment, and the user-set limit: record compatibility, lowering by use
time, raising, Off and back, read-side adoption after a canceled lowering, a
canceled Off and a canceled clear, daily recency, usage and full parts, shared
owners, companions, retry and source-pixel retention
(`ThumbnailDiskCacheLimitTests`, `ApplicationThumbnailCacheLimitTests`,
`ThumbnailCacheLimitTests`, `ThumbnailSourcePixelRetentionTests`). The standalone `ThumbnailCacheWorker` supports a bounded JSON-line
session protocol for independent-process write/read, catalog recovery and OS-lease
checks. See [thumbnail-cache-process-acceptance.md](thumbnail-cache-process-acceptance.md).

An independent source review identified three defects before this checkpoint:
the image checksum did not bind same-product dimension changes, metadata writes
could follow preexisting file links, and nonempty lease files could escape the
metadata byte reserve. The candidate now binds the immutable header to its pixels,
publishes metadata by exclusive temporary creation and atomic replacement, and
rejects linked or nonempty leases without truncation. Corresponding tests are
authored but remain unexecuted. A separate static review corrected an incompatible
exception type pattern and added corrupt shard-lease fallback coverage.

Remaining acceptance work includes compiling Core and its tests, running the new
tests alongside the existing portable suite, restoring the standalone worker's
committed lock file, two-process quota/corruption checks, abandoned-lease recovery,
and measurements against an actual adopted AWT thumbnail path. After building the
worker under the common coordinator, `tools/validation/run-thumbnail-cache-process-probes.py`
accepts `--worker <built worker DLL or executable>` and `--output <new artifact directory>`.
The full profile also exercises the actual 512 MiB defaults. The runner requires
exact audited survivors in fresh readers, observable concurrent workloads, dirty
state recovery, bounded cancellation and correct removal of requested corrupt
entries. It retains failures as well as successes. Neither the helper project nor
the runner constitutes execution evidence until its actual receipt passes.

The first SDK attempt on September 12 was rejected by the common coordinator's
4 GiB free-memory admission guard after its one-minute bound; no compiler ran.
Execution receipts belong under `TestOutput/thumbnail-cache-v1`. Until actual
build/test and independent-process receipts pass, this remains an unverified
isolated candidate. Source-derived complexity notes do not replace the program's
full source-hashed callable inventory and review gate.
