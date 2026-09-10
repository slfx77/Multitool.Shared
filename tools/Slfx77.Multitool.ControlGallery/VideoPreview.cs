using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Foundation;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises actual shared video layout and native player behavior with a generated source.</summary>
internal sealed class VideoPreview : IDisposable
{
    private readonly NativeMediaPreview _preview = new();
    private GeneratedVideoSource _source = new();
    private readonly TextBox _state = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 120 };
    private readonly LocalizationController _localization;
    private int _stopNotifications;
    private bool _transportDisposed;

    /// <summary>Builds a retained video fixture with stock transport and explicitly requested diagnostic snapshots.</summary>
    /// <param name="localization">The existing window display-language controller.</param>
    internal VideoPreview(LocalizationController localization)
    {
        _localization = localization;
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _preview.SetLocalization(localization);
        _preview.NativeStopRequested += OnNativeStopRequested;
        _preview.SetPlayer(_source.Player);
        AutomationProperties.SetAutomationId(_preview, "Gallery.Video.Player");
        View.Children.Add(_preview);
        var actions = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            MaximumRowsOrColumns = 4,
            ItemWidth = 185,
            ItemHeight = 40,
            Margin = new Thickness(0, 8, 0, 8)
        };
        actions.Children.Add(Button("State", OnState));
        actions.Children.Add(Button("Retemplate", OnRetemplate));
        actions.Children.Add(Button("Narrow", OnNarrow));
        actions.Children.Add(Button("Actual", OnActual));
        actions.Children.Add(Button("Language", OnLanguage));
        actions.Children.Add(Button("Detach", OnDetach));
        actions.Children.Add(Button("Attach", OnAttach));
        actions.Children.Add(Button("Long", OnLong));
        actions.Children.Add(Button("TransportTemplate", OnTransportTemplate));
        actions.Children.Add(Button("DisposeTransport", OnDisposeTransport));
        Grid.SetRow(actions, 1);
        View.Children.Add(actions);
        AutomationProperties.SetAutomationId(_state, "Gallery.Video.StateValue");
        Grid.SetRow(_state, 2);
        View.Children.Add(_state);
    }

    /// <summary>The same mounted fixture retained across gallery navigation.</summary>
    internal Grid View { get; } = new() { Padding = new Thickness(16), Visibility = Visibility.Collapsed };

    /// <summary>Detaches the borrowed preview before disposing its generated native source.</summary>
    public void Dispose()
    {
        _preview.SetPlayer(null);
        _preview.NativeStopRequested -= OnNativeStopRequested;
        _source.Dispose();
        _preview.Dispose();
    }

    /// <summary>Creates a localized diagnostic action with a stable automation identifier.</summary>
    /// <param name="suffix">The invariant action suffix used for its resource key and automation identifier.</param>
    /// <param name="handler">The action invoked by the native button.</param>
    /// <returns>A new fixture button bound to the window's existing controller.</returns>
    private Button Button(string suffix, RoutedEventHandler handler)
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, "Gallery.Video." + suffix);
        AutomationProperties.SetAutomationId(button, "Gallery.Video." + suffix);
        button.Click += handler;
        return button;
    }

    /// <summary>Captures actual native presenter geometry and the borrowed media clock without modifying playback.</summary>
    /// <param name="sender">The snapshot button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnState(object sender, RoutedEventArgs args)
    {
        View.UpdateLayout();
        var video = FindPart(_preview.NativeElement, "MediaPlayerPresenter");
        var transport = FindPart(_preview.NativeElement, "TransportControlsPresenter");
        var videoBounds = Bounds(video);
        var transportBounds = Bounds(transport);
        var thumbBounds = Bounds(FindPart(_preview.NativeElement, "HorizontalThumb"));
        var seekBounds = Bounds(FindPart(_preview.NativeElement, "ProgressSlider"));
        var timelineBounds = Bounds(FindPart(_preview.NativeElement, "MediaTransportControls_Timeline_Grid"));
        var previewBounds = Bounds(_preview);
        var session = _source.Player.PlaybackSession;
        _state.Text = string.Create(CultureInfo.InvariantCulture,
            $"{{\"video\":{videoBounds},\"transport\":{transportBounds},\"thumb\":{thumbBounds},\"seek\":{seekBounds},\"timeline\":{timelineBounds},\"preview\":{previewBounds},\"position\":{session.Position.TotalSeconds},\"duration\":{session.NaturalDuration.TotalSeconds},\"state\":\"{session.PlaybackState}\",\"volume\":{_preview.Volume},\"attached\":{(_preview.NativeElement.MediaPlayer is not null ? "true" : "false")},\"presentationVersion\":{_preview.PresentationVersion},\"stopNotifications\":{_stopNotifications},\"transportDisposed\":{(_transportDisposed ? "true" : "false")}}}");
    }

    /// <summary>Counts observations of actual stock Stop activations without changing the player.</summary>
    /// <param name="sender">The retained shared preview forwarding the native button event.</param>
    /// <param name="args">The observation notification.</param>
    private void OnNativeStopRequested(object? sender, EventArgs args) => _stopNotifications++;

    /// <summary>Rebuilds the actual SDK transport template while retaining its controls and borrowed source.</summary>
    /// <param name="sender">The transport-template diagnostic button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnTransportTemplate(object sender, RoutedEventArgs args)
    {
        var controls = _preview.TransportControls;
        var template = controls.Template;
        controls.Template = null;
        controls.Template = template;
        controls.ApplyTemplate();
    }

    /// <summary>Retires shared observers while leaving stock controls mounted to test post-disposal native clicks.</summary>
    /// <param name="sender">The observer-disposal diagnostic button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnDisposeTransport(object sender, RoutedEventArgs args)
    {
        ((PreviewMediaTransportControls)_preview.TransportControls).Dispose();
        _transportDisposed = true;
    }

    /// <summary>Reapplies the existing platform template in place to exercise presenter-row reconstruction.</summary>
    /// <param name="sender">The retemplate button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnRetemplate(object sender, RoutedEventArgs args)
    {
        var element = _preview.NativeElement;
        var template = element.Template;
        element.Template = null;
        element.Template = template;
        element.ApplyTemplate();
    }

    /// <summary>Changes the video host width without replacing its source, player or controls.</summary>
    /// <param name="sender">The width button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnNarrow(object sender, RoutedEventArgs args) =>
        _preview.Width = double.IsNaN(_preview.Width) ? 320 : double.NaN;

    /// <summary>Switches between complete 320-by-180 source pixels and a fitted surface above the measured controls.</summary>
    /// <param name="sender">The actual-size button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnActual(object sender, RoutedEventArgs args)
    {
        var actual = double.IsNaN(_preview.VideoContentHeight);
        _preview.Stretch = actual ? Stretch.None : Stretch.Uniform;
        _preview.Width = actual ? 320 : double.NaN;
        _preview.VideoContentHeight = actual ? 180 : double.NaN;
    }

    /// <summary>Changes display language in the current pane without triggering presentation departure.</summary>
    /// <param name="sender">The display-language button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnLanguage(object sender, RoutedEventArgs args) =>
        _localization.Language.SetLanguage(_localization.Language.IsPseudoLocalized ? "en-US" : "qps-ploc");

    /// <summary>Pauses and detaches the borrowed player to exercise native command readiness.</summary>
    /// <param name="sender">The detach button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnDetach(object sender, RoutedEventArgs args)
    {
        _source.Player.Pause();
        _preview.SetPlayer(null);
    }

    /// <summary>Reattaches the same paused player without automatically starting it.</summary>
    /// <param name="sender">The attach button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnAttach(object sender, RoutedEventArgs args) => _preview.SetPlayer(_source.Player);

    /// <summary>Replaces the owned generated source to exercise hour formatting without buffering its duration.</summary>
    /// <param name="sender">The long-source diagnostic button.</param>
    /// <param name="args">The native button invocation.</param>
    private void OnLong(object sender, RoutedEventArgs args)
    {
        var duration = _source.Player.PlaybackSession.NaturalDuration.TotalSeconds > 30 ? 30 : 3723;
        _preview.SetPlayer(null);
        _source.Dispose();
        _source = new GeneratedVideoSource(duration);
        _preview.SetPlayer(_source.Player);
    }

    /// <summary>Finds one named SDK presenter in the current visual tree for a requested diagnostic snapshot.</summary>
    /// <param name="root">The current native element.</param>
    /// <param name="name">The verified SDK presenter name.</param>
    /// <returns>The existing presenter instance.</returns>
    /// <exception cref="InvalidOperationException">The installed template omits the requested presenter.</exception>
    private static FrameworkElement FindPart(DependencyObject root, string name)
    {
        var pending = new Stack<DependencyObject>();
        pending.Push(root);
        while (pending.TryPop(out var current))
        {
            if (current is FrameworkElement element && element.Name == name) return element;
            for (var index = 0; index < VisualTreeHelper.GetChildrenCount(current); index++)
                pending.Push(VisualTreeHelper.GetChild(current, index));
        }

        throw new InvalidOperationException("The native video fixture could not find presenter " + name);
    }

    /// <summary>Formats the current presenter rectangle relative to the retained fixture using invariant numbers.</summary>
    /// <param name="element">The existing native presenter.</param>
    /// <returns>An invariant JSON rectangle for the native acceptance harness.</returns>
    private string Bounds(FrameworkElement element)
    {
        var point = element.TransformToVisual(View).TransformPoint(new Point());
        return string.Create(CultureInfo.InvariantCulture,
            $"{{\"x\":{point.X},\"y\":{point.Y},\"width\":{element.ActualWidth},\"height\":{element.ActualHeight}}}");
    }
}
