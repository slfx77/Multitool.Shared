# Archive poster source candidate

The Shared poster producer now accepts `IAssetSource` and exact occurrence-qualified
references. It captures arbitrary readable sources, including nonseekable streams,
into one private seekable snapshot on every operating system. The caller retains
its existing `BrowserLease` until the operation and stream cleanup finish.

The `FolderAssetSource` overload retains its Windows protected-file optimization.
General callers always snapshot; adapters explicitly select the folder overload
when applicable. Hashing, format validation before cache hits, and decoding use the
same captured bytes. Capture itself is not an atomic observation of concurrent
source changes, and callbacks must not mutate or dispose borrowed streams.

Copy requests use at most 64 KiB. Snapshot disk usage is capped at 512 MiB,
independently of the application's existing 512 MiB persistent cache budget.
Unknown-length input consumes at most one additional byte to detect overflow;
the excess byte is never written. Seekable length/truncation checks remain in
place. Successful hashing rewinds seekable inputs and the snapshot. Cancellation
or failure attempts every owned stream and exact file/empty-directory cleanup;
a secondary cleanup failure does not replace primary cancellation.

Unix snapshots have user-only file permissions and are immediately unlinked.
Windows snapshots deny sharing and remain delete-on-close. Temporary paths are
created in private random directories; this does not claim protection against
same-user interference. No recursive temporary-directory deletion is used.

Null-occurrence references retain the complete prior cache-key byte layout.
Non-null tokens append a separately framed `asset-occurrence-v1` tag and SHA-256
of exact UTF-16 little-endian code units, including unmatched surrogates. Source
generations remain lifecycle state and do not create new persistent keys.

The three new test classes contain **25 cases**, all **UNRUN**: protected bytes
after original-source mutation, exact source lifetime across replacement,
primary cancellation with cleanup failure, nonseekable/short/truncated/oversized
inputs, exact legacy identity, and distinct opaque occurrence identities. The
existing producer, fixture and policy tests remain byte-identical to `3d6d4ce`.
The [callable review](complexity/archive-poster-source-v1.json) binds current source
hashes and records bounded memory, temporary disk, callback and cleanup costs.

Compilation, Windows/Unix filesystem behavior, consumer integration, actual
archive codec results and GUI lifecycle acceptance still require their own
coordinated checks. This candidate does not complete thumbnail rollout or change
FFmpeg's separately documented persistent runtime-identity limitation.
