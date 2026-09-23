using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises actual shared native waveform presentation with independently prepared matching PCM sources.</summary>
internal sealed class WaveformPreview : IAsyncDisposable
{
    private readonly NativeMediaPreview _preview = new() { IsAudioOnly = true, ShowAudioWaveform = true, Volume = 0.05 };
    private readonly NativeMediaSession _session;
    private readonly TextBlock _error = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly LocalizationController _localization;
    private bool _initialized;
    private bool _disposed;

    /// <summary>Creates a retained, localized gallery destination around the production preview and source owner.</summary>
    internal WaveformPreview(LocalizationController localization)
    {
        _localization = localization;
        _session = new NativeMediaSession(_preview);
        _preview.SetLocalization(localization);
        _session.Failed += OnFailed;
        var panel = new StackPanel { Spacing = 12, Padding = new Thickness(24), MaxWidth = 1000 };
        var description = new TextBlock { TextWrapping = TextWrapping.Wrap };
        localization.Bind(description, TextBlock.TextProperty, "Gallery.Waveform.Description");
        panel.Children.Add(description);
        panel.Children.Add(_preview);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddButton(commands, localization, "Gallery.Waveform.Signal", OnSignal);
        AddButton(commands, localization, "Gallery.Waveform.Silence", OnSilence);
        AddButton(commands, localization, "Gallery.Waveform.Unknown", OnUnknown);
        AddButton(commands, localization, "Gallery.Waveform.Unavailable", OnUnavailable);
        panel.Children.Add(commands);
        var checks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        AddButton(checks, localization, "Gallery.Waveform.Inspect", OnInspect);
        AddButton(checks, localization, "Gallery.Waveform.Language", OnLanguage);
        panel.Children.Add(checks);
        panel.Children.Add(_error);
        AutomationProperties.SetAutomationId(_state, "Gallery.Waveform.State");
        panel.Children.Add(_state);
        View = new ScrollViewer { Content = panel, Visibility = Visibility.Collapsed };
        View.Loaded += OnLoaded;
    }

    /// <summary>The retained native destination; hiding it activates the production stop-on-departure lifecycle.</summary>
    internal ScrollViewer View { get; }

    /// <summary>Drains native player, independent waveform decoder and generated file before disposing controls.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        View.Loaded -= OnLoaded;
        _session.Failed -= OnFailed;
        try { await _session.DisposeAsync(); }
        finally { _preview.Dispose(); }
    }

    /// <summary>Creates one native action with stable automation identity and live localized text.</summary>
    private static void AddButton(Panel parent, LocalizationController localization, string key, RoutedEventHandler click)
    {
        var button = new Button();
        localization.Bind(button, ContentControl.ContentProperty, key);
        AutomationProperties.SetAutomationId(button, key);
        button.Click += click;
        parent.Children.Add(button);
    }

    /// <summary>Prepares the first paused fixture once; subsequent navigation retains the source and envelope.</summary>
    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_initialized || _disposed) return;
        _initialized = true;
        await ReplaceAsync(false, false, true);
    }

    /// <summary>Replaces the current source while a prior progressive scan may still be active.</summary>
    private async void OnSignal(object sender, RoutedEventArgs args) => await ReplaceAsync(false, false, true);
    /// <summary>Exercises zero-amplitude bins with real native duration and seek behavior.</summary>
    private async void OnSilence(object sender, RoutedEventArgs args) => await ReplaceAsync(true, false, true);
    /// <summary>Exercises progressive unknown PCM declaration while retaining the native file's known timeline.</summary>
    private async void OnUnknown(object sender, RoutedEventArgs args) => await ReplaceAsync(false, true, true);
    /// <summary>Exercises explicit unavailable-waveform presentation without removing usable native audio.</summary>
    private async void OnUnavailable(object sender, RoutedEventArgs args) => await ReplaceAsync(false, false, false);

    /// <summary>Uses the actual session's version, cancellation, source retention and native failure handling.</summary>
    private async Task ReplaceAsync(bool silence, bool unknownDuration, bool available)
    {
        if (_disposed) return;
        _error.Text = string.Empty;
        try { await _session.ReplaceAsync(token => WaveformGalleryFile.PrepareAsync(silence, unknownDuration, available, token)); }
        catch (Exception error) { if (!_disposed) _error.Text = error.Message; }
    }

    /// <summary>Displays only current-player native failure already filtered by the production session.</summary>
    private void OnFailed(object? sender, string error) => _error.Text = error;

    /// <summary>Reports actual native and envelope identity for source-bound keyboard, seek and localization probes.</summary>
    private void OnInspect(object sender, RoutedEventArgs args)
    {
        var player = _session.Player;
        var envelope = _preview.AudioWaveform.Envelope;
        _state.Text = System.Text.Json.JsonSerializer.Serialize(new
        {
            playerIdentity = player is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(player),
            state = player?.PlaybackSession.PlaybackState.ToString(),
            positionTicks = player?.PlaybackSession.Position.Ticks,
            durationTicks = player?.PlaybackSession.NaturalDuration.Ticks,
            canSeek = player?.PlaybackSession.CanSeek,
            active = _preview.IsPresentationActive,
            envelopeIdentity = envelope is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(envelope),
            channels = envelope?.Channels,
            bins = envelope?.BinCount,
            processedFrames = envelope?.ProcessedFrames,
            isFinal = envelope?.IsFinal
        });
    }

    /// <summary>Changes language within the active pane so native position and envelope retention can be inspected.</summary>
    private void OnLanguage(object sender, RoutedEventArgs args) =>
        _localization.Language.SetLanguage(_localization.Language.IsPseudoLocalized ? "en-US" : "qps-ploc");
}
