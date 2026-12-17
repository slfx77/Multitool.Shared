# Asset pane layout provenance

`AssetPaneLayout.cs` lifts BethesdaMultitool's persisted asset-browser layout into
Shared. Donor checkpoint: `7cd34b2d9436e53f4ec18feed6e1e7554971850e`. The donor
originated with `slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256
values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Ui/AssetPaneLayout.cs` | the whole record | `d4eef76df0aa6b36af82ddb87b82d5872a7d1eeee9dff98b1415a2e9c6ceaba4` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Layout.cs` | the dragged-width decision of `Pane_SizeChanged` (`AfterTreeResize`, `AfterPreviewResize`) | `01fa94a356004e0f04dbdf1756122f693c29fcd82c37482389105ba128bf69a6` |
| `tests/BethesdaMultitool.Tests/Core/Ui/AssetPaneLayoutTests.cs` | the cases of `Core.Tests/AssetPaneLayoutTests.cs` | `72a3e89ecd07c36a741dbd0defb9abf995b83b32bcc39e42e3dc4b799996e9ba` |

The extraction makes the record public, clamps a width set through a `with`
expression as well, and names its settings by a layout identifier,
`Browser.<layout id>.<name>`, where the donor fixed the prefix
`Browser.Assets.`; BMT's id `Assets` gives the keys BMT already stores. The
dragged-width decision moves out of the tab into the record so Core tests cover
it. Widths, minima, clamping, the invariant-culture parsing, the default preview
width and the rule that only a dragged preview width is restored are unchanged.
This section covers only `AssetPaneLayout.cs` and its Core test.

# Table view settings provenance

`TableViewSettings.cs` takes the stored form of BethesdaMultitool's Details sort, so a
table keyed `Assets.Images` reads the sort BMT already stores. Donor checkpoint:
`7cd34b2d9436e53f4ec18feed6e1e7554971850e`; the donor blob is
`139b03e9c5750cd7958b2673c050cb0f93e77e09`. It originated with `slfx77`, and
BethesdaMultitool is itself 0BSD. This SHA-256 value describes the immutable Git blob:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/AssetBrowse/AssetGallerySort.cs` | `SettingsKey`, `Parse` and `ToSetting`: the key `Browser.Assets.Images.Sort`, the text `<column>:ascending` or `<column>:descending`, only those exact spellings read back, anything else read as no sort, and no sort written as a removed setting | `24042563258a7597f9df410042134e4656abbdb8d9b25cd6f9e5d862974debf0` |

The extraction names the key by the table's settings key, `Browser.<table key>.Sort`,
where the donor fixed `Browser.Assets.Images.`, reads any column identity a setting name
can hold where the donor accepted only its own columns, and keeps the sort as the Core
`TableSort`. The column widths and hidden columns beside it are newly authored, as are
their list forms, and use the repository's 0BSD terms.
