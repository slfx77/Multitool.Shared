# Panel rail state provenance

`PanelRailState.cs` lifts the rule of BethesdaMultitool's icon rails into
Shared. Donor checkpoint: `7cd34b2d9436e53f4ec18feed6e1e7554971850e`. The
donors originated with `slfx77`, and BethesdaMultitool is itself 0BSD. These
SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Ui/WorldPanelRailState.cs` | the rail rule: activate, collapse, reveal, the selected icon | `ea4a5fe3489bf016f21c188f3fe777c8f5b919ca336f72d78dbedf478150a9f9` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetExtractionSettingsPane.cs` | `SetExtractionPage` without toggling: open the pane on a page and never collapse it | `44a76b8f8ab7b942d0cebca8015f84197f80d7dff9a028122145821057b65663` |
| `tests/BethesdaMultitool.Tests/Core/Ui/WorldPanelRailStateTests.cs` | the cases of `Core.Tests/PanelRailStateTests.cs` | `1041b05f83c70520e9f3170d6009083dcfcdf43891cdb424d3e8030a32a57646` |

The extraction makes the rule public, counts pages by index where the donor
named the four Maps sections, and adds the page list replacement and the
collapse or expand the pane reports. The Maps-only rule that keeps the open
Export section while its Live preview runs (`RevealInspection` and its two
tests) is not lifted; it stays in BethesdaMultitool until its Maps panel adopts
the shared rail. This notice covers only `PanelRailState.cs` and its Core test.
