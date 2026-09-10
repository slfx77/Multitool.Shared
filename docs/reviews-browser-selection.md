# Fixed-catalog selection complexity review

All 32 authored callables in four files are reviewed: AssetCheckSelection.cs (13), AssetCheckChange.cs (1), AssetChecksChangedEventArgs.cs (1), and AssetCheckSelectionTests.cs (17). This includes primary/explicit constructors and every private helper. No local functions or explicit accessor bodies exist in these files. Anonymous functions and LINQ work belong to their enclosing callable.

The source is an isolated quality follow-up to SharedBrowserSelection 3c6615d1d4306845c7b2409135464401e1f5f3fb. The ledger reviews/browser-selection.json binds exact final analyzer fingerprints. Evidence is in TestOutput/pending-browser-selection/reviews-v1/final in the parent workspace; the original pre-documentation inventory is preserved. The test edit adds 23 XML comment lines for 17 callables. test-documentation-equivalence.json proves every non-XML source line unchanged against the previously tested file, keeping raw hashes separate. Prior 173 passes and one existing Windows symlink-privilege skip remain historical execution evidence; no new run or PE identity is asserted for comments.

## Evaluated scope

The accepted analyzer DLL SHA256 is FA04BD3585A5FBBCAFBE779F1CFAA99FF42BB6525A3F1F2763F4A98CB96D1B81. A public locked restore and source-only MSBuild evaluation ran under Global\DotnetSharedCompilerBuild. Core, Media and Core.Tests provide the actual source graph. SharpGLTF.Core is an explicitly imported semantic source project, not a public-package substitution or authored-body root. The full inventory has 391 authored callables; only these 32 receive new complexity reviews. The other 359 are dependency context.

Scoped edges are 218 resolved static calls, 2 delegate runtime-dispatch calls and 1 declared-target runtime-dispatch call. Three unrelated generated-JSON/reflection edges remain unresolved outside scope. Imported hashes and actual evaluated project/lock/assets metadata are retained. No corpus/private-source roots or prebuilt application DLL fallbacks are used. Static resolution does not establish all runtime callback targets or complete framework compilation. The final 32-callable scope has no XML documentation findings.

## Cost definitions

N counts attached nodes, R roots and D maximum active depth. P sums identity/source-ID characters visited at attachment. Opaque identities do not define hierarchy. K counts every supplied command, including repeats; U counts distinct command handles. S is the union of affected subtrees. A counts unique nonempty containers/ancestors requiring final aggregation, including containers inside S. V counts transiently modified entries in the before map, V<=S+A. C counts final changed entries, C<=V. M is selected eligible output size.

E_t/E_s account for arbitrary input/child enumeration and selectors beyond ordinary item traversal. H_t/H_s account for source getters and custom comparer work. F_t/F_s account for all invoked Changed handlers and retained output. Runtime dispatch is not assumed constant. Expected hash costs require ordinary buckets; reference identity avoids application Equals/GetHashCode callbacks but does not guarantee absence of collisions. Source comparer/string work scales with characters or its own implementation. Runtime allocation/GC, scheduling and lock waits are separate from logical CPU bounds.

Attachment costs expected O(N+P)+E_t+H_t, O(N) owned topology/index and O(N) peak temporary storage plus callback scratch. Reverse buffers roots, children arrays are materialized once, and wide pending traversal storage can be O(N), not merely O(D). No source lease is owned.

Batch_t(K,U,S,A,C), abbreviated B in test rows, is expected O(K+U log(U+1)+S+A log(A+1)+V+C log(C+1)+1), plus E_t/F_t. Batch_s is O(U+V+A+C+D+1), plus callback scratch. Apply validates input, retains the latest command per handle, sorts disjoint interval starts, sweeps each affected node and aggregates each ancestor once bottom-up. Filtering transient state changes still visits V; sorting/materializing the final event costs O(C log(C+1)) time/O(C) output. A net no-op can require substantial work. Clear uses K=U=R,S=N; even a one-leaf SetChecked may sort a long ancestor chain.

Attach_t(N,P)=O(N+P+1) and Attach_s(N)=O(N+1) for the canonical test keys and fixed selectors. These include AssetReference/path validation and child enumeration. General noncanonical paths may add O(P) normalization storage. Test rows use conservative upper bounds for C/V where convenient. Successful assertions/sequence comparisons and known in-memory fixture cleanup are included; xUnit failure formatting is external.

Capture scans N entries and allocates O(M) references plus read-only wrapper, without copying identity strings or payloads. Event-argument construction only retains an already materialized list; its allocation/sort is charged to Apply. No source I/O or export job is hidden in these operations.

## Generated-member accounting

There are 19 auto-property accessor slots across 14 source properties. They have no authored bodies and the analyzer omits them from its body inventory; coverage.json records each declaration/file fingerprint separately. Generated loads/stores take O(1) logical work/storage. Initializer work is charged to constructors: test Node.Children copies c references in O(c), while controller Entry stores fixed scalar/reference values.

The two positional record structs synthesize properties/accessors, equality/hash/operators, Deconstruct and ToString/PrintMembers. Their authored constructors are reviewed; the other generated members receive no invented authored IDs or blanket O(1) claim. TNode equality/hash/formatting may execute application code. The implicit test-container constructor and field-like event add/remove methods are also separate generated behavior. Subscription/removal costs depend on invocation-list size; invocation is charged through F_t/F_s.

## Deep/wide case and limits

D=10000 wrappers and W=2000 wide leaves give N=D+W+2=12002. The test includes all Node/List allocations, decimal key strings, wide arrays, root child copy, attachment and three operations. The wide batch sorts W commands/changes, the single deep leaf sorts D+1 ancestors, and clear scans N and sorts final changes. Expected full-test work is O(N log(N+1)+P), with O(N+P) fixture/work upper bound and no recursive O(D) call stack. The children-callback counter proves no post-attachment topology enumeration, not linear total work.

Remaining cases exercise ordering/exclusions, nullable and unsupported children, hidden selection, exact source openings, immutable captures and leases, invalid-input atomicity and coherent notifications/reentry. No native controls, real exports, image decoders or GPU are executed by these tests. AWT native adoption is separate evidence; future BMT/OTV recursive adoption is not certified here.

Changes to the four files require new fingerprints. Changes to BrowserSnapshot/BrowserSession, AssetReference/AssetPath, TestAssetSource, callback/comparer contracts or evaluated runtime/package dependencies require reconsidering transitive assumptions even if an individual body hash stays unchanged. This is scoped review coverage, not a repository-wide quality claim.
