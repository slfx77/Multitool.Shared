# Multitool developer tools

`multitool-dev` evaluates managed project inputs with the installed .NET SDK and
uses Roslyn for source symbols and static dependencies. Every command requires an
explicit repository root or artifact. Inventory does not restore, build, format,
or modify application source. Run it after a normal locked restore for resolved
package edges and better semantic resolution.

```powershell
multitool-dev inventory --root C:\repos\Application --out TestOutput\application
multitool-dev graph --inventory TestOutput\application\inventory.json --out TestOutput\application\graphs
multitool-dev review-check --inventory TestOutput\application\inventory.json --ledger TestOutput\application\review-ledger.json
multitool-dev dependencies check --root C:\repos\Application --manifest dependency-policy.json
multitool-dev dependencies sync --root C:\repos\Application --manifest dependency-policy.json
```

`inventory` writes `inventory.json`, `audit.json`, and `review-ledger.json`.
`--ledger` merges an existing review ledger into the output queue: changed source
marks its old review `stale` while preserving the reviewed hash and evidence;
removed methods remain explicitly `removed`. Source fingerprints include exact
UTF-8 declaration text, including documentation. File fingerprints separately
cover the original file bytes, including any byte-order marker. No timestamps are inserted.

The authored callable inventory covers constructors, primary constructors,
methods, operators, destructors, explicit accessor bodies, expression-bodied
properties/indexers, and local functions. Compiler-generated accessors, record
members, and lambda implementation methods do not create independent authored
method entries. Lambda bodies are included in their enclosing authored method's
source hash and direct call analysis. A primary constructor's conservative source
fingerprint covers its type declaration, including initializers.

Each human-reviewed method needs defined input-size variables, time and auxiliary
space bounds, assumptions, symbolic external costs (or `None`), evidence, and a
reviewer identity. `branchPoints` is a syntactic inventory metric, not a proof of
time or space complexity. New entries deliberately contain no complexity claim.
`review-check` fails if any current method is missing, stale, or incompletely
reviewed, or if source inventory coverage is incomplete.

Source roots default to `src`, `tests`, and `tools`. Override them with `--policy`:

```json
{
  "schemaVersion": 1,
  "sourceRoots": ["src", "tests", "tools"],
  "exclusions": [
    { "path": "src/ImportedLibrary", "kind": "imported", "reason": "Upstream-owned code; retain its original license." }
  ]
}
```

Exclusions match exact files or directory prefixes, not globs. Paths must stay
inside the selected repository. Discovery does not follow filesystem links and
skips corpus, build-output, native, and vendor directories. Generated Compile
items are excluded from authored-method reviews but may support semantic
resolution. Excluded directories and source files are recorded in the artifact.
Missing evaluated compile inputs and evaluation/parse failures make source
coverage incomplete; they are never silently treated as a clean review.

`--baseline` accepts the snapshot manifest containing `head` and `files` and
writes its fingerprint and revision to `snapshot-provenance.json`. It records
provenance rather than claiming the current source is unchanged from that
snapshot. Current source hashes remain in each method record.

Graphs contain project references, declared and restored package dependencies,
type dependencies, and direct call targets. JSON, text, and DOT preserve full
identities. SVG includes every node/edge in a deterministic grid; long visible
labels are shortened with complete labels in tooltips. Large graphs are best
explored by rendering the DOT with an external graph-layout tool. Inventory's
`complete` flag describes authored-source coverage, not complete runtime call
resolution. Missing references and dynamic calls produce explicit unresolved
edges; interface/virtual/delegate dispatch is labeled as runtime-dependent.
Reflection targets are unresolved even when the reflection API call itself is
known. Generated method bodies and possible runtime dispatch targets are not
invented. Missing restored assets leave package declarations visible and add a
coverage note rather than asserting a resolved transitive graph.

Dependency policy uses exact literal package versions:

```json
{
  "schemaVersion": 1,
  "version": "0.1.0",
  "packages": { "Slfx77.Multitool.Core": "0.1.0" }
}
```

`dependencies sync` materializes only these entries in the consumer's own
`Directory.Packages.props` before a separate NuGet restore. It preserves unrelated
entries and refuses ambiguous/conditional versions. It never relies on a restored
package's late `buildTransitive` import to select central versions. Commit the
updated props and refreshed package lock files together after compatibility
verification. `check` does not modify files.

Exit codes are `0` for success, `1` for failed review/dependency checks, and `2`
for invalid configuration or incomplete source analysis. An inventory can complete
successfully while containing documentation/partial findings and unreviewed
methods; those artifacts are work queues, not statements of completed cleanup.
