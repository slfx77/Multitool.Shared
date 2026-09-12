# Phase 4 gate 1 — gitlink advance (M3.x)

This page retains the earlier pin-only measurement. The
[completion record](completion-program-2026-09-12.md) now tracks full-source
application checkpoints. A subsequent NMT compatibility repair passes an ordinary
Release solution build and 53 focused tests with two existing skips; the worldzone
regression test is unchanged. Its retained Windows and portable outputs each use
one project-built patched Release SharpGLTF assembly with matching PDB and six
notices. This does not replace the historical full-suite result or provide a new
publish/full-suite pass.

Each application cutover takes **two separate gates**: *gitlink advance*, followed by *reference
expansion*. Advancing a pin leaves application project-reference declarations unchanged, but can
change the shared implementation and its transitive dependencies. This page records gate 1 only.

The gate's stated criterion is *identical build, publish, suite and warning counts* before and after
the submodule pin moves to the foundation pin **`276b1643`**. Three of the four applications have
been measured. Their pin checkpoints and incomplete acceptance evidence are distinguished below.

| App | Milestone | Raw build warnings | Suite | Pin checkpoint |
| --- | --- | --- | --- | --- |
| AweMultitool | M3.1 | 38 → **38** | 577 total, 388 passed / 189 skipped / 0 failed, identical | **Committed** `24f5348`; full gate unverified |
| OregonTrailViewer | M3.4 | 34 → **34** | 186 passed / 0 failed, identical | **Committed** `c0a10ee`; full gate unverified |
| NeversoftMultitool | M3.2 | 685 → **702** | 8,923 total, 7,246 passed / 1,676 skipped / 1 failed, identical | Measured; **uncommitted**, full gate unverified |
| BethesdaMultitool | M3.6 | — | — | Not started |

Both committed gitlinks sit on a `migration/foundation-pin` branch whose parent is the recorded
baseline, so no application's `main` moved. BethesdaMultitool's `main` remains at `c94ac2f1`.

## Missing acceptance evidence

The criterion names four counts. **Build, suite and warnings were measured; publish was not.** No
publish was run for any application at either pin. AWT's and OTV's commits preserve pin checkpoints;
they do not establish the full gate or completion of their application migrations.

## NeversoftMultitool diagnostic reconciliation

NMT's suite totals are identical, including the single known failure
(`Ps2SceneCommandTests.ExecuteWorldzone_RecognizedPakWithNoExportableMesh_ReturnsFailureWithoutOutput`,
the worldzone output-directory defect recorded as an owner decision in Phase 1). Both suite logs
report failure; unchanged results do not mean a passing suite. Both builds report zero errors.

Reanalysis on 2026-09-12 corrects the previously recorded **248 distinct NMT warnings**. Every
diagnostic line was parsed using exact `file(line,column)` plus warning code, with message equality
checked separately. The correct attribution is:

| Origin | Before | After | Added | Removed |
| --- | ---: | ---: | ---: | ---: |
| NMT application source | 164 | 164 | **0** | **0** |
| NMT tests | 357 | 357 | **0** | **0** |
| Shared library | 0 | 0 | 0 | 0 |
| `third_party/SharpGLTF` | 0 | **17** | 17 | 0 |
| **Distinct total** | **521** | **538** | **17** | **0** |

The historical **685 → 702 raw build summaries remain correct**: application diagnostics appear in
two target-framework evaluations (328), with 357 test diagnostics and then 17 imported diagnostics.
The logs repeat these in their summaries, yielding 1,370 and 1,404 parsed diagnostic lines. No
existing diagnostic identity or message changed. Omitting columns would instead give 516 → 533;
neither definition reproduces 248.

The 17 added diagnostics span five SharpGLTF files whose bytes match `UPSTREAM.json` at upstream
commit `5153478a209ca2e276d8092f7166ff9d7ae4974f`. They concern XML documentation and unassigned
`Ktx2Header` fields; none is in the two locally patched files. Under the approved program's policy
allowing narrowly documented exceptions, **these exact 17 visible upstream diagnostics are accepted
as an imported-warning exception for this pin**. This does not suppress them, make the counts
identical, waive future diagnostic changes, or complete the gate.

The prior claim of no behavior change was too strong. `Slfx77.Multitool.Media` changes its
`SharpGLTF.Core` dependency from the public package to the source project containing the documented
skin-validator patch. The retained after-build log also compiles that project into `bin/Debug`
while Media, NMT and its tests use Release. Configuration consistency and the deployed dependency
identity must be verified alongside the missing publish checks.

At that handoff, the NMT branch remained at `83b7ec3d`: its index recorded the old `cd274212` gitlink and its
clean submodule worktree is at `276b1643`. The parent commit has neither `.gitmodules` nor the
gitlink; the tested application integration is still working-tree state. Existing staged changes
also include four unrelated SampleGenerator deletions. A future pin-only checkpoint must preserve
that index and commit only `.gitmodules` and `shared/Multitool.Shared`; a blind ordinary commit would
include unrelated work. It would not commit the tested application implementation.

## Method

Before and after logs remain under `TestOutput/pending-phase41/` (`*-build-before.log`,
`*-build-after.log`, `*-test-before.log`, `*-test-after.log`). The original NMT `nmt-fp-*.txt` files
are empty and `nmt-warnset-*.txt` contain message fragments, so they do not substantiate the formerly
stated location-based comparison.

The reproducible [comparison script](../TestOutput/handoff-reconciliation-20260912/nmt/compare_gate1.py)
completed with exit 0. Its [receipt](../TestOutput/handoff-reconciliation-20260912/nmt/review-receipt.json)
binds all four actual log hashes, complete diagnostic sets, the 17-item delta and the five upstream
source hashes; [execution evidence](../TestOutput/handoff-reconciliation-20260912/nmt/execution-v1.json)
records the review invocation. The receipt SHA-256 is
`baa3e3622176355836dda9b1e33f7cdb72922ee1c01c7970105339594be46459`.
This reanalysis ran no build, suite, publish or GUI and does not supply missing build-time source or
deployed-binary identity evidence. These local artifacts supplement this tracked summary.
