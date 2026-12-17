# Original asset export integration candidate

This source-only candidate adds a real executable operation to the existing
registry and extracts AWT's cabinet export implementation into Core. It does
not complete the processing migration. Compilation, analyzer results, portable
execution, consumer compatibility tests and notice-copy validation remain
unexecuted for these changes.

## Contract and consumer boundary

`IExecutableOperation<TRequest, TResult>` exposes
`Task<TResult> ExecuteAsync(TRequest, CancellationToken)`. `CapabilityRegistry`
retains descriptor registration, `Find` and sorted `List` snapshots. Its typed
registration stores one exact request/result pair; `ListExecutable` excludes
descriptor-only entries. Executing an absent or descriptor-only identifier
throws `NotSupportedException`; the wrong generic pair throws
`ArgumentException` before entering any handler. Dispatch passes the exact
request, token and returned task without reflection, failure wrapping or
implicit browser cancellation. Applications finish registration before serving
requests; concurrent registry mutation is not supported.

`OriginalAssetExportRequest` supplies an `IAssetSource`, exact `AssetReference`,
expected decoded length, adapter-planned relative path, output root and optional
progress. Its result contains the reference, normalized relative and absolute
output paths, byte length and lowercase SHA-256. Paths are checked for rooted
or traversing plans; this operation neither sanitizes names nor resolves
collisions. Adapters must supply filesystem-safe names and retain any original
metadata separately.

AWT's pending adapter registers `asset.export-original` and leaves cabinet
identity validation, full-catalog collision naming and GUI/CLI serialization in
AWT. Its existing GUI and `archive-browse` CLI already call the same cabinet
service. Their commands, options, defaults, exit codes, JSON fields, entry
selection and per-item failure policy remain application responsibilities and
require the unchanged consumer tests before adoption. Legacy audio extraction
and the normalized `WaveExporter` have different semantics and are not routed
through a new transcoder by this change.

## Ownership and output behavior

The operation borrows the source. Its caller retains a `BrowserLease` or an
equivalent owner through completion and supplies an independent job token. It
owns every opened input/output stream and never disposes the source or links a
snapshot's preview cancellation. Input retirement remains at the donor's
method-exit boundary, after a successful publication; an input disposal failure
can therefore propagate after a complete final file exists. Output retirement
precedes publication. Temporary-file deletion retains the donor's error
propagation rather than swallowing cleanup failures.

Original bytes are copied and hashed through a 64 KiB buffer. Short reads and
nonseekable streams are supported. EOF must match the expected length exactly,
and excess length is rejected before writing that block. Cancellation is
observed before opening, each read, flushing and publication. Progress records
completed temporary-file writes, not a committed file; a value equal to the
expected length is not completion. Synchronous progress failures propagate and
remove the uncommitted temporary file. An asynchronously dispatching
`IProgress<T>` owns its later callback behavior.

The `.awe-export-` temporary prefix, decoded-length failure text and portable
case-alias checks are preserved. Existing final files are not overwritten. A
failed item removes its temporary output and preserves earlier successful
outputs. The explicit root is trusted. Existing linked descendants are refused,
but the inherited checks do not prevent another process from replacing output
directories between checks and writes. No stronger hostile-directory race
guarantee is claimed.

The copy buffer has a fixed size; the complete operation is not constant-space.
Directory validation enumerates entries and retains case-alias matches in an
array. Filesystem enumeration, hashing, source opening/decoding, progress and
stream retirement are separate external costs. AWT's current cabinet adapter
still materializes an entry, with its existing 256 MiB source bound; this
extraction does not make that decoder streaming.

`StagedStreamExport.WriteGeneratedAsync` also accepts an explicit
`StagedStreamPublicationPolicy`: existing overloads retain
`PreserveDestinationMetadata` (`File.Replace` for an overwritten existing
file), while `Move` always uses `File.Move` with the caller's overwrite value.
An undefined policy is rejected before filesystem or producer work. Both use
the same temporary, flush, validation, cancellation and failure-retention
implementation. A producer requiring its owned source to close before
publication must finish that cleanup before its callback returns; Shared
continues to borrow the producer's input policy. Callback failure prevents
publication, and an independent temporary-deletion failure preserves both
causes. This explicit policy adds no application route or acceptance claim.

## Validation scope

The new Core tests exercise typed registry dispatch, original bytes/hash,
short nonseekable reads, exact length, cancellation, source and stream ownership,
source replacement while a lease is retained, progress failure, two successive
operations with partial failure, case aliases and a real linked descendant.
The link test explicitly skips when the host lacks link creation permission.
All new executable tests remain unrun until a coordinated SDK build is admitted.
Source parsing is a limited syntax observation, not compiler or runtime proof.

The source-hashed callable review in
`complexity/original-asset-export-v1.json` records the new contracts, production
methods and maintained test helpers separately from generated record/accessor
code. The adaptation's exact donor hashes and historical MIT provenance are
retained in `src/Slfx77.Multitool.Core/Operations/NOTICE.md`. The reviewed owned
adaptations now use the root 0BSD license; only their two-line licensing headers
changed. This licensing update does not rerun or replace the historical
validation evidence. Package/build/publish notice-copy metadata is present but
has not been exercised by this source-only checkpoint.
