# Scoped source provenance

`ThumbnailGallery.xaml` and its container-recycling behavior in
`ThumbnailGallery.xaml.cs` are adapted from AWT's accepted
`src/AweMultitool/App/Tabs/TexturesTab.xaml` and `.xaml.cs`.
The donor source hashes are `fa7138feb43600bf29e857a9300d66957459592d118f584747c35ccd5e442d94` and `8f85bfb6ac8d23102a074c6e3fc731ef1b4a040a8ab95272d86baeda88c75a20`.
These two owned adaptations use the repository root
[0BSD license](../../../LICENSE), as authorized by the application owner.
The [ownership record](../../../docs/owned-source-licensing.md) and
[scoped source review](../../../docs/ownership/winui-gallery-styles-v1.json)
identify the inspected snapshots and donor history. The hashes above preserve
development provenance; they do not impose an additional attribution or license
requirement on these files.

This scope covers the gallery extraction, not every file in this directory.
Game-format decoding, source catalogs and export policy remain application adapters.

`BrowserFilterToolbar.xaml` and `.xaml.cs` are newly authored compositions of
native WinUI controls, the existing shared `BrowserViewSelector`, and the shared
localization and presentation-lifetime services. They do not copy an application
decoder or filtering implementation and use the repository's existing 0BSD
terms. The adjacent AWT MIT notice remains applicable to the gallery extraction
described above; this addition does not relicense those donor files.

`ThumbnailCacheControl.cs` is a newly authored native action over the existing
shared `ApplicationThumbnailCache`. It replaces the application-side scheduling
and presentation previously in AWE's `TexturesTab.xaml.cs` at `a6c8611`, retaining
the workflow's preview/selection behavior and moving its common captions into
Shared. The control and optional toolbar action composition use the repository's
0BSD terms; no imported cache, decoder or gallery implementation is relicensed.

`BrowserTypeFilterControl.cs` is a newly authored native presentation of the
shared portable type-filter selection. It uses the repository's 0BSD terms.
Consumer adapters retain format classification and visibility predicates; the
control does not copy or relicense an application decoder or selection engine.

# Asset tree pane provenance

`AssetTreePane.xaml`, `AssetTreePane.xaml.cs`, `AssetTreeProjection.cs`,
`AssetTreeCommands.cs` and `AssetTreeBinding.cs` lift BethesdaMultitool's Explore >
Assets tree column into Shared, over a generic application tree
(`Core/Browsing/IBrowserTreeSource.cs`).
Donor checkpoint: `a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated
with `slfx77`, and BethesdaMultitool is itself 0BSD. These SHA-256 values describe
immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.xaml` | the tree column (lines 80-161: the tree and its row template, two status lines, Open archive, Up one level) and the Alt+Up accelerator (lines 60-61) | `b6771544aa3ec8445d32f25df453e75abfa965beedccc28c843600881210ccd9` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.xaml.cs` | `SelectTreeNodeSilently`, `ShowTree`, the tree's selection and invoke handlers, `TreeNodeFor`, `PopulateTreeChildren`, `FindTreePath` | `6c417d7008dbdf062ab7a9995594cf75e56947c3af104415488440a99fcae88f` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Selection.cs` | the row check's load and click handlers | `4465a942a8c78e0571ca3778d81fd55d73181c4f2305e4eb9750d72a71cc95f2` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Archives.cs` | the double-click, `TappedAssetNode`, Open archive, `CurrentLevelOffer` (its level rule, the gallery's level else the selected row's, is `AssetTreeBinding.UpOffer`), `UpdateUpOneLevel`, `GoUpOneLevel` and the Up click and accelerator | `10b9bc8a66afc15500a1501d6d8adbe3a71fbe5b8902c2a8a21f3a1ffccf52ce` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.TypeFilter.cs` | `ApplyTreeFilter` (re-listing the listed rows and restoring the selection), `SameChildren`, `UpdateTreeStatus` | `f03e7cb19883a614ca070aee011e21ddf58837ea4c11fd2d3bdfbfa34be031c9` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Explore.cs` | `SelectVisibleTreeNode`, `BringTreeRowIntoViewAsync`, `RealizedTreeRow`, `AssetTreeRowList` and the reveal's three looks 100 ms apart | `c6630ca13eeee2f530c9b986e84d4e2610e6b9150ef27809ba13df7c69a50a7d` |
| `src/BethesdaMultitool/App/Tabs/AssetBrowser/AssetBrowserTab.Actors.cs` | `AssetTreeView_Expanding`: list the opening row's children, then ask for children that come later; `DetachActorBranch`'s order for rows that leave the tree: clear a selection on them silently, clear the rows, then drop them from the registry | `ffa5158d797b00001c11d50d0566bea27e9cadb2bb58e761b5cadc3da83443b1` |

