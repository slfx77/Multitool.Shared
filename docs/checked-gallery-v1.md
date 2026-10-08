# Checked gallery and native table composition

This increment extends the existing shared `ThumbnailGallery`; it does not add
another browser or player. It starts from Shared
`0aee56736c1b2d0c29dc0987b8bde43152d2c85e` and accompanies the
[NMT table implementation extraction](nmt-table-extraction-candidate.md).
Implementation, consumer adoption and execution acceptance remain separate.

`ThumbnailTile.CanCheck` defaults to false. Opting in displays a stock native
checkbox in the thumbnail and default list templates. `IsChecked` is virtual so
an adapter can forward the original operation entry's check rather than create
a second export-selection owner. `NotifyCheckStateChanged` and the existing
protected `OnPropertyChanged` notify the same binding event. Recycling, bitmap
reset, filtering and mode changes do not write check state. Existing AWT image
and audio adapters do not opt in, so their checks remain collapsed.

The gallery accepts an optional `ListItemTemplate` and retained `ListHeader`.
The custom template receives the same tile identities as Thumbnail mode; only
List mode applies it. Null restores the default two-line list. The header is
shown only in List mode and is released on replacement/disposal. Disposal also
clears a still-active caller template from the native GridView before releasing
its field. A read-only lifecycle review found and corrected that latter retained
reference; no native leak measurement is claimed.

Applications supply column schemas and domain bindings. Shared's extracted
`FileTableBehavior` supplies actual sorting, column resizing, fitting and cell
copying. Its explicit `Header` and `ItemsView` attached properties can be set
before mounting, avoiding visual discovery through a collapsed header presenter.
Legacy table hosts retain their inference behavior. Changing these references
does not restart a mounted table. No application singleton enters Shared.

The grouped control-gallery fixture now seeds alternating checks and reports
the checked count over distinct original objects. A repeated leaf in two native
positions shares one check. Hidden entries remain in that count. The existing
four groups, 520 distinct initial leaves/521 positions, deferred maximum of
528/529, and one real bounded synthetic artwork producer are retained. This
fixture uses base check storage; NMT's separate consumer exercises forwarding
from its original conversion entry.

Source verification covers all 86 authored callables in the five affected
gallery/tile/fixture C# files. The
[source-hashed review](complexity/checked-gallery-v1.json) rebinds unchanged
prior analyses and explicitly reviews the added check/header/template accessors.
The XAML was parsed as XML; C# syntax-node correspondence is not compilation.
The separate table extraction has 130 scoped callables and 34 authored portable
cases, all **UNRUN**. No SDK, native application or test runner was launched for
this increment. Memory observations remained below the coordinator's 4 GiB
admission requirement.

Installed WinUI 2.3.6 metadata and templates support the native types and stock
checkbox sizing used here. Collapsed controls contributing no desired size is a
static layout inference, not rendered evidence. In particular,
`IsItemClickEnabled=false` does not prove that a checkbox cannot change native
selection. Pointer, Space, keyboard traversal and automation must demonstrate
that checks preserve preview focus. Required execution also includes:

- Custom-header startup in both saved modes, resizing, themes, long strings and
  list/thumbnail scroll restoration.
- Sort/filter changes, duplicate labels, repeated references, hidden selected
  entries and external operation-owner check/status notifications.
- Template replacement, source replacement, pending callbacks, recycling and
  disposal with no retained custom template or stale preview.
- Existing AWT flat/grouped consumers with checks disabled, plus all migrated
  NMT tables and their cell-copy targets.

This increment introduces no video poster decoder, actor capture, audio artwork
producer or new disk cache. TB1–TB6 remain open where their implementations and
consumer gates are unfinished. Existing AWT-derived MIT notices remain in force;
the [WinUI table extraction](../src/Slfx77.Multitool.WinUI/Tables/NOTICE.md) also
retains its NMT MIT terms. The seven reviewed owned Core table/comparer adaptations
now use 0BSD under the [Presentation notice](../src/Slfx77.Multitool.Core/Presentation/NOTICE.md).
Historical extraction and distribution evidence keeps its original MIT scope.

## List-mode thumbnails and the item context menu

Added on branch `bethesda/gallery-list-context-v1` from `2a1b5ff1` for BMT's
Explorer-style details list. Both changes are opt-in; a consumer that sets
neither sees no change.

`RequestsThumbnailsInList` defaults to false, so rows still request no artwork.
When true, List mode realizes tiles and raises `ThumbnailRequested` exactly as
Thumbnail mode does, so a details column can show loader results such as
dimensions or duration. Changing it in List mode applies to the rows already
realized: true requests each one once from the native panel's cache range,
false releases every realized bitmap. Recycling, source replacement and mode
changes release tiles as before.

`ItemContextRequested` reports a right-click, press and hold, Shift+F10 or Menu
key on one current tile, with its `ThumbnailContextRequestedEventArgs` carrying
the exact tile, the view mode and an `Items` list that handlers fill
synchronously. The gesture is admitted by the same visual-ancestry,
recycled-container and current-membership checks as `ApplyExportCheck`, so a
stale container or replaced source raises nothing. The gallery shows one
`MenuFlyout` only when an entry exists, at the pointer or beside the focused
container, and marks the gesture handled. Selection, preview and export checks
are never changed. Menu items take their accessible name from their text.

When `FileTableBehavior` is mounted over the gallery's own `ItemsView`, the
table finds the gallery as an ancestor of that view and offers it a Copy
factory. While the gallery has subscribers, the table opens no `RightTapped`
menu for a gesture inside a tile container. A List-mode pointer gesture instead
gets the table's localized `Table.Copy` for the cell under the pointer, after a
separator, with the copied value as the item's help text. A tile for which the
application adds nothing still gets that Copy alone, as the table offered
before. Keyboard gestures name no cell and Thumbnail mode has no columns, so
neither adds Copy. Group headers, galleries without subscribers, and tables
over an application's own list view (AWE Gen4, Scenes and Scripts) keep the
table's existing menu.

The opt-in development route
`--gallery-context-probe <new-receipt.jsonl> [--physical-input]` mounts the
production gallery as a shared table over 240 generated rows. Without the flag
it records 29 checks using automation-peer gestures and no physical input:
List-mode request, recycle, toggle and mode-entry rules, one menu per gesture
in both modes, the raised tile and mode, unchanged selection and checks,
accessible names, empty command lists, a replaced source, a recycled container
and disposal. `--physical-input` adds 12 checks that move the real pointer and
press real keys in the probe's foreground window: the table's own Copy without
a subscriber, the merged menu with the Name and Kind cell values, pointer and
container placement, Thumbnail-mode right-click, Shift+F10, the Menu key and
the table menu after disposal. Run that variant only in an announced session
nobody is using.

Verified October 8, 2026 on canonical `ee3376bb` merged in: Full-analyzer builds
of WinUI.Tests and the ControlGallery with zero errors (the new probe route adds
one S3358, as every route of the existing nested-conditional dispatch does) and
WinUI.Tests 199 of 199. The probe's 41 checks are still **UNRUN**: they launch a
window and wait for an announced owner desktop slot.
