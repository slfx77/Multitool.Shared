# Shared title bar alignment

The shell keeps the pinned SDK's `TitleBar` template, native caption insets and
automatic interactive drag regions. `IconSource` forwards the application's
native icon source; `TitleActions` holds leading navigation and
`TrailingTitleActions` uses the native `RightHeader` slot for Help. The SDK's
48-DIP minimum drag region remains between that right header and caption buttons.
No caption button or native template is copied.

Bethesda and Neversoft supply their existing application icons. AWT and Oregon
Trail keep text-only branding until their application icons are designed; the
shell does not insert a colored square or generic replacement icon.

`WindowChrome` also follows the native title bar's arranged height: interactive
48-DIP content uses the system's `TitleBarHeightOption.Tall`, while a compact
32-DIP title uses `Standard`. This keeps Help and the system caption buttons on
the same vertical centerline. The adapter observes `SizeChanged`, detaches when
disposed, and changes caption height only when native customization is supported.

Leading actions use the SDK's scoped `TitleBarContentHorizontalAlignment`
resource and their arranged position to align with the current sidebar extent.
When the sidebar is compact, the shell temporarily hides the displayed native
title if leading navigation needs the space. Its complete public `Title` and
icon remain intact, and the native title returns when the pane opens. Closed
minimal mode has no sidebar width; the retained icon takes precedence over
overlapping navigation. A half-DIP threshold avoids repeated layout writes.
Layout observation exists only while the shell is loaded.

The SDK has no title maximum-width resource. The shell constrains only the
existing native `PART_TitleText.MaxWidth`, found among the template root's direct
children. The available width subtracts measured icon and native spacing from
the sidebar extent; the native `CharacterEllipsis` behavior handles long or
pseudo-localized titles. The complete native text remains available to
accessibility, and the prior maximum width returns when leading navigation is
hidden or the shell unloads. This small template-part dependency is pinned to
WinUI 2.3.6 and requires another native check when that SDK changes.

The pinned `Microsoft.WindowsAppSDK.WinUI 2.3.6` template has `LeftHeader`,
`IconSource`, `Title`, `Content` and `RightHeader` slots. Its content is centered
by default, which caused the earlier combined Back/Forward/Help group to appear
in the middle. The new gallery fixture exercises separate leading and trailing
controls and an icon. The combined gallery build completed with zero warnings
and errors. Native geometry passed 33 assertions across eight states: expanded,
manually collapsed, reopened, compact, compact with the overlay pane open,
restored wide while still manually closed, reopened wide, and an expanded
pseudo-localized title. The final screenshot visibly shows the long title
ellipsized before navigation, with Help aligned to the native caption buttons.
The separate pointer run passed eight assertions for action clicks, dynamic
visibility, dragging, double-click maximize, restore and compact retention; its
five recorded pointer hit observations are not additional test assertions.

These receipts are `TestOutput/pending-stock-controls/`'s
`titlebar-alignment-geometry-3/receipt.json` and
`titlebar-alignment-interaction-2/receipt.json`, both for gallery assembly SHA-256
`c6cd06a4746a88e9460874f7793ad6b698dd227a6b94ac2a50f488431b13a234`.
Earlier failed geometry attempts remain preserved, including the native long
title failure that prompted the width constraint. The checks cover the pinned
default template and normal shell lifetime; an SDK or runtime-template change
requires renewed template-part and lifetime verification.

Bethesda's clean recursive checkout at application checkpoint
`a5d8cf4cccae10827a1946336670d649fc1a6a4a`, with shared commit
`257ae9e21b4d5ded956ec512ad5a11ea5abe66f7`, restored from public NuGet in locked
mode, built and published with zero warnings or errors. Its established GUI
`SkipAnalyzers=true` setting applies; this is not analyzer acceptance. The
published executable's SHA-256 is
`7bc98a94b8fe900354ea12755d2ffc992f7f7746504b1ab282829514e29449a4`.
Native checks passed expanded, collapsed, reopened and narrow layouts, retained
Help outside Explore, invoked the actual shortcuts dialog and retained the
title-bar instance. Visual review confirms that the existing full-color icon
resolves from the published bundle and appears before the title. The receipt is
`TestOutput/pending-stock-controls/bmt-titlebar-native-2/receipt.json`; the first
attempt preserves a harness failure from looking for a child navigation item
inside the closed compact sidebar. Neversoft's bitmap still requires its own
published-bundle check.

[Microsoft's TitleBar guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/title-bar)
describes these native regions and their relationship to system caption buttons.
