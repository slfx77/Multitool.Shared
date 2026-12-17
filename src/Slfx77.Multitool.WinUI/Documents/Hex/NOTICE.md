# Hex view provenance

The hex view merges BethesdaMultitool's Raw View with the Contents controls of AweMultitool, which already live in
Shared as `Documents/AssetContentView.cs`. The donors originated with `slfx77`; BethesdaMultitool is itself 0BSD and
AssetContentView is Shared code, so this owned adaptation uses the repository root 0BSD license. No third-party
source was imported. WinUI and the Community Toolkit remain separately licensed dependencies.

Source hashes identify the working snapshots read for the port; they are not claims that the source matched an
upstream commit.

| Shared file | Donor | Donor path | Source SHA-256 |
| --- | --- | --- | --- |
| `HexView.cs`, `HexKeyboardRouter.cs`, `HexPositionText.cs`, `HexPositionLine.cs`, `HexPageRenderer.cs`, `HexSourceSession.cs`, `HexRowsPresenter.cs`, `HexScrollBar.cs`, `HexScrollRange.cs`, `HexCopyText.cs`, `HexMinimap.cs`, `HexLegendBar.cs`, `HexSearchPanel.cs`, `HexSearchFeedback.cs`, `HexSearchController.cs`, `HexSearchRunner.cs`, `HexViewTheme.cs` | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml.cs` | `0ae4c947a7be240edda21f2d5ffce7ff494e00b3407d01776fe8b7d0313ac5ba` |
| `HexView.cs`, `HexRowsPresenter.cs`, `HexScrollBar.cs`, `HexMinimap.cs`, `HexLegendBar.cs`, `HexLegendPanel.cs`, `HexLegendFlow.cs`, `HexSearchPanel.cs` and `HexPositionLine.cs` layout; `HexKeyboardRouter.cs` accelerators | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml` | `158b8116778690eb2920c563ad4d677e3ebf3a31df0eabbbf616ffe57cf117ef` |
| `HexViewTheme.cs`, `HexViewThemeRules.cs` | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexViewTheme.cs` | `4274a8f0f30b7ef319c4d2556b059219aabb666c5910cf4f41a2cf53b7f6e47d` |
| `HexViewThemeRules.cs` Dark, Light and High Contrast brushes | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App.xaml` | `0ba8beb8ea88507c1e162430451e4a64a9918bfc204252ed2b61552f0f8d1915` |
| `HexSearchController.cs`, `HexSearchRunner.cs`, `HexSearchFeedback.cs` | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexSearcher.cs` | `7694d4d07f12470ddcfa3bc578895b66a38761f15b59619c62d0d5e63374ebf7` |
| `HexRowsPresenter.cs` | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexRowRenderer.cs` | `745d5414b2ce25a972f3806a73ff487762c92bb04f93dc918a321adaf3351593` |
| `HexMinimap.cs`, `HexMinimapDrag.cs` | BethesdaMultitool at `fd1a6cee3` | `src/BethesdaMultitool/App/HexViewer/HexMinimapRenderer.cs` | `e786b4818dcda7364e8ee43da49c3291b0121f2d302890986b3debeadba273e9` |
| `tests/Slfx77.Multitool.WinUI.Tests/HexViewSourceContractTests.cs` color and style scans, `tests/Slfx77.Multitool.WinUI.Tests/HexViewThemeRulesTests.cs` brush checks against the palette | BethesdaMultitool at `fd1a6cee3` | `tests/BethesdaMultitool.Tests/App/Accessibility/HexViewThemeSourceContractTests.cs` | `9b2395e571d31a750b7e483199c162e99bb37781eae1050b8b3c7799083f085a` |
| `HexViewTheme.cs` system color changes | BethesdaMultitool at `905ea8818` | `src/BethesdaMultitool/App/HexViewer/HexViewerControl.xaml.cs` | `42a3bd54c89a8f021dccc5668dda987d6932c8d187ef9ef3ebe0aa438e2b3b44` |
| `tests/Slfx77.Multitool.WinUI.Tests/HexViewSourceContractTests.cs` contrast theme checks | BethesdaMultitool at `905ea8818` | `tests/BethesdaMultitool.Tests/App/Accessibility/HexViewThemeSourceContractTests.cs` | `6027d585193a02a64c2b63a7edcd44e83a80e490d45d2c4fa80f3011664e8c56` |
| `HexView.cs`, `HexViewStatus.cs`, `HexViewStrings.cs`, `HexSourceRetirement.cs`, `HexSourceSession.cs`, `HexTextPresenter.cs`, `HexToolbar.cs`, `HexToolbarChoices.cs`, `HexSearchPanel.cs`, `HexPositionLine.cs`, `HexPositionText.cs`, `HexPageRenderer.cs`, `HexKeyboardRouter.cs`, `HexSearchController.cs`, `HexSearchRunner.cs`, `HexSearchQuery.cs` | Shared at `a936fdc06` | `src/Slfx77.Multitool.WinUI/Documents/AssetContentView.cs` | Shared code; history in Git |

