# AWE browser scroll repair adoption

AWE commit `7dbcec49` adopts exact Shared compatibility commit `39bc8542`.
It contains the four already qualified browser source/test blobs from canonical
`d0d30834` on AWE's retained base. No shared source was authored in the submodule.
The application source from `863d9ec3` is unchanged.

The actual Full Release Windows build passes with **788 warnings and zero errors**
in **3m56.65s**, using isolated compilation, one node, committed locks and no restore.
Twelve actual PE/PDB document bindings match the built app, Media and Core,
including both changed browser documents. All 44 guarded inputs and 24 locks retain
their bytes. Existing diagnostic debt remains; this is not a zero-warning result.

The earlier Shared 34-case pass and AWE 61-case pass retain their recorded source
and payload scope. They were not rerun as reassurance for this pin-only adoption.

The actual GUI run now provides partial evidence at that qualified consumer.
Its first check passed; the second failed because selecting outfit4 moved native
List scroll from **100% to 91.94630872483222%**. The viewport size stayed the same,
with the same SB_Model source selected and visible and the outfit rendered.
No compensating scroll occurred between the witnesses. The prior jump to the top
was not reproduced in this run, but the smaller scroll movement remains a defect.
The other **nine checks were not reached**; this is not an 11-check pass.

A separate probe opened and closed the outfit dropdown without changing its
selection: native List scroll stayed at 100% at all three observations. The failed
batch also retains its restoration-control failure. The following owned app run
closed normally with exit 0, absent process and released coordinator lease;
that closure is separate from passing GUI checks or proving GPU/resource disposal.

Root inspected the actual PNG: outfit4 is visible in the source bind pose, and
the UI reports five warnings, 1296 triangles, 118 bones and 0 clips. No portrait/idle,
engine-shading, animation, saved-export, full application or platform acceptance
follows from it. Earlier startup-helper failures remain retained provenance,
separate from the actual app run and product observations.

- [Actual failed batch and scroll witnesses](../TestOutput/browser-filter-awe-adoption-20261019/gui-batch/actual-adoption-01/result.json).
- [Actual GUI screenshot](../TestOutput/browser-filter-awe-adoption-20261019/gui-batch/actual-adoption-01/failure-before-restoration.png).
- [Dropdown-open/no-selection probe](../TestOutput/browser-filter-awe-adoption-20261019/gui-batch/dropdown-open-scroll-probe.json).
- [Normal app exit and coordinator release](../TestOutput/browser-filter-awe-adoption-20261019/gui-batch/launch-actual-04/launch-state.json).

Repair the residual scroll movement, then rerun the affected scroll, selection,
checkbox and active-gallery checks against identified current source/payload.

[Validation receipt](validation/browser-filter-awe-adoption-20261019.json).
The existing [owner feedback card](http://127.0.0.1:8768/#sample-awe-bfbb-selected-outfit-gui-20261019)
preserves the original partial interaction and actual screenshots. The separate
[residual-scroll card](http://127.0.0.1:8768/#sample-awe-bfbb-scroll-residual-20261019)
now serves this newer failed interaction. Its separate activation record preserves
all69 previous items and13 saved feedback events without copying media or forcing
a browser reload.
