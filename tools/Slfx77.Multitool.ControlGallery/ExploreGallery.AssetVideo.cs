// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Playback;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    /// <summary>Plays the bundled MP4 excerpt. The gallery never sends the game's Bink file to FFmpeg.</summary>
    private sealed class AssetVideoPreview : IAsyncDisposable
    {
        private readonly NativeMediaPreview _view = new() { Stretch = Stretch.Uniform, Volume = 0.8 };
        private readonly NativeMediaSession _session;
        private readonly ScrollViewer _scroll = new()
        {
            HorizontalScrollMode = ScrollMode.Enabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        private readonly CheckBox _fit = new() { Content = "Fit to width", IsChecked = true };
        private readonly CheckBox _filter = new() { Content = "Filtering", IsEnabled = false };
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly Task<bool> _ready;
        private XamlRoot? _root;
        // Native playback uses the dimensions of the packaged excerpt until track metadata is available.
        private DecodedVideoFormat _format = new(320, 180, 320, 180);
        private bool _decoded, _closed;
        private bool _active = true;
        private int _version;

        public AssetVideoPreview(ExploreGallery gallery, StackPanel panel, string path, bool clip = false)
        {
            AutomationProperties.SetAutomationId(_view, clip ? "Assets.Extract.Movie" : "Assets.Video.Playback");
            AutomationProperties.SetAutomationId(_fit, "Assets.Video.FitWidth");
            AutomationProperties.SetAutomationId(_filter, "Assets.Video.Filtering");
            AutomationProperties.SetAutomationId(_status, "Assets.Video.Status");
            _view.SetLocalization(gallery._localization);
            _session = new NativeMediaSession(_view);
            _session.FailureReported += (_, error) => { if (!_closed) _status.Text = error.Message; };
            _session.PlayerReplaced += (_, _) =>
            {
                if (_closed || _session.Player is null) return;
                if (_session.Tracks.FirstOrDefault(t => t.Id == _session.TrackSelection.VideoTrackId)?.Video is { } format)
                    _format = format;
                Resize();
            };
            _scroll.Content = _view;
            _scroll.Loaded += (_, _) =>
            {
                if (_closed) return;
                if (_root != null) _root.Changed -= RootChanged;
                _root = _scroll.XamlRoot;
                if (_root != null) _root.Changed += RootChanged;
                Resize();
            };
            _scroll.SizeChanged += (_, _) => Resize();
            _fit.Click += (_, _) => Resize();
            _filter.Click += (_, _) => Resize();
            panel.Children.Add(_scroll);
            if (!clip) panel.Children.Add(ToolBar(_fit, _filter));
            panel.Children.Add(_status);
            _ready = OpenAsync(path);
        }

        private void RootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => Resize();

        private void Resize()
        {
            if (_closed || _scroll.ActualWidth < 1) return;
            double dpi = _root?.RasterizationScale ?? 1;
            double available = _scroll.ActualWidth;
            bool fit = _fit.IsChecked == true;
            _filter.IsEnabled = _decoded && fit;
            bool smooth = fit && _filter.IsChecked == true;
            double ratio = fit ? PixelWidthFit.Scale(_format.DisplayWidth, available, dpi, smooth) : 1;
            if (_decoded && !smooth && ratio > 1)
                ratio = VideoPresentationFit.ClampToBudget(_format.StoredWidth, _format.StoredHeight,
                    (int)ratio, VideoPresentationOptions.DefaultMaximumScaledFrameBytes);
            // Constrain the video row only. Leave room for the measured transport and any track selectors.
            _view.Width = fit ? available : Math.Max(available, _format.DisplayWidth / dpi);
            _view.VideoContentHeight = _format.DisplayHeight * ratio / dpi;
            _view.FilteringEnabled = smooth;
        }

        private async Task<bool> OpenAsync(string path)
        {
            try
            {
                try
                {
                    await _session.PresentDecodedAsync(token => OpenExcerptAsync(path, token),
                        new VideoPresentationOptions(), autoPlay: false);
                    if (_closed) return false;
                    _decoded = true;
                    _status.Text = "MP4 preview · Decoded playback";
                }
                catch (MediaDecoderProvidersDeclinedException error)
                    when (!_closed && !error.Data.Contains(DecodedMediaProviderChain.RetirementDataKey))
                {
                    await _session.ReplaceAsync(_ => Task.FromResult(PreparedMediaInput.FromFile(path)), autoPlay: false);
                    if (_closed) return false;
                    _filter.IsChecked = true;
                    _status.Text = "MP4 preview · Windows playback uses filtering";
                }
                Resize();
                return !_closed && _session.Player != null;
            }
            catch (Exception error)
            {
                if (!_closed) _status.Text = error.Message;
                return false;
            }
        }

        private static async Task<IDecodedMediaSession> OpenExcerptAsync(string path, CancellationToken token)
        {
            var input = new MediaDecoderInput(path, Path.GetFileName(path), requirements: new MediaDecoderRequirements(
                [new MediaTrackRequirement(DecodedMediaKind.Video), new MediaTrackRequirement(DecodedMediaKind.Audio)]));
            var providers = new DecodedMediaProviderChain([new FfmpegDecoderProvider()]);
            var decoder = await providers.OpenAsync(input, new MediaInputOwner(File.OpenRead(path)), token);
            try { return new DecodedMediaSession(decoder); }
            catch
            {
                await decoder.DisposeAsync();
                throw;
            }
        }

        public async void Seek(double seconds)
        {
            int version = ++_version;
            try
            {
                if (await _ready && !_closed && _active && version == _version)
                    _session.Seek(TimeSpan.FromSeconds(seconds));
            }
            catch (Exception error) { if (!_closed) _status.Text = error.Message; }
        }

        public async void Play()
        {
            int version = _version;
            try
            {
                if (_active && await _ready && !_closed && _active && version == _version) _session.Play();
            }
            catch (Exception error) { if (!_closed) _status.Text = error.Message; }
        }

        public void SetActive(bool active)
        {
            if (_closed || active == _active) return;
            _active = active;
            if (_active) return;
            _version++;
            _session.Pause();
        }

        public async ValueTask DisposeAsync()
        {
            if (_closed) return;
            _closed = true;
            if (_root != null) _root.Changed -= RootChanged;
            try { await _session.DisposeAsync(); }
            finally { _view.Dispose(); }
        }
    }
}
