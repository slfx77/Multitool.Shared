# Native browser layout candidate

Status: **UI and consumer acceptance outstanding** for TB1/TB3, extending the
existing six-milestone program. This branch starts at persistent-cache candidate
`eb9d8000fe93ba901c948268d4da5ee6e54733ed`. Its portable Core/Media build and Core
tests now have the source-bound evidence below. Native interaction and consumer
acceptance remain open. No application release pin is advanced.

## Shared implementation

`ThumbnailGallery` keeps its existing native `GridView`, source collection,
selected item and typed thumbnail loader seam. The List presentation uses
`ItemsStackPanel` and a row template; Thumbnails uses the existing `ItemsWrapGrid`
and artwork template. Both are native virtualizing panels supported by the
[WinUI list/grid guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/listview-and-gridview).
No embedded browser or second item collection is introduced.

Mode changes retain preview focus and remember a vertical offset for each mode.
Restoration waits for ordinary layout of the new panel; it does not force layout
or install a render timer. A collection reset or source replacement resets both
offsets and invalidates a pending old restoration. Native extent timing and
selection continuity remain interaction checks, not established behavior merely
because the source requests them.

Rows do not request artwork. Leaving thumbnail mode releases realized bitmap
references through the existing lifecycle; returning requests current source
tiles again through the bounded memory/disk cache. No export check is changed by
these controls. Complete metadata is bound both to templates and to the
keyboard-focusable native item container's tooltip, accessible name and help text.
`ThumbnailTile.RefreshMetadata` refreshes these bindings without resetting art.

`BrowserViewSelector` supplies two mutually exclusive native icon buttons for
the existing toolbar. Common labels use the shared catalog and the window's
existing localization controller. `BrowserViewSettings` uses the existing
`WorkflowSettingsStore`, separate from theme/language preferences. Initial reads
do not create files or rewrite unknown future values. Explicit choices use
invariant `list`/`thumbnails` values under an application/browser-specific key.
Writes are ordered off the UI thread. A late initial read cannot overwrite a
newer user choice. Disposal drains accepted writes and reports an unresolved
final save failure.

Automation checks must exercise the native Toggle pattern. WinUI routes that
pattern through the button's click behavior in its
[ToggleButton implementation](https://github.com/microsoft/microsoft-ui-xaml/blob/main/dxaml/xcp/dxaml/lib/ToggleButton_Partial.cpp).
The control retains the same generated WinRT-exposed partial-class pattern as
the existing shared settings and media controls.

## First consumer candidate

The separate AWT browser candidate starts at full cache-adoption checkpoint
`803942d14d505f12b664bec5d027758bacae425e`. Textures adds the shared mode buttons
beside its existing search and filter dropdown, preserving cards and splitters.
Search covers names, source/relative paths, available chunk IDs and offsets.
Filtering retains the active preview even when it is hidden; clearing the filter
selects the same retained item without another decode. Source replacement still
clears the preview and retires the old decoder generation.

Canvas metadata includes untruncated names/paths, dimensions, depth, provenance,
stored bytes where available, chunk/offset identity and available format packing
facts. Loose names include their file extension. The application owns these
format-specific facts; their shared native presentation refreshes with language.
Window cleanup now drains Textures' view preference writes.

This increment does **not** finish shared search/filter/tree/table orchestration,
AWT export checkbox adoption, audio/video/actor modes, artwork/posters, or other
application migrations. AWT keeps its existing texture search/filter adapter.
The original TB1–TB6 acceptance rows remain open.

## Verification and costs

Nine authored portable preference cases cover untouched defaults, independent
browser keys and concurrent workflow updates, future-value retention, malformed
file preservation and invalid identifiers/modes. These passed in the first
portable run at `378547936b18107e16499717fda2481c4f97da15`: 411 passed, zero failed,
five skipped, 416 total. The Windows process lacked symbolic-link privileges:
four cache-link cases and one folder-source link case remain unavailable here.
This was a guarded Release test build with one node and isolated compilation;
admission observed 4.06 GiB free. Core, Media and test PE/PDB pairs were checked
against their exact compiled source before subsequent edits; Core separately
reports 17 virtual generated documents. The retained xUnit runtime was .NET
10.0.12; the SDK installation reports 10.0.400.

The run emitted the documented upstream SharpGLTF warnings and actionable
`xUnit1051` cancellation warnings in two cache test files. Those calls now carry
the test cancellation token, with the explicit timeout case retaining its linked
cancellation source. Those test-only edits still need a compiler/test rerun;
the 411-pass receipt describes the earlier exact source. See
`TestOutput/browser-modes-v1/portable-acceptance-v1.json` and its hashed runner/PDB
reports. The new WinUI controls have only tree-sitter syntax and XML/JSON parsing
so far; those checks do not validate WinUI APIs, XAML compilation or runtime
behavior. A separate waveform test attempt was refused before SDK execution when
memory again fell below 4 GiB.

The development gallery contains the same selector and duplicate-name metadata.
The next actual checks must identify built source and payload, then exercise:

- Both directions of switching after scrolling, rapid repeated switches, source
  replacement during a pending restoration and changed-size content.
- Same selected identity and preview instance before/after switching; hidden
  filter matches restore without decoding and exports retain their semantics.
- Keyboard focus, native hover/focus metadata, pseudo-localization, unopened
  controls, high DPI, resizing and the existing bounded thumbnail lifecycle.
- Restart persistence, initial-load/user-choice races, denied or malformed
  settings storage and closing with pending writes.
- Real AWT OMT and loose images; existing cache identity, cancellation and bitmap
  checks. Gallery success alone is not AWT acceptance.

Layout changes release O(R) realized tile references, where R is bounded by the
native viewport/cache realization policy; decoding retains the existing worker
limits. Finding the scroll host examines O(T) control-template nodes with O(H)
call stack and stops before item templates. Metadata formatting is O(L) in the
length of its source/display strings. AWT filtering examines the existing N-item
catalog and string lengths; native collection notification/layout costs are
external and still require measurement. Preference operations inherit the
workflow store's 1 MiB JSON cap, atomic update and bounded file-lock wait.
These source-derived observations are not benchmark results or complete callable
review coverage.
