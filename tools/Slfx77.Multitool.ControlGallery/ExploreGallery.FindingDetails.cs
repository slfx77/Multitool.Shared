// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class FindingReview
    {
        private readonly StackPanel _details = new() { Spacing = 10 };
        private readonly StackPanel _contents = new() { Spacing = 8 };
        private readonly StackPanel _output = new() { Spacing = 10 };
        private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        private string FileCount(bool loose) => _sample is null
            ? "Built-in voice index · private review files unavailable"
            : $"{_sample.Records:N0} records · {_sample.BaseFiles + (loose ? _sample.LooseFiles : 0):N0} files in scope";

        private async Task ConfigureAsync()
        {
            if (_dialog is not null || View.XamlRoot is null) { return; }
            Pause();
            static CheckBox Check(string id, string caption, bool state)
            {
                var item = new CheckBox { Content = Label(caption), IsChecked = state };
                AutomationProperties.SetName(item, caption);
                AutomationProperties.SetAutomationId(item, "Unused.Options." + id);
                return item;
            }
            bool available = _sample is { Missing.Length: > 0 } && _sample.Missing.All(item => item.Sources.Length > 0);
            var loose = Check("Loose", "Include loose files", _options.Loose);
            var compare = Check("Compare", "Compare missing paths with Fallout 3 archives", _options.Compare);
            var voice = Check("Voice", "Find recordings without a dialogue line", _options.Voice);
            var paths = Check("Paths", "Find named files missing from this source", _options.Paths);
            paths.IsEnabled = available;
            var estimate = Label("", "ExploreMetadataStyle");
            var limitations = Column(Label(_sample is null
                ? _problem ?? "Attach the private review files for missing paths, archive comparison and recordings."
                : "Direct references from " + string.Join(", ", _sample.Types) +
                  ". Folder references, alternate sound extensions, DLC and patches are excluded."),
                Label("This sample checks names and references. It cannot determine reachability, conditions or player routes."));
            var body = Column(Label("Review indexed examples from FalloutNV.esm and six base archives. No installation is scanned."),
                Label("Scope", "BodyStrongTextBlockStyle"), loose, compare,
                Label("Tier 1 · Names and references", "BodyStrongTextBlockStyle"), voice, paths,
                new Expander
                {
                    Header = "What can this sample check?", Content = limitations,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                }, estimate);
            var dialog = new ContentDialog
            {
                XamlRoot = View.XamlRoot, Title = "Analyze unused content", Content = Scroll(body),
                PrimaryButtonText = "Analyze sample", CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };
            AutomationProperties.SetAutomationId(dialog, "Unused.Options.Dialog");
            void Update()
            {
                loose.IsEnabled = compare.IsEnabled = paths.IsChecked == true;
                dialog.IsPrimaryButtonEnabled = paths.IsChecked == true || voice.IsChecked == true;
                estimate.Text = dialog.IsPrimaryButtonEnabled ? FileCount(loose.IsChecked == true) : "Choose at least one check.";
            }
            foreach (var item in new[] { loose, compare, voice, paths }) { item.Click += (_, _) => Update(); }
            Update();
            _dialog = dialog;
            try
            {
                if (await dialog.ShowAsync() == ContentDialogResult.Primary && !_owner._galleryClosing)
                {
                    Apply(new Analysis(loose.IsChecked == true, compare.IsChecked == true, voice.IsChecked == true,
                        paths.IsChecked == true));
                }
            }
            catch (Exception ex)
            {
                if (!_owner._galleryClosing) { _status.Text = ex.Message; }
            }
            finally { _dialog = null; }
        }

        private static TextBlock Copyable(string text)
        {
            var label = Label(text);
            label.IsTextSelectionEnabled = true;
            return label;
        }

        private void Inspect(Row? row)
        {
            RetireVoice();
            _selected = row;
            _export.IsEnabled = row is not null;
            _details.Children.Clear();
            _contents.Children.Clear();
            _output.Children.Clear();
            _workspace.InspectorHeader = Label(row?.Title ?? "No selection", "ExploreSectionHeadingStyle");
            if (row is null)
            {
                foreach (var page in new[] { _details, _contents, _output })
                {
                    page.Children.Add(Label("No matching entries. Try another search or group."));
                }
                return;
            }
            var item = _evidence[row];
            _details.Children.Add(Copyable(row.Subtitle));
            if (item.Missing is { } missing) { DescribeMissing(missing); }
            else { DescribeRecording(row, item.Clip); }
            var fields = _group!.Columns.Zip(row.Cells).ToDictionary(p => p.First, p => p.Second);
            var raw = JsonSerializer.Serialize(new
            {
                Fields = fields, item.Path, Bytes = item.Clip?.Bytes, Sha256 = item.Clip?.Sha256,
                References = item.Missing?.Sources, MatchingArchive = _options.Compare ? item.Missing?.Comparison : null
            }, Indented);
            var json = Copyable(raw);
            json.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Consolas");
            _contents.Children.Add(Label("Sample fields", "BodyStrongTextBlockStyle"));
            _contents.Children.Add(json);
            ShowExport(row);
        }

        private void Evidence(string heading, string fact, string verdict)
        {
            _details.Children.Add(Label(heading, "BodyStrongTextBlockStyle"));
            var block = new Border
            {
                BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(10, 0, 0, 0),
                Child = Column(Copyable(fact), Copyable(verdict))
            };
            if (Application.Current.Resources.TryGetValue("ExploreAccentBrush", out var accent))
            {
                block.BorderBrush = accent as Microsoft.UI.Xaml.Media.Brush;
            }
            _details.Children.Add(block);
        }

        private void DescribeMissing(Missing item)
        {
            _details.Children.Add(Label(Kind(item.Path) + " · FalloutNV.esm", "ExploreMetadataStyle"));
            Evidence("Why it is missing", item.Path, item.Loose
                ? "A loose file exists outside the selected archives."
                : _options.Loose ? "No matching path in the base archives or loose files." : "No matching path in the base archives.");
            if (_options.Compare)
            {
                _details.Children.Add(ExplorePropertyRow.Text("Fallout 3", item.Comparison ?? "No archive match"));
                if (item.Comparison is not null)
                {
                    _details.Children.Add(Label("Only the path was compared. File contents may differ.", "ExploreMetadataStyle"));
                }
            }
            _details.Children.Add(Label("Named by", "BodyStrongTextBlockStyle"));
            foreach (var source in item.Sources)
            {
                _details.Children.Add(new StackPanel
                {
                    Children =
                    {
                        Copyable(source.Editor),
                        Label($"{source.Type} · {source.Field} · {source.Id}", "ExploreMetadataStyle")
                    }
                });
            }
        }

        private void DescribeRecording(Row row, Voice? clip)
        {
            string archive = clip?.Archive ?? "Fallout - Voices1.bsa";
            _details.Children.Add(Label(row.Cells[1] + " · " + archive, "ExploreMetadataStyle"));
            if (clip is not null) { AddRecording(row, clip); }
            else { _details.Children.Add(Label(_problem ?? "Original audio is unavailable in this collection.", "ExploreMetadataStyle")); }
            const string Group = "granitetillerorchard_";
            if (row.Cells[0].Contains(Group, StringComparison.OrdinalIgnoreCase))
            {
                var links = ToolBar();
                foreach (var other in _group!.Rows.Where(r => r.Cells[0].Contains(Group, StringComparison.OrdinalIgnoreCase)))
                {
                    var jump = Command(other.Cells[2], () =>
                    {
                        if (!VisibleRows().Contains(other)) { _search.Text = ""; }
                        _binding!.SelectedItem = other;
                        Inspect(other);
                    });
                    AutomationProperties.SetAutomationId(jump, "Unused.Doc." + other.Cells[2]);
                    jump.IsEnabled = row != other;
                    links.Children.Add(jump);
                }
                _details.Children.Add(Label("Same topic", "BodyStrongTextBlockStyle"));
                _details.Children.Add(links);
            }
            Evidence("Why it is unused", $"The file name points to dialogue line {row.Cells[2]}.",
                "FalloutNV.esm has no record with this ID.");
            _details.Children.Add(ExplorePropertyRow.Text("Voice type", row.Cells[1]));
            _details.Children.Add(ExplorePropertyRow.Text("Line ID", row.Cells[2]));
            _details.Children.Add(ExplorePropertyRow.Text("Size", row.Cells[3] + (clip is null ? "" : $" · {clip.Bytes:N0} bytes")));
            _details.Children.Add(ExplorePropertyRow.Text("Archive", archive));
            _details.Children.Add(ExplorePropertyRow.Text("Source", "FalloutNV.esm"));
        }
    }
}
