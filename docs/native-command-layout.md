# Native scene command layout

The native preview uses the shared `ResponsiveCommandPanel` for source selection,
camera commands and rendering commands. Each group keeps its existing native
controls, automation identities and owners. Commands wrap at their natural widths;
an oversized group is measured at the available width so its commands and status
text can wrap within it. Collapsed controls do not reserve a gap. A normal-width
English toolbar remains one row.

The layout adds no source, camera, playback, localization or capture owner. It
does not recreate controls, move them into popups, or change their reading/tab
order when captions grow. Existing native flyouts and control templates remain.
Map mode still hides the same scene controls. An individual control's native
minimum width remains a lower bound on the usable host width.

Canonical implementation: `c534cd43029276115408797f6b48fed601e738c3`.
AWE implementation: `e0de00dfc61d1e7d7c0d07fcab475e94e65d9b3d`, exact scoped
Shared pin `177aea09de733490e6393c0f6e17001c95ac379b`. The four changed paths
are source-identical to canonical Shared. Pending Granny writer changes remain
outside this application pin.

## Review and validation

Independent source review found no required correction. The native layout keeps
inherited themes and flow direction, existing accessible command names, and all
original event and disposal paths. Each measure/arrange pass visits the short
child collection once with constant auxiliary space; measurement additionally
pays the native cost of each child, twice for an oversized child.

`NativeCommandAweBuild01` passes locked incremental Release with Full analysis:
104 existing WinUI warnings, 104 existing Direct3D12 warnings, zero application
warnings and zero errors. The new panel introduces no analyzer finding; the two
existing findings in `NativeSceneRenderControls` are in unchanged method bodies.
Core and Media payload hashes are unchanged from `BrowserToolbarAweBuild03`.

The first two UI scripts stopped on harness ambiguity: a tooltip added another
PopupHost, then the expanded native ComboBox appeared twice in the main window's
automation tree. Both receipts remain intact. The corrected script selects a
popup by the exact expected automation identity and checks the already-selected
row within that popup before closing it. No product change was needed for these
automation failures.

The third script incorrectly compared the ComboBox's expanded automation outline
against the viewport edge. Its 4-pixel outline fits inside the preview card's
existing 8-pixel inset. The final assertion uses that actual card boundary and
retains pairwise command-overlap checks. `NativeCommandAweUi03` is preserved.

`NativeCommandAweUi04` passes on the actual AWE process from Build01. The five
camera/render commands occupy one row in English, two rows with expanded
pseudo-localized captions, and one row after restoring the system language.
Fly mode and wireframe remain selected through language changes; the native
View menu still works. Orbit and solid rendering are restored afterward.
All three screenshots have been visually inspected in the
[current review](awe-visual-review-20260930.html#native-commands).

`NativeCommandAweGui01/acceptance.json` ties the process and screenshot checks
to the built application hash and exact pin. Source request 1, sample revision 2,
camera pose and lens remain unchanged throughout. Normal closure returns zero,
with zero graphics leases, owner cleanup failures or dropped trace events.

The scene is the existing synthetic authored-camera fixture. Physical keyboard
and dragging remain unverified because foreground activation was unavailable.
Narrow/wide breakpoints, RTL, high contrast, text scaling and map-mode reflow
remain validation gaps. No unchanged rendering or export suite was rerun for
this layout-only consumer change. [Callable review](complexity/native-command-layout.json)
records source hashes and costs for the five changed/added methods.

This component does not establish clean recursive builds, release readiness,
game rendering parity, or completion of the AWE migration.

## Overlay strips (October 21, 2026)

At the owner's request (October 14, 18 and 21: the statistics over the top of the 3D
view and the text explaining the controls over its bottom, each on a slightly
darkened background, hideable and shown by default; "The controls shouldn't be an
overlay over the render at all"; a ^ or V to expand a strip that would need more
than one line), `NativeScenePreview` keeps the layout above and places its viewport
in one internal panel, `NativeSceneOverlayStage`, which lays two one-line strips
over the viewport's edges.

