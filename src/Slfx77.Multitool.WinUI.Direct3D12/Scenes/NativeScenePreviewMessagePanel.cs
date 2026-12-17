// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The message of a scene preview (<see cref="ScenePreviewMessage" />): a progress ring and the summary, the reason,
///     and the parts the picture leaves out under the caption <c>SceneMessage.NotDrawn</c>.
/// </summary>
/// <remarks>
///     <para>
///         The panel lies in the preview's grid, never over a picture (<see cref="ScenePreviewMessageLayout" />): in the
///         viewport's row, centred and under the commands a host moved onto the picture, while the view shows nothing
///         mounted and the map is hidden; in a row of its own at the bottom of the preview while a picture or the map
///         shows, scrolling past its height limit. It moves when the view's visibility or content or the map's
///         visibility changes, and takes no room while no message is set, so a host that never sets one is laid out as
///         before. The host's texts are shown as given; the panel's own caption, the ring's name and the panel's name
///         follow the window's language owner. The summary is a polite live region.
///     </para>
///     <para>
///         Nothing in it takes keyboard focus. <see cref="Retire" /> sets every text the panel bound through the
///         language owner raw at its current value and forgets the owner, as the overlay stage does. Owns no native
///         resource; use on the owning UI thread.
///     </para>
/// </remarks>
internal sealed class NativeScenePreviewMessagePanel
{
    private readonly int _belowRow;
    private readonly UIElement _map;
    private readonly FrameworkElement _owner;
    private readonly int _pictureRow;
    private readonly NativeSceneView _view;
    private LocalizationController? _localization;
    private ScenePreviewMessagePlacement _placement;

