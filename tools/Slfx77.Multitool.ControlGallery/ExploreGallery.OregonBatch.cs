// SPDX-License-Identifier: 0BSD
using MeltySynth;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class OregonAssetsPane
    {
        private readonly Button _single = new() { Content = "Extract original" };
        private readonly Button _convert = new() { Content = "Batch convert…" };
        private readonly CheckBox _replaceConverted = new() { Content = "Replace converted files" };
        private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed, Maximum = 1 };
        private readonly TextBlock _summary = Label("");
        private readonly TextBlock _checkSummary = Label("", "ExploreMetadataStyle");
        private readonly ItemTable _receipt = new() { MaxHeight = 220 };
        private readonly OperationRows _outcomes = new();
        private readonly Grid _report = new() { Visibility = Visibility.Collapsed };
        private readonly Button _collapse = new() { Content = "Hide results" };
        private bool _converting;
        private readonly CheckBox _checkedOnly = new() { Content = "Checked only" };
        private readonly CheckBox _fullPaths = new() { Content = "Full paths" };
        private readonly TextBox _findOutput = new() { PlaceholderText = "Filter results", Width = 164, MinWidth = 0 };
        private List<string[]> _records = [];

        private void RefreshReport()
        {
            bool full = _fullPaths.IsChecked == true;
            string query = _findOutput.Text.Trim();
            _outcomes.Set(_records.Where(row => row.Any(value => value.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .Select(row => full ? row : new[] { row[4], row[1], row[5], row[3], row[0], row[2] }));
        }

        private static string ShortPath(string path) =>
            Path.Combine(Path.GetFileName(Path.GetDirectoryName(path)) ?? "", Path.GetFileName(path));

        private Grid WithOutputReport()
        {
            AutomationProperties.SetAutomationId(_receipt, "Oregon.Assets.OutputResults");
            AutomationProperties.SetName(_progress, "Output progress");
            var columns = new[] { "Source", "Status", "Output", "Detail" };
            double[] widths = [264, 112, 320, 210];
            _receipt.Bind(columns.Select((caption, i) =>
                new TableColumn<OperationLine>(caption, "Gallery.Column." + caption, TableColumnKind.Text, row => row.Cells[i])
                {
                    MinWidth = i == 1 ? 80 : 120,
                    Width = i == 3 ? double.NaN : widths[i],
                    Star = i == 3,
                    ToolTip = row => i is 0 or 2 && _fullPaths.IsChecked != true ? row.Cells[i == 0 ? 4 : 5] : row.Cells[i]
                }).ToArray(), _outcomes, new TableOptions { Selection = TableSelection.None }, _gallery._localization);
            _report.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _report.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var head = new Grid { Margin = new Thickness(10, 4, 10, 4), ColumnSpacing = 8 };
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _summary.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(_summary);
            Grid.SetColumn(_findOutput, 1);
            head.Children.Add(_findOutput);
            Grid.SetColumn(_fullPaths, 2);
            head.Children.Add(_fullPaths);
            _findOutput.TextChanged += (_, _) => RefreshReport();
            _fullPaths.Click += (_, _) => RefreshReport();
            Grid.SetColumn(_collapse, 3);
            head.Children.Add(_collapse);
            _collapse.Click += (_, _) => ShowReport(_receipt.Visibility != Visibility.Visible);
            _report.Children.Add(head);
            Grid.SetRow(_receipt, 1);
            _report.Children.Add(_receipt);
            var body = new Grid();
            body.RowDefinitions.Add(new RowDefinition());
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.Children.Add(_layout);
            Grid.SetRow(_report, 1);
            body.Children.Add(_report);
            return body;
        }

        private void ShowReport(bool open)
        {
            _findOutput.Visibility = _fullPaths.Visibility = _receipt.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            _collapse.Content = open ? "Hide results" : "Show results";
        }

        private StackPanel OutputControls()
        {
            _checkedOnly.Click += (_, _) => Filter();
            _single.Click += (_, _) => RunOutput(false, true);
            _extract.Click += (_, _) => RunOutput(false);
            _convert.Click += (_, _) => RunOutput(true);
            _cancel.Click += (_, _) => _job?.Cancel();
            return Column(Label("Original bytes", "ExploreSectionHeadingStyle"), _single, _extract, _replace,
                Label("Conversion", "ExploreSectionHeadingStyle"), _checkSummary, _convert, _replaceConverted,
                _checkedOnly, Command("Clear selection", () => Mark(_all, false)), _cancel, _progress, _feedback);
        }

        private void RunOutput(bool convert, bool single = false)
        {
            if (_closed || _job is not null || !_work.IsCompleted)
            {
                return;
            }
            // Snapshot checks, focused row, overwrite policy and bank before opening the picker.
            OregonResource[] rows = single ? (_focused is null ? [] : [_focused.Reference])
                : _items.Where(t => _checked.Contains(t) && (!convert || t.Reference.Convertible)).Select(t => t.Reference).ToArray();
            if (rows.Length > 0)
            {
                _work = WriteOutputsAsync(rows, convert, (convert ? _replaceConverted : _replace).IsChecked == true, _soundFont, _bankName);
            }
        }

        private async Task<ReadOnlyMemory<byte>> OutputBytesAsync(OutputFile file, bool convert, SoundFont? bank,
            CancellationToken token)
        {
            if (file.Manifest is not null)
            {
                return await File.ReadAllBytesAsync(Path.Combine(_root, file.Manifest), token);
            }
            var row = file.Inputs[0];
            if (row.Kind == "LooseWav")
            {
                return await ReadRecordingAsync(row, token);
            }
            if (!convert || row.Kind == "EmbeddedWav")
            {
                return _data.AsMemory(row.Start, row.Size);
            }
            return await Task.Run(() => row.Kind switch
            {
                "LooseMid" => RenderSong(_songs[row.Id], bank ?? throw new InvalidOperationException("Select a MIDI sound bank."), token),
                "StringTable" or "RcDataText" => TableBytes(file.Inputs, token),
                "Cursor" => PngExporter.Encode(CursorImage(row, token), token),
                _ => PngExporter.Encode(Decode(row.Image!, token), token)
            }, token);
        }

        private async Task WriteOutputsAsync(OregonResource[] rows, bool convert, bool overwrite, SoundFont? bank, string bankName)
        {
            using var job = new CancellationTokenSource();
            _job = job;
            _converting = convert;
            Sync();
            var results = new List<string[]>();
            int saved = 0, skipped = 0, failed = 0, processed = 0;
            string heading = convert ? "Conversion" : "Extraction";
            string? destination = null;
            string? interrupted = null;
            try
            {
                var plan = PlanOutputs(rows, convert).ToArray();
                destination = await _gallery._picker.PickFolderAsync();
                if (string.IsNullOrEmpty(destination))
                {
                    return;
                }
                _progress.Maximum = plan.Length;
                _progress.Value = 0;
                _progress.Visibility = Visibility.Visible;
                _report.Visibility = Visibility.Collapsed;
                foreach (var file in plan)
                {
                    job.Token.ThrowIfCancellationRequested();
                    _feedback.Text = $"{_progress.Value + 1:N0} / {plan.Length:N0} · {Path.GetFileName(file.Path)}";
                    string status;
                    string detail = file.Manifest is not null ? "Supplemental manifest"
                        : file.Inputs.Length > 1 ? $"{file.Inputs.Length} resources in this CSV"
                        : convert && file.Inputs[0].Kind == "LooseMid" ? bankName : file.Inputs[0].Kind;
                    try
                    {
                        var bytes = await OutputBytesAsync(file, convert, bank, job.Token);
                        if (await SaveOriginalAsync(destination, file.Path, bytes, overwrite, job.Token))
                        {
                            status = "Saved";
                            saved++;
                        }
                        else
                        {
                            status = "Skipped";
                            detail = "File already exists";
                            skipped++;
                        }
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    {
                        status = "Failed";
                        detail = error.Message;
                        failed++;
                    }
                    if (file.Manifest is not null)
                    {
                        results.Add(["Manifest", status, file.Path, detail, "Manifest", ShortPath(file.Path)]);
                    }
                    foreach (var source in file.Inputs)
                    {
                        string caption = source.ModuleName is null ? source.Id :
                            $"{source.ModuleName} · {OregonResource.Identifier(source.Name)}";
                        results.Add([source.Id, status, file.Path, detail, caption, ShortPath(file.Path)]);
                        processed++;
                    }
                    _progress.Value++;
                }
            }
            catch (OperationCanceledException) when (job.IsCancellationRequested)
            {
                interrupted = "Canceled";
            }
            catch (Exception error)
            {
                interrupted = error.Message;
            }
            finally
            {
                if (!_closed)
                {
                    if (!string.IsNullOrEmpty(destination))
                    {
                        string status = interrupted is null ? heading : $"{heading} · {interrupted}";
                        _summary.Text = $"{status} · {processed:N0} / {rows.Length:N0} resources · {saved:N0} files saved · {skipped:N0} skipped · {failed:N0} failed";
                        _feedback.Text = destination;
                        _records = results;
                        _findOutput.Text = "";
                        RefreshReport();
                        _report.Visibility = Visibility.Visible;
                        ShowReport(results.Count > 0);
                    }
                    else if (interrupted is not null)
                    {
                        _feedback.Text = interrupted;
                    }
                    _progress.Visibility = Visibility.Collapsed;
                }
                _job = null;
                _converting = false;
                if (!_closed)
                {
                    Sync();
                }
            }
        }
    }
}
