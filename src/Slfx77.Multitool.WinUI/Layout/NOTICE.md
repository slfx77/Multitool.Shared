# Scoped source provenance

The owned implementations listed below use the repository root [0BSD license](../../../LICENSE) under the application owner's authorization. The bounded [ownership review](../../../docs/owned-source-licensing.md#completed-scope-remaining-shared-application-adaptations) preserves their provenance without imposing the donor applications' former MIT attribution requirement.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `PanelWidthClamp.cs` | AWT | `src/AweMultitool/App/Helpers/PanelWidthClamp.cs` | `fc897e82de654dfafc574f202a70e8e8d56943d01a51a53691bc26012f9e95da` |
| `PanelCollapseController.cs` | AWT | `src/AweMultitool/App/Helpers/PanelCollapseController.cs` | `4b6f1cc5b8271081e7987befdf9084dab344ac43779b87c59e31860b2d2c21e8` |
| `RoundedClipHelper.cs`, `RoundedClipAttachment.cs` | NMT | `src/NeversoftMultitool/App/Controls/RoundedClipHelper.cs` | `134e457fda7be18f0537cd4732af0c67531eb5025662508170cae3261bde75ac` |

The former copied AWT and NMT license texts remain in Git history. Native SDK and dependency licenses are unchanged.

`PanelWidthClamp` additionally supports a two-pane layout with parent-slot width
constraints and a retained star-sized preview. This shared adaptation preserves
the donor provenance and leaves the original three-pane calculation unchanged.

`CollapsiblePanel.xaml`, `CollapsiblePanel.xaml.cs` and `CollapsiblePanelAutomationPeer.cs` are new shared composition
code under the repository's 0BSD terms. They reference the shared AWE card style
and controller rather than copying a consumer's panel layout. The controller,
clamp and subsequent ownership/focus adaptations use the same 0BSD terms.
This disposition does not relicense imported code.

The rounded clip extraction preserves NMT's composition rectangle and resize behavior. The shared attachment adds explicit ownership: its view owner disposes the resize subscription and clip when permanently retiring that view. NMT's model and video views use this shared implementation. Audio-only transport uses the SDK's own rounded control panel with sufficient layout height and does not need a composition clip.

The shared adaptation separates application format decoding from image presentation and preserves donor provenance. No third-party decoder implementation is included in these files.

## Asset browser layout provenance

`AssetBrowserLayout.xaml`, `AssetBrowserLayout.xaml.cs`, `AssetPaneLayoutStore.cs`, `RailPageCollection.cs`, `PanelRail.xaml` and `PanelRail.xaml.cs` lift BethesdaMultitool's Explore > Assets layout and its two icon rails into Shared. Donor checkpoint: `7cd34b2d9436e53f4ec18feed6e1e7554971850e`. The donors originated with `slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.xaml` | the column grid, splitters, gallery card, Ctrl+Shift+T/P accelerators, preview heading, the preview pane's two page rows, rail and bottom strip (lines 51-77, 163-169, 408-425, 858-871) | `b6771544aa3ec8445d32f25df453e75abfa965beedccc28c843600881210ccd9` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Layout.cs` | pane initialization, the persisted layout and when it is saved, the rail taking the collapsed preview's column, the pane toggles and retirement | `01fa94a356004e0f04dbdf1756122f693c29fcd82c37482389105ba128bf69a6` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetExtractionSettingsPane.cs` | `SetExtractionPage` and the page part of `UpdateExtractionPanels`: heading, page visibility, the preview kept above the open page (rows 1* and 1.15*), rail checks | `44a76b8f8ab7b942d0cebca8015f84197f80d7dff9a028122145821057b65663` |
| `src/BethesdaMultitool/App/Tabs/SingleFile/WorldPanelRail.xaml` | the toggle look and Up/Down movement between the icons | `26ac5c782cf23dc397e8804c0d21b53b42bc1375c54c28d8a8a23dcdf23170ea` |
| `src/BethesdaMultitool/App/Tabs/SingleFile/WorldPanelRailController.cs` | icon flips handled through Checked and Unchecked against the state | `6ebc7c1ebbbf6328be4944df69e9372b7fbfc6c4c0e64221c3c0f8e952d14816` |

The extraction replaces the tab's partial parts with one control and three collaborators, the two fixed rails with one rail over a page list, the BMT logger with the `SettingsFailed` event, and the hard-coded settings file with the application's workflow store. The rail rule itself (BMT `Core/Ui/WorldPanelRailState.cs`) and the dragged-width decision now live in Core, `Layout/PanelRailState.cs` and `Settings/AssetPaneLayout.cs`, whose notices record them. Widths, minima, the 38-DIP rail, the accelerators, the debounced save, the rule that only a dragged width is stored, the preview shown above Extraction settings for a previewed movie (`ShowPreviewWithPage`) and the rail's behaviour are preserved. The Assets rail gains the Maps rail's Up/Down movement between icons. `PanelRailPage.cs` and `AssetBrowserLayoutAutomationPeer.cs` are authored Shared code under the repository's 0BSD terms.
