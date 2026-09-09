# Selection performance and path correctness

Shared Core `.7` avoids splitting canonical asset paths and uses dictionary span
lookup to avoid allocating successively shorter parent strings. Callers with
string-only comparers retain a compatible fallback.

The same pass fixes two independently reproduced defects. Dot removal can expose
a drive prefix (`./C:/outside`), so normalization now rejects that result.
Linguistic comparers can equate different-length folder spellings, or a soft
hyphen with the empty root. Subtree replacement now examines actual ancestor
boundaries and clears exclusions under those equivalent names.

## Measured workload

The [maintained harness](../tools/benchmarks/Selection/README.md) processes 50,000
canonical paths, with 10,000 duplicate references in its aggregation case. Both
runs use .NET 10.0.12 on Windows build 26200 with tiered compilation disabled,
three warmups and seven retained measured samples. Baseline source is commit
`3fb3f72`; the identical harness measures the final path-correctness implementation.

| Case | Baseline median | Final median | Baseline allocation | Final allocation |
| --- | ---: | ---: | ---: | ---: |
| Normalize canonical paths | 19.724 ms | 2.848 ms | 30,400,000 B | 0 B |
| Check selected folder | 33.835 ms | 16.215 ms | 59,600,000 B | 0 B |
| Check exclusions | 34.014 ms | 17.099 ms | 59,399,456 B | 0 B |
| Resolve overlap | 138.135 ms | 104.175 ms | 74,159,560 B | 2,880,648 B |

All independent count/content/order checks pass. The [raw measurements and source
hashes](benchmarks/selection-20260909.json) retain every sample and both Core DLL
hashes. The optimization-only preliminary run preceded the path correctness fixes;
the table uses the final rerun. Version/build-path metadata can change a DLL hash
without changing its method bodies.

These are single-machine measurements of calling-thread managed allocation and
elapsed work. They exclude setup, final JSON serialization, filesystem/archive
I/O, thumbnails and GUI response. Ordinary elapsed-time variation remains visible
in the raw samples. Repeated prefix hashing still has quadratic worst-case
character cost for deep paths; the change removes allocation rather than that
time bound. Custom comparers retain their own costs.

## Acceptance

Windows Core: 74 passed and one explicit symlink-privilege skip. Linux Core: all
75 passed. Linux Media's eight and DevTools' five tests also pass. Builds and
the four immutable `.7` package builds have zero warnings/errors. An empty-cache
Linux consumer restored exact Core/Media `.7` packages with no project references,
passed 14 checks, and retained its committed lock file byte for byte.

Regression cases cover path roots/traversal/nulls, dot removal, slash conventions,
case-sensitive identities, overlapping selections, exclusions, arbitrary
string-only comparers, different-length linguistic ancestors and equivalent root
names. Nine workspace integration tests also pass, including deferring an
unaccepted increment without changing its original files or integration hashes.

The package checkpoint has 272 authored managed callables across nine evaluated
projects. Six review ledgers match 122 current source fingerprints; 150 remain
unreviewed. Three changed asset methods were re-reviewed, and `SetSelected`'s
transitive cost was corrected for linguistic ancestor scans. The new benchmark,
comparer fixture and path/selection tests have 16 individual reviews in
`reviews/selection-performance.json`. Scoped review checks pass; the full check
intentionally fails for the remaining 150 reviews.

The checkpoint inventory SHA-256 is
`1404950dc7229a24388b5017c24168f6ec853a59b9c19a574454c239b5513cec`.
Its graph contains 1,453 nodes and 3,275 static edges with four parseable SVG
projections. Dynamic/reflection dispatch and unresolved semantic edges retain
their explicit limitations. Local evidence is under
`TestOutput/devtools-pack-v7`, `selection-reviews`, `selection-correctness-*`,
`shared-selection-pack-v7.log`, and the two Linux acceptance directories documented
in [Linux validation](linux-validation.md). Later model work is a separate increment.
