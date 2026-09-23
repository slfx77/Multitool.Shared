# Asset occurrence identity

This Core change extends `AssetReference` at Shared checkpoint
`3d6d4ce6f3b8b13128b68ae477336c0fc7a68bf2`. Original source-relative paths remain
unchanged. An optional, exact `OccurrenceId` distinguishes separate archive or
resource occurrences that share a path. Sources define and resolve these tokens;
they are independent of display names, content hashes and browser generations.

The explicit two-argument constructor remains available. The JSON constructor
adds an optional third argument, including when required-constructor-parameter
validation is enabled. Null occurrence identity is omitted from JSON, preserving
the original `SourceId` and `Path` fields and their legacy serialized shape.
Path-only record diagnostic text is unchanged. Record equality includes an
occurrence token when supplied; blank tokens are rejected and other tokens retain
their exact spelling. `AssetReferenceComparer` uses the source's path comparer
only for paths, with ordinal source and occurrence comparison for equality,
hashing and ordering. Custom path comparers must keep those operations consistent.

`AssetSelection` keeps its string-based subtree rules and adds exact-reference
overrides. A reference command affects only that occurrence. A later covering
path/subtree command replaces both descendant path rules and exact overrides.
`Resolve` retains different occurrences once each, ordered by path then ordinal
occurrence token, with null tokens first. Overlapping entries for one complete
identity retain the first entry's metadata, including existing path-comparer
aliases. `AssetCheckSelection` permits different occurrences of the same path,
while retaining its rejection of duplicate complete identities or repeated node
objects. Captures retain the original complete references and source leases.

`FolderAssetSource` rejects a supplied occurrence token before opening the loose
path. `IAssetSource` documents full-reference resolution and refusal of unknown
or unsupported tokens without path fallback. Other source adapters must implement
that contract when adopting occurrence-bearing references. Generic companion
lookup continues to return all matching occurrences; it does not infer a unique
container or game binding. Original export destinations remain independently
planned paths. Browser sessions, generations, leases and cancellation behavior
are unchanged.

The authored portable tests add **18 cases, all unrun**: legacy and occurrence
JSON, required constructor parameters, record diagnostics/equality, custom path
comparers, exact exclusions and subtree replacement, overlap deduplication,
duplicate fixed-tree checks, a selected exact payload read through a retained
lease after source replacement, strict rejection of unknown/absent tokens,
duplicate sibling companion ambiguity and loose-source rejection. The new
`OccurrenceAssetTestSource` resolves every identity field and returns different
bytes for same-path occurrences. Existing permissive fixtures remain unchanged.

The [source-hashed callable review](complexity/asset-occurrence-identity-v1.json)
records changed methods, unchanged declarations, working/LF/Git identities and
explicit external costs. C# source parsing and scoped `git diff --check` pass.
No SDK, compiler, test runner or private corpus was used for this scope. Media
cache-key encoding, protected archive poster input, application adapters, output
collision planning and consumer GUI acceptance have separate implementation and
validation boundaries; this Core patch does not claim their completion.