The extraction makes the tab's partial parts one control and three collaborators.
A row's content is an `AssetTreeRow` in place of BMT's `AssetNode`, bound with
`x:Bind` casts in place of `{Binding Content.*}`, and its check state is copied
from the check owner's `Changed` notifications in place of `AssetNode.SetCheckState`.
BMT's `IsCurrentAssetNode` becomes the source's `Contains` plus the binding's
identity. The way back out of a container (`ExploreArchiveTrail.Step`) becomes the
`ContainerExitName` string, and its leaving becomes `UpRequested` with no node; the
trail itself stays in BMT. The plugin-actors expander becomes the general rule
"an expander with no children listed yet" (`HasChildren`) and the `NodeExpanding`
event, with `ShowStatus` for BMT's "listing its actors" line. `FindTreePath`'s
filter test reads the rows the pane has listed instead of BMT's
`AssetTreeVisibility`, and a refresh re-lists every listed row rather than only
folders and the actor plugin. `DetachActorBranch`'s release of actor rows becomes
the general rule that a re-listing releases the rows of children the source no
longer `Contains`, and the rows under them, in BMT's order. Up one level's choice
(the `LeaveContainer` branch of BMT's `ExploreLevels.Offer` and its visibility
rule) is Core's `BrowserTreeUp`, recorded in `Core/Browsing/NOTICE.md`; the
commands read it. The BMT logger lines are dropped, the automation
identities take a prefix (BMT's `Assets` keeps `Assets.UpOneLevel`), and the Alt+Up
accelerator can be scoped to the whole layout as BMT scopes it to its columns.
Row template, margins, sizes, trimming, the secondary-text style
(`MultitoolTabSubtitleStyle`, the same setters as BMT's `TabSubtitleStyle`), the
selection rules, the double-click, the three-state click, the reveal and both
commands' enabling, captions and help texts are preserved. The disabled Up's help
text is Shared's existing `Browser.UpAtTop`, which ends in a full stop where BMT's
does not. `AssetTreeBinding.cs` is authored Shared code apart from `UpOffer`,
which carries `CurrentLevelOffer`'s level rule. `AssetTreeRow.cs` and
`AssetTreeEventArgs.cs` are authored Shared code under the repository's 0BSD terms.

## Explore source bar provenance

`SourceToolbar.AddStandardCommands` (in `SourceToolbar.xaml.cs`), `StandardSourceCommands.cs`,
`SourceCommandOrder.cs` and `SourceContextRow.cs` lift BethesdaMultitool's Explore source bar into Shared. Donor
checkpoint: `a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated with `slfx77`, and BethesdaMultitool is
itself 0BSD. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/App/Tabs/Explore/ExploreTab.xaml` | the context row under the source commands: the wrapping, initially hidden summary and the closable status bar (lines 13-20) | `75cb0851ce2f66ec1617632545067d9df3dbc7242d818bc0d03c439740df173d` |
| `src/BethesdaMultitool/App/Tabs/Explore/ExploreTab.xaml.cs` | the command set and its icons (Open with the Open file and Open folder flyout, Reload disabled until a source is open, Load Order between them and Cancel, Cancel hidden while idle; lines 51-69), the busy rule of `SetBusy` (lines 943-950), and the summary and status display of `UpdateRecordSourceSummary`, `ShowStatus` and `ShowLocalizedStatus` (lines 659-672, 953-989) | `1131d618609ab970252bbbdaa3e15b1281e1d740abcf608c4732954370123a74` |

The extraction keeps the commands, their order, icons and states, and the row's controls. It moves the captions to
the `Source.*` keys (an application catalog entry under the same key keeps an application's own wording), gives the
commands `Explore.*` automation identities, and places an application's own primary commands before Cancel. The
Load Order command and its enabled rule stay in BethesdaMultitool. `SourceCommandOrder.cs` is a plain-value helper the
portable WinUI tests link.
