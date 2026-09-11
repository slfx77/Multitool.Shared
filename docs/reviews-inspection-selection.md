The inspection selection scope at `ec97f1489674ed2f05d1128536fdaba8ea98a140`
has 52 individually reviewed analyzer callables across seven implementation/test
files. The other two scoped files are enums with no authored callables. A separate
source-hashed supplement reviews 21 automatic accessors across 18 properties;
the maintained analyzer intentionally omits these semicolon-only bodies. There
are no authored local functions in this scope. Test lambdas are reviewed with
their enclosing callable, consistent with the analyzer's declared boundary.

`reviews/inspection-selection.json` retains every original analyzer ID and declaration hash.
`scoped-inventory-v1.json` changes only the method selection and adds derivation
metadata; all original diagnostics, exclusions, projects and full-context graph
data remain present. The 713 other context callables have no complexity review
from this task. The separate manual accessor keys are not represented as
DevTools identities or as analyzer coverage.

The main complexity findings are:

- Constructing history capacity H allocates and initializes H reference slots.
  A changed Bind, Clear and ClearCore clear the full capacity, even when current
  history is empty. These operations cost O(H+1); same-reference Bind, Select,
  Back and query invalidation use constant local work.
- A current query materializes n admitted hits in O(n) transient storage.
  Integer HashSet uniqueness checks give expected O(n) local work and a
  conservative O(n^2) collision bound. The additional Count and indexed-provider
  costs are arbitrary external work. One captured Count bounds the number of
  reads; it does not establish provider coherence, elapsed-time bounds or
  successful allocation. Foreign/stale queries return before list/cancellation
  access. Validation and final cancellation precede publication.
- Tests use small explicit fixtures, but the history theory and Bound helper
  retain their O(H) capacity cost. The oversized-count test rejects before
  allocation/indexed reads even for Int32.MaxValue. Delegate/exception/assertion
  work is included or explicitly external; no uniform zero-allocation claim is
  made. This task did not rerun these tests.

The source-only evaluation covers Core, Media and their two test projects, with
SharpGLTF supplied as imported semantic reference context. The accepted analyzer
DLL is SHA256 `fa04bd3585a5fbbcafbe779f1cfaa99ff42bb6525a3f1f2763f4a98cb96d1b81`;
its actual PE/PDB, 32 source documents and 34 payload files are bound by
`proposal-v1.json`. Its reported informational version is preserved in the
inventory; it is not substituted for the actual binary/source provenance.
Public locked restores supplied package metadata only. No target Build or test
run occurred, and all 695 frozen checkout inputs remained unchanged.

The original inventory is complete under the maintained source policy:
765 authored callable records, five project/framework records, zero audit
issues, 1,730 graph nodes and 8,051 edges. Its ten diagnostics remain verbatim.
The 123 exclusions comprise 116 imported SharpGLTF source files, four generated
obj directories, one permitted generated partial declaration, one imported
project and its signing key. Imported bodies are not authored review coverage.
Executing .NET 10 runtime metadata supplies framework references; target-specific
missing APIs remain unresolved rather than being guessed.

`graphs-v1/` retains the maintained full JSON/text/DOT/SVG projections. Structural
readback checked graph JSON equality, all edge endpoints, projection node/edge
counts, and complete SVG identity/label titles. The projections contain
8 project nodes/10 edges, 23 package nodes/59 edges, 385 type nodes/2,804 edges,
and 1,311 call nodes/4,239 edges. These are static semantic dependencies, not
executed traces, measured hot paths or a graphical layout-quality assertion.

The scoped call neighborhood contains 316 emitted calls: 314 resolved symbols
and two delegate-runtime-dispatch edges. There are no incoming calls from the
other authored context callables at this checkpoint. A resolved symbol is not
a complete runtime dispatch set. The maintained call collector does not emit
property/indexer access or synthesized automatic-accessor call edges: the real
IReadOnlyList Count/indexer boundary in CaptureResults is therefore recorded as
two separate manual annotations in `scope-graph-v1.json`. It must not disappear
behind a claim of zero unresolved inspection calls. Delegate implementations,
virtual/interface target sets and generated bodies remain runtime boundaries.

