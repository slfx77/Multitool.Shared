# Model format catalog

`ModelFormatCatalog.Capture` snapshots the application's existing source and writer
registries. Registration identity and ordering remain authoritative. The snapshot
retains no reader, writer, source, document, environment or live callback, and invokes
no probe, read, preflight, admission, resolution or output operation.

Readers may implement `IModelSourceFormatMetadataProvider`; writers may implement
`IModelWriterFormatMetadataProvider`. Providers return immutable descriptions of
actual implemented variants and conditional rules. Implementations without providers
remain listed with metadata explicitly unavailable. A provider returning null or an
implementation changing its registered identity fails capture.

`ModelStaticAdmissionRule` describes a condition and its handling. It is not a
document fidelity result: actual recognition, reading, planning and requested
resolution remain necessary. Catalog rules must not substitute fabricated document
targets or measured error bounds. Source-unit metadata reuses `SceneUnits` and its
provenance. Unknown factor one remains an arithmetic fallback, not a claim of meters.

Descriptors snapshot at most 64 variant descriptions and 256 unique ordinal rule
IDs. IDs contain at most 256 UTF-16 characters; descriptive fields and unit evidence
contain at most 8,192. Lazy sequences stop at the first excessive entry. Capture also
enforces an aggregate eight-MiB UTF-16 text payload budget, counting every displayed
field occurrence at two bytes per character, including repeated immutable descriptors.
Object overhead, provider allocations and JSON escape expansion are separate costs.

`ModelFormatTextFormatter.Write` emits invariant escaped text and neither flushes nor
closes the borrowed writer. `ModelFormatJsonFormatter.Write` manually streams the
`multitool.mesh-formats/1` object, flushes rows and leaves its borrowed writer open.
JSON preserves the numeric unit factor and explicit provenance; text prints Unknown
when provenance is unknown. Both formatters propagate destination failures and
cancellation without rolling back already written output.
