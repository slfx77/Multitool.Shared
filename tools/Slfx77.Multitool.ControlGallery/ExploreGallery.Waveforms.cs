// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private static async ValueTask<IAudioSource> OpenWaveAsync(byte[] bytes, CancellationToken token)
    {
        var stream = new MemoryStream(bytes, writable: false);
        try { return await PcmWaveReader.OpenAsync(stream, cancellationToken: token); }
        catch { stream.Dispose(); throw; }
    }

    // Called by the thumbnail workers. Use the same PCM reader and peak reduction as the player.
    private static async ValueTask<ThumbnailContent> WaveThumbnailAsync(byte[] bytes, int width, CancellationToken token)
    {
        AudioWaveformEnvelope? envelope = null;
        await foreach (var snapshot in AudioWaveformGenerator.GenerateAsync(
            t => OpenWaveAsync(bytes, t), cancellationToken: token))
            envelope = snapshot;
        if (envelope is not { BinCount: > 0 }) throw new InvalidDataException("Empty audio preview.");
        var columns = new AudioWaveformColumns(envelope, width);
        int height = Math.Max(2, width * 5 / 11);
        var rgba = new byte[width * height * 4];
        for (int x = 0; x < width; x++)
        {
            token.ThrowIfCancellationRequested();
            float low = 0, high = 0;
            for (int ch = 0; ch < columns.Channels; ch++)
            {
                var peak = columns.GetPeak(x * columns.Count / width, ch);
                low = Math.Min(low, peak.Minimum);
                high = Math.Max(high, peak.Maximum);
            }
            int top = (int)((1 - high) * height / 2), bottom = (int)((1 - low) * height / 2);
            for (int y = 0; y < height; y++)
            {
                bool ink = y >= top && y <= bottom;
                int i = (y * width + x) * 4;
                rgba[i] = ink ? (byte)0x87 : (byte)0x21;
                rgba[i + 1] = ink ? (byte)0xd9 : (byte)0x2c;
                rgba[i + 2] = ink ? (byte)0xe4 : (byte)0x30;
                rgba[i + 3] = 255;
            }
        }
        return new ThumbnailContent(new DecodedImage(width, height, rgba));
    }

    private sealed class ReviewWavePlayer : IAsyncDisposable
    {
        public NativeMediaPreview View { get; } = new()
        {
            IsAudioOnly = true, ShowAudioWaveform = true, ShowFilteringToggle = false, Volume = .8
        };
        private readonly NativeMediaSession _session;
        private readonly TextBlock _message;
        private Task<bool> _preparing = Task.FromResult(false);
        private int _version;
        private bool _active = true, _closed;
        public bool Playing => _session.Player?.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;

        public ReviewWavePlayer(ExploreGallery gallery, string id, TextBlock message)
        {
            _message = message;
            View.SetLocalization(gallery._localization);
            AutomationProperties.SetAutomationId(View, id);
            _session = new NativeMediaSession(View);
            _session.FailureReported += (_, e) => { if (!_closed) _message.Text = e.Message; };
        }

        public void Load(Func<CancellationToken, Task<byte[]>>? read, bool resume = false)
        {
            if (_closed) return;
            _preparing = PrepareAsync(read is null ? null : async token =>
            {
                var bytes = await read(token);
                var input = await PreparedMediaInput.FromWaveAsync(bytes, token);
                return input.WithWaveformSource(t => OpenWaveAsync(bytes, t));
            }, ++_version);
            if (resume) Play();
        }

        // Retain the same encoded recording for Windows playback and independent waveform decoding.
        public void LoadRecording(string path)
        {
            if (_closed) return;
            _preparing = PrepareAsync(token =>
            {
                token.ThrowIfCancellationRequested();
                var input = new MediaDecoderInput(path, Path.GetFileName(path));
                var decoders = new DecodedMediaProviderChain([new FfmpegDecoderProvider()]);
                return WindowsFirstMediaInput.CreateAsync(input, new MediaInputOwner(File.OpenRead(path)), decoders, token);
            }, ++_version);
        }

        private async Task<bool> PrepareAsync(Func<CancellationToken, Task<PreparedMediaInput>>? prepare, int version)
        {
            try
            {
                if (prepare == null)
                {
                    await _session.ClearAsync();
                    return false;
                }
                await _session.ReplaceAsync(prepare, autoPlay: false);
                return true;
            }
            catch (OperationCanceledException) { return false; }
            catch (Exception e)
            {
                if (!_closed && version == _version) _message.Text = e.Message;
                return false;
            }
        }

        public async void Play()
        {
            int version = _version;
            try
            {
                if (_active && await _preparing && _active && version == _version) _session.Play();
            }
            catch (Exception e) { if (!_closed && version == _version) _message.Text = e.Message; }
        }

        public void SetActive(bool active)
        {
            if (_closed) return;
            _active = active;
            if (!active)
            {
                ++_version;
                _session.Pause();
            }
        }

        public async ValueTask DisposeAsync()
        {
            SetActive(false);
            _closed = true;
            try { await _session.DisposeAsync(); }
            finally { View.Dispose(); }
        }
    }
}
