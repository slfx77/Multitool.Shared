# Explore shell provenance

`ExploreSourceDrop.cs` and `ExploreShell.EnableSourceDrop` (in `ExploreShell.cs`) lift BethesdaMultitool's
drop-to-open into Shared. Donor checkpoint: `a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated with
`slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/Explore/ExploreTab.xaml` | the drop target on the Explore root (`AllowDrop`, `DragOver`, `Drop`; line 9) | `75cb0851ce2f66ec1617632545067d9df3dbc7242d818bc0d03c439740df173d` |
| `src/BethesdaMultitool/App/Tabs/Explore/ExploreTab.xaml.cs` | `Workspace_DragOver` and `Workspace_Drop`: accepted as a link captioned Open only while Open is enabled, the first item opened, a read failure shown as an error, an item without a path on disk shown as information (lines 204-264) | `1131d618609ab970252bbbdaa3e15b1281e1d740abcf608c4732954370123a74` |

The extraction keeps the rule and the messages, takes the Open rule as the application's `canOpen`, shows the two
failures in the Shared `SourceContextRow`, and raises `ExploreShell.SourceDropped` where BMT called its opening path.

`ExploreRouteSelector.cs`, the in-view route selector, and `ExploreRouteRegistration.InView` are authored Shared code
under the repository's 0BSD terms; BethesdaMultitool has no in-view selector. They use the stock native SelectorBar.
