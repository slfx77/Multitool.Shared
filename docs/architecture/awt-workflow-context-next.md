# AWE workflow context: next implementation boundary

The scoped seven-pane service injection described below is now implemented and
verified at AWE `0f63980` / Shared `02ef900`. See
[the current consumer evidence](../awt-window-workflow-context-20260914.md).
The bootstrap, detached-label and viewer-global boundaries were subsequently
implemented and verified at AWE `14257e3` / Shared `448d822`; see
[the follow-up evidence and limits](../awt-window-localization-20260914.md).
These historical notes retain their original proposed type names. The implemented
application context is now `WindowWorkflowContext`. Full live option captions,
shared collapsible panels and workflow registration remain outstanding.

These are implementation notes for the existing
[shared workflow design](shared-workflow-design.md), not a replacement plan.
They cover window service injection into AWE's seven folder bindings. They do not
change the migration order, registration coverage, renderer admission or release
requirements.

Reviewed application source:
`ef8e9791d7916dc609c4e321a42653887f310487` in
`C:/dev/Multitool-validation/20260912-integration/AweMultitool`, with Shared pinned
to `281c7ababbbcf8d6ae3a1b92e5488fd418a00f38`. The checkout was clean during this
read-only review. No build, test or desktop interaction was performed for these
notes. Proposed types below are not implemented at these commits.

## Smallest useful change

Inject one window-owned service object and the existing `ExploreWorkspace` after
`MainWindow.InitializeComponent`, before shell selection or any pane's `Loaded`
work. Keep the existing parameterless XAML constructors and retained pane
instances. Keep source opening policy in `ExploreWorkspace`; do not add another
session, generation counter, router or pane lifetime owner.

The portable `BrowserSourceLoad` extraction has already landed in this checkpoint.
Its task coalescing, lease ownership, retry and failure behavior should remain
unchanged by this step. `SharedFolderBinding` remains the application adapter
between that shared loader, AWE's workspace and WinUI visibility.

Suggested minimal interfaces and files:

| File | Responsibility and proposed API |
| --- | --- |
| Shared `src/Slfx77.Multitool.WinUI/Workflows/IWindowWorkflowServices.cs` | Borrowed window services: `LocalizationController Localization`, `Task<string?> PickFolderAsync()`, `Task<string?> PickFileAsync(IReadOnlyList<string> extensions)`, `SetStatus(string)`, `SetStatusResource(string, params object?[])`, and `ReportFailure(string workflow, Exception)`. No application types or source replacement methods. |
| Shared `src/Slfx77.Multitool.WinUI/Workflows/WindowWorkflowServices.cs` | The reusable native picker implementation initialized with the owning window handle; forwards status and diagnostic callbacks supplied by the application. Keeps existing stock WinRT pickers and extension filters. The service borrows its localization, window and callbacks; it does not dispose the session, controller or panes. |
| AWE `src/AweMultitool/App/Helpers/FolderWorkflowContext.cs` | A small immutable application composition with the existing `ExploreWorkspace Workspace` and `IWindowWorkflowServices Window`. This is the only new type that needs AWE's concrete workspace. Do not duplicate `Workspace.Session` as independently replaceable state. |
| AWE `src/AweMultitool/App/Helpers/SharedFolderBinding.cs` | Require the explicit context in its constructor. Replace the singleton workspace lookup, folder picker and diagnostic sink with that context. Preserve `Sync`, `EnsureLoadedAsync`, source identity checks, observer deduplication, visibility subscription and disposal behavior. |
| AWE `src/AweMultitool/App/MainWindow.xaml.cs` | Create the service from this window and its existing status/localization owners, compose the context, and call `BindWorkflow(context)` on the seven already-created panes. Keep `WindowLifetime` and ordered resource retirement. |
| AWE `src/AweMultitool/App/Tabs/{Scripts,Levels,Scenes,Gen4,Models,Textures,Audio}Tab.xaml.cs` | Store the borrowed context through an internal `BindWorkflow` method. Use it when the current `Loaded` handler creates the binding, and for Audio/Textures toolbar localization. Models' existing `EnsureFolderBinding` uses the same stored context for ordinary and parity startup. |

`BindWorkflow` should reject a different owner after binding and reject use after
disposal. It should attach the existing localization controller explicitly to the
pane with `Localization.SetContext(this, context.Window.Localization)`. It should
not scan, pick an input, select a navigation destination, recreate controls or
dispose borrowed services. A repeated call with the same owner may be idempotent;
it must not add duplicate subscriptions.

Status messages must preserve the existing resource key and captured arguments.
Passing already translated text instead of the current `SetStatusResource` call
would lose immediate language updates. Keep raw status paths for source values
and existing messages that already use them. The application diagnostic callback
must preserve its console prefix and localized error resource without forwarding
back through the singleton-based `TabChrome.Report` implementation.

## Initialization order

1. Preserve construction of the window's `DisplayLanguage` and
   `LocalizationController` before `InitializeComponent`.
2. Run `InitializeComponent` as today. All seven panes and their existing media or
   viewer controls are constructed by `MainWindow.xaml`.
3. Create the window services and AWE context. Bind the seven panes, attach the
   root localization context, and retain the existing thumbnail cache injection.
   Complete this before `BuildShell` can change pane visibility and before the
   window is activated.
4. Leave the current first-`Loaded` setup in the panes. `SelectorBar` selection and
   `PanelWidthClamp` need the mounted tree. Textures' thumbnail dimensions use
   `XamlRoot.RasterizationScale`. Audio and Textures must finish
   `SearchToolbar.InitializeAsync` before constructing and synchronizing their
   folder binding; retain their post-await disposal checks.