- The command panel above the viewport gains the Overlays button
  (`SceneOverlay.Options`) after the render commands. Its menu shows or hides each
  strip ("Show statistics", "Show controls help"); H toggles both while the viewport
  or a strip's chevron has keyboard focus, with the capture shortcut's admission
  (not a repeat, the window in the foreground, no Control, Alt or Shift). The state
  is `ShowStatistics` and `ShowControlsHelp` (default true);
  `OverlayVisibilityChanged` reports every change once; Shared never persists it.
  In map mode the button is hidden with the camera and render commands and neither
  strip shows.
- The Statistics strip lies over the top of the viewport: the document name, trimmed
  first, and `SceneStatistics.Values`, the nodes, triangles and distinct textures
  the adopted scene draws at rest (`Core/Presentation/SceneDrawStatistics`, counted
  off the UI thread before preparation; a scene choice counts its own roots).
- The controls help strip lies over the bottom of the viewport:
  `SceneInspection.Prompt`, the text the inspection row showed before, or
  `SceneInspection.AuthoredCameraPrompt` while an authored camera is followed. The
  same text is the help text of the view and of its mounted viewport, the control
  that takes keyboard focus. It names the camera's mouse actions; when they change,
  the prompt changes with them. While the strip is hidden, the inspection row below
  the viewport says when an authored camera is followed. Status and error lines
  stay outside the viewport.
- Both strips use `MultitoolSceneOverlayStripStyle` (60% black, the window color in
  high contrast) with dark-theme text and show one line. A strip overflows when its
  text's natural one-line width exceeds the strip's width less 16 DIP of padding
  (`Core/Presentation/SceneOverlayStripLayout`); its text then makes room for a
  chevron at its trailing end (24 DIP, or one text line if taller, plus a 4 DIP gap)
  and is cut: the document name trims first and is left out when narrower than the
  chevron, and counts that still fit stay whole, so the chevron shows exactly when
  the text is cut. While the text fits, each segment is laid out with the line's
  spare width beside it, so no rounding can show an ellipsis there. The chevron
  (top: U+E70D, U+E70E when expanded; bottom: U+E70E, U+E70D when expanded) is a
  button named "Expand ..." or "Collapse ..." that shows every line, up to 40% of
  the viewport's height and never less than one line, and collapses the strip
  again; it stays at the strip's fixed edge, and its tooltip names its action and
  repeats the strip's whole text, which the line or the height limit may cut. In a
  viewport under about 115 DIP high the limit leaves one line, so a press only
  records the expansion for a larger viewport. A strip that fits shows no chevron
  and keeps its text at full width. Expansion is per strip and preview, collapsed
  at first and never persisted. The cap is each strip's height constraint, so it
  follows the viewport's height, also in a host that measures the preview without
  a height or width limit, where the stage corrects it once from its arranged size,
  whether that grew or shrank.
- Only the chevrons take input over the viewport: the strips' text and background
  are not hit-testable, so a drag that starts on them turns the camera and a click
  picks the part beneath. Tab and the reading order follow the screen: the commands,
  the Statistics chevron, the viewport, the help chevron, then the rows below; strip
  text has no tab stop. A chevron that disappears while it has focus hands focus to
  the viewport first, while the viewport is shown; map mode, entered from the view
  mode selector, collapses the viewport with the strips and leaves focus to WinUI.
- The stage measures as the viewport (as the map in map mode), so no strip,
  expansion or toggle changes the viewport's size or the camera aspect. Captures
  read the native frame without the strips.
- The inspection row below the viewport keeps its height but stays empty until there
  is something to inspect: `NativeScenePreview` sets the internal
  `NativeSceneInspectionControls.ShowsIdlePrompt` false, and the row's details
  button keeps its place while hidden, so a pick never resizes the viewport. The
  button stays shown while its flyout is open; once the flyout has closed with
  nothing left to inspect it hides again, handing keyboard focus to the viewport
  first. `DiagnosticControls` is bound, localized and disposed by the presenter but
  not placed; a host that wants the notes summary places it.
