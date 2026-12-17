// SPDX-License-Identifier: 0BSD
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Documents.Hex;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record FileFact(string Label, string Value);
    private sealed record FileCount(string Label, long Count);
    private sealed record FileGroup(string Name, FileCount[] Rows, bool Spanning);
    private sealed record FileRegion(long Offset, int Length, string Label, string Kind, string Color, string? Filename,
        string? Type = null, string? Category = null)
    {
        public string AssetType => Type ?? Path.GetExtension(Filename ?? "").TrimStart('.').ToUpperInvariant();
    }
    private sealed record FileCoverage(string[][] Summary, string[][] Classifications, FileGap[] Gaps, FileRegion[] Regions);
    private sealed record FileGap(int Index, string FileOffset, string Size, string Classification, string Recoverable,
        string Evidence, string Context, long RawFileOffset, long RawSize);
    private sealed record ReviewFile(string Id, string File, string Platform, FileFact[] Facts, string Totals,
        FileGroup[] Groups, FileCoverage? Coverage, string? Bytes, string? Folder);

    private HexView? _recoveryHex;

    private FrameworkElement BethesdaFileSample(bool recovery)
    {
        var files = PrivateModel<ReviewFile[]>("bethesda-files/catalog");
        if (files is not { Length: > 0 }) return MissingModel();
        var (header, bar) = SampleSource("PC");
        var chooser = bar.AddCommand("Gallery.Toolbar.File", "BethesdaFile.Open", new SymbolIcon(Symbol.OpenFile));
        var overview = new OverviewSample(_localization);
        var tabs = new DataTabHost();
        tabs.Initialize(_localization);
        var reports = ReportSample(recovery ? "bmt-coverage" : "bmt-overview", tabs);
        var summary = new DataTabSpec("Overview", "Data.Tab.Overview", () => overview.View);
        if (!recovery)
        {
            tabs.SetTabs([summary, reports.Tab]);
            var all = files.ToList();
            if (Plugins is { } catalog)
            {
                all.AddRange(catalog.Plugins.Where(p => files.All(f => f.Id != p.Id)).Select(PluginOverview));
            }
            var order = new PluginSelection("GunRunnersArsenal.esm", []);
            bool folder = false;
            void Browse(ReviewFile source, bool fromFolder = false, PluginSelection? applied = null)
            {
                folder = fromFolder;
                order = applied ?? new PluginSelection(source.File, []);
                SetSource(source);
                if (folder) bar.SourcePath = "Fallout New Vegas/Data";
                if (applied is not null && Plugins is { } currentCatalog)
                {
                    var facts = source.Facts.ToList();
                    facts.Add(new FileFact("Load order", PreviewOrder(currentCatalog, order).Message));
                    if (order.Csv.Length > 0) facts.Add(new FileFact("Subtitles CSV", order.Csv));
                    source = source with { Facts = facts.ToArray() };
                }
                SetOverview(source);
                reports.Open(source.Id);
            }
            SampleSourceMenu(chooser, all.Select(f => (f.File, (Action)(() => Browse(f)))));
            var folders = bar.AddCommand("Gallery.Toolbar.Folder", "BethesdaFile.Folder", new SymbolIcon(Symbol.Folder));
            SampleSourceMenu(folders, files.Where(f => f.Folder is not null).Select(f => (f.Folder!, (Action)(() =>
            {
                Browse(f, true);
            }))));
            if (Plugins is not null)
            {
                bar.AddCommand("Gallery.Toolbar.LoadOrder", "BethesdaFile.Order", new SymbolIcon(Symbol.List),
                    async (_, _) =>
                    {
                        if (await EditOrderAsync(bar.XamlRoot, order, folder) is { } applied)
                            Browse(all.First(file => file.File == applied.Primary), folder, applied);
                    });
            }
            Browse(files.First(f => f.Id == "plugin"));
            return WithToolbar(header, tabs);
        }

        var analyze = bar.AddCommand("Gallery.File.Analyze", "BethesdaFile.Analyze", new SymbolIcon(Symbol.Play));
        var hex = _recoveryHex = HexView.CreateDocumentView();
        hex.Initialize(_localization, "BethesdaFile.Hex");
        var regions = new ComboBox
        {
            PlaceholderText = "Go to region", MinWidth = 0, DisplayMemberPath = "Label",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(regions, "Go to region");
        AutomationProperties.SetAutomationId(regions, "BethesdaFile.Regions");
        var save = new Button { Content = "Save asset", IsEnabled = false };
        var message = Label("");
        message.Visibility = Visibility.Collapsed;
        void Feedback(string text)
        {
            message.Text = text;
            message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        var results = new RawResults(this, hex, regions, save, message, (region, offset) =>
        {
            regions.SelectedItem = region;
            hex.NavigateToOffset(offset, 1);
        }, Feedback);
        var raw = results.View;
        byte[] rawBytes = [];
        regions.SelectionChanged += (_, _) =>
        {
            var region = regions.SelectedItem as FileRegion;
            Feedback("");
            results.Select(region);
            save.IsEnabled = region?.Filename is not null;
            if (region is not null) { hex.NavigateToOffset(region.Offset, 1); }
        };
        save.Click += async (_, _) =>
        {
            if (regions.SelectedItem is not FileRegion { Filename: { } name } region) return;
            var payload = rawBytes.AsMemory(checked((int)region.Offset), region.Length);
            try
            {
                var path = await _picker.PickSaveFileAsync(name, "Carved asset", [Path.GetExtension(name)]);
                if (path is null) { return; }
                await File.WriteAllBytesAsync(path, payload);
                if (ReferenceEquals(regions.SelectedItem, region)) { Feedback("Saved " + Path.GetFileName(path)); }
            }
            catch (Exception error) { Feedback(error.Message); }
        };
        var coverage = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        var pending = Label("Select Analyze to read this file.");
        pending.Margin = new Thickness(16);
        var stage = new Grid();
        stage.Children.Add(tabs);
        stage.Children.Add(pending);
        hex.Failed += (_, error) =>
        {
            pending.Text = error.Message;
            pending.Visibility = Visibility.Visible;
            tabs.Visibility = Visibility.Collapsed;
            analyze.IsEnabled = true;
        };
        var current = files.First(f => f.Id == "dump");
        void Read()
        {
            analyze.IsEnabled = false;
            SetOverview(current);
            var pages = new List<DataTabSpec> { summary };
            reports.Open(current.Id);
            if (current.Coverage is { } report)
            {
                coverage.Content = CoverageDetails(report, offset =>
                {
                    tabs.TrySelect("Raw");
                    regions.SelectedItem = report.Regions.FirstOrDefault(r => r.Offset == offset);
                    hex.NavigateToOffset(offset, 1);
                });
                pages.Add(new("Raw", "Gallery.File.Raw", () => raw));
                pages.Add(new("Coverage", "Gallery.File.Coverage", () => coverage));
                var path = Path.Combine(_artwork!, "demo", "models", "bethesda-files", current.Bytes!);
                rawBytes = File.ReadAllBytes(path);
                results.Load(report.Regions);
                regions.ItemsSource = report.Regions;
                var bands = report.Regions.Select(r => new HexRegion(r.Offset, r.Offset + r.Length, r.Label,
                    ArgbColor.FromArgb(0xff000000u | Convert.ToUInt32(r.Color.TrimStart('#'), 16)),
                    r.Kind == "gap" ? HexRegionKind.Gap : HexRegionKind.Data)).ToArray();
                // Keep every range addressable. The legend describes categories, not individual spans.
                var legend = bands.Select((band, index) => new HexLegendEntry(
                    band.Kind == HexRegionKind.Gap ? "Gap" :
                    report.Regions[index].AssetType is { Length: > 0 } type ? type : band.Label,
                    band.BaseColor, band.Kind))
                    .DistinctBy(entry => (entry.Kind, entry.Label)).ToArray();
                var overlay = HexRegionSet.Create(bands, legend);
                _ = hex.SetSourceAsync(new MemoryByteSource(rawBytes), new HexViewSetup { Regions = _ => ValueTask.FromResult(overlay) });
            }
            else
            {
                coverage.Content = null;
                _ = hex.ClearAsync();
            }
            pages.Add(reports.Tab);
            tabs.SetTabs(pages);
            tabs.TrySelect("Overview");
            pending.Visibility = Visibility.Collapsed;
            tabs.Visibility = Visibility.Visible;
        }
        void Choose(ReviewFile source)
        {
            current = source;
            reports.Open(null);
            SetSource(source);
            regions.SelectedItem = null;
            Feedback("");
            pending.Text = "Select Analyze to read this file.";
            tabs.Visibility = Visibility.Collapsed;
            pending.Visibility = Visibility.Visible;
            analyze.IsEnabled = true;
        }
        analyze.Click += (_, _) => Read();
        SampleSourceMenu(chooser, files.Select(f => (f.File, (Action)(() => Choose(f)))));
        var openFolder = bar.AddCommand("Gallery.Toolbar.Folder", "BethesdaFile.RecoveryFolder", new SymbolIcon(Symbol.OpenLocal));
        SampleSourceMenu(openFolder, files.Where(f => f.Folder is not null).Select(f => (f.Folder!, (Action)(() =>
        {
            Choose(f);
            bar.SourcePath = f.Folder!;
        }))));
        Choose(current);
        Read();
        tabs.TrySelect("Coverage");
        return WithToolbar(header, stage);

        void SetSource(ReviewFile source)
        {
            bar.SourcePath = source.File;
            header.SourceLabel = Game;
            header.PlatformLabel = source.Platform;
        }
        void SetOverview(ReviewFile source)
        {
            overview.SetSource(source.Facts.Select(f => new OverviewFact(DocumentText.Raw(f.Label), f.Value)).ToArray(),
                source.Groups.Select(g => new OverviewGroup(DocumentText.Raw(g.Name),
                    g.Rows.Select(r => new OverviewCount(DocumentText.Raw(r.Label), r.Count)).ToArray(), g.Spanning)).ToArray(),
                DocumentText.Raw(source.Totals));
        }
    }

    private static FrameworkElement CoverageDetails(FileCoverage data, Action<long> openOffset)
    {
        var facts = new StackPanel { Spacing = 8, Padding = new Thickness(12) };
        foreach (var (title, lines) in new[] { ("Coverage Summary", data.Summary), ("Gap Classification", data.Classifications) })
        {
            facts.Children.Add(Label(title, "ExploreSectionHeadingStyle"));
            var table = new Grid { ColumnSpacing = 8, RowSpacing = 3 };
            for (int i = 0; i < lines[0].Length; i++)
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            for (int r = 0; r < lines.Length; r++)
            {
                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int c = 0; c < lines[r].Length; c++)
                {
                    var cell = Label(lines[r][c], r == 0 ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle");
                    cell.FontSize = 12;
                    cell.TextWrapping = TextWrapping.Wrap;
                    cell.IsTextSelectionEnabled = true;
                    if (c > 0) cell.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetRow(cell, r);
                    Grid.SetColumn(cell, c);
                    table.Children.Add(cell);
                }
            }
            facts.Children.Add(table);
        }

        string[] columns = ["#", "File offset", "Size", "Classification", "Recoverable", "Evidence", "Context"];
        double[] widths = [48, 110, 88, 145, 112, 195, 165];
        var gaps = new StackPanel { Spacing = 1 };
        var buttons = new Button[4];
        var headers = new Grid();
        var sort = 0;
        var ascending = true;
        for (int i = 0; i < columns.Length; i++)
        {
            var index = i;
            headers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[i]) });
            FrameworkElement control;
            if (i < 4)
            {
                var button = buttons[i] = new Button { HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                AutomationProperties.SetName(button, "Sort by " + columns[i]);
                AutomationProperties.SetAutomationId(button, "BethesdaFile.Sort." + i);
                button.Click += (_, _) =>
                {
                    if (sort != index) { sort = index; ascending = true; }
                    else if (ascending) ascending = false;
                    else { sort = 0; ascending = true; }
                    Update();
                };
                control = button;
            }
            else control = Label(columns[i], "BodyStrongTextBlockStyle");
            Grid.SetColumn(control, i);
            headers.Children.Add(control);
        }
        void Update()
        {
            for (int c = 0; c < buttons.Length; c++) buttons[c].Content = columns[c] + (sort == c ? ascending ? " ↑" : " ↓" : "");
            IEnumerable<FileGap> sorted = sort switch
            {
                1 => ascending ? data.Gaps.OrderBy(g => g.RawFileOffset) : data.Gaps.OrderByDescending(g => g.RawFileOffset),
                2 => ascending ? data.Gaps.OrderBy(g => g.RawSize) : data.Gaps.OrderByDescending(g => g.RawSize),
                3 => ascending ? data.Gaps.OrderBy(g => g.Classification, StringComparer.OrdinalIgnoreCase) : data.Gaps.OrderByDescending(g => g.Classification, StringComparer.OrdinalIgnoreCase),
                _ => ascending ? data.Gaps.OrderBy(g => g.Index) : data.Gaps.OrderByDescending(g => g.Index)
            };
            gaps.Children.Clear();
            foreach (var gap in sorted)
            {
                var row = new Grid();
                string[] values = [gap.Index.ToString(), gap.FileOffset, gap.Size, gap.Classification, gap.Recoverable, gap.Evidence, gap.Context];
                for (int c = 0; c < values.Length; c++)
                {
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(widths[c]) });
                    var cell = Label(values[c]);
                    cell.Margin = new Thickness(6, 3, 4, 3);
                    cell.FontSize = 12;
                    cell.TextTrimming = TextTrimming.CharacterEllipsis;
                    ToolTipService.SetToolTip(cell, values[c]);
                    Grid.SetColumn(cell, c);
                    row.Children.Add(cell);
                }
                var link = new Button { Content = row, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    HorizontalAlignment = HorizontalAlignment.Stretch, Style = (Style)Application.Current.Resources["SubtleButtonStyle"] };
                AutomationProperties.SetName(link, $"Gap {gap.Index}, {gap.FileOffset}, {gap.Classification}");
                AutomationProperties.SetAutomationId(link, "BethesdaFile.Gap." + gap.Index);
                link.Click += (_, _) => openOffset(gap.RawFileOffset);
                gaps.Children.Add(link);
            }
        }
        Update();
        var details = WithToolbar(Label("Gap Details", "ExploreSectionHeadingStyle"), new ScrollViewer
        {
            Content = WithToolbar(headers, new ScrollViewer { Content = gaps }),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        details.Padding = new Thickness(12);
        var area = new Grid();
        var left = new ColumnDefinition { Width = new GridLength(350), MinWidth = 230 };
        var divider = new ColumnDefinition { Width = new GridLength(1) };
        area.ColumnDefinitions.Add(left);
        area.ColumnDefinitions.Add(divider);
        area.ColumnDefinitions.Add(new ColumnDefinition());
        area.RowDefinitions.Add(new RowDefinition());
        var bottom = new RowDefinition { Height = new GridLength(0) };
        area.RowDefinitions.Add(bottom);
        var summary = new ScrollViewer { Content = facts };
        var splitter = new GridSplitter { Style = (Style)Application.Current.Resources["ExploreColumnSplitterStyle"] };
        Grid.SetColumn(splitter, 1);
        Grid.SetColumn(details, 2);
        area.Children.Add(summary);
        area.Children.Add(splitter);
        area.Children.Add(details);
        bool compact = false;
        double previous = 350;
        area.SizeChanged += (_, args) =>
        {
            bool stack = args.NewSize.Width < 750;
            if (stack == compact) return;
            compact = stack;
            if (stack) previous = Math.Max(230, left.ActualWidth);
            left.MinWidth = stack ? 0 : 230;
            left.Width = new GridLength(stack ? 0 : previous);
            divider.Width = new GridLength(stack ? 0 : 1);
            bottom.Height = stack ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            Grid.SetColumnSpan(summary, stack ? 3 : 1);
            Grid.SetColumn(details, stack ? 0 : 2);
            Grid.SetColumnSpan(details, stack ? 3 : 1);
            Grid.SetRow(details, stack ? 1 : 0);
            splitter.Visibility = stack ? Visibility.Collapsed : Visibility.Visible;
        };
        return area;
    }
}
