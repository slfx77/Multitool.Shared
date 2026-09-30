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
