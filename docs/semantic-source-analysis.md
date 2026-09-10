# Source-backed dependency analysis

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
