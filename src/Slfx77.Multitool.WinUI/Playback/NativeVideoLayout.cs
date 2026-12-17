using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Places an existing native transport below its video surface without deriving or replacing the media element.</summary>
/// <remarks>
///     Presenter names and direct-parent relationships are verified against Microsoft.WindowsAppSDK.WinUI 2.3.6.
///     An optional presenter box sizes the three row-0 parts to an exact device-pixel size for pixel-perfect video.
/// </remarks>
internal sealed class NativeVideoLayout : IDisposable
{
    private readonly MediaPlayerElement _element;
    private readonly long _templateToken;
    private bool _isAudioOnly;
    private Grid? _layout;
    private Image? _poster;
    private (double Width, double Height)? _presenterSize;
    private Grid? _timedText;
    private ContentPresenter? _transport;
    private FrameworkElement? _video;
    private double _videoContentHeight = double.NaN;

    /// <summary>Observes native template lifetime while retaining the same element, player and transport controls.</summary>
    /// <param name="element">The existing native element owned by the shared preview.</param>
    internal NativeVideoLayout(MediaPlayerElement element)
    {
        _element = element;
        _element.Loaded += OnLoaded;
        _element.Unloaded += OnUnloaded;
        _templateToken = _element.RegisterPropertyChangedCallback(Control.TemplateProperty, OnTemplateChanged);
    }

    /// <summary>Retains the SDK's original single-row composition for audio-only presentation.</summary>
    internal bool IsAudioOnly
    {
        get => _isAudioOnly;
        set
        {
            if (_isAudioOnly == value)
            {
                return;
            }

            _isAudioOnly = value;
            ApplyRows();
        }
    }

    /// <summary>Reserves source-pixel height, or NaN to fit above the measured stock transport.</summary>
    internal double VideoContentHeight
    {
        get => _videoContentHeight;
        set
        {
            if (_videoContentHeight.Equals(value))
            {
                return;
            }

            _videoContentHeight = value;
            ApplyRows();
        }
    }

    /// <summary>The exact size, in DIPs, given to the video, poster and timed-text parts, or null to fill the video row.</summary>
    /// <remarks>
    ///     A box is centered in row 0 with layout rounding on, so a size computed from device pixels lands on whole
    ///     device pixels. The element's Stretch must be Uniform while a box is applied; None would draw at the DIP size.
    /// </remarks>
    internal (double Width, double Height)? PresenterSize
    {
        get => _presenterSize;
        set
        {
            if (_presenterSize == value)
            {
                return;
            }

            _presenterSize = value;
            ApplyPresenter();
        }
    }

    /// <summary>The measured height of the stock transport row, or 0 before the template has been arranged.</summary>
    internal double TransportHeight => _transport?.ActualHeight ?? 0;

    /// <summary>Detaches template observers and releases cached visuals without changing or disposing the player.</summary>
    public void Dispose()
    {
        _element.Loaded -= OnLoaded;
        _element.Unloaded -= OnUnloaded;
        _element.LayoutUpdated -= OnLayoutUpdated;
        _element.UnregisterPropertyChangedCallback(Control.TemplateProperty, _templateToken);
        ForgetTemplate();
    }

    /// <summary>Raised after a newly applied native template has been located and its rows arranged.</summary>
    /// <remarks>The transport row has a measured height from this point, so a presentation fit can be planned.</remarks>
    internal event Action? TemplateArranged;