5. Leave `MainWindow.OnLoaded` settings initialization, native configuration and
   startup source opening in their existing order. Models' parity route must be
   able to call `EnsureFolderBinding` from its stored context even when its pane
   `Loaded` setup has not yet run. Its explicit request and normal visibility
   request must still join the same `BrowserSourceLoad` task.

Do not create and synchronize all seven bindings in `BindWorkflow`. A published
source could otherwise load a visible pane before its toolbar or thumbnail
worker is ready. Do not add a new asynchronous context lookup whose completion
could race the already-fixed parity catalog publication.

## Picker and direct-model boundaries

`SharedFolderBinding.PickAsync` opens a folder into the existing shared workspace
with `refresh: true`. The service only chooses a path; the adapter remains
responsible for opening it. Preserve dismissal as a no-op. Reject a late picker
completion after pane/window disposal before publishing into a retired workspace;
the current MainWindow source handlers already check `_closed` after their await.

Models has three distinct picker uses:

- `OpenModel_Click` accepts exactly `.grn`, `.gr2` and `.glb`. It inspects the
  chosen file, cancels that pane's scan, resets its catalog, then publishes and
  selects a single GLB/Granny row. ASE is opened through the folder/parity routes;
  it is not an existing filter or branch of this picker.
- `ChooseAnimation_Click` accepts `.gr2` and modifies the selected Granny 2
  model's explicit animation choice.
- `PickFolderAsync` chooses an export destination; it must never open that output
  directory as the Explore source.

Replacing the native picker construction with the injected picker service must
leave these decisions in their handlers. Do not route Open Model through
`Workspace.OpenFolderAsync`, silently change its filters, or claim a lease on an
unrelated Explore folder owns the separately chosen file. Preserving this input
boundary does not itself resolve all direct-file source ownership work.

The other panes' export partial files also call `TabChrome.PickFolderAsync`.
Those calls choose destinations and must remain separate from the binding's
input selection. Redirecting them to the injected picker can be a mechanical
follow-up in the same ownership step; it must not refactor their conversion,
selection capture or export cancellation semantics at the same time.

## Localization bootstrap and remaining singleton scope

Removing `MainWindow.Instance` from `SharedFolderBinding` and the two toolbar
initializers is feasible without changing the existing localization framework.
It does **not** establish that every pane is independent of the singleton.

Concrete remaining bootstrap dependencies at the reviewed source are:

- `UiText.OnKeysChanged` binds XAML declarations while the tree is being built.
  `UiText.Owner` falls back to `MainWindow.Instance.Localization` because the
  target is not yet attached to a window context.
- Audio and Textures subscribe to `UiText.Language.Changed` in their constructors
  and unsubscribe through that same global property during disposal.
- Both retained `ModelViewerControl` instances bind their placeholder and
  subscribe to language changes in their constructors. Their page string refresh
  also reads the global language.
- `TabChrome` obtains picker ownership and status sinks globally. Levels and
  Models additionally post status directly through `MainWindow.Instance`.

For operational calls in the seven panes, use the stored context's controller
and language instead of reading the active window globally. Move Audio/Textures
language subscription to `BindWorkflow`, store the exact subscribed
`DisplayLanguage`, and unsubscribe that same instance during their existing
cleanup. Apply the same explicit service binding to `ModelViewerControl` when its
status/language calls are included; its `Unloaded`, presentation activity and
native/browser cleanup behavior must remain intact.

Construction-time `UiText` declarations are a separate bootstrap boundary.
Shared `Localization.GetContext` walks visual parents; it cannot find a future
ancestor during child construction, and detached flyouts require an explicit
controller. Simply deleting the current fallback after adding post-XAML context
injection would break initial localization. Finish that removal through the
existing shared localization implementation with deferred declarations and
explicit detached-target ownership, rather than introducing another application
language registry. Until that is implemented and checked, document the remaining
bootstrap use accurately and retain it. Do not claim this first binding change
has removed the entire application singleton.

## Lifecycle and verification boundaries

The context borrows the existing owners. Pane disposal still detaches its folder
binding and drains its own media/preview work; it must not dispose the workspace
or localization controller. Keep `MainWindow.DisposeCoreAsync` ordering: retire
presentation, drain its pending bridges, release panes, release native graphics
only after Models' native resources retire, then release the workspace, settings
and localization. Binding disposal must remain safe when other pane cleanup
steps still need to run.

Preserve background load reporting once per observed task, current-source checks
and explicit caller failure propagation. New status/picker callbacks must belong
to the same retained window and must not look up a later active window. Do not
move loading onto a different synchronization context or hide independent
`OperationCanceledException` failures during this injection.

Acceptance for this step should use the actual consumer checkpoint: ordinary
startup and each retained folder pane; Audio/Textures toolbar initialization;
same-source refresh and source replacement; the native parity startup join;
picker dismissal and direct GLB/Granny selection; export destination selection;
language changes with a closed filter; and shutdown with work pending. Existing
portable `BrowserSourceLoad` tests remain relevant to coalescing, but cannot prove
WinUI construction, picker HWND ownership or pane cleanup. No new evidence is
claimed by this source review.

Primary source locations are `App/MainWindow.xaml`,
`App/MainWindow.xaml.cs:65`, `App/Helpers/SharedFolderBinding.cs:26`,
`App/Helpers/UiText.cs:10`, `App/Helpers/TabChrome.cs:21`,
`App/Tabs/ModelsTab.xaml.cs:159`, `App/Tabs/ModelsTab.xaml.cs:283`,
`App/Tabs/AudioTab.xaml.cs:58`, `App/Tabs/TexturesTab.xaml.cs:57` and
`App/Controls/ModelViewerControl.xaml.cs:74`, under `src/AweMultitool` at the
identified application commit. The shared context lookup is
`src/Slfx77.Multitool.WinUI/Localization/Localization.cs:24` at the identified
submodule pin.
