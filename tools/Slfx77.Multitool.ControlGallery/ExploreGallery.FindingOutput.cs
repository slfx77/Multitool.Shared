// SPDX-License-Identifier: 0BSD
using System.Security.Cryptography;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class FindingReview
    {
        private NativeMediaPreview? _transport;
        private MediaPlayer? _player;
        private MediaSource? _audio;
        private IRandomAccessStream? _stream;
        private readonly CancellationTokenSource _lifetime = new();
        private Task _saving = Task.CompletedTask;
        private int _exportScope;
        private TextBlock? _entries;

        public void Pause() => _player?.Pause();

        private void RetireVoice()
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

        private byte[] ReadClip(Voice clip)
        {
            var path = Path.Combine(_owner._artwork!, "demo", "models", "unused-voice.bin");
            using var bank = File.OpenRead(path);
            if (clip.Offset < 0 || clip.Bytes is < 4 or > 8 * 1024 * 1024 || clip.Offset > bank.Length - clip.Bytes)
            {
                throw new InvalidDataException("The recording is incomplete.");
            }
            bank.Position = clip.Offset;
            var bytes = new byte[clip.Bytes];
            bank.ReadExactly(bytes);
            if (!bytes.AsSpan().StartsWith("OggS"u8) ||
                !Convert.ToHexString(SHA256.HashData(bytes)).Equals(clip.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The recording does not match the review index.");
            }
            return bytes;
        }

        private void AddRecording(Row row, Voice clip)
        {
            byte[] bytes;
            try { bytes = ReadClip(clip); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                _details.Children.Add(Label("Recording unavailable. " + e.Message, "ExploreMetadataStyle"));
                return;
            }

            var message = Label("", "ExploreMetadataStyle");
            var save = new Button { Content = "Save original" };
            AutomationProperties.SetAutomationId(save, "Unused.SaveOriginal");
            save.Click += (_, _) => Save(row.Cells[0], "Ogg Vorbis audio", ".ogg", bytes, message);
            const string unsupported = "Unable to play this Ogg recording here. Save the original to listen in another player.";
            try
            {
                _stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
                _audio = MediaSource.CreateFromStream(_stream, "audio/ogg");
                var player = new MediaPlayer { AutoPlay = false };
                _player = player;
                var queue = View.DispatcherQueue;
                player.MediaFailed += (_, _) => queue.TryEnqueue(() =>
                {
                    if (_player == player) { message.Text = unsupported; }
                });
                _transport = new NativeMediaPreview { IsAudioOnly = true, ShowAudioWaveform = false, ShowFilteringToggle = false };
                AutomationProperties.SetAutomationId(_transport, "Unused.Recording");
                _transport.SetLocalization(_owner._localization);
                _transport.SetPlayer(player);
                player.Source = _audio;
                _details.Children.Add(_transport);
            }
            catch (Exception)
            {
                RetireVoice();
                message.Text = unsupported;
            }
            _details.Children.Add(save);
            _details.Children.Add(message);
        }

        private void ShowExport(Row item)
        {
            var scope = Options("Unused.Export.Scope", "Export scope", ["Visible results", "Current entry"]);
            scope.SelectedIndex = _exportScope;
            var save = new Button { Content = "Save CSV" };
            AutomationProperties.SetAutomationId(save, "Unused.Export.Save");
            var message = Label("", "ExploreMetadataStyle");
            _entries = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(_entries, "Unused.Export.Count");
            scope.SelectionChanged += (_, _) =>
            {
                _exportScope = scope.SelectedIndex;
                UpdateExport();
            };
            save.Click += (_, _) =>
            {
                if (_selected != item) { return; }
                Row[] rows = _exportScope == 0 ? VisibleRows() : [item];
                if (rows.Length > 0) { Save("unused-nv.csv", "CSV", ".csv", Csv(rows), message); }
            };
            _output.Children.Add(Label(item.Subtitle, "BodyStrongTextBlockStyle"));
            _output.Children.Add(scope);
            _output.Children.Add(_entries);
            _output.Children.Add(save);
            _output.Children.Add(Label(_group!.Key == "Voice"
                ? "Includes the source, file, voice type, line ID and size."
                : "Includes the full path, every referring record and the active scope.", "ExploreMetadataStyle"));
            _output.Children.Add(message);
            UpdateExport();
        }

        private void UpdateExport()
        {
            if (_entries is null || _selected is null) { return; }
            int count = _exportScope == 0 ? _binding!.Projection.Rows.Count : 1;
            _entries.Text = $"{count} {(count == 1 ? "entry" : "entries")} · {_group!.Label}";
        }

        private byte[] Csv(Row[] rows)
        {
            var group = _group!;
            bool paths = group.Key != "Voice";
            var headings = new List<string> { "Source" };
            headings.AddRange(group.Columns);
            if (paths)
            {
                headings.AddRange(["Path", "References", "Scope"]);
                if (_options.Compare) { headings.Add("Matching archive"); }
            }
            var output = new StringBuilder();
            void Write(IEnumerable<string> fields) => output
                .AppendJoin(",", fields.Select(value => "\"" + value.Replace("\"", "\"\"") + "\"")).Append("\r\n");
            Write(headings);
            foreach (var row in rows)
            {
                var fields = new List<string> { group.Label };
                fields.AddRange(row.Cells);
                if (_evidence[row].Missing is { } missing)
                {
                    fields.Add(missing.Path);
                    fields.Add(string.Join(" | ", missing.Sources.Select(r => $"{r.Editor} ({r.Id}, {r.Type}.{r.Field})")));
                    fields.Add(_options.Loose ? "Base + loose" : "Base archives");
                    if (_options.Compare) { fields.Add(missing.Comparison ?? ""); }
                }
                Write(fields);
            }
            return Encoding.UTF8.GetBytes(output.ToString());
        }

        private void Save(string name, string type, string extension, byte[] bytes, TextBlock message)
        {
            if (!_saving.IsCompleted || _owner._galleryClosing) { return; }
            Pause();
            _saving = SaveAsync(name, type, extension, bytes, message);
        }

        private async Task SaveAsync(string name, string type, string extension, byte[] bytes, TextBlock message)
        {
            var cancellation = _lifetime.Token;
            try
            {
                var target = await _owner._picker.PickSaveFileAsync(name, type, [extension], cancellation);
                if (target is null) { return; }
                cancellation.ThrowIfCancellationRequested();
                await StagedStreamExport.WriteGeneratedAsync(target, (stream, token) =>
                    stream.WriteAsync(bytes.AsMemory(), token).AsTask(), overwrite: true, cancellationToken: cancellation);
                message.Text = "Saved " + Path.GetFileName(target);
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { message.Text = e.Message; }
        }

        public async ValueTask DisposeAsync()
        {
            _dialog?.Hide();
            RetireVoice();
            await _lifetime.CancelAsync();
            await _saving;
            _lifetime.Dispose();
        }
    }
}
