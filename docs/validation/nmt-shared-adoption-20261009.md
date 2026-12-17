# Neversoft Shared pin adoption

October 9, 2026. Neversoft checkpoint `014df3679088b118e7dee8b5a217bd7ce03edd2c`
records Shared `087390b95dcffdf6a6749e1780a4e48d6db4c88c`, replacing `09f6610c`.
This is current consumer compatibility evidence, not complete Neversoft migration
or release qualification. [Machine receipt](nmt-shared-adoption-20261009.json).

The pin carries integrated world-layer lowering, authored static visibility and
native thumbnail revision 8. Layer-free NMT documents retain their existing
composition. The cache revision prevents old pixels from surviving the previously
integrated depth/visibility changes; it does not delete cache entries or change
the budget. Its 41 existing identity tests pass after a Full portable native-policy
build with 483 warnings and no errors. Code review found no new ownership,
threading, dependency or API issue in the one-file revision change.

## Consumer checks

| Check | Result |
| --- | --- |
| Full portable test-project build | 1,364 warnings, 0 errors; 245.732 seconds |
| Full x64 Windows application build | 988 warnings, 0 errors; 271.032 seconds |
| Existing focused native model/placement/thumbnail tests | 95 passed, 0 failed |
| Actual GUI checks | 6 passed, 0 failed on final attempt |
| Normal shutdown | Exit 0, empty stderr; six unchanged original inputs released |

There are no findings on added or changed production lines. Windows reports four
distinct existing findings in changed files; the portable build reports none in
those files. These results do not clear repository-wide analyzer or dependency
debt. No production project, package, lock or schema change was required.

The GUI checks present the original controller in Models with Orbit, preserve its
source/selection/camera across navigation, present the original Earth prop through
Maps with Fly, refresh and re-admit the original source, and restore the original
persistent browser modes. Both captures were visually inspected:

- [Models: controller and Orbit](../../../NeversoftMultitool/TestOutput/shared-adoption-20261009/models-controller.png)
- [Maps: Earth and Fly](../../../NeversoftMultitool/TestOutput/shared-adoption-20261009/maps-earth.png)

Two earlier harness failures are retained. Camera popup/layout transitions briefly
exposed zero or multiple automation peers. The final harness waits for one settled
native identity; no application code or rebuilt payload changed between attempts.
Both earlier launches also closed normally and released their unchanged inputs.

## Boundaries and retention

This validates the exact clean Shared pin in the existing dirty Neversoft checkout.
The receipt hashes eleven selected source files, five actual built payloads and
six original fixture files. Inherited source changes and four original staged
deletions are preserved. Clean recursive builds and complete source reconciliation
remain separate gates.

Controller and Earth are frontend props. Maps still uses coarse placed-DDM
eligibility; these checks establish placed-scene routing, not semantic levels or
game-world fidelity. Picking, source navigation, direct generation telemetry,
engine comparison, advanced animation/export fidelity and platform publishes
remain unqualified by this receipt. Archive live-language acceptance and broader
M1-M6/TB1-TB6 obligations remain open.

No corpus or payload was copied and no export was generated. Three completed logs
totaling 2,018,733 bytes were losslessly compressed to 92,544 bytes, independently
decoded and hash-checked, then individually removed. Local evidence/helpers are
about 0.59 MiB; exact size and hashes are in the receipt. The owned GUI/build/test
jobs ended and the checkout-specific compiler pipe was absent after coordinated
shutdown. No public push, release, sibling pin change or R6 freeze occurred.