Full-context unresolved edges also remain explicit in
`graph-validation-v1.json`: nine calls (reflection in localization/media tests
and unresolved generated JSON serialization) and one JSON-related type edge.
No provider picking, rendered visibility, camera/source integration or future
inspection-provider implementation was reviewed here.

The frozen 52-entry ledger passed the exact maintained-tool review-check with
exit 0 under Global\DotnetSharedCompilerBuild. That check validates
identity/hash/text coverage; it cannot prove the reviewer's complexity
reasoning. The 21 automatic accessors are manually reviewed outside that tool
check. The terminal receipt is `review-check-result-v1.json` in the evidence
directory below.
This review document and its companion ledger record the inspected scope;
they do not change production behavior or application dependencies.
The evidence is a bounded inspection review, not repository-wide quality
acceptance or permission for a cleanup refactor.

All local execution evidence and the preserved full graph artifacts are under
`TestOutput/pending-inspection-quality-v1/` in the parent workspace.
`acceptance-v1.json` binds the source-only run, exact review-check and proposal;
`automatic-accessor-review-v1.json` retains the expanded machine-readable manual
entries. The source-only inventory SHA256 is `03322480d9dc4cf86788ab190a39cfc5ffc9bc51157be35cac33ad030e57509d`.
The passed ledger SHA256 is `b0a0234c73fb7a2db3bf931957156a7d60d40e7a988709519e430cea3d8588dd`.

The following raw source hashes bind the nine-file scope. Declaration hashes in
the ledger include authored source trivia; raw file hashes retain original
newline bytes. Automatic-accessor hashes below cover the exact raw declaration
line, including indentation/newline, so getter and setter on the same line
intentionally share that declaration hash. They are manual keys, not invented
DevTools method identities.