`HexKeyTarget.cs`, `HexViewCommand.cs` and `HexLegendPanelAutomationPeer.cs` are authored for the merged view and
have no donor file. So are `HexColumnsViewport.cs`, `HexSideScroll.cs`, `HexSideScrollBar.cs`, `HexSearchRow.cs` and
`HexSearchRowFlow.cs`, the sideways scroll and the narrow search row of BMT review update 141, and `HexNarrowFit.cs`,
the widths that fit the whole view into a 288 DIP pane.

What came from where:

- BMT Raw View: the layout (legend, bytes with scroll bar, search bar, position line, minimap beside a splitter), the
  keys (Ctrl+F, F3, Shift+F3, Esc, Enter and Shift+Enter in the query box, the scrolling keys forwarded from the view,
  one wheel row or ten with Ctrl, Ctrl+C), the position line's text, the palette choice per element theme and High
  Contrast, the search that finds every match and steps through them with wrap-around, NavigateToOffset keeping the
  highlight, the columns' run coloring and the ASCII copy without row breaks (HexRowRenderer), the reversed row
  slider, and the minimap's well, zoom slider, two-line viewport frame and drag with the grab offset kept
  (HexMinimapRenderer).
- AWE Contents (AssetContentView): Initialize with an automation prefix and the window's localization owner, ownership
  of the source with drained retirement and retried disposal, the hidden-view rule (PresentationActivity), the
  mode, encoding, Previous, Next, offset box, Go and Cancel commands, the Text-mode page with its four extra bytes
  (shown by HexTextPresenter in AWE's read-only, no-wrap monospace box with its Boundaries tooltip), the statuses and
  the query identity (text, hex mode and encoding; the merge adds the case rule).

The merged view changes BMT in these ways: every on-screen string comes from the shared catalog (HexView.* and
AssetContent.* keys); the scrolling keys scroll only where the focused element has no use for them; a search that
reaches Core's 10,000-match cap continues from its last match; reads go through a bounded RAM cache, and a search
scan reads the source beside the view's page reads; the position line is set on every load and move, not only after
the first scroll; minimap bands show their region's label as a tooltip; the zoomed minimap does not scroll under the
pointer during a drag; the legend wraps in its own HexLegendPanel, a named group for screen readers, instead of the
Community Toolkit WrapPanel; the search bar adds AWE's Cancel and a progress bar while a scan runs; match counts are
grouped in the display culture; AWE's three rows of commands become one toolbar row that wraps in a narrow pane; in a
pane narrower than the columns, the offset, hex and ASCII columns keep their full width and scroll sideways under a
slider of their own (or with a horizontal wheel) and move to a search match's bytes, while the search row narrows its
query box, then puts the count and Cancel on a line of their own, so Search and the count stay in view;
Ctrl+F from outside the view opens the search bar instead of toggling it, as AWE's find accelerator did; a view with
no ready source leaves its keys to the focused control and the host; and Ctrl+C in the position or status line copies
that line's own selection. It changes AWE in one way: when the host's setup gives an offset base, the offset box and
the match status show the offset column's values, and the box takes them and refuses an offset outside the base
through the base plus the length.

The contrast theme rules follow BethesdaMultitool `905ea8818` ("Raw View keeps its colors under a Windows contrast
theme"). `HexViewTheme` also follows `UISettings.ColorValuesChanged`, raised off the UI thread and queued onto the
view's, because a Windows contrast theme turned on or off while the host's theme setting is Light or Dark changes no
ActualTheme; the legend, the minimap and the colored runs then repaint without reopening the view. The column styles'
`HighContrastAdjustment` is recorded in `Styles/NOTICE.md`. `HexViewSourceContractTests` carries that commit's two
checks with their near misses.
