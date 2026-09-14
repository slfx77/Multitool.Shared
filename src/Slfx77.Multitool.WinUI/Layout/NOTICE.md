# Scoped source provenance

The implementations listed below retain their donor MIT terms. The repository root 0BSD license does not replace those terms. Include the applicable adjacent license files when distributing copies or substantial portions of this code.

AWT means AweMultitool (repository directory `AweMultitool`, named `JimmyPCTool` when these snapshots were taken); NMT means NeversoftMultitool. Source hashes identify the preserved working snapshots used for extraction, including local changes; they are not claims that the source matched an upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `PanelWidthClamp.cs` | AWT | `src/AweMultitool/App/Helpers/PanelWidthClamp.cs` | `fc897e82de654dfafc574f202a70e8e8d56943d01a51a53691bc26012f9e95da` |
| `PanelCollapseController.cs` | AWT | `src/AweMultitool/App/Helpers/PanelCollapseController.cs` | `4b6f1cc5b8271081e7987befdf9084dab344ac43779b87c59e31860b2d2c21e8` |
| `RoundedClipHelper.cs`, `RoundedClipAttachment.cs` | NMT | `src/NeversoftMultitool/App/Controls/RoundedClipHelper.cs` | `134e457fda7be18f0537cd4732af0c67531eb5025662508170cae3261bde75ac` |

AWT terms are retained verbatim in `LICENSE.AWT.txt`; NMT terms are retained verbatim in `LICENSE.NMT.txt`.

`PanelWidthClamp` additionally supports a two-pane layout with parent-slot width
constraints and a retained star-sized preview. This shared adaptation retains
the donor notice and leaves the original three-pane calculation unchanged.

`CollapsiblePanel.xaml`, `CollapsiblePanel.xaml.cs` and `CollapsiblePanelAutomationPeer.cs` are new shared composition
code under the repository's 0BSD terms. They reference the shared AWE card style
and controller rather than copying a consumer's panel layout. The controller and
clamp retain the donor terms above, including their subsequent ownership and
focus adaptations. This entry does not relicense imported code.

The rounded clip extraction preserves NMT's composition rectangle and resize behavior. The shared attachment adds explicit ownership: its view owner disposes the resize subscription and clip when permanently retiring that view. NMT's model and video views use this shared implementation. Audio-only transport uses the SDK's own rounded control panel with sufficient layout height and does not need a composition clip.

The shared adaptation separates application format decoding from image presentation, and preserves the applicable donor notices. No third-party decoder implementation is included in these files.
