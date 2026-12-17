# Neversoft native placed-DDM Levels

October 8, 2026. NMT runtime `17030f26c1e3b638143d1aa0686369df30d550bc`
retains Shared `1129b70e4d9da79c0a468e4a4625141642508093`. Canonical checkouts
were used; no Shared runtime, peer application, or pin changed in this component.

## Implementation and integration

Levels mounts Shared's `NativeWorldScenePresenter`, camera settings and inspection
controls in its existing layout. The application keeps one preview scheduler and
source owner, original browser/export checks, 2D presentation and contextual tools.
It does not add a second catalog or export shell.

`DdmWorldDocumentSource` adapts admitted static placed documents directly, retaining
original geometry, placement matrices, scene/node identities and material/image
objects. Units stay explicitly unknown. Exact entry identity and source generation
authorize navigation. Unsupported effects and ranked passes retain compatibility
rendering; no geometry or metadata is removed to force native admission.

Source leases cover preparation, native presentation, fallback, capture and
retirement. Failed input releases remain reachable for retry. This does not establish
retryable renderer/device cleanup: the existing Shared failure boundary stays
fail-closed. Selected PNG export obtains the retained compatibility payload lazily.

## Verification

| Check | Result and boundary |
| --- | --- |
| Final Windows build | Full analyzer profile, locked/no-restore Release:344 warnings,0 errors,2:53.33. Existing diagnostic debt remains; no finding in the component files. |
| Final portable test-project build | Full profile, locked/no-restore Release, incremental:314 warnings,0 errors,1:54.96. This count does not replace the earlier complete graph's942 warnings. |
| Focused portable tests |60 passed,0 failed;1 explicit existing corpus case unrun. Includes20 new transform, duplicate-identity, source authority, lease, composition/picking and strict-admission cases. |
| Original fixtures | THPS2X Xbox frontend Earth:540 triangles, one node/mesh/material/texture, admitted with original DDM/PSX/DDX. Four boombox/controller candidates refused ranked-pass metadata without transferring ownership. Original inputs were not copied or edited. |
| Actual GUI | Six checks pass: original Maps row, native viewport, shared Frame command, Settings round trip with collapsed panel, retained search/export check, controller compatibility fallback. Screenshots inspected. |
| Shutdown | Normal close requested; process exit observed and stderr empty. The process API did not provide an exit code; no exit-zero claim. |

The [machine receipt](nmt-native-placed-ddm-20261008.json) records13 source hashes,
three final payload hashes, builds and evidence paths. Original-fixture admission
receipts identify their earlier portable payload separately. They are not relabeled
as final GUI evidence.

Review repaired the left-panel reference, native-aware PNG enablement, canceled
preparation ownership, deferred failure authority and camera readiness. The initial
Windows attempt failed a mixed camera-state expression and cascading XAML compilation;
the expression was repaired. Nine introduced test warnings and runtime analyzer
findings were fixed. Admission routing uses parsed `DdmPlacedLevel`, not the scanner's
display label `DDM (placed)`.

Automation setup initially used a wrong navigation selector; interrupting that
launcher also closed its child. The subsequent app instance supplied the results.
The first batch misinterpreted a zero-match search as an error; the corrected batch
retained the same assertions and passed. A final optional Earth reselection raced
search refresh and did not select a row; its screenshot is labeled controller,
not native Earth. These failures are retained in the evidence folder.

## Actual renders and open work

![Native Earth in Neversoft Maps](../../TestOutput/world-viewer-20261008/nmt-native-earth.png)

![Controller retained in the compatibility viewer](../../TestOutput/world-viewer-20261008/nmt-level-controller-wide.png)

Windows refused foreground pointer input even after normal activation attempts.
Actual click-to-inspect/source reveal, drag suppression, loaded replacement and PNG
export remain open. UIA and portable checks do not substitute for them. Broader
theme/DPI/localization, map/scene/capture fidelity, animation, large-world performance,
platform publishes and release qualification remain separate gates. This pilot does
not complete NMT or reduce the six milestones and TB1-TB6.