    /// <summary>Arranges the initial native template after it has entered its visual owner.</summary>
    /// <param name="sender">The retained media element.</param>
    /// <param name="args">The native loaded notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (!EnsureCurrentTemplate())
        {
            AwaitTemplateLayout();
        }
    }

    /// <summary>Releases detached template parts while retaining any newer mount already present.</summary>
    /// <param name="sender">The retained media element.</param>
    /// <param name="args">The native unloaded notification.</param>
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        // Keep arranging the current template when an earlier mount's notification arrives late.
        if (_element.IsLoaded)
        {
            OnLoaded(sender, args);
            return;
        }

        _element.LayoutUpdated -= OnLayoutUpdated;
        ForgetTemplate();
    }

    /// <summary>Waits for the next applied layout only when the native template property changes.</summary>
    /// <param name="sender">The retained native media element.</param>
    /// <param name="property">The changed native template property.</param>
    private void OnTemplateChanged(DependencyObject sender, DependencyProperty property)
    {
        ForgetTemplate();
        if (_element.IsLoaded)
        {
            AwaitTemplateLayout();
        }
    }

    /// <summary>Drops every cached part of a template that is gone or about to be replaced.</summary>
    private void ForgetTemplate()
    {
        _layout = null;
        _transport = null;
        _video = null;
        _poster = null;
        _timedText = null;
    }

    /// <summary>Observes only pending template application, without a permanent per-frame layout subscription.</summary>
    private void AwaitTemplateLayout()
    {
        _element.LayoutUpdated -= OnLayoutUpdated;
        _element.LayoutUpdated += OnLayoutUpdated;
    }

    /// <summary>Arranges a newly applied template and immediately retires the temporary layout observer.</summary>
    /// <param name="sender">The retained media element.</param>
    /// <param name="args">The native layout notification.</param>
    private void OnLayoutUpdated(object? sender, object args)
    {
        if (_element.IsLoaded && EnsureCurrentTemplate())
        {
            _element.LayoutUpdated -= OnLayoutUpdated;
        }
    }

    /// <summary>Locates the verified direct presenter children once per native template instance.</summary>
    /// <returns>True once a native template has been applied and arranged.</returns>
    /// <exception cref="InvalidOperationException">The installed template changes the verified presenter hierarchy.</exception>
    private bool EnsureCurrentTemplate()
    {
        if (VisualTreeHelper.GetChildrenCount(_element) == 0)
        {
            return false;
        }

        var root = VisualTreeHelper.GetChild(_element, 0);
        if (ReferenceEquals(root, _layout))
        {
            return true;
        }

        if (root is not Grid { Name: "LayoutRoot" } layout
            || layout.Children.OfType<ContentPresenter>()
                .SingleOrDefault(item => item.Name == "TransportControlsPresenter") is not { } transport
            || layout.Children.OfType<FrameworkElement>()
                .SingleOrDefault(item => item.Name == "MediaPlayerPresenter") is not { } video
            || layout.Children.OfType<Image>().SingleOrDefault(item => item.Name == "PosterImage") is not { } poster
            || layout.Children.OfType<Grid>().SingleOrDefault(item => item.Name == "TimedTextSourcePresenter") is not
                { } timedText)
        {
            throw new InvalidOperationException(
                "The native media template does not expose the supported presenter layout.");
        }

        _layout = layout;
        _transport = transport;
        _video = video;
        _poster = poster;
        _timedText = timedText;
        Grid.SetRow(video, 0);
        Grid.SetRow(poster, 0);
        Grid.SetRow(timedText, 0);
        ApplyRows();
        TemplateArranged?.Invoke();
        return true;
    }

    /// <summary>Changes layout rows only, reserving measured controls below complete video pixels.</summary>
    private void ApplyRows()
    {
        if (_layout is null || _transport is null)
        {
            return;
        }

        _layout.RowDefinitions.Clear();
        Grid.SetRow(_transport, _isAudioOnly ? 0 : 1);
        ApplyPresenter();
        if (_isAudioOnly)
        {
            return;
        }

        _layout.RowDefinitions.Add(new RowDefinition
        {
            Height = double.IsNaN(_videoContentHeight)
                ? new GridLength(1, GridUnitType.Star)
                : new GridLength(_videoContentHeight)
        });
        _layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    }

    /// <summary>Sizes and centers the three row-0 parts to the presenter box, or lets them fill the row as the SDK does.</summary>
    private void ApplyPresenter()
    {
        foreach (var part in new[] { _video, _poster, _timedText })
        {
            if (part is null)
            {
                continue;
            }

            if (_presenterSize is { } size)
            {
                part.Width = size.Width;
                part.Height = size.Height;
                part.HorizontalAlignment = HorizontalAlignment.Center;
                part.VerticalAlignment = VerticalAlignment.Center;
                part.UseLayoutRounding = true;
            }
            else
            {
                part.ClearValue(FrameworkElement.WidthProperty);
                part.ClearValue(FrameworkElement.HeightProperty);
                part.ClearValue(FrameworkElement.HorizontalAlignmentProperty);
                part.ClearValue(FrameworkElement.VerticalAlignmentProperty);
                part.ClearValue(UIElement.UseLayoutRoundingProperty);
            }
        }
    }
}
