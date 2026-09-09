# Initial managed-source inventory

Generated on September 9, 2026 from the isolated application worktrees. These are
source and review-work-queue measurements, not completed method complexity reviews.

| Repository | Project/framework evaluations | Authored callable configurations | Graph nodes | Static edges | Documentation/partial findings |
| --- | ---: | ---: | ---: | ---: | ---: |
| Xbox360MemoryCarver | 18 | 55,758 | 161,426 | 513,801 | 27,469 |
| NeversoftMultitool | 7 | 32,454 | 116,272 | 337,410 | 19,296 |
| JimmyPCTool | 5 | 3,429 | 10,838 | 31,654 | 1,538 |
| OTWINRe | 5 | 952 | 2,478 | 8,552 | 587 |

Each framework receives its own callable identity. Counts therefore include the
same physical method in both portable and Windows configurations when applicable.
All four inventories completed their evaluated-source coverage without errors.
Every review remains `unreviewed`, with blank time/space claims. Source hashes and
snapshot manifest provenance are retained in the artifacts.

Artifacts live under `TestOutput/devtools-baseline/<repository>/`: inventory,
audit, review ledger, snapshot provenance, and complete project/package/type/call
graphs in JSON, text, DOT, and SVG. `summary.json` records these measurements.
Imported BMT `src/DDXConv` is explicitly excluded by
`policies/bethesda-source.json`. Generated output, vendor/native trees, filesystem
links, and corpus directories are accounted for as exclusions.

Some projects were not restored, and some restored projects had only their
portable target available. Their package graphs retain declared dependencies and
explicit resolution notes. These reports do not assert complete transitive
package resolution or complete runtime call graphs. Re-run after the relevant
locked restores for richer metadata. Type/call graphs retain unresolved and
runtime-dispatched edges instead of guessing targets.

The developer-tool test project passes five tests covering real MSBuild Compile
item evaluation, local and dynamic call edges, stale review invalidation,
atomic/exact dependency synchronization, and escaped graph output. Final test
build completed with zero warnings and errors. JSON validation confirmed unique
review IDs, 64-character source/file hashes, and no fabricated complexity claims.
