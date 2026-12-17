// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using MeltySynth;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Media.Audio;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    // The gallery shares the review MIDI files and SoundFonts with the browser. Oregon Trail Viewer
    // owns Windows-first playback, installation scanning and live resource decoding.
    private sealed partial class OregonAssetsPane
    {
        private sealed record Song(string Name, int Frames, int Tracks, byte[] Original, string Directory, int[][] Notes);
        private readonly TextBlock _bankStatus = Label("", "ExploreMetadataStyle");
        private readonly Button _bankButton = new() { Content = "MIDI sound bank…" };
        private readonly Dictionary<string, Song> _songs = new(StringComparer.Ordinal);
        private ResourceTile[] _items = [];
        // A borrowed cancellation handle. Inspect owns each request and disposes it when rendering unwinds.
        private CancellationTokenSource? _render;
        private SoundFont? _soundFont;
        private string _bankName = "Frontier.sf2";

        private static Slfx77.Multitool.Core.Media.DecodedImage NotePreview(Song song, CancellationToken token)
        {
            const int width = 248, height = 144;
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = 31;
                pixels[i + 1] = 43;
                pixels[i + 2] = 48;
                pixels[i + 3] = 255;
            }
            foreach (var note in song.Notes)
            {
                token.ThrowIfCancellationRequested();
                var left = Math.Clamp((int)((double)note[0] * width / song.Frames), 0, width - 1);
                var right = Math.Clamp((int)((double)note[1] * width / song.Frames), Math.Min(left + 2, width), width);
                var top = Math.Clamp((int)(137 - (note[3] - 24) * 1.9), 0, height - 2);
                int color = note[2] switch { 20 => 0xd8bc7a, 24 => 0x7acbdd, 32 => 0x83c0a6, _ => 0xc5ace8 };
                for (int y = top; y < top + 2; y++)
                for (int x = left; x < right; x++)
                {
                    var at = (y * width + x) * 4;
                    pixels[at] = (byte)(color >> 16);
                    pixels[at + 1] = (byte)((color >> 8) & 255);
                    pixels[at + 2] = (byte)(color & 255);
                }
            }
            return new(width, height, pixels);
        }

        private readonly CancellationTokenSource _bankLifetime = new();
        private Task _bankChange = Task.CompletedTask;
#if GALLERY_OREGON_DLS
        private static readonly string[] BankExtensions = [".sf2", ".dls"];
        private const string BankLabel = "SoundFont (.sf2) or DLS bank";
#else
        private static readonly string[] BankExtensions = [".sf2"];
        private const string BankLabel = "SoundFont (.sf2)";
#endif

        private static SoundFont LoadMidiBank(string path, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var extension = Path.GetExtension(path);
            if (!BankExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"Choose a {BankLabel}.");
            using var input = File.OpenRead(path);
            if (input.Length > 128 * 1024 * 1024) throw new InvalidDataException("Choose a bank up to 128 MiB.");
#if GALLERY_OREGON_DLS
            if (extension.Equals(".dls", StringComparison.OrdinalIgnoreCase))
            {
                var sounds = OregonTrailViewer.Core.Dls.DownloadableSounds.Parse(input, token);
                using var output = new MemoryStream();
                OregonTrailViewer.Core.Dls.DlsToSf2Converter.Convert(sounds, output, token);
                token.ThrowIfCancellationRequested();
                output.Position = 0;
                return new SoundFont(output);
            }
#endif
            return new SoundFont(input);
        }

        private void SetupMidi(string root)
        {
            var flyout = new Flyout();
            var fallback = Path.Combine(root, _bankName);
            var bank = new TextBox { Header = BankLabel, Text = fallback };
            var feedback = Label("", "ExploreMetadataStyle");
            var apply = new Button { Content = "Apply" };
            var browse = new Button { Content = "Browse…" };
            var reset = new Button { Content = "Review default" };
            var options = new ComboBox { Header = "Sound banks", HorizontalAlignment = HorizontalAlignment.Stretch };
            var paths = new List<string>();
            void AddBank(string name, string path)
            {
                if (!File.Exists(path)) return;
                options.Items.Add(name);
                paths.Add(path);
            }
            AddBank("Frontier.sf2", fallback);
            AddBank("Dusk.sf2", Path.Combine(root, "Dusk.sf2"));
#if GALLERY_OREGON_DLS
            AddBank("Riverside.dls", Path.Combine(root, "Riverside.dls"));
            AddBank("Windows default (gm.dls)", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "gm.dls"));
