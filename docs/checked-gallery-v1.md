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