- New automation identities under the preview's prefix: `.Statistics`,
  `.Statistics.Caption`, `.Statistics.Values`, `.Statistics.Expand`,
  `.ControlsHelp`, `.ControlsHelp.Text`, `.ControlsHelp.Expand`, `.Overlays`,
  `.Overlays.Statistics` and `.Overlays.ControlsHelp`. Every earlier identity is
  unchanged.

The ControlGallery's `--native-scene-selection-probe` checks this layout (see its
README). Pointer input, H and Enter or Space through physical keys, right-to-left,
fractional display scales and large text scales remain gaps, and so does an
ExpandCollapse pattern on the chevrons: screen readers learn the state from the
switched name, as with the map legend and the collapsible panels. The [callable
review](complexity/scene-preview-overlays-20261019.json) is written from the
qualified tree after the gate.

## Picture-first layout (December 7, 2026)

At the owner's request (December 7, 2026: "The entire interface (shared?) should be
updated to replicate BMT's") a host may lay the preview out as BethesdaMultitool lays
out its viewer: nothing fixed above the picture, the wireframe toggle on the picture,
and Save image and the camera commands in a Render pane beside it. For a host that
opts in, this request overrides the October 18 rule quoted above ("The controls
shouldn't be an overlay over the render at all") and the gallery README's "buttons
remain outside the scene viewport": two buttons then lie over the render. Nothing
changes for a host that makes none of the calls below. AWE and every other existing
host keep the layout of the sections above, identities included, until they opt in.

The calls, each one way and safe to repeat, in any order:

- `NativeScenePreview.MoveCommandsOntoPicture()` moves the wireframe toggle and the
  Overlays button out of the command row into a `ResponsiveCommandPanel` that the
  overlay stage lays over the viewport's top right corner. The panel lies below the
  Statistics strip, not on it: its top is 8 DIP below the strip's shown height (8 DIP
  below the viewport's top edge while the strip is hidden), so it moves down when the
  strip expands and never covers the counts or the strip's chevron. Its right edge is
  8 DIP inside the viewport's. It ends 8 DIP above the controls help strip and is cut
  off rather than laid over a strip when the strips leave it no room
  (`Core/Presentation/SceneOverlayCornerLayout`). It is measured after the strips and
  never changes the stage's desired size, the viewport's size or the camera aspect;
  captures read the native frame without it. In map mode it is hidden with the camera
  commands. `CommandsOnPicture` says whether the call was made.
- `NativeScenePreview.DetachCameraControls()` takes the camera commands out of the row
  and returns them (`CameraControls`). `NativeSceneRenderControls.DetachCaptureCommand()`
  does the same for Save image and its status line, as before. The presenter keeps
  both bound, localized and disposed. `NativeSceneRenderControls.DetachWireframeToggle()`
  is the call `MoveCommandsOntoPicture` makes; a host with its own place for the
  toggle may call it instead, and must then not call `MoveCommandsOntoPicture`.
- `SceneRenderPane` (in `Slfx77.Multitool.WinUI/Rendering`, so a viewer that does not
  use the Direct3D 12 preview can host it too) shows what the host gives it under
  three headings: `Capture`, `Camera` and `Output`, the host's own export settings. A
  section without content, or whose content is collapsed, is collapsed with its
  heading. `UnavailableReason`, the host's own translated text, replaces the capture
  content while the shown viewer cannot save its picture.

After the first of these calls the command row takes room only while one of the
commands left in it is shown: with the view mode and scene selectors hidden and the
render controls emptied, the row and its 8 DIP margin collapse and the picture starts
at the preview's top edge. A host that leaves the camera or Save image commands in the
row keeps the row.

`NativeSceneRenderControls.WireframeChanged` is raised after `Wireframe` changed
value, whether the user pressed the toggle or the host set the view's wireframe. A
host with 3D surfaces the Shared toggle does not reach (a web viewer, a world viewer)
applies the value to them from this event. While the native preview is hidden its
toggle is hidden with it, so such a host keeps a wireframe control of its own on those
surfaces and sets the value on the native view when that view is shown again.

Tab and reading order with the commands on the picture: the command row while it
shows, the Statistics chevron, the wireframe toggle, the Overlays button, the
viewport, the help chevron, then the rows below. The on-picture panel has no
background, so only its two buttons take input from the viewport.

Automation identities: the panel is `<prefix>.Corner`; on the picture the toggle is
`<prefix>.Wireframe` (it is `SceneRender.Wireframe` while it lies in the row); the
Overlays button stays `<prefix>.Overlays`. The pane is `SceneRender.Pane` with
`SceneRender.Pane.Capture`, `SceneRender.Pane.Camera` and `SceneRender.Pane.Output`,
each heading with `.Heading`, and `SceneRender.Unavailable` for the reason; a window
with more than one pane gives each its own `AutomationPrefix`. The headings are the
shared texts `SceneRender.Section.Capture`, `SceneRender.Section.Camera` and
`SceneRender.Section.Output`. Panels have no automation peer, so `<prefix>.Corner` and
the pane's section identities are read in process, as the probe reads them, while the
buttons and the headings are visible to UI Automation.

The placement is lifted from BethesdaMultitool; the NOTICE files beside the code name
the donor files and commits. The ControlGallery's `--native-scene-selection-probe`
ends with this layout, and `--native-scene-picture-layout-probe` shows it alone and
stays open for a screenshot (see its README). Not checked: the keyboard focus walk,
popups and pointer input with the commands on the picture, and a viewport so small
that the strips leave the commands no room.

## Preview messages (December 7, 2026)

The six-milestone plan replaces the applications' web viewers with native rendering
(owner, December 7, 2026: a guest without WebView is more reason to build out Shared's
renderer). Their own text lines were the only place a refusal could be read.
`NativeScenePreview.SetMessage` gives every host one message surface on the Shared
preview instead, so that BMT's status line under its preview and NMT's refusal reasons
become one Shared control.
A message (`Core/Presentation/ScenePreviewMessage`) holds the host's texts, already in
the display language: a one-sentence `Summary`, an optional `Reason` over one or more
lines, the `NotDrawn` list naming each part a picture leaves out because its behaviour
is not understood, and `IsLoading` for a progress ring beside the summary. Setting an
equal message changes nothing; null removes it.

Placement follows the owner's October request that no note lies over the preview, as
for `DiagnosticControls` (`Core/Presentation/ScenePreviewMessageLayout`): while nothing
is presented (the view collapsed or empty, the map hidden) the message takes the
viewport's place, centred and at most 560 DIP wide, drawn under any commands the host
moved onto the picture so they stay usable; while a picture or the map shows it lies in
its own row at the bottom of the preview, at most 40% of the preview's height, and
scrolls beyond that. Nothing in it takes keyboard focus, and a host that sets no
message is laid out as before. The presenter clears the message when it adopts a
scene, a scene choice included, just before the view takes the viewport's place; a host
sets again a message that still applies after adoption. Presenter retirement releases
the panel's own captions (`SceneMessage.NotDrawn`, `SceneMessage.Loading`,
`SceneMessage.Name`) as the overlay strips release theirs; the host's texts stay as
shown.

Automation identities: `<prefix>.Message` for the panel, with `.Summary` (a polite live
region), `.Reason`, `.NotDrawn` and `.Loading`. `.NotDrawn` is a panel and is read in
process; the others are visible to UI Automation. The ControlGallery's
`--native-scene-selection-probe` checks the message in the viewport's place with
nothing presented, its clearing by an adoption, its row below a picture and the room it
gives back (`scene-message-*`), and in the picture-first layout both probes reach
(`--native-scene-picture-layout-probe` shows only that) that the commands on the
picture stay over it and take their hits. Not checked yet: the GUI
walk of a refused row on the guest and the screen reader's reading of the live summary.
