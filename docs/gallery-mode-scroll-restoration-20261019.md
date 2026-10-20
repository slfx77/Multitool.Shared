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

A further source-only correction keeps an already pending mode/reset request's
viewport qualification and cancellation authority through immutable publication.
Previously publication carried its offset but captured potentially provisional
native geometry and always relabeled the request as publication-owned. A later
structural notification could then cancel an explicit reset before layout applied
it. Fresh publication-owned restoration retains its existing cancellation rules.

Three additional observations cover publication immediately after each mode
return, and an explicit reset followed by immutable replacement and structural
addition. All prior checks and tolerances remain. This follow-up is unbuilt and
unexecuted; the linked review above describes the earlier candidate, not this
[follow-up](complexity/gallery-mode-publication-intent-20261020.json). It does not establish the cause or repair of the retained AWE failure.

The separate table Copy failure has a source-only guard correction. Native
remounts can leave a connected row template's `IsLoaded` flag false, as the
existing table-layout path already accounts for. Copy now uses the loaded,
current item container and the row's connected ancestry and matching `XamlRoot`
instead of that template flag. Source membership, item/container identity,
captured data context and retirement checks remain required, including when a
retired gallery leaves its borrowed native table active. Active galleries keep
their original single-menu composition and keyboard behavior.

The existing `disposed-gallery-returns-keyboard-table-copy` assertion and the
77-observation nonphysical cohort remain unchanged; only that assertion's
failure detail now records the native container, row and header attachment
state. The earlier `reached=True; menus=0` receipt did not identify which guard
rejected its row. This fixes a source counterexample; an actual rerun must
establish whether it repairs that recorded failure. No SDK, native run, consumer
adoption or acceptance has been performed for this correction.
[Scoped callable review](complexity/table-copy-row-retirement-20261020.json).

The October 20 R3 WinUI build compiled with 110 warnings and no errors, but its
component-quality gate rejected three S3267 loop findings before Gallery/native
execution. Their source-only repair keeps each existing `ToArray()` snapshot
before deferred `Where`, preserving order, predicates and per-item retirement.
All 77 native observations remain unchanged. The original R3 quality rejection
is preserved; the dated addendum in the existing scoped review records the new
source hashes and changed callables. This successor remains unbuilt/unexecuted.

R4 also compiled with zero errors, then stopped on three S2971 findings before
Gallery/native execution. The required eager snapshots are now explicit named
locals immediately before the filtered loops. Their creation, deferred predicate
evaluation and retirement order remain unchanged; this successor is unbuilt.

R5 reached all 77 native observations: 76 passed; disposed-gallery keyboard Copy
still failed. Its recorded row/container lifetime checks all passed, so the earlier
template-flag correction did not repair that run. The disposed gallery already
admits the retained table's current items; its retained reference is not the cause.

The next source-only repair retains each registered header's actual schema cell
while attached. Copy requires that cell still belong to the current header and
its button still belong to that cell, then reads the current `Grid.Column`.
This preserves live column moves and rejects removed/reparented schema entries
without depending on the whole borrowed header staying visually mounted. The
probe and all 77 predicates remain unchanged. Actual causality and acceptance
remain pending; R5's failure is preserved in the dated table-Copy review.
