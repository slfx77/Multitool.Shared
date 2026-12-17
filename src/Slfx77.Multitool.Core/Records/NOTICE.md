# Scoped source provenance

## Record models

`RecordDocument.cs`, `RecordSection.cs` and `RecordField.cs` are the plain models of AweMultitool's `App/Records`
record view (`src/AweMultitool/App/Records/RecordDocument.cs`, `RecordSection.cs`, `RecordField.cs`), moved here so
that an application's readers can build records without WinUI; the view itself is in Shared WinUI's `Records` folder,
whose `NOTICE.md` records the rest of the donor. Donor checkpoint: AweMultitool
`d99f661968dd180ef72dcded2b99edfd799f7d87`. The donors originated with `slfx77`, written through the owner's Claude
sessions; AweMultitool is itself 0BSD, so these owned adaptations use the repository root
[0BSD license](../../../LICENSE) under the application owner's authorization.

Changed from the donors: the namespace, and the documentation names "a record view" where it named the WinUI control,
which Core cannot reference. No third-party implementation is included.
