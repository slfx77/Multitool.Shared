using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Hosts a record-backed actor browser, an application-owned appearance preview and an inspector.</summary>
/// <remarks>The two views share one native items collection. Applications retain actor identities, selection,
/// portrait requests, scene construction, and any classic sprite, playback, inventory and export controls.</remarks>
public sealed partial class ActorBrowserView : UserControl, IAsyncDisposable
{
    private Task? _disposeTask;

    /// <summary>Creates the three resizable panes and starts the actor browser in Details view.</summary>
    public ActorBrowserView()
    {
        Gallery.ViewMode = BrowserViewMode.List;
        var browser = new Grid { RowSpacing = 6 };
        browser.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        browser.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        browser.Children.Add(Toolbar);
        Grid.SetRow(Gallery, 1);
        browser.Children.Add(Gallery);
        Workspace.BrowserContent = browser;
        Content = Workspace;
    }

    /// <summary>Provides collapse, resizing, and slots for actor kinds, the renderer and the application's inspector.</summary>
    public BrowserWorkspace Workspace { get; } = new();

    /// <summary>Provides search, filter and action slots and the same view selector used by Assets.</summary>
    public BrowserFilterToolbar Toolbar { get; } = new();

    /// <summary>Receives the actor rows, their optional list template and on-demand portrait provider.</summary>
    public ThumbnailGallery Gallery { get; } = new() { RevealUncheckedCheckForSelection = false };

    /// <summary>Connects localized captions and optional view preferences scoped to this application's actor browser.</summary>
    public Task InitializeAsync(LocalizationController localization, BrowserViewSettings? settings = null)
    {
        ObjectDisposedException.ThrowIf(_disposeTask is not null, this);
        Workspace.Initialize(localization, "Data.Tab.Actors", "SceneInspection.Details", "Actors");
        return Toolbar.InitializeAsync(Gallery, localization, settings);
    }

    /// <summary>Releases control subscriptions and drains outstanding view-setting writes.</summary>
    public ValueTask DisposeAsync() => new(_disposeTask ??= DisposeCoreAsync());

    private async Task DisposeCoreAsync()
    {
        try { await Toolbar.DisposeAsync(); }
        finally
        {
            Gallery.Dispose();
            Workspace.Dispose();
        }
    }
}
