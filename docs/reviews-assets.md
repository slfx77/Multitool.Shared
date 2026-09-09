# Shared asset and selection complexity review

`reviews/assets-and-selection.json` contains 17 individually derived reviews for every authored
callable in Core `Assets/` and `Browsing/AssetSelection.cs`: 12 ordinary methods (including two
interface declarations), three explicit constructors, one primary constructor, and one
expression-bodied getter. Coverage is bound to the complete final inventory; all seven scoped
source files matched its exact file hashes before the callable hashes were accepted.

Each entry defines its own input variables, expected and worst-case costs, live auxiliary space,
external work, assumptions, and a source-based derivation. Anonymous predicates/key selectors
are reviewed with their enclosing methods. There are no authored local functions or explicit
accessor bodies in this scope. Automatic getters and generated record members do not have
authored implementation bodies and are excluded by the developer-tools inventory policy.

The main findings are:

- `IsSelected` hashes and copies successively shorter ancestor paths. Many short path segments
  can cause quadratic character work despite expected constant hash-bucket length.
- `SetSelected` examines all dictionary used slots and materializes descendant keys before
  removing them. Retained slots after previous removals matter, as do collision worst cases.
- `CompanionResolver.FindAsync` enumerates the complete source and retains both exact and
  fallback candidate lists before sorting the chosen set. Finding a sibling does not stop the scan.
- Folder path resolution repeatedly copies a growing absolute prefix and can perform three
  filesystem metadata probes per segment. Lazy folder enumeration avoids retaining a complete
  catalog, but recursive runtime enumeration has its own pending-path storage.
- `OpenReadAsync` opens a stream without copying the entire file; its name does not make file
  opening itself asynchronous. Filesystem latency and later caller reads are separate costs.
- `IAssetSource` specifies ownership and metadata behavior without constraining an implementation's
  algorithm, buffering, or I/O. Its two reviews explicitly retain unknown implementation costs.

String lengths are character counts. Space means peak live storage introduced by the operation,
including returned collections/strings when stated, excluding the preexisting source/catalog and
payloads. Cumulative allocation is called out where it differs from peak live space. Runtime heap
reservation, delayed garbage collection, OS buffers, scheduling, and device latency are not bounded
by those managed-space expressions. Ordinal comparer and expected hash-distribution bounds are
conditional; custom comparer costs and collision worst cases are stated separately.

This is implementation inspection, not a benchmark or a performance guarantee for arbitrary
sources. Existing `AssetSelectionTests` and `FolderAssetSourceTests` exercise identity, selection,
companion ambiguity, cancellation, stream ownership, and linked descendants; those behavioral
tests do not prove asymptotic costs. No implementation or test source was changed for this review.

## Provenance and invalidation

The authoritative `TestOutput/devtools-final-cleanup/shared/inventory.json` is complete, with
256 authored callables across eight project/framework evaluations and zero audit findings.
Its SHA-256 is `d24c5db00ce10f30f6affabc9de8d9afb82f4191e03ab2e8efae955764a98aed`.
This ledger covers exactly its 17 matching callable IDs, including the `net10.0` project identity.
The binding step verified each current source file's SHA-256 before copying exact declaration
`sourceHash` values. Documentation is part of those fingerprints; the primary-constructor hash
conservatively covers its complete type declaration.

The refreshed developer tool accepted the 17-method scoped projection with exit 0. Replacing
one reviewed fingerprint with an intentionally wrong hash in an ignored test ledger produced
`Stale source fingerprint` and exit 1. Source files were not changed for that check. Evidence,
including all seven verified file hashes, is under `TestOutput/assets-review-validation`:
`provenance.json`, `scoped-inventory.json`, `review-check.log`, and `stale-check.log`.

```powershell
dotnet src/Slfx77.Multitool.DevTools/bin/Release/net10.0/Slfx77.Multitool.DevTools.dll review-check --inventory TestOutput/assets-review-validation/scoped-inventory.json --ledger reviews/assets-and-selection.json
```

The projection filters the complete inventory by `src/Slfx77.Multitool.Core/Assets/` and the
exact `src/Slfx77.Multitool.Core/Browsing/AssetSelection.cs` path. Regenerate the full inventory
and that projection before checking changed source; a retained old inventory cannot detect new
edits. `ReviewChecks.Merge` preserves the old review hash/evidence and marks changed declarations
stale. Never copy a replacement hash into a prior claim without rereading the changed callable.

The ledger covers only this scope and must not be presented as a passing review of the complete
shared repository. The complete inventory and other reviewed ledgers remain separate. Transitive
costs rely on the inspected helper implementations and named runtime/comparer assumptions;
changing those assumptions requires review even if a caller's own source hash remains identical.
