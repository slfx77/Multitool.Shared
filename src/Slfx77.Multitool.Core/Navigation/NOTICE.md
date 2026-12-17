# Record navigation provenance

`RecordNavigationHistory.cs`, `RecordNavigationAuthority.cs` and `RecordNavigationTicket.cs` lift the Back and
Forward history and the publication authority of BethesdaMultitool's record document into Shared. Donor checkpoint:
`a7d681a84a9aa2b29f342e483829e0409b8b92fc`. The donors originated with `slfx77`, and BethesdaMultitool is itself
0BSD. These SHA-256 values describe immutable Git blobs at that checkpoint:

| Donor path | Lifted part | SHA-256 |
| --- | --- | --- |
| `src/BethesdaMultitool/Core/Ui/RecordNavigationHistory.cs` | the history: the 100-entry back list, a push clearing Forward, moves keeping the current location, stale-source entries dropped, the pending origin of a waiting link | `b804f9d1661c23f05e6951dd40e8fd86352bb95c4f372d5a625c53cccfdd2ca9` |
| `src/BethesdaMultitool/Core/Ui/RecordNavigationAuthority.cs` | the ticket and the authority: Begin, Supersede, RenewSource, IsSourceCurrent, MayPublish | `049d1767f1a666537276bc9328504bd8be486c6801dafabe9504f09f59b1cb9e` |
| `src/BethesdaMultitool/Core/Ui/ExploreViewPolicy.cs` | `OwnsRecordNavigation`: the buttons follow the presented record pane (lines 23-29), now the owner's `IRecordHistoryOwner.OwnsRecordNavigation` | `d95bbddb1036ea9969007f4c189e9ebb63cddd3e5ce876b33a670662f5a087f2` |
| `tests/BethesdaMultitool.Tests/Core/Ui/RecordNavigationHistoryTests.cs` | the cases of `Core.Tests/RecordNavigationHistoryTests.cs` | `f3ceef253f66d865b6a2b3271bf08464f5dd071e13ec632e7f14c75c1468167f` |
| `tests/BethesdaMultitool.Tests/Core/Ui/RecordNavigationAuthorityTests.cs` | the cases of `Core.Tests/RecordNavigationAuthorityTests.cs` | `1682aed52e8c63dc6563f8d3489c3252b2216b26368da6edaab61933e767cedd` |

The extraction makes the types public, puts the ticket in its own file, keeps every rule and limit, and keeps the
history generic over its location type, so an application can key it by a string record key (as the tests do) or by
its own location record. `IRecordHistoryOwner.cs` is new Shared code under the repository's 0BSD terms that carries
the `OwnsRecordNavigation` rule above as a contract: the window's Back and Forward buttons read it, replacing BMT's
`MainWindow.SetNavButtonStates` call from the record tab.
