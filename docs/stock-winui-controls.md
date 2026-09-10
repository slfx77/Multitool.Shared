# Stock WinUI control audit

The shared GUI should compose existing WinUI controls and keep custom code for
source identity, game data, rendering fidelity and lifetime management. The
current dependency is `Microsoft.WindowsAppSDK 2.4.0`, which resolves
`Microsoft.WindowsAppSDK.WinUI 2.3.6`. Direct inspection of that package's
`Microsoft.WinUI.dll` metadata confirms `TitleBar`, its content/header properties,
`AutoRefreshDragRegions` and `RecomputeDragRegions`; its accompanying XML comments
do not list the newer control.

The shared shell now uses native `TitleBar`, replacing the fixed 40-pixel Grid
and guessed 140-pixel caption padding. Native layout supplies caption insets,
compact/expanded height, RTL layout and interactive drag regions. The existing
`TitleActions` property retains its application controls through one presenter;
an empty value leaves native Content null. Automatic drag-region refresh covers
BMT's back/forward visibility changes and live text changes. `NavigationView`,
the workspace, existing Settings destination and application handlers are
retained. The generated control gallery passed actual mouse clicks on retained
and dynamically shown actions, native caption dragging, caption double-click
maximize, restore and an 800-pixel same-instance action check. This shared-control
gate does not replace each application's native acceptance.
[Microsoft TitleBar guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/title-bar)
and [Microsoft implementation](https://github.com/microsoft/microsoft-ui-xaml/blob/main/controls/dev/TitleBar/TitleBar.cpp).

`WindowChrome` still connects `Window.SetTitleBar` and the supported backdrop.
Its app-theme caption-color refresh remains because the system caption buttons
belong to `AppWindowTitleBar`, outside the native control's theme-aware content.
Native title-bar layout replaces the old geometry, not that separate window
responsibility. [Microsoft title-bar customization](https://learn.microsoft.com/en-us/windows/apps/develop/title-bar).

The four Explore source headers now adopt shared `Browsing.SourceToolbar`,
composing `CommandBar`/`AppBarButton` dynamic overflow and a read-only source
TextBox. Each app registers its existing handlers, resource keys and automation
IDs. BMT retains its Open flyout, record selector and source InfoBar; NMT retains
dependency tools. The app still controls enabled/cancel states and publishes
the exact source path; localization only updates captions. A labeled source field
now fills the space beside the native command strip, using the shared default
TextBox style. The Grid reserves up to 240 pixels for actions and lets native
dynamic overflow handle narrower widths. Primary action icons occupy 40 pixels;
overflowed commands return to automatic width for their complete labels. Full
paths remain selectable/copyable with a tooltip. There are no copied templates or
per-app resize calculations. The command's native Loaded event refreshes width
when it moves between presenters: `IsInOverflow` is computed from native command
membership, so a dependency-property callback does not observe that move.
[Microsoft AppBarButton implementation](https://github.com/microsoft/microsoft-ui-xaml/blob/main/dxaml/xcp/dxaml/lib/AppBarButton_Partial.cpp).
The prior synthetic gallery destination passed
21 native checks. The revised source row passes 31 checks covering narrow overflow
and repeated wide restoration, caller-owned enabled state, actual callbacks and
keyboard Enter, raw-path retention, existing path/context control identities,
live-language refresh, expanded path width and compact action spacing. Native
screenshots verify complete overflow labels and the labeled source field. Each
consuming application's source operations still require its own native acceptance. Existing
category `DropDownButton` → `Flyout` → `CheckBox` composition already provides
stock interaction. [CommandBar guidance](https://learn.microsoft.com/en-us/windows/apps/design/controls/command-bar).

Images already use native Image, ScrollViewer, ComboBox, CheckBox and ProgressRing.
Ordinary touch/wheel/keyboard/pinch manipulation belongs to ScrollViewer or
ScrollView. Optional mouse dragging and game-specific pixel-exact sizing are
separate policy; nearest-neighbor/device-pixel rendering and the alpha background
must remain faithful when simplifying ordinary viewport code. Shared thumbnail
decoding, cancellation and bounded caching are data work behind native item
controls. [Scroll controls](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/scroll-controls).

NavigationView, settings ComboBoxes/InfoBar/ScrollViewer, ProgressBar and native
TreeView/ListView/GridView are already stock composition. Preserve virtualized
containers and keep checked export identities separate from preview focus;
TreeView's built-in multiselection does not encode archive provenance or retained
hidden selections. Use InfoBar for a typed operation failure when appropriate;
ordinary terse status need not become a notification.
[Virtualization guidance](https://learn.microsoft.com/en-us/windows/apps/develop/performance/optimize-gridview-and-listview).

The shared settings page places its 24-pixel inset inside the scroll content.
The pinned native ComboBox template draws its keyboard-focus highlight four
pixels outside the field. Applying padding to ScrollViewer instead clips both
horizontal edges of that highlight, even though the field's measured bounds do
not change. A padded content Border leaves room for the complete native focus
outline and retains the existing field alignment, selectors and event handlers.
The captured Bethesda baseline reproduces this with actual Tab/Shift+Tab input.
Native checks of the revised shared control retain the same field bounds in dark
and light themes and a 760-pixel pseudo-localized window; exact-window screenshots
verify that all four rounded focus corners remain visible. Consumer adoption and
build checks remain separate from this shared-control gate.

`NativeMediaPreview` composes `MediaPlayerElement` and the SDK transport template.
The pinned WinUI transport has no public casting-visibility switch, so a small
template-part hook removes `CastButton` after the SDK initializes its command bar.
The native template, commands, clock and accessibility peers remain SDK-owned.
Audio-only presentation reserves 72 pixels for the stock panel and its margins,
which preserves the rounded top corners without an extra composition clip.
Forty-four native gallery checks cover transport behavior, source replacement,
template reapplication, casting removal, compact sizing and stopping on pane
departure. Separate native checks verify volume-popup dismissal through pointer
and UI Automation navigation and the shared presentation lifecycle. Application gates and
the explicit external MCI backend remain separate. See the
[playback boundary](playback-transport.md) and Microsoft's
[media-control guidance](https://learn.microsoft.com/en-us/windows/apps/develop/ui/controls/media-playback).
