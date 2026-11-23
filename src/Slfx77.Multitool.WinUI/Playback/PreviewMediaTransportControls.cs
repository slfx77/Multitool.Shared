using Windows.Media.Playback;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using WinRT;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Uses the SDK transport template and omits casting from asset previews.</summary>
/// <remarks>The template-part names are verified against Microsoft.WindowsAppSDK.WinUI 2.3.6.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class PreviewMediaTransportControls : MediaTransportControls, IDisposable
{
    private readonly NativeMediaTimeline _timeline = new();
    private bool _disposed;
    private ButtonBase? _stopButton;
    private FlyoutBase? _volumeFlyout;

    /// <summary>Keeps the SDK's default style, responsive layout, commands and accessibility peers.</summary>
    public PreviewMediaTransportControls()
    {
        DefaultStyleKey = typeof(MediaTransportControls);
        _timeline.SeekRequested += OnNativeSeek;
    }

    /// <summary>Retires shared timeline observers when its owning preview is permanently disposed.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DetachStopButton();
        NativeStopRequested = null;
        NativeSeekRequested = null;
        _timeline.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Identifies an explicit activation of the stock Stop action after its normal SDK handler.</summary>
    internal event EventHandler? NativeStopRequested;

    /// <summary>Observes explicit seek gestures on the current SDK timeline.</summary>
    internal event EventHandler? NativeSeekRequested;

    /// <summary>Forwards the retained timeline's completed gesture without replacing its native action.</summary>
    private void OnNativeSeek(object? sender, EventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _timeline))
        {
            NativeSeekRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Removes only the casting action after the SDK has initialized its current template.</summary>
    protected override void OnApplyTemplate()
    {
        DetachStopButton();
        DismissTransientUi();
        _timeline.DetachTemplate();
        base.OnApplyTemplate();
        if (_disposed)
        {
            return;
        }

        _stopButton = GetTemplateChild("StopButton") as ButtonBase;
        if (_stopButton is not null)
        {
            _stopButton.Click += OnNativeStop;
        }

        _volumeFlyout = (GetTemplateChild("VolumeMuteButton") as AppBarButton)?.Flyout;
        if (GetTemplateChild("CastButton") is AppBarButton castButton)
        {
            castButton.Visibility = Visibility.Collapsed;
            castButton.IsEnabled = false;
            castButton.IsTabStop = false;
            if (GetTemplateChild("MediaControlsCommandBar") is CommandBar commandBar)
            {
                commandBar.PrimaryCommands.Remove(castButton);
            }
        }

        if (GetTemplateChild("ProgressSlider") is Slider slider
            && GetTemplateChild("MediaControlsCommandBar") is CommandBar commands)
        {
            _timeline.Attach(slider, commands);
        }
    }

    /// <summary>Observes the current borrowed native session for duration presentation only.</summary>
    /// <param name="session">The current native session, or null before its player is disposed.</param>
    internal void SetTimelineSession(MediaPlaybackSession? session)
    {
        if (!_disposed)
        {
            _timeline.SetSession(session);
        }
    }

    /// <summary>Observes the exact stock button without replacing or handling its native action.</summary>
    /// <param name="sender">The retained template button which was activated.</param>
    /// <param name="args">The SDK routed event; its handling state remains unchanged.</param>
    private void OnNativeStop(object sender, RoutedEventArgs args)
    {
        if (!_disposed && ReferenceEquals(sender, _stopButton))
        {
            _timeline.CancelSeekGesture();
            NativeStopRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Releases the old template before replacement or permanent disposal.</summary>
    private void DetachStopButton()
    {
        if (_stopButton is not null)
        {
            _stopButton.Click -= OnNativeStop;
        }

        _stopButton = null;
    }

    /// <summary>Closes this transport's transient flyout and marker tooltip without changing playback state.</summary>
    internal void DismissTransientUi()
    {
        _volumeFlyout?.Hide();
        _timeline.DismissTransientUi();
    }
}