#endif
            options.SelectedIndex = paths.IndexOf(fallback);
            options.SelectionChanged += (_, _) =>
            {
                if (options.SelectedIndex >= 0) bank.Text = paths[options.SelectedIndex];
            };
            bank.TextChanged += (_, _) =>
            {
                options.SelectedIndex = paths.FindIndex(p => p.Equals(bank.Text, StringComparison.OrdinalIgnoreCase));
            };
            if (paths.Count == 0) options.Visibility = Visibility.Collapsed;
            var actions = Column(browse, apply);
            actions.Orientation = Orientation.Horizontal;
            var body = Column(Label("Previews and new conversions use this bank. Running conversions keep their original bank."),
                options, bank, actions, reset, feedback);
            body.MaxWidth = 360;
            flyout.Content = body;
            _bankButton.Flyout = flyout;
            void EnableBankControls(bool enabled) =>
                options.IsEnabled = bank.IsEnabled = apply.IsEnabled = browse.IsEnabled = reset.IsEnabled = enabled;
            void ReportError(Exception error)
            {
                if (_closed) return;
                feedback.Text = error.Message;
                _bankStatus.Text = _soundFont is null ? error.Message : $"{_bankName} · {error.Message}";
            }
            async Task ChangeBankAsync(string path)
            {
                if (_closed) return;
                EnableBankControls(false);
                feedback.Text = "Reading sound bank…";
                try
                {
                    var selected = string.IsNullOrWhiteSpace(path) ? fallback : Path.GetFullPath(path.Trim());
                    var token = _bankLifetime.Token;
                    var soundFont = await Task.Run(() => LoadMidiBank(selected, token), token);
                    if (_closed) return;
                    _soundFont = soundFont;
                    _bankName = Path.GetFileName(selected);
                    bank.Text = selected;
                    _bankStatus.Text = _bankName;
                    feedback.Text = "Bank selection applied.";
                    if (_focused?.Reference.Kind == "LooseMid") Inspect(_focused);
                }
                catch (Exception error) { ReportError(error); }
                finally { if (!_closed) EnableBankControls(true); }
            }
            apply.Click += (_, _) => _bankChange = ChangeBankAsync(bank.Text);
            reset.Click += (_, _) => _bankChange = ChangeBankAsync(fallback);
            browse.Click += async (_, _) =>
            {
                flyout.Hide();
                EnableBankControls(false);
                try
                {
                    var path = await _gallery._picker.PickFileAsync(BankExtensions);
                    if (!_closed && path is not null) await (_bankChange = ChangeBankAsync(path));
                }
                catch (Exception error) { ReportError(error); }
                finally { if (!_closed) EnableBankControls(true); }
            };
        }

        private static OregonResource AppendSong(MemoryStream stream, Song song)
        {
            var start = checked((int)stream.Length);
            stream.Write(song.Original);
            return new OregonResource(song.Name, "LooseMid", JsonSerializer.SerializeToElement("MIDI"),
                JsonSerializer.SerializeToElement(song.Name), 0, song.Original.Length, start, true, null,
                $"{TimeSpan.FromSeconds(song.Frames / 44100d):m\\:ss} · {song.Tracks} tracks", song.Directory);
        }

        private static byte[] RenderSong(Song song, SoundFont bank, CancellationToken token)
        {
            const int rate = 44100;
            token.ThrowIfCancellationRequested();
            using var midi = new MemoryStream(song.Original, false);
            var file = new MidiFile(midi);
            var frames = checked((long)Math.Ceiling(file.Length.TotalSeconds * rate));
            if (frames < 1 || frames > rate * 120) throw new InvalidDataException("Unexpected review MIDI duration.");
            var renderer = new MidiFileSequencer(new Synthesizer(bank, new SynthesizerSettings(rate)));
            renderer.Play(file, false);
            IEnumerable<ReadOnlyMemory<short>> Blocks()
            {
                const int count = 4096;
                var left = new float[count];
                var right = new float[count];
                var samples = new short[count * 2];
                for (long i = 0; i < frames; i += count)
                {
                    token.ThrowIfCancellationRequested();
                    var n = (int)Math.Min(count, frames - i);
                    renderer.Render(left.AsSpan(0, n), right.AsSpan(0, n));
                    for (var j = 0; j < n; j++)
                    {
                        samples[2 * j] = (short)(Math.Clamp(left[j], -1f, 1f) * 32767);
                        samples[2 * j + 1] = (short)(Math.Clamp(right[j], -1f, 1f) * 32767);
                    }
                    yield return samples.AsMemory(0, n * 2);
                }
            }
            using var output = new MemoryStream();
            WaveExporter.WritePcm16Blocks(output, rate, 2, frames, Blocks(), null, token);
            return output.ToArray();
        }
    }
}