    /// <summary>Creates the hidden panel and follows what the preview presents.</summary>
    /// <param name="owner">The preview, whose height limits a message below the picture.</param>
    /// <param name="view">The preview's viewport.</param>
    /// <param name="map">The preview's map.</param>
    /// <param name="pictureRow">The grid row of the viewport and the map.</param>
    /// <param name="belowRow">The preview's last grid row, an automatic row kept for the message.</param>
    /// <exception cref="ArgumentNullException">The owner, the view or the map is null.</exception>
    internal NativeScenePreviewMessagePanel(FrameworkElement owner, NativeSceneView view, UIElement map,
        int pictureRow, int belowRow)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(map);
        _owner = owner;
        _view = view;
        _map = map;
        _pictureRow = pictureRow;
        _belowRow = belowRow;
        AutomationProperties.SetLiveSetting(Summary, AutomationLiveSetting.Polite);
        var heading = new Grid { ColumnSpacing = ScenePreviewMessageLayout.Spacing };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(Summary, 1);
        heading.Children.Add(Loading);
        heading.Children.Add(Summary);
        NotDrawn.Children.Add(NotDrawnCaption);
        var content = new StackPanel { Spacing = ScenePreviewMessageLayout.Spacing / 2 };
        content.Children.Add(heading);
        content.Children.Add(Reason);
        content.Children.Add(NotDrawn);
        Root.Content = content;
        Grid.SetRow(Root, pictureRow);
        // Under the stage that shares the viewport's cell: commands a host moved onto the picture draw over a message
        // in the picture's place and keep their hits. The stage draws nothing there while nothing is presented.
        Canvas.SetZIndex(Root, -1);
        view.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, OnPictureChanged);
        view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, OnPictureChanged);
        map.RegisterPropertyChangedCallback(UIElement.VisibilityProperty, OnPictureChanged);
        owner.SizeChanged += OnOwnerSizeChanged;
        Localize(null);
    }

    /// <summary>Gets the panel the preview places in its grid; it scrolls a message taller than its room.</summary>
    internal ScrollViewer Root { get; } = new()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        IsTabStop = false,
        Visibility = Visibility.Collapsed
    };

    /// <summary>Gets the ring shown beside the summary while a picture is on its way.</summary>
    internal ProgressRing Loading { get; } = new()
    {
        Width = 20,
        Height = 20,
        IsActive = false,
        IsTabStop = false,
        Visibility = Visibility.Collapsed,
        VerticalAlignment = VerticalAlignment.Top
    };

    /// <summary>Gets the summary sentence.</summary>
    internal TextBlock Summary { get; } = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };

    /// <summary>Gets the reason.</summary>
    internal TextBlock Reason { get; } = new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>Gets the caption and one line per part left out.</summary>
    internal StackPanel NotDrawn { get; } = new() { Visibility = Visibility.Collapsed };

    /// <summary>Gets the caption over the parts left out.</summary>
    internal TextBlock NotDrawnCaption { get; } = new() { FontWeight = FontWeights.SemiBold };

    /// <summary>Gets the message shown, or null.</summary>
    internal ScenePreviewMessage? Current { get; private set; }

    /// <summary>Shows a message, replacing the one shown, or hides the panel.</summary>
    /// <param name="message">The message, or null to hide the panel.</param>
    internal void Show(ScenePreviewMessage? message)
    {
        if (Equals(Current, message))
        {
            return;
        }

        Current = message;
        if (message is not null)
        {
            Summary.Text = message.Summary;
            Reason.Text = message.Reason ?? "";
            Reason.Visibility = message.Reason is null ? Visibility.Collapsed : Visibility.Visible;
            Loading.IsActive = message.IsLoading;
            Loading.Visibility = message.IsLoading ? Visibility.Visible : Visibility.Collapsed;
            while (NotDrawn.Children.Count > 1)
            {
                NotDrawn.Children.RemoveAt(NotDrawn.Children.Count - 1);
            }

            foreach (var part in message.NotDrawn)
            {
                NotDrawn.Children.Add(new TextBlock
                {
                    Text = part,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(ScenePreviewMessageLayout.Spacing * 1.5, 0, 0, 0)
                });
            }

            NotDrawn.Visibility = message.NotDrawn.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        else
        {
            Loading.IsActive = false;
        }

        Place();
    }

    /// <summary>Hides the panel, as an adoption does.</summary>
    internal void Clear()
    {
        Show(null);
    }

    /// <summary>Binds the panel's own texts to the window's language owner, as the presenter does for its controls.</summary>
    /// <param name="localization">The owner, or null for the shared English text.</param>
    internal void SetLocalization(LocalizationController? localization)
    {
        _localization = localization;
        Localize(localization);
    }

    /// <summary>
    ///     Sets the caption, the ring's name and the panel's name raw at their current values and forgets the language
    ///     owner, as the presenter retires; the message itself stays as shown.
    /// </summary>
    internal void Retire()
    {
        if (_localization is { } owner)
        {
            owner.SetRaw(NotDrawnCaption, TextBlock.TextProperty, NotDrawnCaption.Text);
            owner.SetRaw(Loading, AutomationProperties.NameProperty, AutomationProperties.GetName(Loading));
            owner.SetRaw(Root, AutomationProperties.NameProperty, AutomationProperties.GetName(Root));
        }

        _localization = null;
    }

    /// <summary>Gives the panel and its parts their stable automation identifiers.</summary>
    /// <param name="prefix">The preview's automation prefix.</param>
    internal void ApplyAutomationPrefix(string prefix)
    {
        AutomationProperties.SetAutomationId(Root, ScenePreviewMessageLayout.AutomationId(prefix));
        AutomationProperties.SetAutomationId(Summary,
            ScenePreviewMessageLayout.AutomationId(prefix, ScenePreviewMessageLayout.SummaryPart));
        AutomationProperties.SetAutomationId(Reason,
            ScenePreviewMessageLayout.AutomationId(prefix, ScenePreviewMessageLayout.ReasonPart));
        AutomationProperties.SetAutomationId(NotDrawn,
            ScenePreviewMessageLayout.AutomationId(prefix, ScenePreviewMessageLayout.NotDrawnPart));
        AutomationProperties.SetAutomationId(Loading,
            ScenePreviewMessageLayout.AutomationId(prefix, ScenePreviewMessageLayout.LoadingPart));
    }

    /// <summary>Shows the panel's own texts in the display language.</summary>
    /// <param name="localization">The owner, or null for the shared English text.</param>
    private void Localize(LocalizationController? localization)
    {
        NativeSceneOverlayStage.Display(localization, NotDrawnCaption, TextBlock.TextProperty, "SceneMessage.NotDrawn");
        NativeSceneOverlayStage.Display(localization, Loading, AutomationProperties.NameProperty,
            "SceneMessage.Loading");
        NativeSceneOverlayStage.Display(localization, Root, AutomationProperties.NameProperty, "SceneMessage.Name");
    }

    /// <summary>Moves the panel when the preview starts or stops presenting a picture or the map.</summary>
    /// <param name="sender">The view or the map.</param>
    /// <param name="property">The changed property.</param>
    private void OnPictureChanged(DependencyObject sender, DependencyProperty property)
    {
        Place();
    }

    /// <summary>Limits a message below the picture to its share of the preview's new height.</summary>
    /// <param name="sender">The preview.</param>
    /// <param name="args">The size change.</param>
    private void OnOwnerSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (_placement == ScenePreviewMessagePlacement.BelowPicture)
        {
            Root.MaxHeight = ScenePreviewMessageLayout.BelowPictureHeightLimit(args.NewSize.Height);
        }
    }

    /// <summary>Hides the panel, or places it in the picture's place or below the picture.</summary>
    private void Place()
    {
        var pictureShown = (_view.Visibility == Visibility.Visible && _view.Content is not null) ||
                           _map.Visibility == Visibility.Visible;
        var placement = ScenePreviewMessageLayout.Place(Current is not null, pictureShown);
        if (placement == _placement)
        {
            return;
        }

        _placement = placement;
        switch (placement)
        {
            case ScenePreviewMessagePlacement.InPlaceOfPicture:
                Grid.SetRow(Root, _pictureRow);
                Root.HorizontalAlignment = HorizontalAlignment.Center;
                Root.VerticalAlignment = VerticalAlignment.Center;
                Root.MaxWidth = ScenePreviewMessageLayout.InPlaceMaximumWidth;
                Root.MaxHeight = double.PositiveInfinity;
                Root.Margin = new Thickness(ScenePreviewMessageLayout.Spacing * 2);
                Root.Visibility = Visibility.Visible;
                break;
            case ScenePreviewMessagePlacement.BelowPicture:
                Grid.SetRow(Root, _belowRow);
                Root.HorizontalAlignment = HorizontalAlignment.Stretch;
                Root.VerticalAlignment = VerticalAlignment.Top;
                Root.MaxWidth = double.PositiveInfinity;
                Root.MaxHeight = ScenePreviewMessageLayout.BelowPictureHeightLimit(_owner.ActualHeight);
                Root.Margin = new Thickness(0, ScenePreviewMessageLayout.Spacing, 0, 0);
                Root.Visibility = Visibility.Visible;
                break;
            default:
                Root.Visibility = Visibility.Collapsed;
                break;
        }
    }
}
