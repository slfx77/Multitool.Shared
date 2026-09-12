# Phase 4 gate 1 — gitlink advance (M3.x)

Each application cutover takes **two separate gates**: *gitlink advance*, which changes no project
reference and no behaviour, and then *reference expansion*. This page records gate 1 only.

The gate's stated criterion is *identical build, publish, suite and warning counts* before and after
the submodule pin moves to the foundation pin **`276b1643`**. Three of the four applications have
been measured; one of the three does not meet that criterion literally, and the deviation is
recorded here rather than absorbed.

| App | Milestone | Build warnings | Suite | Gate 1 |
| --- | --- | --- | --- | --- |
| AweMultitool | M3.1 | 38 → **38** | 577 total, 388 passed / 189 skipped / 0 failed, identical | **Committed** `24f5348` |
| OregonTrailViewer | M3.4 | 34 → **34** | 186 passed / 0 failed, identical | **Committed** `c0a10ee` |
| NeversoftMultitool | M3.2 | 685 → **702** | 8,923 total, 7,246 / 1,676 skipped / 1 failed, identical | Measured; **commit withheld** |
| BethesdaMultitool | M3.6 | — | — | Not started |

Both committed gitlinks sit on a `migration/foundation-pin` branch whose parent is the recorded
baseline, so no application's `main` moved. BethesdaMultitool's `main` remains at `c94ac2f1`.

## What "publish" means here, and what was not measured

The criterion names four counts. **Build, suite and warnings were measured; publish was not.** No
publish was run for any application at either pin, so this page claims three of the four and says so
rather than implying a fourth.

## NeversoftMultitool: the one deviation, fully attributed

NMT's suite is identical in every field, including the single known failure
(`Ps2SceneCommandTests.ExecuteWorldzone_RecognizedPakWithNoExportableMesh_ReturnsFailureWithoutOutput`,
the worldzone output-directory defect recorded as an owner decision in Phase 1). Its **warning count
is not identical**: 685 → 702.

Attributing every warning by the project that emitted it:

| Origin | Before | After | Added | Removed |
| --- | ---: | ---: | ---: | ---: |
| NMT's own source | 248 | 248 | **0** | **0** |
| Shared library | 0 | 0 | 0 | 0 |
| `third_party/SharpGLTF` | 0 | **17** | 17 | 0 |

Nothing was removed and NMT's own code is unchanged in warning terms. Every new warning comes from
the vendored SharpGLTF sources — `Ktx2Header` fields never assigned, a malformed `cref` in
`gltf.MaterialParameter.cs`, an undocumented parameter on `DangerousCreatePointerChannel` — which
enter NMT's build graph for the **first time** at this pin, pulled in transitively through
`Slfx77.Multitool.Media`. They are the same 17 that AweMultitool has always carried, which is why
AWT's count did not move.

So the gate's *substance* holds — no behaviour change, no first-party change — while its *wording*
does not. **The commit is deliberately withheld** pending an owner decision on whether a
third-party-only warning delta satisfies "identical warning counts", because relaxing a gate is not
a call this program's measurements can make for themselves. The measurement stands either way, and
the branch and submodule are already positioned.

## Method

Before and after logs are under `TestOutput/pending-phase41/` (`*-build-before.log`,
`*-build-after.log`, `*-test-before.log`, `*-test-after.log`). Warning sets are compared as
**distinct** `file(line): code` entries rather than raw counts, because MSBuild reports the same
warning once per target-framework evaluation and a raw count therefore moves when the evaluation
count moves, with nothing about the code having changed.

The comparison script is `tools/scripts/` adjacent scratch work rather than a tracked tool; the logs
it read are the durable artefact.
