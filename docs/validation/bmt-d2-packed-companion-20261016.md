# BMT D-2 packed-companion omission — October 16, 2026

Shared source `b59338b3aeba6fe87f5633ef9e6c03834594bb17`, frozen base
`35a03e4b2a8647b9a5eae58682a68e011046a1a6`. [Receipt](bmt-d2-packed-companion-20261016.json).

A missing packed scalar companion now produces binding/layer Dropped rows instead of refusing the material.
If the normal carrier is missing, the scalar binding is omitted and its source identity is reported. An image
used by another retained binding still survives: the new actual-GLB regression checks that its base-color image
and exact PNG bytes remain present. The report describes the omitted binding without falsely claiming the
image is globally absent. No public API or Blender writer changed.

The preserved October 14 D-2 candidate was independently reviewed and corrected in a separate package before
application. All five canonical preimages and candidate hashes matched. Foundation acknowledged exact-file
ownership and isolated successor qualification. The original candidate and S0b/D1 worktrees remain unchanged.

Full-analyzer Release x64 build through the coordinator passed with 710 warnings, zero errors, zero analyzer
crashes/locked-copy warnings and no added-line diagnostics. Existing warnings on unchanged lines remain.
All five changed sources match their exact PDB documents; both PE/PDB identities, obj/bin outputs and test
deployment of the Media/Core producers match.

| Class | Executed / succeeded / skipped / failed |
| --- | --- |
| ModelGltfUnresolvedImageTests | 5 / 5 / 0 / 0 |
| ModelGlbCoordinatedLoweringTests | 5 / 5 / 0 / 0 |
| ModelGltfNormalCompanionTests | 10 / 10 / 0 / 0 |
| ModelGltfMaterialTests | 24 / 24 / 0 / 0 |

All accepted process exits are zero and console/JUnit totals agree. Normal admission, one runner thread and
memory/time watchdogs were used. The initial material-class filter mistakenly included `.Models`; it matched
zero cases and failed with process exit 8. Its receipt is preserved, and the corrected invocation ran all 24
cases. No passing cohort was repeated to repair that harness mistake.

Full evidence: `C:/dev/Multitool/BethesdaMultitool/TestOutput/codex-d2-integration-20261016/`.
BMT pin adoption and its independent reader/oracle/consumer checks are separate pending gates. The existing
scalar companion's derived-image preservation route after losing its normal carrier remains owed. This bounded
receipt does not establish native rendering, saved Blender readback, visual, full-suite or platform acceptance.
