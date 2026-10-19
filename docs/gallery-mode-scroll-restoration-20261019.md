# Gallery mode scroll restoration — October 19, 2026

Source checkpoint only, based on canonical `f25df27e`. No SDK build, regression
execution, consumer adoption or native acceptance has run for this repair.

A queued mode return could previously consume its remembered offset while the
new native layout temporarily reported a zero scroll extent. It then discarded
the pending request; the eventual extent recovery could not restore it.

The existing layout observer now applies its viewport-qualified wait to mode
returns as well as immutable-row publication. Each mode remembers its own
viewport, including rapid switches and remounts. Actual viewport changes permit
clamping. Structural changes invalidate viewport qualification without canceling
an intentional reset or mode request. No timer, forced layout, alternate source
owner or new scroll controller is introduced.

The original diagnostic field labels remain. Existing regression assertions are
retained, with three additional observations for resize clamping and an explicit
reset taking priority over a pending return in both modes. The original AWE
actual11 script and 0.1-percent tolerance are unchanged.

This fixes a deterministic source counterexample. It does **not** prove that the
recorded AWE native failure followed that path. AWE's current pin and prior
4-pass/1-fail/6-unreached result remain unchanged. After an admitted build, run the
existing native regression and adopt into the actual consumer, then rerun the
original interaction batch before claiming that gate passes.

[Scoped callable review](complexity/gallery-mode-extent-restoration-20261019.json).
