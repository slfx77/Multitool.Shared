# Start a desktop consumer

Start with one WinUI window, one retained pane and one source owner. Add format
readers and other workflows as the application needs them. The [portable
quickstart](../README.md#start-a-portable-consumer) is the smaller starting point
for a reader or CLI that does not need Windows presentation.

## Project setup

1. Pin Shared and select its SDK as described in the portable quickstart. Put your
   app project under `src/MyTool/` so its compile glob cannot include the submodule.
2. Use a WinUI desktop application with `net10.0-windows10.0.19041.0`, `UseWinUI`,
   x64 and an application manifest. The existing [Control Gallery project](../tools/Slfx77.Multitool.ControlGallery/Slfx77.Multitool.ControlGallery.csproj)
   is the concrete unpackaged, self-contained host example. Retain its Windows
   SDK/App SDK settings and Shared `ProjectReference` metadata. A basic shell
   needs only the `Slfx77.Multitool.WinUI` reference, which brings Core and
   Media. Add Direct3D12 only for native 3D, and omit the Gallery's probe resources
   and external renderer sample from your app. From `src/MyTool/MyTool.csproj`,
   set the WinUI project's `Include` path to
   `../../shared/Multitool.Shared/src/Slfx77.Multitool.WinUI/Slfx77.Multitool.WinUI.csproj`.
3. Match the pinned [central dependency versions](../build/Multitool.Dependencies.props)
   and [SDK build-tools version](../Directory.Packages.props) in your app's package
   configuration. In an app using central package management, import the shared
   dependency props and [analyzer versions](../build/Multitool.Analyzers.Versions.props)
   from its `Directory.Packages.props`. Enable
   `MultitoolEnableAnalyzerPackages` for your owned projects and import
   [Multitool.Analyzers.props](../build/Multitool.Analyzers.props) early from your
   `Directory.Build.props`, before restore selects output paths. Also enable
   nullable reference types and implicit usings for the snippets below.
   The source-built Win2D dependency needs the [NuGet source and
   mapping](../NuGet.Config): from the app root its local feed is
   `shared/Multitool.Shared/third_party/Win2D/packages`. The checkout already
   includes the pinned x64 package in that feed. [Win2D package](../third_party/Win2D/packages/)
4. Merge `ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml` into the app's
   resources, as shown in [Gallery App.xaml](../tools/Slfx77.Multitool.ControlGallery/App.xaml).
   Change its `x:Class` to `MyTool.App` and omit the Gallery-specific resource dictionary.
   Keep the window's `LocalizationController` alive and call
   `ApplicationShell.BindLocalization` with it. Put application labels in the app's string catalog.

If you build through a Visual Studio solution, add the Shared projects to that
solution as well as keeping the app's project reference. AWE and NMT encountered
`PRI252` on clean solution builds when the WinUI project was missing from the solution.
For the basic host above, add these entries inside the app's `.slnx` file.
[Clean solution build results](phase4-prerequisites.md)

```xml
<Folder Name="/Shared/">
  <Project Path="shared/Multitool.Shared/src/Slfx77.Multitool.WinUI/Slfx77.Multitool.WinUI.csproj" />
  <Project Path="shared/Multitool.Shared/src/Slfx77.Multitool.Core/Slfx77.Multitool.Core.csproj" />
  <Project Path="shared/Multitool.Shared/src/Slfx77.Multitool.Media/Slfx77.Multitool.Media.csproj" />
  <Project Path="shared/Multitool.Shared/src/Slfx77.Multitool.Media.Processing/Slfx77.Multitool.Media.Processing.csproj" />
  <Project Path="shared/Multitool.Shared/third_party/SharpGLTF/SharpGLTF.Core.csproj" />
</Folder>
```

The minimal project needs `MyTool.csproj`, `app.manifest`, `App.xaml`,
`App.xaml.cs` and `MainWindow.cs`. Give the manifest your app's identity. For the
application entry point, `App.xaml.cs` can contain:

```csharp
using Microsoft.UI.Xaml;

namespace MyTool;

public sealed partial class App : Application
{
    private Window? _window;

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        _window.Activate();
    }
}
```

The `App` partial declaration pairs with WinUI-generated XAML code.
`MainWindow.cs` can be an ordinary `internal sealed class MainWindow : Window`
in the same namespace; it does not need a separate XAML file. Put the following
shell setup inside its public parameterless constructor.

## Mount and register a workflow

Mount a Data pane once in your window constructor. This example uses
`Microsoft.UI.Xaml`, `Microsoft.UI.Xaml.Controls`, `Slfx77.Multitool.WinUI.Controls` and
`Slfx77.Multitool.WinUI.Shell`.

```csharp
var frame = new ApplicationShell { Title = "MyTool" };
frame.SettingsNavigationItem.Visibility = Visibility.Collapsed;
var explore = new ExploreShell();
var workspace = new Grid();
var pane = new TextBlock { Text = "Open a source." };
workspace.Children.Add(pane);
explore.WorkspaceContent = workspace;
explore.RegisterPane(new ExplorePaneRegistration("records", () => pane));
explore.RegisterRoute(new ExploreRouteRegistration(
    "records", "data", new ExplorePresentation("records"), IsDefault: true));
explore.SetViewAvailable("maps", false);
explore.SetViewAvailable("assets", false);
foreach (var item in explore.NavigationItems)
{
    frame.ExploreNavigationItem.MenuItems.Add(item);
}
frame.Navigation.SelectionChanged += (_, args) =>
{
    var active = explore.TrySelectNavigationItem(args.SelectedItem) ||
        ReferenceEquals(args.SelectedItem, frame.ExploreNavigationItem);
    explore.SetHostActive(active);
};
frame.Workspace = explore;
Content = frame;
var chrome = new WindowChrome(this, frame);
Closed += (_, _) => chrome.Dispose();
frame.Navigation.SelectedItem = explore.SelectedNavigationItem;
```

The application owns and mounts the pane. Registration calls the factory once
and borrows the returned pane. Supply
`SetPresentationActive` when a pane starts background work or playback, retain the
resulting tasks, and stop that work when inactive. Keep panes across navigation
and language changes. The [registration probe](../tools/Slfx77.Multitool.ControlGallery/ExploreRegistrationProbeWindow.cs)
shows the complete host, localization, independent Settings content and shutdown.
It deliberately does not load actual sources. Enable only implemented routes.

## Open a source and keep it alive

Use one [BrowserSession](../src/Slfx77.Multitool.Core/Browsing/BrowserSession.cs)
per window. Put a [SourceToolbar](../src/Slfx77.Multitool.WinUI/Browsing/SourceToolbar.xaml.cs)
in `explore.SourceHeader`, configure its localization and add your Open command.
Your application opens the source and displays its path through the toolbar's `SourcePath`.

- Open a `FolderAssetSource` or your `IAssetSource` adapter, then publish it with
  `BrowserSession.ReplaceAsync`. Ownership transfers on publication. A later
  failure retiring the previous source can throw after the new source is already
  live. Dispose the candidate only if ownership never transferred. Serialize
  replacements in the window's source owner.
- Give each loading pane a [BrowserSourceLoad](../src/Slfx77.Multitool.Core/Browsing/BrowserSourceLoad.cs).
  `EnsureAsync(snapshot, load)` coalesces work for that exact snapshot and holds its
  source lease through completion. Pass its cancellation token to reads, keep
  expensive synchronous decoding off the UI thread, and check
  `session.IsCurrent(snapshot)` on the UI thread before publishing results.
- A preview or export outliving the load acquires its own lease with `snapshot.AcquireLease()`
  and releases it after its reads and dependent work finish. Keep the session across tab changes.
  Replacing the source invalidates old work and results.
- Retain a [WindowLifetime](../src/Slfx77.Multitool.WinUI/Shell/WindowLifetime.cs)
  created with `(this, frame, releaseOwners, reportFailure)`. In your asynchronous
  cleanup callback, cancel work, drain pane loaders/previews and native resources,
  then dispose the session and localization owner. Attempt independent cleanup
  even after a failure, while preserving sources still used by failed dependents.
  Native hosts also supply its close-readiness/retry callbacks. Use
  `WindowLifetime.CloseAsync()` for programmatic closure.

The [workflow ownership guide](architecture/shared-workflow-design.md) covers
multiple panes, injected services and application-specific operations.

## Build only what you are changing

Install the existing [application wrapper](../tools/scripts/application-build.ps1)
as your app's `tools/scripts/build.ps1` and build from the app root.

```powershell
New-Item -ItemType Directory -Force tools/scripts | Out-Null
Copy-Item shared/Multitool.Shared/tools/scripts/application-build.ps1 tools/scripts/build.ps1
pwsh -NoProfile -File tools/scripts/build.ps1 -Project src/MyTool/MyTool.csproj -AnalyzerProfile Development -Configuration Release -Property Platform=x64
```

This produces `src/MyTool/bin/development/x64/Release/net10.0-windows10.0.19041.0/win-x64/MyTool.exe`.
The wrapper builds the app. Launch the executable to try navigation and the
native title bar. Source browsing requires the Open command described above.

Build the existing host example from the Shared root.

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1 -Project tools/Slfx77.Multitool.ControlGallery/Slfx77.Multitool.ControlGallery.csproj -AnalyzerProfile Development -Configuration Release -Property Platform=x64
```

For portable experiments, use the Core-only CLI from the README and select that
project in its wrapper. Use `Development` for normal iteration with analyzers,
`Fast` for a temporary compile check that skips build analyzers, and `Full` for
distribution checks. Each profile has a separate output directory. Run with
the same profile, platform and framework you built. [Analyzer profiles](analyzer-profiles.md)
