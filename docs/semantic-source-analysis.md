# Source-backed dependency analysis

The source fingerprints and review-ledger checks described here belong to
DevTools' optional exact-body ledger mode and the historical runs recorded below.
Ordinary M6 review uses current symbols and Git changes; it does not require
refreshing these fingerprints for each edit. See the
[current verification workflow](verification.md#current-source-change-workflow).

DevTools now connects supported project references to captured current source
compilations. Cross-project method and type edges identify the owning project
and framework. Previously unresolved signatures such as `IAudioSource` and
`AssetEntry[]` now resolve to their shared namespaces. Project outputs from
`bin` or `obj` are never used as substitutes for source.

Exact and explicitly overridden framework targets are supported, together with
the same .NET runtime version's portable target when the caller has a platform
target. Direct aliases, compile participation and transitive-reference opt-out
are preserved. Unsupported metadata, framework negotiation, unavailable sources,
assembly-name collisions and cycles retain explicit unresolved edges. Runtime
metadata comes from the executing .NET runtime; this does not prove complete
target-platform API coverage or runtime dispatch resolution.

Top-level statements now have an authored call root whose stable identity uses
the project, framework and source path. Its conservative source fingerprint
covers the whole file, including using aliases. Local functions and declared
types are excluded from the top-level body's direct calls and branch count.
Multiple top-level files are counted individually and make authored coverage
incomplete because a unique compiler entry point cannot be selected.

The September 9 staged baseline demonstrated the missing behavior. The refined
implementation and the applied working-tree build each passed all 25 DevTools
tests without skips. Both builds had zero warnings and errors. Coverage includes
13 semantic cases, seven dependency-policy cases and five existing tests. The
temporary semantic projects reject Build/Restore target execution; assertions
verify exact call identities and unchanged fixture bytes, including a misleading
stale output DLL. Dependency-policy tests verify byte-preserving rejection of
conditional, duplicated or misplaced central-management declarations and
conditional policy groups.

The captured shared inventory has 369 authored callables across ten project and
framework evaluations, 1,421 graph nodes and 4,594 static edges. All edge endpoints
exist, and all four generated SVG projections parse as XML. The inventory hash is
`5ab2659bfe953bd26b8c65ac3886443216a86494770ea4319c249e2d1d64b7d9`.
Its only XML finding is the previously uncounted top-level body in
`tools/validation/package-consumer/Program.cs`. `ExploreShell.cs` changed after
capture during the navigation redesign; this artifact is a captured checkpoint,
and the next package gate must regenerate the full inventory after those edits.

Twelve resolver, helper and positional-constructor methods have individually
derived bounds in [semantic-source-binding.json](../reviews/semantic-source-binding.json).
Three corrected cross-project identities were explicitly re-reviewed in
[semantic-identity-corrections.json](../reviews/semantic-identity-corrections.json).
Original review records and evidence remain in their prior ledgers. Review
merging marks those old identities removed; it does not automatically transfer
approval based on a matching source hash. The new identities document the
inspected dependency contracts and their current costs.

At this checkpoint, 145 current methods are reviewed and 224 remain pending.
Four historical identities are retained as removed, including the earlier
`StoragePath` removal. Both new scoped review checks pass. The full review check
correctly exits 1 because complete method review coverage is still outstanding.
This increment does not complete milestone 6 or application-wide analysis.

Local evidence is under `TestOutput/pending-semantic/`:

- `applied-manifest.json` and `apply-backup/`: exact baseline and applied paths.
- `current-build.log`, `current-tests.log`, and `current-tests/*.trx`: applied
  build and all 25 executed tests.
- `current-inventory/`: inventory, audit, review queue and JSON/text/DOT/SVG
  graph artifacts.
- `review-remap-audit.json`, `combined-ledger.json`, scoped check logs and
  `full-review-check.log`: preserved evidence and remaining review work.
- `acceptance-receipt.json`: tool DLL, source and artifact hashes, counts and
  the explicit post-capture source mismatch.

These results use an unpackaged working-tree DevTools build after the immutable
`.9` package snapshot. The receipt's DLL hash identifies it; they do not claim
that the already captured `.9` package contains this increment. No application
originals or public packages were changed by this analysis work.

## Explicit imported source references

`SourcePolicy.SemanticReferenceProjects` is an optional list of exact
repository-relative `.csproj` paths. It supplies imported declarations needed
to resolve authored signatures and calls while preserving the ownership
boundary. For example, a source-built dependency under `third_party` can be
selected explicitly:

```json
{
  "schemaVersion": 1,
  "sourceRoots": ["src", "tests", "tools"],
  "semanticReferenceProjects": ["third_party/SharpGLTF/SharpGLTF.Core.csproj"],
  "exclusions": []
}
```

The ordinary source roots and exclusions still control authored discovery.
Only the named project files are additionally evaluated, once per declared
framework; their directories and nearby upstream project files are not walked.
Their evaluated Compile inputs, constants and implicit usings form source
compilations used by the existing project-reference resolver. No build,
restore, assembly emission, application output DLL or tool-runtime application
assembly is used as a substitute. Runtime and already restored package metadata
retain their existing documented limits.

The imported project and every parsed Compile input receive explicit
`semantic-reference-project` / `semantic-reference-source` exclusions, with
SHA-256 fingerprints of the actual file bytes. Compile-source fingerprints
come from the same byte read used to parse syntax. An explicit semantic project
admits its contained Compile inputs for binding even under an ownership
exclusion or generated/vendor path. All those trees remain outside authored
method, accessor, constructor, local-function, type-body and XML/partial audit
traversal. Its ProjectRecord.SourceFiles is zero, and its framework graph node
has kind `semantic-project`. A caller can still have resolved type/call edges
to that imported project: such target nodes do not claim that its body was
inventoried or reviewed. The separate `project-file:` node describes the
declared project reference rather than the framework's ownership role.

Missing inputs, malformed imported syntax, project-evaluation failures and
outside/link-following Compile inputs make the inventory incomplete. Before
evaluation, invalid or missing project paths, non-project files, normalized
duplicates, and projects already discovered as authored are rejected. Relative
paths must remain within the selected repository, and no file/directory link
below that root is followed. This is a source-ownership boundary, not a sandbox
for arbitrary MSBuild evaluation; project/props files remain trusted inputs,
and concurrent filesystem mutation is outside the snapshot guarantee.

The allowlist does not inject every imported assembly into every compilation
and does not recursively admit dependencies. A normal evaluated ProjectReference
must reach the imported project, directly or through supported transitive
references. Additional imported dependencies need their own explicit entries.
Existing alias, framework, ReferenceOutputAssembly, transitivity, conflict and
cycle rules remain unchanged; unresolved boundaries stay visible. An empty or
omitted option preserves ordinary discovery and ordinary exclusion JSON.

This fixes the scene inventory's source-built SharpGLTF ownership boundary:
excluding its bodies must not degrade `SharpGLTF.Schema2.ModelRoot` in an
authored signature to an unresolved `ModelRoot`. A fresh inventory is required
after selecting the dependency. Historical degraded identities and failed
review checks remain evidence; reviewed costs must be rebound only after
verifying the newly qualified IDs and unchanged declaration/file hashes.
Imported source hashes also require dependent semantic/cost review when they
change even if a caller's declaration hash remains unchanged. Complete authored
coverage still does not mean complete virtual/reflection/generated dispatch,
full target-framework metadata, or imported-library review coverage.

The isolated September 10 implementation passed all 43 DevTools cases (25
existing and 18 new) with no skips. Public locked restore and the normal tool/test
build passed with zero warnings and errors. New cases cover exact qualified
signature/call identities, changed imported-source fingerprints, zero imported
body/audit counts, semantic graph ownership after consumer-first discovery,
root paths with trailing separators, supported transitive visibility without
global injection, malformed policy/project/input boundaries, and optional JSON
hash fields. The fixtures refuse Build/Restore execution and verify unchanged
files/no output directories. Filesystem-link rejection is source-reviewed but
not a privilege-dependent native-link test in this Windows run. These tool
results are separate from the subsequent scene inventory/review regeneration.
Exact payload/source receipts are under `TestOutput/pending-semantic-imports/`.

## Source assembly identity for packaged APIs

Source references also need the identity expected by restored external APIs.
For example, the packaged SharpGLTF Toolkit references signed
`SharpGLTF.Core, Version=1.0.0.0`; a source compilation with Roslyn's unsigned
`0.0.0.0` defaults cannot stand in for that assembly even when its types have
the correct names. Imported ownership alone did not correct this boundary.

The analyzer now captures evaluated `AssemblyVersion`, `Version`, the SDK
assembly-info/version generation switches, and compiler signing inputs. When
SDK version generation is enabled, it adds an explicit assembly-version
attribute to compilation-only syntax using the captured compilation's language
version. That synthetic support tree contributes no authored methods or source
coverage. An explicit numeric assembly version takes precedence; otherwise a
supported numeric package version supplies the SDK default. When generation is
disabled, captured source assembly attributes determine the version instead.
The bounded implementation follows the installed SDK's
`Microsoft.NET.GenerateAssemblyInfo.targets` contract without executing its
`GetAssemblyVersion` or generation targets.

For an evaluated `.snk` or `.pub` key, the analyzer verifies a contained,
non-link path before reading it, checks its SHA-256 before and after public
Roslyn key-file interpretation, and freezes only the resulting public key in
the semantic compilation. No project assembly is emitted or loaded, no machine
key container is consulted, and private key bytes are never put in the report.
The key is recorded as an `assembly-signing-key` or
`semantic-reference-signing-key` exclusion with its hash. Each captured project
also has a `source-assembly:` graph node containing the actual Roslyn display
identity and an `assembly-identity` provenance edge. File/informational versions
do not affect CLR API binding. Public-sign/delay-sign options are captured for
identity construction; this operation does not sign or validate a binary.

Unsupported flags, conflicting key paths, missing/outside/linked keys,
certificate/password or machine-container resolution, source key-file/key-name
or signature-key attributes, duplicate version attributes, and nonconstant,
wildcard or invalid versions make the affected inventory incomplete. Supported
numeric versions have two through four decimal components in `0..65534`;
package prerelease/build suffixes use nonempty dot-separated ASCII identifiers.
Custom targets that rewrite compiler identity after evaluation are outside this
evaluation-only contract. Concurrent filesystem replacement remains outside the
snapshot guarantee; the key checks bracket Roslyn's file read rather than
claiming that its internal stream is the hash stream.

Ordinary project-reference visibility, imported source/body ownership, and
external package metadata rules remain unchanged. A mismatched declared public
key leaves the external API call unresolved; the tool does not map identities
by name or fabricate successful resolution. Stale restored assets that provide
an obsolete package in addition to a source project still need a fresh locked
restore. JSON source generation, reflection, and the separately identified
`nameof`/`notnull` analyzer false positives are not changed by this correction.

The separate September 10 identity checkpoint passed all 64 DevTools cases
(43 prior and 21 new), with zero skips, after public locked restore and a normal
zero-warning/error build. Its fixture emits only an external API metadata
assembly against an in-memory signed dependency; no dependency output exists
for the inventory to load. Both public-sign option values resolve the package
return type and its source-owned method, source edits change imported hashes,
and an independently different public key remains unresolved. Other cases cover
SDK/source version origins and explicit unsupported identities. Exact tool/test
PDB checks bind 32 and 12 source files respectively. Receipts and preserved
intermediate failures are under `TestOutput/pending-semantic-identity/`; actual
scene graph regeneration remains a separate acceptance step.

## Compile-time language constructs

The separate language-construct correction uses Roslyn's `INameOfOperation`
to recognize the actual `nameof` operator. It removes that operation from the
runtime call graph and excludes only its operator identifier from the type
traversal. Argument descendants are still visited: a type mentioned only in
`nameof(Library.ArgumentOnly)` remains a source-owned dependency. A real method
named `@nameof`, including a legal unescaped or qualified call to that method,
keeps its normal resolved call edge. An escaped call with missing metadata is
still unresolved.

An unescaped `notnull` identifier is omitted only when it is a type-constraint
syntax node and the containing type-parameter symbol actually has
`HasNotNullConstraint`. This covers class, method, local-function and nested
delegate declarations. A user type named `@notnull` remains a type dependency,
including in a real type constraint. The correction does not suppress unknown
types by display name: Roslyn's `?` error type for an invalid `nameof` argument
and unresolved neighboring constraints remain visible. Full generator and
runtime reflection resolution are still outside the analyzer's scope.

The isolated follow-up passed all 77 cases (64 prior and 13 new), with no skips,
after a public locked restore and normal zero-warning/error build. Tests cover
the semantic distinctions above, an argument-only external source type, and
preserved runtime reflection. The first test run retained the expected genuine
argument error edge but exposed an overly specific test label expectation;
the final assertion preserves Roslyn's actual error symbol. Exact source,
binary and PDB receipts are under `TestOutput/pending-semantic-language/`.
The subsequent real scene graph comparison is a separate acceptance step.

## Authored delegate type ownership (source candidate)

The October 20 source candidate includes namespace-level and nested delegate
declarations in the existing type graph. Their source-path ownership, return,
parameter, generic argument and supported constraint dependencies use the same
type identities and resolved/unresolved rules as other authored types. A nested
delegate's signature traversal no longer assigns its dependencies to the
containing type. Missing signature types remain unresolved edges.

Delegate declarations do not create authored `Invoke` implementation methods.
Calls through a delegate retain the existing `delegate-runtime-dispatch` edge;
the tool does not infer callback implementations. No graph schema or projection
format changes. Runtime Full and Tests Full now compile with 16 and 2 warnings,
zero errors and zero findings in the changed code. Actual PE/PDB correspondence
binds six source documents in seven producer/deployment occurrences.

The 21-case / 14-method focused acceptance is still **incomplete**. After a runner
report-option correction, two attempts reached 14 and 18 passing progress
observations before their 180/360-second watchdogs. Neither produced a complete
passing case report. An isolated read-only query of the exact retained fixture
completed normally in 21.65 seconds. These observations do not establish the cause
of the cohort delay. Preserve the qualified builds and raw failures; diagnose
fixture evaluation at a later quiet boundary before another complete run.
[Current evidence](validation/devtools-delegate-types-20261020.json). No fresh
repository graph or whole-program review is claimed.
