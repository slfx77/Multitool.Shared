# Multitool developer tools

`multitool-dev` evaluates managed project inputs with the installed .NET SDK and
uses Roslyn for source symbols and static dependencies. Every command requires an
explicit repository root or artifact. Inventory does not restore, build, format,
or modify application source. Run it after a normal locked restore for resolved
package edges and better semantic resolution.

Use Git diffs and the affected tests during feature development. At the M6
checkpoint, review methods by symbol and revisit behavior or dependency costs
that changed. The optional inventory command fingerprints declarations and files
whenever it runs. Its exact-text ledger is available for reproducing a historical
review. Formatting and documentation edits alone can flag that ledger as stale.

```powershell
multitool-dev inventory --root C:\repos\Application --out TestOutput\application
multitool-dev graph --inventory TestOutput\application\inventory.json --out TestOutput\application\graphs
multitool-dev review-check --inventory TestOutput\application\inventory.json --ledger TestOutput\application\review-ledger.json
multitool-dev layering --layers layering-policy.json --inventory TestOutput\application\inventory.json --out TestOutput\application\layering.json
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
properties/indexers, local functions, and authored top-level statement bodies. Compiler-generated accessors, record
members, and lambda implementation methods do not create independent authored
method entries. Lambda bodies are included in their enclosing authored method's
source hash and direct call analysis. A primary constructor's conservative source
fingerprint covers its type declaration, including initializers. A top-level
entry point has a stable identity based on its project, framework and source path;
its conservative fingerprint covers the complete source file, including using
aliases that can change call targets. Local function and declared type bodies
remain separate from its branch and direct-call attribution. Multiple top-level
files are individually inventoried but make source coverage incomplete because
the compiler cannot select a unique entry point.

The documentation audit requires an XML `summary` containing a letter or digit
for ordinary authored callables. Local functions use an adjacent block of ordinary
line comments instead, because C# rejects `///` documentation there with CS1587:

```csharp
// <summary>Resolves the captured selection only while its source is current.</summary>
// <returns>The current target, or null after source replacement.</returns>
InspectionTarget? ResolveCurrent() => IsCurrent() ? target : null;
```

The local block must contain exactly one direct `summary`; blank lines,
directives and other trivia break its adjacency. Strings and function bodies do
not supply documentation. `hasStructuredLocalDocumentation` records this case
separately from `hasXmlDocumentation`; older records without the new field default
to false. Local XML documentation produces `INVALID_LOCAL_XML_DOCUMENTATION`;
missing or empty documentation produces `XML_DOCUMENTATION`. This local-function
exception does not relax the XML requirement for ordinary members or accessors.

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

Project references bind to captured current source compilations, with exact
project/framework ownership on cross-project method and type edges. The evaluator
supports exact framework matches, explicit `TargetFramework` overrides, and a
Windows/platform target referencing the same .NET runtime version's portable
framework. Direct assembly aliases and `ReferenceOutputAssembly=false` retain
their evaluated meaning. Ordinary source references are transitive unless
`DisableTransitiveProjectReferences` is true. Unsupported framework negotiation,
configuration/output/asset overrides, non-global transitive aliases, unavailable
projects, cycles and duplicate assembly names remain explicit unresolved edges.
The tool never substitutes a project DLL from `bin` or `obj` for current source.
Framework metadata comes from the executing .NET runtime, so target-specific
missing APIs remain unresolved. Restored package compile metadata is used when
available; generated support sources can contribute semantics but are excluded
from authored review coverage. Source text and raw-byte hashes are taken from
the same read for each project/framework snapshot.

Correcting a formerly unresolved semantic signature can change a method's
identity even when its source text is unchanged. Review merging retains the old
identity and evidence as `removed`; the corrected identity starts `unreviewed`
until its assumptions and current dependency costs are reviewed. It does not
transfer approval merely because source hashes match.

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

Operator call extraction uses the same authored callable boundaries and exact
source/external symbol ownership as ordinary calls. It records Roslyn-supplied
unary, binary, conversion, increment/decrement and compound-assignment methods,
including implicit and compound input/output conversions, checked overloads and
lifted nullable operators. Anonymous functions stay with their authored owner;
local functions remain separate, and `nameof` operands create no runtime calls.
Built-in operations do not acquire invented method targets. Constrained static
abstract interface operators retain their declared runtime-dependent target.
Dynamic or unresolved operator semantics are explicit unresolved edges.

The public binary operation model supplies the `&`/`|` method for user-defined
`&&`/`||`, but does not expose its additional implicit `false`/`true` method. The
graph records the known method and a separate unresolved truth-target edge; it
does not infer a target by name. Direct condition truth methods exposed as unary
operations are recorded normally. This is an operator-specific extension, not an
inventory of every compiler-generated call, property access, disposal or runtime
implementation. The [operator qualification](../../docs/devtools-operator-call-test-diagnostics-20261019.md)
records 56 passing cases across 28 methods for the original runtime and test
source. The later [test-only qualification](../../docs/foundation-source-qualification-20261020.md)
passes both cases in the changed method with no finding in that test file,
retaining the protected runtime. These are separate recorded phases, not a new
whole-suite result. Repository-wide graph regeneration and quality remain open;
the September baseline counts retain their original source and limitations.

Layering policy declares an ordered source layering. `dependencies check` cannot
express one - it validates central NuGet versions - so `layering` is a separate
command reading the same inventory and graph substrate:

```json
{
  "schemaVersion": 1,
  "scope": ["src/Application/Core/Formats/**"],
  "requireEveryScopedFileClassified": false,
  "layers": [
    { "name": "media-category", "paths": ["src/Application/Core/Formats/Audio/"] },
    { "name": "format", "paths": ["src/Application/Core/Formats/Nif/", "src/Application/Core/Formats/Dds/"] },
    { "name": "game-adapter", "paths": ["src/Application/Core/Formats/Daggerfall/"], "isolatePeers": true }
  ],
  "allowances": [
    { "from": "src/Application/Core/Formats/Audio/**", "to": "src/Application/Core/Formats/Nif/**", "reason": "Recorded crossing pending the M2.3 move." }
  ]
}
```

Layers are ordered most general first, so a game adapter may depend on a format
and a format on a media category, never the reverse. A pattern uses `*` inside
one segment, `**` across segments, and a trailing `/` for a directory and
everything beneath it; the pattern naming the most leading segments literally
claims a file, so a nested layer needs no exclusion written into its parent.
`isolatePeers` additionally rejects one pattern of a layer depending on another
pattern of the same layer, which is how sibling game adapters stay separate.

Only resolved first-party `call` and `type-signature` dependencies are judged.
Reflection, dynamic dispatch, string-named types and container wiring are
invisible to this rule, and the report says so: it carries the limitation list, a
census of every edge set aside and why, the layer each scoped file was assigned,
and the files no layer claimed. An `allowance` suppresses one crossing but
requires a reason and is reported with the number of dependencies it covered, so
a zero means it is dead and a rising number means it is widening. A type
declared across several files is judged once per declaring file, and each of those
file pairs is reported separately, so an allowance must name every half of a
partial type it means to permit. A clean result
means no resolved first-party dependency crosses the layering; it is not a claim
that the layering holds at runtime.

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

Exit codes are `0` for success, `1` for failed review/layering/dependency checks, and `2`
for invalid configuration or incomplete source analysis. An inventory can complete
successfully while containing documentation/partial findings and unreviewed
methods; those artifacts are work queues, not statements of completed cleanup.
