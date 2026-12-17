# Scoped source provenance

## Record view

The record view in this folder is AweMultitool's `App/Records` control, which draws a record in the manner of
BethesdaMultitool's record details: a title and caption, then sections under heading bands, each a list of name and
value rows in one aligned grid, every second visible row shaded, expandable rows whose children are built on first
expansion and capped at 1,000, links handed back to the host, and code values in a monospace block. AweMultitool wrote
it with WinUI and .NET types only so that it could move here for the other applications. Donor checkpoint:
AweMultitool `d99f661968dd180ef72dcded2b99edfd799f7d87`. The donors originated with `slfx77`, written through the
owner's Claude sessions; AweMultitool is itself 0BSD, so these owned adaptations use the repository root
[0BSD license](../../../LICENSE) under the application owner's authorization.

Donor paths (under AweMultitool `src/AweMultitool/App/Records/` unless named): `RecordView.cs`,
`RecordViewAutomationPeer.cs`, `RecordRowExpander.cs`, `RecordRowExpanderAutomationPeer.cs`, `RecordRowExpansion.cs`,
`RecordSectionBands.cs`, `RecordRowBanding.cs`, `RecordBandNode.cs`, `RecordChildCap.cs`, `RecordThemeColors.cs` and
`RecordLinkInvokedEventArgs.cs`; the tests come from `tests/AweMultitool.Tests/App/Records/` (`RecordChildCapTests.cs`,
`RecordRowBandingTests.cs`, `RecordRowExpansionTests.cs`) and are in `tests/Slfx77.Multitool.WinUI.Tests/`.

The three plain models (`RecordDocument`, `RecordSection`, `RecordField`) moved to Core's `Records` folder, whose
`NOTICE.md` records them, so an application's reader can build a record without WinUI. Changed from the donors:
the namespaces; `RecordView` carries `GeneratedWinRTExposedType` and the `partial` keyword the WinRT source
generator needs for a public control, as Shared's other code-built controls do; its row builders moved into the
internal `RecordRowFactory`, which keeps the view under 500 lines; the "and N more" row reads its text from Shared's
catalog (`Records.MoreRows`) through `Initialize(LocalizationController)`; the view follows a contrast theme switched
while it is shown; a failed theme colour lookup returns the documented fallback from inside its handler instead of
an empty handler; and the glyph test reads each chevron through `Assert.Single`, as Shared's xUnit analyzers ask.
Rows, banding, expansion and links behave as in the donor. No third-party implementation is included. The existing
WinUI `**/NOTICE.md` rule includes this provenance in package, build and publish output.
