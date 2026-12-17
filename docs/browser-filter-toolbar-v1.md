# Shared browser search and filter toolbar

## Responsive layout adopted in AWE — September 30, 2026

AWE runtime `b0784f13` uses exact Shared pin `efdd5ec3`, source-identical toolbar
files from canonical `ef7acdab`. All application source remains in its existing
main checkout. Shared owns the implementation; no toolbar code was copied into AWE.

Search takes a full row when command widths would leave fewer than 160 effective
pixels for it. Wide allocations keep one row. Native Grid rows wrap the retained
view/filter/action controls without reparenting them, changing tab order or resetting
query, selection, flyout contents or localization bindings. Native size changes
invalidate measurement so translated captions cannot retain stale command offsets.

Locked Full incremental Windows Release passes: 104 existing Shared WinUI warnings,
zero application warnings, zero errors; no new diagnostics in the toolbar. Actual
AWE Models checks pass for a 302-pixel search field at 100% DPI, nonoverlapping
English/pseudo/restored command bounds, query retention, list/thumbnail switching
and native checkbox filters. Normal closure releases all graphics leases without
owner failures or dropped trace events. The synthetic camera scene remains intact.

[Actual screenshots](awe-visual-review-20260930.html#browser-toolbar) and
[interaction receipt](../TestOutput/archive-waveform-20260914/BrowserToolbarAweGui02/acceptance.json)
identify the tested payload. Receipts `BrowserToolbarAweBuild01–03` and
`BrowserToolbarAweGui01–02` retain the rejected experimental WrapPanel and the
first live-localization overlap, followed by the corrected build and GUI run.
Source review used the WinUI review checklist and independent layout review.

Physical drag and keyboard checks remain open: Windows refused foreground
activation, so no input was redirected elsewhere. Wide/minimum breakpoint
interaction, text scaling and high contrast are not established by this pass.
The separate native scene top toolbar still overflows with long captions; that
visible issue remains follow-up work. These results do not complete all browsers,
full migration, clean checkout/publish validation or the six-milestone program.

## Historical candidate description

The following records the initial candidate and its original unexecuted acceptance
list. Its old callable hashes are historical, not current whole-component coverage.

This candidate adds a native `BrowserFilterToolbar` and adopts it in the control
gallery. It is source-reviewed only: no SDK build, XAML compilation, native
interaction run, or application adoption is established by this document.

The toolbar composes one `TextBox`, the existing `BrowserViewSelector`, and an
optional `DropDownButton`/`Flyout` in a single three-column row. Native controls
inherit the existing shared theme. The search column has a zero minimum width;
the view buttons and filter dropdown keep their native sizing.

`InitializeAsync(ThumbnailGallery, LocalizationController, BrowserViewSettings?)`
injects the retained gallery, window localization owner and optional workflow
settings. `Query` exposes exact input and `SearchChanged` reports changes.
`Filters` accepts application-owned UI content and hides the dropdown when null.
Applications bind domain checkbox text directly through their localization owner
before the first opening; the common search/filter captions, assistive names and
flyout heading are bound directly through the shared catalog. Language changes
never assign to the query.

`SettingsFailed` forwards the existing selector's errors. Async disposal disables
input, detaches callbacks and waits for the selector's pending preference writes.
The existing `PresentationActivity` dismisses an open flyout after a retained
ancestor pane becomes hidden; unloading and disposal also dismiss it. None of
these departures reset query, view mode or the caller's browser source.

The control gallery uses `BrowserFilterController<GalleryThumbnailItem>` with
the same source objects in both views. Its existing replace/clear/inspect actions
remain in the existing top row. Two domain checkboxes demonstrate combined
filtering without generating pixels. The original 512-item generated-pixel
recipe and duplicate display names remain unchanged. Existing diagnostic fields
remain present, with visible count and checkbox state appended.

Native acceptance remains outstanding:

- Empty-source search stays enabled. Setting or typing a query filters both
  modes; keyboard focus, resizing and pseudo-localization remain usable.
- Searching `tile-000` matches distinct references 0 and 1. Searching
  `item-0010.rgba` matches reference 10 through complete tooltip metadata.
- With an empty query, valid-only retains 481 of 512 items, even-only retains
  256, and both retain 240. These are expected fixture counts, not executed test
  results.
- View changes retain the selected object and independent scroll positions.
  A repeated filter with identical reference-ordered results does not reset the
  item source. Changed filter results release removed realized bitmaps.
- Change language before opening Filters, while it is open, and after leaving
  the pane. Common and domain captions update; query and checkbox state remain.
- Leave the pane with Filters open, then return. The popup closes and the query,
  mode and source remain. Dispose with queued settings writes and verify that
  completion/failure matches the existing selector.
- Replace or clear the source while tiles are decoding. Current generation
  and realization guards reject obsolete publication; no filter callback
  directly decodes images or starts playback.

The scoped provenance remains in `src/Slfx77.Multitool.WinUI/Browsing/NOTICE.md`.
New toolbar composition uses the repository's existing 0BSD terms; the gallery
extraction retains its existing AWT MIT notice. Callable review coverage is in
`docs/complexity/browser-filter-toolbar-v1.json`; hashes use LF-normalized UTF-8
source and do not claim compiler or GUI validation.
