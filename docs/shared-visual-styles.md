# Shared visual styles

AWT supplies the appearance for all four applications: dark section backgrounds,
subtle light borders, rounded corners and narrow draggable gaps. The shared
dictionary preserves AWT's card colors and eight-pixel corners. Light and high
contrast themes use the corresponding shared brushes. Applications retain their
own content and specialized rendering surfaces inside these containers.

Import `Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml` once in the application's
merged dictionaries, before application styles. It imports `PlatformStyles.xaml`,
which resolves the native WinUI and Toolkit defaults within the same dictionary.
Applications do not need a second `XamlControlsResources` instance.

| Resource | Use |
| --- | --- |
| `MultitoolCardBorderStyle` | Section containers; applications may retain their existing padding |
| `MultitoolIoTextBoxStyle` | Workflow path fields, based on `DefaultTextBoxStyle` |
| `MultitoolIoSectionGridStyle`, `MultitoolIoLabelStyle` | Spacing and label alignment for file input and output fields |
| `MultitoolTabHeaderStackPanelStyle`, `MultitoolTabSubtitleStyle` | Tab headings and their theme-aware subtitles |
| `MultitoolColumnHeaderGridStyle`, `MultitoolListItemRowGridStyle` | Column headers and row spacing for file listings |
| `MultitoolSelectButtonsPanelStyle` | Horizontal button groups for checking and clearing selections |
| `MultitoolContentDialogStyle` | Derived dialogs, based on `DefaultContentDialogStyle` |
| `MultitoolColumnSplitterStyle` | Eight-pixel column gap, vertical native grip |
| `MultitoolRowSplitterStyle` | Eight-pixel row gap, horizontal native grip |
| `MultitoolSceneOverlayScrimBrush` | The scene preview's overlay strips (Statistics and controls help): 60% black (`#99000000`) in Dark and Light, the window color in high contrast; strip text and chevrons use the dark theme |
| `MultitoolSceneOverlayStripStyle` | A `Border` on that scrim; its theme resource setter follows a theme change, which a brush read once in code would not |

Keyed control styles inherit their native default styles. Omitting inheritance
can discard corner radii and other defaults even when a fallback template still
renders. Derived ContentDialog classes require their native style explicitly;
Bethesda's keyboard-shortcuts dialog uses the shared dialog style for this reason.
[Microsoft derived-dialog guidance](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.contentdialog?view=windows-app-sdk-1.8#derived-controls-with-winui-styles).

The splitter styles inherit `DefaultGridSplitterStyle` from the exact pinned
`CommunityToolkit.WinUI.Controls.Sizers` package. The package's `SizerBase.xaml`
dictionary supplies pointer manipulation, keyboard input, focus, cursor and
interaction states. The shared styles change gap sizing and grip padding; they
do not copy templates or implement dragging. Grid row/column definitions continue
to own application-specific minimum and maximum sizes. The native implementation
rejects out-of-range resize steps rather than snapping them to a boundary.
[Toolkit GridSplitter guidance](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/windows/sizers/gridsplitter).

The control gallery's Layout destination mounts the actual shared resources and
retains search text, selection and resized panes across navigation. It includes
both splitter directions, editable and read-only text fields, and a derived Help
dialog. Native checks must cover pointer and keyboard resizing, size constraints,
dark/light appearance, rounded dialogs and state retention. A successful XAML
compile alone does not establish resource lookup or interaction behavior.

Application adoption is tracked separately from gallery validation. Common styles
do not frame an existing application pane until that pane actually consumes them.
The broader viewer/controller consolidation remains in the
[component ledger](shared-foundation.md).

The Windows gallery build and locked restore passed with zero warnings/errors.
The native `gallery-styles-native-7` receipt records 31 observations, including
actual pointer movement in both directions, eight-pixel keyboard steps, size
constraints, retained input/selection, rounded fields and derived dialog opening.
The source boundary includes explicit XAML hashes and matching assembly/PDB
documents. Earlier SetCursorPos-based drag observations failed; the final check
uses native SendInput and verifies the cursor, button and hit-test state.
Visual review confirms the shared cards and field corners in both themes. The
detached gallery dialog still follows the system theme after the window changes
to Light; dialog owners must explicitly propagate their window's theme. That
remaining host fix is separate from the accepted native dialog template.
