// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class NeversoftFilesPane
    {
        private static readonly int[] ImageWidths = [256, 320, 384, 480, 512, 640, 768, 1024];
        private static readonly int[] Rates = [0, 11025, 22050, 44100];
        private readonly Dictionary<string, int> _widths = [];
        private readonly ComboBox _rate = Options("Nmt.Files.Export.Rate", "Sample rate", RateNames());
        private int _previewRateIndex;
        private NativeMediaPreview? _transport;
        private MediaPlayer? _player;
        private MediaSource? _audio;
        private IRandomAccessStream? _stream;

        private static string[] RateNames() => Rates.Select(rate => rate == 0 ? "Authored rate" : $"{rate:N0} Hz").ToArray();

        private static DecodedImage DecodeTexture(ReadOnlySpan<byte> data, CdTexture t, CancellationToken token)
        {
            var pixels = new byte[checked(t.Width * t.Height * 4)];
            for (int y = 0, k = 0; y < t.Height; y++)
            {
                token.ThrowIfCancellationRequested();
                var line = data[(t.Start + y * t.Pitch)..];
                for (int x = 0; x < t.Width; x++, k += 4)
                {
                    int index = t.Colors == 16 ? (line[x / 2] >> ((x & 1) * 4)) & 15 : line[x];
                    int color = BinaryPrimitives.ReadUInt16LittleEndian(data[(t.Palette + index * 2)..]);
                    if ((color & 32767) == 31775) continue;
                    for (int j = 0; j < 3; j++) pixels[k + j] = (byte)(((color >> (5 * j)) & 31) * 255 / 31);
                    pixels[k + 3] = 255;
                }
            }
            return new(t.Width, t.Height, pixels);
        }

        private CdEntry WithWidth(CdEntry row)
        {
            if (row.Kind != "Image" || !_widths.TryGetValue(row.Path, out int width)) return row;
            int length = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(row.Offset + 8));
            return row with { Width = width, Height = (length - 8) / 2 / width };
        }

        private void ShowImage(CdEntry row)
        {
            var image = Decode(WithWidth(row), CancellationToken.None);
            _picture.SetSource(image);
            ShowBody(_picture);
            var save = Command("Save PNG", () => SaveBytes(Path.ChangeExtension(row.Name, ".png"), PngExporter.Encode(image)));
            if (row.Kind != "Image")
            {
                _commands.Children.Insert(0, save);
                return;
            }
            var width = Options("Nmt.Files.Width", "Image width", ImageWidths.Select(w => w.ToString()).ToArray());
            width.SelectedIndex = Array.IndexOf(ImageWidths, image.Width);
            width.SelectionChanged += (_, _) =>
            {
                if (width.SelectedIndex < 0 || _focus?.Reference != row || _closed) return;
                _widths[row.Path] = ImageWidths[width.SelectedIndex];
                image = Decode(WithWidth(row), CancellationToken.None);
                _picture.SetSource(image);
            };
            _commands.Children.Insert(0, ToolBar(Label("Width"), width, save));
        }

        // The review bank supplies byte ranges and rates. Each clip starts with a fresh PS1 ADPCM history.
        private byte[] DecodeSound(CdEntry row, CdSound sound, int rate, out short[] pcm)
        {
            ReadOnlySpan<int> a = [0, 60, 115, 98, 122], b = [0, 0, -52, -55, -60];
            var bytes = _data.AsSpan(row.Offset, row.Size)[sound.Start..sound.End];
            pcm = new short[bytes.Length / 16 * 28];
            int count = 0, u = 0, v = 0;
            for (int pos = 0; pos + 16 <= bytes.Length; pos += 16)
            {
                int shift = bytes[pos] & 15, filter = bytes[pos] >> 4;
                if (filter >= a.Length) throw new InvalidDataException("Invalid sound predictor.");
                if (shift > 12) shift = 9;
                for (int i = 0; i < 28; i++)
                {
                    int n = (bytes[pos + 2 + i / 2] >> ((i & 1) * 4)) & 15;
                    int x = ((n >= 8 ? n - 16 : n) << (12 - shift)) + ((a[filter] * u) >> 6) + ((b[filter] * v) >> 6);
                    v = u;
                    u = Math.Clamp(x, short.MinValue, short.MaxValue);
                    pcm[count++] = (short)u;
                }
                if ((bytes[pos + 1] & 1) != 0) break;
            }
            if (count != pcm.Length) Array.Resize(ref pcm, count);
            using var wav = new MemoryStream();
            WaveExporter.WritePcm16(wav, rate == 0 ? sound.Rate : rate, 1, pcm);
            return wav.ToArray();
        }

        private async Task PlayWhenReadyAsync(CdTile tile, Task showing)
        {
            await showing;
            if (ShowingPreview && _focus == tile && _showing == showing) _player?.Play();
        }

        private void StopSound()
        {
            _transport?.SetPlayer(null);
            _transport?.Dispose();
            _transport = null;
            _player?.Dispose();
            _player = null;
            _audio?.Dispose();
            _audio = null;
            _stream?.Dispose();
            _stream = null;
        }

        private void ShowBank(CdEntry row)
        {
            var clips = row.Sounds!;
            var pick = Options("Nmt.Files.Clip", "Sound", clips.Select(s => s.Name).ToArray());
            var rate = Options("Nmt.Files.Rate", "Sample rate", RateNames());
            rate.SelectedIndex = _previewRateIndex;
            var host = new Grid();
            var status = Label("", "ExploreMetadataStyle");
            byte[]? wav = null;
            var save = Command("Save WAV", () =>
            {
                if (wav != null && pick.SelectedIndex >= 0) SaveBytes(clips[pick.SelectedIndex].Name, wav);
            });
            var bank = Column(Label($"VAB bank · {clips.Length} members", "BodyStrongTextBlockStyle"),
                pick, host, status, Label("Preview rate"), rate, save,
                Label("Check the bank in Files to extract all or selected members at a separate output rate.", "ExploreMetadataStyle"));
            _other.Content = AudioExamples(bank, LoadClip);
            pick.SelectionChanged += (_, _) => LoadClip();
            rate.SelectionChanged += (_, _) => LoadClip();
            LoadClip();

            void LoadClip()
            {
                if (_closed || _focus?.Reference != row || pick.SelectedIndex < 0 || rate.SelectedIndex < 0) return;
                StopSound();
                _previewRateIndex = rate.SelectedIndex;
                host.Children.Clear();
                var clip = clips[pick.SelectedIndex];
                int hz = rate.SelectedIndex == 0 ? clip.Rate : Rates[rate.SelectedIndex];
                wav = null;
                save.IsEnabled = false;
                try
                {
                    wav = DecodeSound(row, clip, hz, out var samples);
                    save.IsEnabled = true;
                    var envelope = new AudioWaveformBuilder(hz, 1, samples.Length);
                    envelope.Append(Array.ConvertAll(samples, sample => sample / 32768f));
                    status.Text = $"{hz:N0} Hz · Mono · {(double)samples.Length / hz:0.00} s";
                    _stream = new MemoryStream(wav, false).AsRandomAccessStream();
                    _audio = MediaSource.CreateFromStream(_stream, "audio/wav");
                    var player = _player = new MediaPlayer { AutoPlay = false };
                    var queue = host.DispatcherQueue;
                    player.MediaFailed += (_, _) => queue.TryEnqueue(() =>
                    {
                        if (_player == player) status.Text = "Playback unavailable. Save WAV to listen externally.";
                    });
                    _transport = new NativeMediaPreview { IsAudioOnly = true, ShowAudioWaveform = true, ShowFilteringToggle = false };
                    _transport.SetLocalization(_gallery._localization);
                    host.Children.Add(_transport);
                    _transport.SetPlayer(player);
                    player.Source = _audio;
                    _transport.AudioWaveform.SetAvailable(true);
                    _transport.AudioWaveform.SetEnvelope(envelope.Complete());
                }
                catch (Exception e) { status.Text = e.Message; }
            }
        }
    }
}
