# AWE gallery view adoption — actual consumer failure

AWE `3c1c27fe` deliberately adopts exact Shared compatibility commit `83e74586`:
five canonical blobs from `c885a520`, applied to its retained `39bc8542` base.
The Windows build passes with **788 warnings and zero errors in 4m10.11s**.
Actual app/Media/Core/WinUI PE/PDB bindings match **13 source documents**.
These establish the tested payload; they do not establish GUI parity.

The actual eleven-check GUI batch is **one pass, one failure and nine unreached**.
Selecting outfit4 moves native List scroll from **100% to 91.94630872483222%**
with unchanged viewport size **80.92189500640205%**, the same selected `SB_Model`
visible, and no compensating scroll. Root reviewed the captured PNG and observed
the rendered outfit. **This candidate does not repair the actual UI defect.**
The 12 passing new synthetic assertions do not override this consumer failure;
the full synthetic context probe also remains unaccepted at 70/71.

The batch's restoration separately failed to find `Models.Outfit.Selection`.
The app (PID 69136) subsequently closed normally: exit 0, absent process, no forced
termination, released coordinator lease and `launchLifecycleAccepted=true`.
That lifecycle result is separate from GUI success or resource-disposal proof.

- [Actual failed batch](../TestOutput/gallery-projection-view-20261019/awe-adoption/actual-01/result.json)
- [Captured outfit and scroll failure](../TestOutput/gallery-projection-view-20261019/awe-adoption/actual-01/failure-before-restoration.png)
- [Normal exit and lease release](../TestOutput/gallery-projection-view-20261019/awe-adoption/launch-01/launch-state.json)
- [Build receipt](../TestOutput/gallery-projection-view-20261019/awe-adoption/windows-build.log.json) and [13-document correspondence](../TestOutput/gallery-projection-view-20261019/awe-adoption/source-correspondence.json)

The [validation receipt](validation/gallery-view-awe-adoption-20261019.json)
records the exact commits, five source blobs, freeze, four assembly/PDB pairs and
all artifact hashes. Preparation-time pending-GUI/uncommitted-pin labels remain
in their immutable original receipts; the executed failed run above supersedes
those labels. The [prior `7dbcec49`/`39bc8542` failure](browser-filter-awe-adoption-20261019.md)
remains preserved, as does the [separate synthetic failure](gallery-projection-view-preservation-20261019.md).

Next: repair the actual scroll/layout transition and rerun the affected consumer
batch. Nine checks, synthetic disposal/context coverage, physical/recycling
witnesses, and platform/release acceptance remain open. The static bind/rest-pose
screenshot proves no portrait/idle, animation, engine shading or saved-export
fidelity. No full application acceptance is claimed.
