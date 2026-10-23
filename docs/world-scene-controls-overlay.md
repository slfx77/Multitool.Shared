# World scene controls overlay

The native world presenter now uses the existing shared bottom controls-help strip over its existing `NativeSceneView`. This closes the source composition gap on the BMT Maps route: the separate Notes box had been removed, but the actual world presenter still hosted a bare viewport without the shared help strip.

The world path supplies its current camera mode, authored-camera state and selectable placement capability. Orbit, Fly and Walk prompts advertise only those capabilities; inspection text is absent when no selectable placement domain is available. The ordinary model preview keeps its existing free/authored prompt keys through the same selector. A native-only stage creates no unused map control.

The existing camera, display and layer settings remain. The shared Overlays menu can hide the help; its unavailable statistics command is collapsed. Structured notes remain in the existing Notes/log/status path. The stage does not add a notes box, renderer, frame query, draw-count estimate or source lease. Source/pane readiness hides the strip while clearing, replacing, cancelling or faulting. Camera observation and localization use the existing retirement path.

## Qualification on 2026-10-23

Four canonical Release/Full builds passed with source/PE/PDB bindings and normal deployment checks: Core 187, Core.Tests 324, native-policy tests 57 and renderer 108 warnings; each had zero errors, affected-file findings or changed-hunk findings. These warning counts remain recorded debt. The embedded Core catalog matched its 37,740 source bytes and SHA-256. The actual bindings report physical source documents per producer; their counts are not a distinct-file total.

The final tests-only R3 ran **66 passing case executions across 18 methods**: 51 existing strip-layout/visibility cases and 15 new help-policy cases. This is one 66-case result. No older 192-case anisotropy cohort was repeated or added to this count. The current four build/PDB proofs and 50 sealed producer/deployed product files were retained; R3 rebuilt nothing.

R1's test launch used unsupported report flags and ran zero cases; its raw worker failure and safe=false remain unchanged. R2's strict UTF8 usage-log check refused before output/worker/test creation; its raw false flags also remain unchanged. A separate root-observed return receipt records disposal of that controller/readers, no worker/test/SDK launch, returned slot and removed matching HOLD. R3 checked the same sealed log as bytes, used the supported report flags and returned all phase/controller/readers/leases normally, without timeout, kill or cleanup failure.

Runtime commit `8647b296d90e1f022026b6c94dcc35140080f30f` contains exactly the six qualified source paths. The commit preserved their qualified bytes; no rebuild or consumer adoption was inferred from the commit.

## Remaining acceptance

BMT consumer adoption/build and actual BoS PS2 BAR Scene3D pixels remain open. Review the bottom strip/no-notes appearance, chevron/menu focus, theme/high contrast, text scaling, localization, picking and source replacement/retirement after adoption. No current BAR PNG, native UI, rendering-fidelity, allocation/performance, corpus, complete-program or release acceptance is claimed. Owner feedback item `sample-bmt-inspection` remains open.

The [validation receipt](validation/world-scene-controls-overlay-20261023.json) contains exact source, build, catalog, XML and owner records. The [cost review](complexity/world-scene-controls-overlay-20261023.json) records added work and unmeasured UI costs. Original receipts remain under `TestOutput/bmt-world-overlay-proposal-20261023`.
