// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Play, the position and Loop in one row, for a recording in a side panel. The waveform above it seeks.</summary>
internal sealed partial class PanelTransport : UserControl
{
    private readonly Button _play = new() { MinWidth = 64 };
    private readonly TextBlock _time = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox _loop;
    private readonly Slider _volume = new() { Maximum = 100, StepFrequency = 1 };
    private readonly Grid _volumeRow;
    private IStringCatalog _strings = SharedStrings.Create();
    private MediaPlayer? _player;
    private MediaPlaybackSession? _session;
    private int _refreshQueued;

    internal PanelTransport()
    {
        _time.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        _loop = PanelRow.Check(_strings.GetString("Playback.Loop"));
        _play.Click += (_, _) => Toggle();
        _loop.Click += (_, _) =>
        {
            if (_player is { } player)
            {
                player.IsLoopingEnabled = _loop.IsChecked == true;
            }
        };
        AutomationProperties.SetAutomationId(_play, "Playback.Panel.Play");
        AutomationProperties.SetAutomationId(_time, "Playback.Panel.Position");
        AutomationProperties.SetAutomationId(_loop, "Playback.Panel.Loop");
        AutomationProperties.SetAutomationId(_volume, "Playback.Panel.Volume");
        _volumeRow = PanelRow.Entry(_strings.GetString("Playback.Volume"), _volume);
        _volumeRow.Visibility = Visibility.Collapsed;
        Content = new StackPanel
        {
            Spacing = WorkspaceMetrics.Gap,
            Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap, Children = { _play, _time, _loop } }, _volumeRow }
        };
        Refresh();
    }

    /// <summary>Follows another player, or none. Loop stays as the person left it.</summary>
    internal void SetPlayer(MediaPlayer? player)
    {
        if (_session is not null)
        {
            _session.PositionChanged -= OnSessionChanged;
            _session.NaturalDurationChanged -= OnSessionChanged;
            _session.PlaybackStateChanged -= OnSessionChanged;
        }
        _player = player;
        _session = player?.PlaybackSession;
        if (_session is not null)
        {
            _session.PositionChanged += OnSessionChanged;
            _session.NaturalDurationChanged += OnSessionChanged;
            _session.PlaybackStateChanged += OnSessionChanged;
            if (_loop.IsChecked == true)
            {
                player!.IsLoopingEnabled = true;
            }
            _volume.Value = player!.Volume * 100;
        }
        Refresh();
    }

    /// <summary>Adds the volume below the commands. It sets the preview's volume and follows changes made elsewhere.</summary>
    internal void AddVolume(NativeMediaPreview preview)
    {
        if (_volumeRow.Visibility == Visibility.Visible)
        {
            return;
        }
        _volumeRow.Visibility = Visibility.Visible;
        _volume.Value = preview.Volume * 100;
        _volume.ValueChanged += (_, args) => preview.Volume = args.NewValue / 100;
        preview.VolumeChanged += (_, volume) =>
        {
            if (Math.Abs(_volume.Value - (volume * 100)) >= 1)
            {
                _volume.Value = volume * 100;
            }
        };
    }

    /// <summary>Names the commands in the window's display language.</summary>
    internal void SetStrings(IStringCatalog strings)
    {
        _strings = strings;
        string loop = strings.GetString("Playback.Loop");
        ((TextBlock)_loop.Content).Text = loop;
        AutomationProperties.SetName(_loop, loop);
        string volume = strings.GetString("Playback.Volume");
        ((TextBlock)_volumeRow.Children[0]).Text = volume;
        AutomationProperties.SetName(_volume, volume);
        Refresh();
    }

    private static string Clock(TimeSpan time, CultureInfo culture) => ((int)time.TotalMinutes).ToString(culture) + time.ToString(@"\:ss\.f", culture);

    private void Toggle()
    {
        if (_player is not { } player)
        {
            return;
        }
        if (_session!.PlaybackState == MediaPlaybackState.Playing)
        {
            player.Pause();
        }
        else
        {
            player.Play();
        }
    }

    // The player reports from its own thread and often; one refresh covers every report before it.
    private void OnSessionChanged(MediaPlaybackSession sender, object args)
    {
        if (Interlocked.Exchange(ref _refreshQueued, 1) != 0)
        {
            return;
        }
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            Interlocked.Exchange(ref _refreshQueued, 0);
            Refresh();
        }))
        {
            Interlocked.Exchange(ref _refreshQueued, 0);
        }
    }

    private void Refresh()
    {
        bool playing = _session?.PlaybackState == MediaPlaybackState.Playing;
        _play.Content = _strings.GetString(playing ? "Playback.Pause" : "Playback.Play");
        _play.IsEnabled = _player is not null;
        _time.Text = $"{Clock(_session?.Position ?? TimeSpan.Zero, _strings.Culture)} / {Clock(_session?.NaturalDuration ?? TimeSpan.Zero, _strings.Culture)}";
    }
}
