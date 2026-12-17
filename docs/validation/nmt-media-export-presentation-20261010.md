# Neversoft shared Audio/Video export presentation

Source `89c3590df99467eba9687a9704f0ca8251a88852`, canonical NMT
`migration/foundation-pin`; clean recorded/working Shared remains
`56ebdd274187933712b13ca517c7c60cf22cd96c`.

| State | Evidence |
| --- | --- |
| Implementation | Both controllers instantiate the existing typed Shared ExportJobPresenter; no new Shared framework or pin. |
| Consumer integration | Actual Audio/Video codebehinds provide retained native controls and window localization. Full Windows compilation passed. |
| Acceptance | Scoped source/lifetime review passed; native job, keyboard, theme, localization, reset and shutdown checks remain queued. |

The six files are each pane's XAML, codebehind and conversion controller. Shared
owns its serialized job, one-slot pending batch progress, local live captions and
native progress/cancel display. Video also delegates common failure aggregation.
Audio retains its original execution-I/O versus aggregate-retirement distinction,
including new native presentation failures. Adapters preserve exact row accounting,
output plans, per-file encoder updates and admitted global status authority.

Audio source replacement still cancels/drains before releasing its borrowed sources.
Video keeps its independently transferred lease, returned failed-owner retry and
Cancel command while another source is shown. Both clear obsolete local presentation;
Video does not cancel its independent job. Terminal percentages remain visible only
for the original admitted local display. Each new Audio native write rechecks authority
after possible callback reentry, and clear cannot hide a newer admitted status.

Full Release Windows compilation passed in 364.46 seconds with 338 warnings/0 errors.
All 43 frozen inputs remained unchanged. Ten unique findings in VideoConverterTab.xaml.cs
map to unchanged baseline source lines and identical preceding-build messages; zero
introduced findings were found. Those ten and wider diagnostic debt remain actionable,
not exemptions. The [machine receipt](nmt-media-export-presentation-20261010.json)
records mapped diagnostics, source hashes and actual payloads; deployed Shared WinUI
matches its pinned child output. The first qualifying build includes the reentry fix.
No portable tests/builds were repeated: these App files are excluded from that target,
and unchanged Core/CLI operation checks would not qualify native presentation.

The post-build WinUI review confirms retained stock controls/styles, wrapping captions,
stable automation identifiers and polite status announcements. Processing remains in
existing background handlers. One per-window localization owner is borrowed; default
Shared captions update without re-running jobs. The new local caption reports actual
Shared outcomes; original global elapsed/error and late-cancel phrasing remain, including
their existing localization gap. No application singleton is imported into Shared.

For N captured inputs and R confirmed results, adapters retain O(N) capture/reconciliation
and original processing costs/storage. Shared batch pending state is O(1). Existing
per-row/per-encoder queued callbacks remain and have no new bound or speed claim.
No codec, Core/CLI, output convention, package or lock changes are introduced.

Native cancellation, reset/reentry, mixed failures, failed-owner retry, retained terminal
percentage, language changes, keyboard/resizing and shutdown still need actual interaction.
Compilation does not qualify those checks, full fidelity, clean recursive/platform
publishes, licensing or release readiness. Evidence is bounded under
`TestOutput/nmt-media-export-presentation-20261010`; inherited index/README and unrelated
changes are preserved. The entire M1-M6/TB1-TB6 program remains active.
