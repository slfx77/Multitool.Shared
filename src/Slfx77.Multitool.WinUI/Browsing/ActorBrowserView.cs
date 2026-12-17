using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Uses the shared gallery workspace with portrait tiles and actor-specific accessible pane names.</summary>
public sealed partial class ActorBrowserView : GalleryBrowserView
{
    /// <summary>Creates the actor presentation. The application provides its record source and retained preview.</summary>
    public ActorBrowserView() : this(useLabeledViews: true) { }

    /// <summary>Chooses labeled view buttons or compact icons with localized tooltips and accessible names.</summary>
    public ActorBrowserView(bool useLabeledViews) : base(useLabeledViews)
    {
        Gallery.UsePortraitTiles();
        // Preserve the three inspector choices in the snapped layout.
        Workspace.SizeChanged += (_, args) => Workspace.FitInspector(args.NewSize.Width, 272);
    }

    /// <summary>Connects the common actor captions and the calling application's optional view preferences.</summary>
    public Task InitializeAsync(LocalizationController localization, BrowserViewSettings? settings = null) =>
        InitializeAsync(localization, "Data.Tab.Actors", "SceneInspection.Details", "Actors", settings);
}
