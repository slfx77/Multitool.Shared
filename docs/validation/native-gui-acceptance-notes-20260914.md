# Native GUI acceptance observations

These observations come from the source-bound [AWE panel checks](../awt-collapsible-panels-20260914.md).
They qualify test preparation and do not replace consumer behavior assertions.

- Establish an active desktop before inspecting pixels. The same owned gallery
  window was black after prolonged inactivity and rendered after guarded pointer
  input. Automation-only activity did not establish visible rendering. Record
  actual captures; process/UIA success alone does not pass visual acceptance.
- Keep UIA screen rectangles, native cursor reads and input normalization in the
  same physical coordinate space. Scope a per-monitor-aware thread context and
  restore the previous context; an application's 96-DPI value does not establish
  the helper's desktop-metric context.
- Some native point lookups report a hosting pane rather than the precise child.
  Validate the owned HWND and the current named control bounds, record the point
  result, and verify the intended action's actual effect. Do not infer a successful
  resize merely because input was delivered.
- Let successive pointer events cross the native manipulation threshold. The
  Toolkit forwards cumulative gesture deltas, and the first reported movement may
  exclude a small initial distance. Require subsequent width changes to follow
  pointer increments, record any bounded initial allowance, and use the observed
  final width for collapse/restore checks. A system drag metric is a diagnostic,
  not proof of the gesture recognizer's exact threshold.
- The retained AWE WebView can interrupt an outer-window descendant search while
  native inspector siblings remain visible. A bounded native raw-tree walk that
  skips browser descendants can retrieve their live peers. Preserve exact IDs,
  ownership, uniqueness, current visibility, pattern and retained-identity checks;
  incomplete traversal is not an accepted match. This does not prove general
  accessibility or repair the underlying provider boundary.
- For session-only layout, do not restore preference files between the first
  window and the restart being tested. Compare their bytes across both phases;
  restore the user's original files after the final owned process has exited.

Keep failed attempts immutable and describe whether the failure came from product
behavior, an unsupported test assumption, or an unresolved boundary. Use one
owned GUI process at a time, except when a test explicitly requires multiple
windows; release synthetic keys/buttons and close only owned processes.
