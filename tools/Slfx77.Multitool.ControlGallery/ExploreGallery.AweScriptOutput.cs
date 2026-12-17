// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Operations;
using Slfx77.Multitool.WinUI.Playback;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class AweScriptsPane
    {
        private readonly ComboBox _format = new() { Header = "Table format", HorizontalAlignment = HorizontalAlignment.Stretch };
        private readonly OutputFolderControl _destination = new();
        private readonly Button[] _exportButtons = [
            new() { Content="Export this file…" }, new() { Content="Export everything…" },
            new() { Content="Export selected table as TSV…" }, new() { Content="Export all tables as TSV…" },
            new() { Content="Export dialogue tables as TSV…" }];
        private readonly TextBlock _exportStatus = Label("", "ExploreMetadataStyle");
        private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed };
        private readonly Button _cancel = new() { Content = "Cancel", Visibility = Visibility.Collapsed };
        private CancellationTokenSource? _job, _voiceSave;
        private readonly NativeMediaPreview _playerView = new() { IsAudioOnly = true, Height = 66 };
        private MediaPlayer? _player;
        private MediaSource? _audioSource;
        private VoiceManifest? _manifest;
        private VoiceLine? _shownVoice;
        private StackPanel? _voiceHost;
        private string? _speechFile;
        private VoiceManifest? _speechManifest;
        private sealed record VoiceManifest(VoiceLine[] Rows);
        private sealed record VoiceLine(int LineIndex, string? Speaker, string ExpectedPath, string Status, string Reason,
            VoiceCandidate[] Candidates, VoiceFile? Audio);
        private sealed record VoiceCandidate(string Path, string Sha256, long Bytes, string Origin);
        private sealed record VoiceFile(string File, string DownloadName, long Bytes, double DurationSeconds);

        private FrameworkElement BuildExportPanel()
        {
            _format.Items.Add("Decoded text (.txt)"); _format.Items.Add("JSON (.json)"); _format.SelectedIndex = 0;
            _format.SelectionChanged += (_, _) => SyncExport();
            _destination.Initialize(_gallery._localization, "AweScripts.Output");
            _destination.BrowseRequested += async (_, _) =>
            {
                try { await _destination.PickAsync(() => _gallery._picker.PickFolderAsync(), () => !_disposed && _job is null); }
                catch (Exception e) { _exportStatus.Text = e.Message; }
            };
            var body = Column(Label("Export scripts", "BodyStrongTextBlockStyle"), _format, _destination);
            string[] ids = ["Selected", "All", "SelectedTsv", "AllTsv", "DialogueTsv"];
            for (var i = 0; i < _exportButtons.Length; i++)
            {
                var mode = i; var button = _exportButtons[i];
                AutomationProperties.SetAutomationId(button, "AweScripts.Export." + ids[i]);
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                button.Click += (_, _) => Track(ExportAsync(mode));
                if (i == 2) body.Children.Add(Label("Tab-separated values", "BodyStrongTextBlockStyle"));
                body.Children.Add(button);
            }
            _cancel.Click += (_, _) => _job?.Cancel();
            AutomationProperties.SetAutomationId(_exportStatus, "AweScripts.ExportStatus");
            body.Children.Add(_cancel); body.Children.Add(_progress); body.Children.Add(_exportStatus);
            _playerView.SetLocalization(_gallery._localization);
            return Scroll(body);
        }

        private ScriptOutput? OutputFor(AweScriptFile file) =>
            file.Outputs.GetValueOrDefault(file.Kind == "level" || (_format.SelectedIndex == 1 && file.Kind is "dialogue-table" or "script-table") ? "json" : "text");

        private void SyncExport()
        {
            if (_inArchive && !_disposed) _syncArchiveExport?.Invoke();
            var ready = _job is null && !_disposed;
            _format.IsEnabled = _destination.IsEnabled = ready;
            _exportButtons[0].IsEnabled = ready && _file is not null;
            _exportButtons[1].IsEnabled = ready && _admitted.Length > 0;
            _exportButtons[2].IsEnabled = ready && _file?.Outputs.ContainsKey("tsv") == true;
            _exportButtons[3].IsEnabled = ready && _source.TsvAll is not null;
            _exportButtons[4].IsEnabled = ready && _source.TsvDialogue is not null;
            _progress.Visibility = _cancel.Visibility = _job is null ? Visibility.Collapsed : Visibility.Visible;
        }

        private async Task ExportAsync(int mode)
        {
            if (_job is not null || _disposed) return;
            var source = _source;
            ScriptOutput?[] requested = mode switch
            {
                0 => [_file is not null ? OutputFor(_file) : null],
                1 => _admitted.Select(OutputFor).ToArray(),
                2 => [_file?.Outputs.GetValueOrDefault("tsv")],
                3 => [source.TsvAll],
                _ => [source.TsvDialogue]
            };
            var outputs = requested.OfType<ScriptOutput>().ToArray();
            if (outputs.Length == 0) return;
            using var owner = _job = new CancellationTokenSource();
            var token = owner.Token;
            _progress.Value = 0; _progress.Maximum = outputs.Length;
            try
            {
                _exportStatus.Text = "";
                string? path = mode < 2 ? await _destination.CaptureAsync(() => _gallery._picker.PickFolderAsync(), () => !_disposed && !token.IsCancellationRequested)
                    : await _gallery._picker.PickSaveFileAsync(outputs[0].Name, "Tab-separated values", [".tsv"]);
                token.ThrowIfCancellationRequested();
                if (path is null) return;
                SyncExport();
                int saved = 0, failed = 0;
                foreach (var output in outputs)
                {
                    token.ThrowIfCancellationRequested();
                    var name = mode == 1 ? output.AllName ?? output.Name : output.Name;
                    var target = mode < 2 ? Path.Combine(path, name) : path;
                    _exportStatus.Text = $"Exporting {name} · {saved + failed} of {outputs.Length}";
                    try
                    {
                        if (mode < 2) Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        await StagedStreamExport.WriteGeneratedAsync(target, async (stream, current) =>
                        {
                            using var original = Packed(output.Path); await original.CopyToAsync(stream, current);
                        }, overwrite: true, cancellationToken: token);
                        saved++;
                    }
                    catch (Exception e) when (e is not OperationCanceledException) { failed++; ToolTipService.SetToolTip(_exportStatus, e.Message); }
                    _progress.Value = saved + failed;
                }
                if (source == _source && !token.IsCancellationRequested) _exportStatus.Text = $"{saved} exported · {failed} failed";
            }
            catch (OperationCanceledException) { if (source == _source) _exportStatus.Text = "Export canceled"; }
            catch (Exception e) { if (source == _source) _exportStatus.Text = e.Message; }
            finally { _job = null; SyncExport(); }
        }

        private void RetireVoice()
        {
            _shownVoice = null;
            if (_voiceHost is { } previous) { previous.Children.Clear(); previous.Visibility = Visibility.Collapsed; }
            _voiceHost = null;
            _player?.Pause(); _playerView.SetPlayer(null);
            _player?.Dispose(); _player = null; _audioSource?.Dispose(); _audioSource = null;
        }

        private void ShowVoice()
        {
            if (_folderDialogue is null) return;
            var speech = _active && !_inArchive && _folderTabs.SelectedKey == "Dialogue";
            VoiceLine? line = null;
            var host = speech ? _folderDialogue.Speech : _voice;
            if (speech && _folderDialogue.SelectedVoice is { } source)
            {
                if (source.FileId != _speechFile)
                {
                    _speechFile = source.FileId;
                    _speechManifest = _gallery.PrivateModel<VoiceManifest>("awe-scripts/audio/" + source.FileId);
                }
                line = _speechManifest?.Rows.FirstOrDefault(r => r.LineIndex == source.Index);
            }
            else if (_active && !_inArchive && _folderTabs.SelectedKey == "Records" && !_workspace.InspectorPanel.IsCollapsed &&
                     _tabs.SelectedItem == _detailsTab && _file?.Kind == "dialogue-table" && _item is { Index: > 0 } item)
                line = _manifest?.Rows.FirstOrDefault(r => r.LineIndex == item.Index);
            if (ReferenceEquals(line, _shownVoice) && ReferenceEquals(host, _voiceHost)) return;
            RetireVoice();
            if (line is null) return;
            _voiceHost = host;
            _shownVoice = line; host.Visibility = Visibility.Visible;
            bool matched = line.Status == "Matched" && line.Candidates.Length == 1;
            string? speaker = speech ? _folderDialogue.SelectedSpeaker : null;
            var status = matched ? "Matched" : line.Status is "Ambiguous" or "Missing" ? line.Status : "Unavailable";
            host.Children.Add(Label($"{speaker ?? line.Speaker ?? "Unknown speaker"} · {status}", "BodyStrongTextBlockStyle"));
            host.Children.Add(Label(matched ? Path.GetFileName(line.Candidates[0].Path) : status switch
            {
                "Ambiguous" => "Several lines share this identity. A recording cannot be assigned to just one line.",
                "Missing" => "No recording was found at the expected path.",
                _ => "This source has no supported voice match for the selected line."
            }, "ExploreMetadataStyle"));
            var evidence = Column(ExplorePropertyRow.Text("Status", line.Status));
            if (speaker != null && line.Speaker is { Length: > 0 } code && speaker != code)
            {
                evidence.Children.Add(ExplorePropertyRow.Text("Speaker ID", code));
            }
            if (!string.IsNullOrEmpty(line.ExpectedPath))
            {
                evidence.Children.Add(ExplorePropertyRow.Text("Expected path", line.ExpectedPath));
            }
            evidence.Children.Add(Label(line.Reason, "ExploreMetadataStyle"));
            foreach (var candidate in line.Candidates)
            {
                evidence.Children.Add(ExplorePropertyRow.Text("Candidate", candidate.Path));
                evidence.Children.Add(ExplorePropertyRow.Text("SHA-256", candidate.Sha256));
                evidence.Children.Add(ExplorePropertyRow.Text("Origin", candidate.Origin));
                evidence.Children.Add(ExplorePropertyRow.Text("Bytes", candidate.Bytes.ToString("N0")));
            }
            var expand = new Expander { Header = "Source details", Content = Scroll(evidence), MaxHeight = 205, HorizontalAlignment = HorizontalAlignment.Stretch };
            host.Children.Add(expand);
            if (!matched)
            {
                host.Children.Add(Label("Skipped for audio export. The dialogue text is still available.", "ExploreMetadataStyle"));
                return;
            }
            string path = line.Candidates[0].Path;
            var plan = Column(ExplorePropertyRow.Text("Original", path),
                ExplorePropertyRow.Text("Output", line.Audio?.DownloadName ?? Path.ChangeExtension(Path.GetFileName(path), ".wav")),
                ExplorePropertyRow.Text("Scope", "Selected line"));
            host.Children.Add(new Expander { Header = "Review audio export", Content = plan, HorizontalAlignment = HorizontalAlignment.Stretch });
            if (line.Audio is not { } audio)
            {
                host.Children.Add(Label("Verified voice. Audio for this table is outside the review sample.", "ExploreMetadataStyle"));
                return;
            }
            var original = Path.Combine(_directory, "audio", audio.File);
            try
            {
                _audioSource = MediaSource.CreateFromUri(new Uri(original));
                _player = new MediaPlayer { AutoPlay = false, Source = _audioSource };
                _playerView.SetPlayer(_player); host.Children.Add(_playerView);
            }
            catch (Exception e) { host.Children.Add(Label(e.Message)); }
            var save = new Button { Content = "Export dialogue audio…" };
            var cancel = new Button { Content = "Cancel", Visibility = Visibility.Collapsed };
            var result = Label("", "ExploreMetadataStyle");
            AutomationProperties.SetAutomationId(save, "AweScripts.ExportVoice");
            host.Children.Add(Alongside(save, cancel)); host.Children.Add(result);
            cancel.Click += (_, _) => _voiceSave?.Cancel();
            save.Click += (_, _) => Track(SaveAsync());
            async Task SaveAsync()
            {
                if (_voiceSave is not null) return;
                using var control = _voiceSave = new CancellationTokenSource();
                save.IsEnabled = false; cancel.Visibility = Visibility.Visible;
                try
                {
                    var target = await _gallery._picker.PickSaveFileAsync(audio.DownloadName, "WAVE audio", [".wav"]);
                    control.Token.ThrowIfCancellationRequested(); if (target is null) return;
                    await StagedStreamExport.WriteGeneratedAsync(target, async (stream, token) =>
                    {
                        using var input = File.OpenRead(original); await input.CopyToAsync(stream, token);
                    }, overwrite: true, cancellationToken: control.Token);
                    result.Text = "Saved " + Path.GetFileName(target);
                }
                catch (OperationCanceledException) { result.Text = "Canceled"; }
                catch (Exception e) { result.Text = e.Message; }
                finally { _voiceSave = null; save.IsEnabled = true; cancel.Visibility = Visibility.Collapsed; }
            }
        }
    }
}
