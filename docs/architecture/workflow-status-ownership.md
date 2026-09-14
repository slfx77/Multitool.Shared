# Workflow status ownership

Design note, September 14, 2026. The source findings and sequence below describe the original `2a6e81e` / `4a50477` starting point within the existing shared workflow-context requirement. [Implementation and acceptance](../workflow-status-ownership-20260914.md) are now recorded separately: Shared `64862fdd` passes Core 673/6 and native 15/107, and AWE `3e54e624` commits the analyzer-corrected adoption. The corrected Build 2 passes with 20 emitted application warnings; scoped AWE footer/routing interaction passes 786 observations / 43 exact readings and eight separately reviewed captures. Broader request races and visual gaps remain open. Other applications retain their current pins.

## Observed source and problem

Reviewed AWE `2a6e81e3894457350ed16ce4bd41595fdeb05c06` with Shared `4a50477cf84aa1ea19525591adcfec8f1bccbb10`. The associated AWE routing GUI run passed its existing interaction checks, but screenshot review found unrelated catalog messages in the global footer: image status in Audio/Archive and sound/Gen4 status in Models. Routing acceptance does not establish correct status ownership.

| Source at these commits | Current responsibility and missing boundary |
|---|---|
| AWE `src/AweMultitool/App/MainWindow.xaml.cs:67–103` | Supplies one `WindowWorkflowContext` and unrestricted window services to the retained panes. |
| AWE `src/AweMultitool/App/MainWindow.xaml.cs:119–145` | Every status callback replaces `ApplicationFrame.StatusElement`; queued publication checks closure, but carries no workflow or source identity. |
| AWE `src/AweMultitool/App/Helpers/WindowWorkflowContext.cs:17–34` | Borrows the existing workspace, native window services and closing predicate. It creates no source or navigation owner. |
| AWE `src/AweMultitool/App/Helpers/SharedFolderBinding.cs:43–86` | Admits visible-pane catalog work through `BrowserSourceLoad` and the exact existing snapshot. Admitted scans can complete after navigation. |
| Shared `src/Slfx77.Multitool.WinUI/Workflows/WindowWorkflowServices.cs:100–128` | Forwards status and diagnostic callbacks without workflow arbitration. |
| Shared `src/Slfx77.Multitool.WinUI/Controls/ExploreShell.cs:192–196,420–485` | Owns desired presentation and successful pane activity. `SetHostActive` does not emit `NavigationSelectionChanged`; desired selection alone does not prove successful presentation after callback failure. |
| Shared `src/Slfx77.Multitool.WinUI/Shell/ApplicationShell.xaml.cs:110–119` | Exposes separate status and operation-progress targets. |

The fix belongs in shared presentation services. Canceling catalog work whenever navigation changes would alter the existing source-owned loading behavior and would not supply retained status on return.

## Bounded implementation sequence

1. Add a shared status controller retaining one last message per registered **pane ID**: either untranslated text or a resource key with copied arguments. An inactive pane updates its own slot; only the successfully presented pane supplies `Application.Status`. Archive Data/Assets use the same Archive slot. Keep storage bounded by registered panes.
2. Expose a narrow settled-presentation notification from `ExploreShell`, including host deactivation for Settings and failed/reentrant transitions. Derive it from the existing reconciliation state. Do not add a second active-pane dictionary, select navigation, or infer authority from native `SelectedItem` or visibility callbacks.
3. Supply scoped shared status services through AWE's existing contexts for Scripts, Levels, Scenes, Gen4, Models, Textures, Audio and Archive. Pickers, localization, source policy, leases, task draining and disposal remain with their existing owners. Pane failures still reach the diagnostic sink even when their display message is inactive.
4. Capture status authority when work is admitted, and check it again when queued UI publication executes. Folder work uses the exact existing session/snapshot identity, not a path or bare generation number. Never assign a late result to whichever source is current when it finishes. Preserve admitted catalog scans across navigation.
5. Preserve Models' independent direct-file catalog (`src/AweMultitool/App/Tabs/ModelsTab.xaml.cs:325–388`). Its status follows the existing catalog-request validity and latest-only scan owner. Do not bind it to an unrelated Explore snapshot or invalidate it solely because that snapshot changes.
6. On source replacement, discard only obsolete source-bound status. Avoid unconditional clearing after source callbacks: an earlier listener may already have published the new generation's scanning message. Keep per-request validity distinct from pane activation and source validity.
7. Restore the selected pane's retained status on navigation. Use the window's existing `LocalizationController` to render stored keys and arguments in the current language, preserving raw values. Settings hides pane status without erasing it. Language changes do not reload catalogs, recreate controls or restart playback. Window/source-command failures remain explicit window-owned messages, rather than acquiring a misleading pane identity.
8. Preserve independent export progress and results. AWE's existing local `ExportRun` and Archive export remain their current owners; status arbitration must not cancel them or clear their progress. Archive export intentionally retains its captured source lease and source-named results across replacement (`src/AweMultitool/App/Tabs/ArchiveTab.cs:564–590`). Preserve the separate `ApplicationShell` operation-progress targets for executable-job integration; do not treat an old-source job result as current-preview status.

## Acceptance for this change

- An inactive scan completion updates its retained slot without replacing the active footer; returning to that pane restores its latest valid message.
- Parent navigation, Archive Data/Assets overrides, Settings return and language changes preserve the correct pane identity and stored status. Repeated selection causes no new source or playback work.
- Queued old-source and superseded-request messages cannot overwrite current status, including replacement between scheduling and dispatcher execution. New-generation messages survive source-listener ordering.
- Direct Models input retains its independent authority and existing request ordering; later valid catalog replacement wins.
- Failed or reentrant presentation callbacks do not publish an unpresented pane as active. Inactive failures remain observable in diagnostics.
- Existing export cancellation, captured-source results, successful outputs, local progress and shutdown draining remain intact during navigation and source replacement.
- Extend the existing actual AWE routing GUI verification with footer assertions alongside retained-pane assertions. Validate raw text, keyed arguments and pseudo-localization without changing the existing interaction or shutdown oracles.

The design review itself performed no SDK build, GUI operation or production-source edit. Subsequent Shared implementation tests and native probe results belong to the linked exact-source report; scoped actual AWE footer/routing acceptance is recorded separately. Legacy unsolicited pose provenance and Models pre/post-load diagnostic-only failures remain explicit limits there.
