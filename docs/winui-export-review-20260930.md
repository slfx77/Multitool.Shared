# Models export code review — September 30, 2026

Applied the requested `winui-code-review` skill to the active Shared writer work
and AWE's Models export call path. This is a bounded code review, not a claim that
the entire application or all XAML has been reviewed. The narrow accessibility
change also follows the `winui-design` guidance.

## Findings and corrections

| Severity | Location | Finding | Correction |
| --- | --- | --- | --- |
| Warning | AWE `src/AweMultitool/App/Tabs/ModelsTab.xaml.cs`, `RunSourceActionAsync` | A completed conversion's detailed per-item report was shown only after job retirement/presentation succeeded. A later failure could hide successful outputs and individual failures. | Render the captured report in `finally`, retaining source revision/disposal checks and the independent outer error report. This matches the existing package-export behavior. Clear stale details when a new source action is admitted. |
| Warning | AWE `ModelsTab.xaml`, `ExportStatus`; `ModelsTab.xaml.cs`, `RunModelExportAsync` | Terminal export status was not announced while keyboard focus remained on Convert/Cancel. | Keep automatic live updates off and issue one native automation notification for the active, loaded, visible export pane and current action. Progress, localization and hidden panes stay quiet. Notification failure uses existing contained diagnostics and cannot replace the conversion result. |
| Error | Shared `SceneHierarchyArithmeticCertificate.EncloseNode` | Ideal output multiplication introduced tiny proof-rounding noise even when source arithmetic error was exactly zero, violating the documented source-error domain. | Preserve a proven zero source-error array while still enclosing the complete ideal reference. Nonzero source errors retain their existing conservative propagation. The original assertion is unchanged; 41 affected cases pass. |
| Error | Shared `BlendGrannySrtDestinationCertificate.Prepare` | Tiny matrix-key spans were rejected as unsafe easing divisors even when Blender's fuzzy key lookup returns a stored key before easing. | Admit only spans proved wholly inside that lookup branch. Keep full key-snap and loaded-subnormal charges; direct easing still refuses unsafe divisors. Original failing fixtures remain; corrected C# execution is pending. |

Both AWE findings predate this increment. Their corrections are in the canonical
AWE checkout, with its Shared pin unchanged. No additional UI-thread dispatch or
source-lease defect was found in the reviewed path: conversion/package operations
run through the existing background operations, capture input ownership before
the picker, and await job/returned-resource retirement. The original UI
continuation owns control updates.

## Evidence and limits

- Shared's six-project Release build passes with existing diagnostics plus the
  documented new Blender findings subsequently corrected in source. See
  [writer receipts and remaining checks](granny-numeric-curves.md#independent-writer-integration--september-30).
- The installed Windows App SDK 1.8 metadata contains the native
  `AutomationPeer.RaiseNotificationEvent` API used by the AWE fix.
- AWE's two-file correction is committed as `a5771b9` after the Windows build
  `PortraitPresetsAweGui01` passed. Actual startup and model/gallery interaction
  also pass after restoring the independently missing `ListPanel` resource.
  The export correction has not been exercised with a screen reader. The same
  build includes the separate portrait/cache adoption `1bd232e`, pinned to
  Shared `e558ea72`; see [the visual review](awe-visual-refresh-20260930.md).
- Shared's `c9dcf590` correction is a local checkpoint, not an acceptance result:
  `GrannyWriterBlenderBuild02` stopped before compilation at the 4 GiB gate.
  The three failing Blender managed cases and actual saved-file checks still
  need execution. All launched checks are terminal.
- No Windows App SDK analyzer injection, complete keyboard/DPI acceptance or
  screen-reader announcement is claimed by this code review. The subsequent
  visual pass establishes the specific GUI interactions described above.
- Existing invariant export identifiers and numerical reports are preserved;
  the notification uses the existing localized status caption.