| Source path | Raw SHA256 | Analyzer callables |
| --- | --- | ---: |
| `src/Slfx77.Multitool.Core/Inspection/InspectionDomain.cs` | `539c42112076e209308534bd721707146358eacceff32d8a0124b25d581cd821` | 1 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionHitKind.cs` | `8d849e3bb852915a0c685cf5c47bd6c363d0578dfc5f41942cb52b76439d58e1` | 0 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionMissBehavior.cs` | `580966613c13b66a828464903a0a753cd6a2fad2292018d7265fb9fa7865634e` | 0 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionQuery.cs` | `959212e36a04b109b2ba5f4e445bd38991fb39e56689e505275fbe3d8600d2f0` | 1 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionResult.cs` | `851b84021715e47dfc9a48f741764f76f9766a9fa3744f664adba2387257c88e` | 1 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionSelection.cs` | `7ec7ea8e020f01fa1e3318defff0005221e0586d121a5b1aaf9ed8d54b81004e` | 15 |
| `src/Slfx77.Multitool.Core/Inspection/InspectionTarget.cs` | `e1fa7289bed7fee5970c23dbcf42bfdecd192467b26b35b03fb69facd4151506` | 4 |
| `tests/Slfx77.Multitool.Core.Tests/InspectionSelectionTests.cs` | `17f21c0791970e0c7c3d6135e6b8f5ce01d92e2c72a1dee231e8a35bec9492ec` | 25 |
| `tests/Slfx77.Multitool.Core.Tests/InspectionTestList.cs` | `bde9cd9ff76344aec51cb3556643dd64cfab5a5d5a0e408c3adf525bcd81ae97` | 5 |

Automatic-accessor accounting follows. Every getter is one fixed-size
backing-field read: O(1) logical time/extra space, returning a value/reference
without copying its reachable graph. Each private setter is one reference
assignment: O(1) logical time/extra space plus runtime write-barrier cost, with
no disposal of the previous object. These operations have no authored callback;
callers still serialize access, so a getter is not a concurrent snapshot.
Containing constructors/mutators own validation and retention costs.

| Type.property.accessor | Source line | Raw declaration SHA256 | Operation |
| --- | ---: | --- | --- |
| `InspectionDomain.SourceIdentity.get` | 36 | `157a15638634d2d01d6c4371a64069815cedbc4dbe5bc784216c9ba0f07fea8b` | Backing-field read |
| `InspectionDomain.SourceGeneration.get` | 38 | `eb235d0d918f7ebfa0a65797663088ea0c9f2c77e6cddc1ed0f0f18c2f8321db` | Backing-field read |
| `InspectionDomain.CatalogIdentity.get` | 40 | `ca4662902423fc5940af4b2bef44929df173fa8c896d08a08c91b4914f850167` | Backing-field read |
| `InspectionDomain.ProviderIdentity.get` | 42 | `ceacc5ec11f4750eb035098fc8f707705ef9c87888b6c00f4d77e5e4dbfc1495` | Backing-field read |
| `InspectionDomain.GranularityIdentity.get` | 44 | `f5c65c203ddd369fb02cb6061e82934ff17f70d9c4608503c6dafcea7b82efed` | Backing-field read |
| `InspectionDomain.TargetCount.get` | 46 | `9665c8164bc8cdfd57800d90ca3b05b5684d9ff0085216a9d479ae577a88580a` | Backing-field read |
| `InspectionQuery.Domain.get` | 13 | `7b702b8ec6de8d4fae786a51ea4a5041ff55ef08bd1849aa388aed205ee8c6e4` | Backing-field read |
| `InspectionResult.Target.get` | 41 | `0faac982c7f58a6ba06f6573b08972b44787665c6efcdd2adb934646daf63452` | Backing-field read |
| `InspectionResult.Kind.get` | 43 | `f9d4fab22c24f26cf64d2b7982c67f51dbce85bf6d2dd6bd0300482722593b04` | Backing-field read |
| `InspectionResult.Distance.get` | 45 | `3eb74a868d064631d7cb723ad3f03fd91f1351e8525cb6da34a77e189361b9da` | Backing-field read |
| `InspectionResult.Position.get` | 47 | `b28c01ef596ef80bfa8f5ab252c9b2c0f67b89650a6ef7ee08f258991d38db0f` | Backing-field read |
| `InspectionResult.PrimitiveIndex.get` | 49 | `405ce650d6ed7bce03e174881d574effbcef577d9c865c2732ae27ab6cfaae01` | Backing-field read |
| `InspectionResult.TriangleIndex.get` | 51 | `cd8386d0490320fe72a634aa79ca6b84866117b0c4f537a38e3c13ba35b69cb9` | Backing-field read |
| `InspectionSelection.Domain.get` | 30 | `474041614d629558a82d05661e9032706f1040f2abc8b8b10fd2b18210a504fb` | Backing-field read |
| `InspectionSelection.Domain.set` | 30 | `474041614d629558a82d05661e9032706f1040f2abc8b8b10fd2b18210a504fb` | Private reference store |
| `InspectionSelection.SelectedTarget.get` | 32 | `602f7079c4a3a4adbf28f2a2d20a6d143c56357db64a1dcbd1c51c62b4de1a36` | Backing-field read |
| `InspectionSelection.SelectedTarget.set` | 32 | `602f7079c4a3a4adbf28f2a2d20a6d143c56357db64a1dcbd1c51c62b4de1a36` | Private reference store |
| `InspectionSelection.CurrentResult.get` | 34 | `15355b61e509d4d04097fa826edfc42f4788216c7a936820e8437e9dfa864be2` | Backing-field read |
| `InspectionSelection.CurrentResult.set` | 34 | `15355b61e509d4d04097fa826edfc42f4788216c7a936820e8437e9dfa864be2` | Private reference store |
| `InspectionTarget.Domain.get` | 25 | `7b702b8ec6de8d4fae786a51ea4a5041ff55ef08bd1849aa388aed205ee8c6e4` | Backing-field read |
| `InspectionTarget.OccurrenceIndex.get` | 27 | `2bb47247bec839725e99ce69591701eb3ac0832f558501c19822eab20627047b` | Backing-field read |

Changes to any scoped declaration require new ledger/accessor fingerprints.
Changes to called selection helpers, framework HashSet/array/cancellation
contracts, actual provider accessors, xUnit assertion behavior or analyzer
policy/metadata require reconsidering the affected transitive assumptions even
when a caller’s declaration hash is unchanged. No future provider or native
inspection behavior is certified by these source-level reviews.
