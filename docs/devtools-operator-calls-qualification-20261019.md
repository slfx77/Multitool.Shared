# DevTools operator-call qualification — October 19, 2026

The operator-call implementation in `0d5268bf81cd700e5da1a80908ee587fe7efb513` passed its focused build and test batch at canonical Shared `21ba4542eaf900f359478858c17ea5a61d17a210`. This is selected implementation evidence, with diagnostic cleanup and wider rollout still open.

| Check | Actual result |
|---|---|
| Release `net10.0` test-project build | Full analyzers, isolated compiler, one node, committed locked inputs, no restore; 19 warnings, 0 errors; build elapsed 12.03 seconds |
| Selected portable regressions | 56 passed, 0 failed, 0 skipped, across 28 methods; CTRF test interval 1 minute 47.853 seconds |
| Operator cases | 35 cases / 15 methods |
| Language cases | 13 cases / 6 methods |
| General analysis cases | 5 cases / 5 methods |
| Source assembly identity cases | 3 cases / 2 methods |
| Source correspondence | 3 PE/PDB pairs, 7 unique selected authored documents, 9 source occurrences; 4 executed DLL/PDB hashes and 2 runtime deployment comparisons |
| Owned runner | PID 30008 exited 0, no timeout, process absent and lease released |

The cases exercise actual declared targets for user-defined, checked, lifted and implicit operators; compound-assignment conversions; built-in and `nameof` exclusion; unresolved/dynamic sites; callable ownership; and source/external identity. For conditional `&&`/`||`, the public Roslyn operation exposes `&`/`|` but not the implicit truth call. The extractor records that limit explicitly instead of inventing a method.

One new test diagnostic, **CA1861** at the tested `OperatorCallTests.cs:283`, remains open in this evidence. The test-only successor under preparation has not been built or executed. Its current source does not inherit this pass. The 19-warning build also retains existing diagnostic debt; this report does not claim analyzer clearance.

The [machine-readable receipt](validation/devtools-operator-calls-20261019.json) gives exact source and evidence hashes. Its authority is the sealed batch in `TestOutput/devtools-operator-calls-20261019`, including the accepted correspondence receipt and case-level report, with terminal ownership recorded in `TestOutput/foundation-batch-20261019-terminal.json`. Execution finished at 04:03:50 UTC on October 20 (23:03:50 CDT on October 19); the shared build window was returned at 23:05 CDT.

No new repository inventory or complete graph was generated. This pass does not qualify every DevTools test, all authored callables, consumer adoption, native/GUI behavior, performance, other platforms or publication. The ten deferred Core fixture cases remain unbuilt and unexecuted.
