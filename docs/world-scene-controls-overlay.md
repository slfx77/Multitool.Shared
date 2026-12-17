# World scene controls overlay

The native world presenter now uses the existing shared bottom controls-help strip over its existing `NativeSceneView`. This closes the source composition gap on the BMT Maps route: the separate Notes box had been removed, but the actual world presenter still hosted a bare viewport without the shared help strip.

The world path supplies its current camera mode, authored-camera state and selectable placement capability. Orbit, Fly and Walk prompts advertise only those capabilities; inspection text is absent when no selectable placement domain is available. The ordinary model preview keeps its existing free/authored prompt keys through the same selector. A native-only stage creates no unused map control.

The existing camera, display and layer settings remain. The shared Overlays menu can hide the help; its unavailable statistics command is collapsed. Structured notes remain in the existing Notes/log/status path. The stage does not add a notes box, renderer, frame query, draw-count estimate or source lease. Source/pane readiness hides the strip while clearing, replacing, cancelling or faulting. Camera observation and localization use the existing retirement path.

## Qualification on 2026-10-23

Four canonical Release/Full builds passed with source/PE/PDB bindings and normal deployment checks: Core 187, Core.Tests 324, native-policy tests 57 and renderer 108 warnings; each had zero errors, affected-file findings or changed-hunk findings. These warning counts remain recorded debt. The embedded Core catalog matched its 37,740 source bytes and SHA-256. The actual bindings report physical source documents per producer; their counts are not a distinct-file total.

The final tests-only R3 ran **66 passing case executions across 18 methods**: 51 existing strip-layout/visibility cases and 15 new help-policy cases. This is one 66-case result. No older 192-case anisotropy cohort was repeated or added to this count. The current four build/PDB proofs and 50 sealed producer/deployed product files were retained; R3 rebuilt nothing.

R1's test launch used unsupported report flags and ran zero cases; its raw worker failure and safe=false remain unchanged. R2's strict UTF8 usage-log check refused before output/worker/test creation; its raw false flags also remain unchanged. A separate root-observed return receipt records disposal of that controller/readers, no worker/test/SDK launch, returned slot and removed matching HOLD. R3 checked the same sealed log as bytes, used the supported report flags and returned all phase/controller/readers/leases normally, without timeout, kill or cleanup failure.

Runtime commit `8647b296d90e1f022026b6c94dcc35140080f30f` contains exactly the six qualified source paths. The commit preserved their qualified bytes; no rebuild or consumer adoption was inferred from the commit.

## Actual BAR placement check

The subsequent owned GUI batch on 2026-10-23 displayed the original BoS PS2 BAR in BMT Maps Scene3D with Shared runtime `8647b296`. Root viewed both actual window captures and accepted the help strip at the bottom inside the viewport, absence of a separate legacy Notes pane, and observed Overlays hide/restore. The two PNGs have identical bytes and represent the restored same visible state, not two independent scene samples.

This is separate scope adjudication over the immutable actual result: its raw visual-acceptance flags remain false and its capture-review fields remain pending. The SDK result at capture also remains failed only for its eight known HMI/test quality findings; those were explicitly admitted for this BAR UI test and were not cleared. This run preceded the later HMI/actor repairs.

The [BAR GUI receipt](validation/bmt-world-controls-overlay-gui-20261023.json) references actual images, source/product/PDB and root return records. Expanded-help wrapping, theme/high contrast, focus/keyboard movement, picking, source replacement and whole-scene fidelity remain open. Owner feedback and whole GUI/consumer/release acceptance are not closed by this check.

## Remaining acceptance

The scoped BAR placement and hide/restore check above is accepted by root. Expanded-help wrapping, chevron/menu focus, theme/high contrast, text scaling, localization, picking and source replacement/retirement still require their own observations. Consumer quality/delivery, rendering fidelity, allocation/performance, corpus, complete-program and release acceptance remain separate gates. Owner feedback item `sample-bmt-inspection` remains open.

The [validation receipt](validation/world-scene-controls-overlay-20261023.json) contains exact source, build, catalog, XML and owner records. The [cost review](complexity/world-scene-controls-overlay-20261023.json) records added work and unmeasured UI costs. Original receipts remain under `TestOutput/bmt-world-overlay-proposal-20261023`.
