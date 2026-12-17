// SPDX-License-Identifier: 0BSD
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.WinUI.Operations;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Task<byte[]>? _recoveryPayload;

    // Both panes use the same length- and SHA-verified, immutable review pack.
    private Task<byte[]> RecoveryPayload(ReviewPack<RecoveredContainer> model) =>
        _recoveryPayload ??= LoadReviewPackAsync("awe-recovery", model);

    private static IEnumerable<MediaEntry> RecoveredSounds(ReviewPack<RecoveredContainer> pack)
    {
        foreach (var container in pack.Sources)
        foreach (var entry in container.Rows)
        {
            if (entry.Kind != "Wave" || entry.Duplicate || entry.Silent) continue;
            yield return new MediaEntry("sounds", $"recovery/{container.Path}/{entry.Name}",
                Path.GetFileNameWithoutExtension(entry.Name), Path.GetFileName(container.Path), entry.Length,
                null, 0, 0, 0, null, 0, entry.Channels, entry.Bits, entry.Rate, entry.Frames,
                entry.Samples, entry.Loops, entry.Cues, null, null, entry.Origin, null, null, false,
                Offset: entry.Offset, Recovered: entry);
        }
    }

    private sealed partial class AweMediaPane
    {
        private readonly CheckBox _recovered = new() { Content = "Show recovered", IsChecked = true };
        private readonly TextBlock _soundTitle = Label("", "ExploreSectionHeadingStyle");
        private readonly TextBlock _soundInfo = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _soundChecks = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _soundHint = Label("", "ExploreMetadataStyle");
        private readonly OutputFolderControl _destination = new();
        private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed };
        private readonly Button _cancel = new() { Content = "Cancel", Visibility = Visibility.Collapsed };
        private readonly ReviewWavePlayer? _player;
        private readonly ReviewPack<RecoveredContainer>? _recovery;
        private Task<byte[]>? _payload;

        private FrameworkElement SoundPreview(ReviewWavePlayer player)
        {
            AutomationProperties.SetAutomationId(_loop, "Awe.Audio.Loop");
            AutomationProperties.SetAutomationId(_recovered, "Awe.Audio.Recovered");
            AutomationProperties.SetAutomationId(_soundChecks, "Awe.Audio.CheckedSummary");
            AutomationProperties.SetAutomationId(_soundHint, "Awe.Audio.LoopHint");
            _loop.Click += (_, _) =>
            {
                if (_selection is not null) LoadAudio(_selection.Reference, player.Playing);
            };
            _recovered.Click += (_, _) =>
            {
                if (_recovered.IsChecked != true)
                    Mark(_marks.Where(t => t.Reference.Recovered != null).ToArray(), false);
                Filter();
            };
            _destination.Initialize(_gallery._localization, "Awe.Audio.Output");
            _destination.BrowseRequested += async (_, _) =>
            {
                try { await _destination.PickAsync(_gallery._picker.PickFolderAsync, () => _active && !_closed && _exporting is null); }
                catch (Exception e) { _status.Text = e.Message; }
            };
            _export.Children.Add(Label("Export sounds", "ExploreSectionHeadingStyle"));
            _export.Children.Add(Label("Original WAV files keep their cue points and loop data.", "ExploreMetadataStyle"));
            _export.Children.Add(_destination);
            _export.Children.Add(_soundChecks);
            _cancel.Click += (_, _) => _exporting?.Cancel();
            var panel = Column(Column(_soundTitle, _soundInfo), player.View, Column(_loop, _soundHint));
            panel.MaxWidth = 520;
            panel.Spacing = 16;
            panel.VerticalAlignment = VerticalAlignment.Center;
            return Scroll(panel);
        }

        private void UpdateSoundChecks()
        {
            int hidden = _marks.Count - _visible.Count(_marks.Contains);
            var summary = $"{_marks.Count} checked";
            if (hidden > 0) summary += $" · {hidden} hidden";
            if (_marks.Count > 0) summary += $" · {_marks.Sum(t => (long)t.Reference.Size):N0} bytes";
            _soundChecks.Text = summary + Environment.NewLine + (_recovered.IsEnabled
                ? "Use this sound or checked sounds for recovered audio."
                : "Container and collection exports include all indexed sounds, even when filtered.");
        }

        private void UpdateSoundSelection()
        {
            if (_selection != null && _visible.Contains(_selection)) return;
            if (_visible.FirstOrDefault() is { } first)
            {
                Inspect(first);
                return;
            }
            _selection = null;
            _description.Children.Clear();
            _soundTitle.Text = "No sounds shown";
            _soundInfo.Text = _recovered.IsEnabled && _recovered.IsChecked == false
                ? "Enable Show recovered to browse the recovery sample." : "Check the search or expand a container.";
            _loop.Visibility = _player!.View.Visibility = Visibility.Collapsed;
            _soundHint.Visibility = Visibility.Collapsed;
            _loop.IsChecked = false;
            _player.Load(null);
        }

        private async Task<byte[]> ReadSoundAsync(MediaEntry row, CancellationToken token)
        {
            if (row.Recovered is { } entry)
            {
                var pack = await _payload!.WaitAsync(token).ConfigureAwait(false);
                return pack.AsSpan(entry.Start, entry.Length).ToArray();
            }
            var bytes = await File.ReadAllBytesAsync(Path.Combine(_root, row.File), token).ConfigureAwait(false);
            if (bytes.Length != row.Size || !string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), row.Sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The audio sample does not match its catalog.");
            return bytes;
        }

        private void LoadAudio(MediaEntry row, bool resume)
        {
            _soundTitle.Text = row.Name;
            _soundInfo.Text = $"{row.Source} · {row.Rate:N0} Hz · {row.Bits}-bit · {row.Channels} ch · {(double)row.Frames / row.Rate:F2} s";
            _soundHint.Visibility = Visibility.Visible;
            _loop.Visibility = _player!.View.Visibility = Visibility.Visible;
            _loop.IsEnabled = row.Loops is { Length: > 0 };
            if (!_loop.IsEnabled) _loop.IsChecked = false;
            bool loop = _loop.IsChecked == true;
            _soundHint.Text = row.Loops is { Length: > 0 } ranges
                ? $"Loop frames {ranges[0][0]:N0} – {ranges[0][1]:N0} · Preview only"
                : "No loop in this recording.";
            _player.Load(async token =>
            {
                byte[] bytes = await ReadSoundAsync(row, token).ConfigureAwait(false);
                if (!loop || row.Loops is not { Length: > 0 }) return bytes;
                int start = row.Loops[0][0], end = row.Loops[0][1] + 1;
                var align = (ushort)(row.Channels * row.Bits / 8);
                int repeats = Math.Clamp((int)Math.Ceiling(300d * row.Rate / (end - start)), 1, 64);
                var format = new PcmWaveFormat((ushort)row.Channels, (uint)row.Rate, (uint)(row.Rate * align), align, (ushort)row.Bits);
                var plan = new PcmWaveLoopPlan(format, row.Samples, row.Frames * align, start, end, repeats);
                return await Task.Run(() => WaveExporter.RenderLoop(plan, bytes), token).ConfigureAwait(false);
            }, resume);
        }
    }
}
