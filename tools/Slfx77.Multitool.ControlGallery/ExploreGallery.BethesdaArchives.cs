// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Microsoft.UI.Xaml.Automation;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ReviewPack<T>(string Sha256, int Length, T[] Sources);

    private async Task<byte[]> LoadReviewPackAsync<T>(string name, ReviewPack<T> pack)
    {
        var path = Path.Combine(_artwork!, "demo", "models", name, "assets.gz");
        await using var file = File.OpenRead(path);
        await using var input = new GZipStream(file, CompressionMode.Decompress);
        var bytes = new byte[pack.Length];
        await input.ReadExactlyAsync(bytes);
        if (input.ReadByte() != -1 || Convert.ToHexStringLower(SHA256.HashData(bytes)) != pack.Sha256)
        {
            throw new InvalidDataException("The archive sample did not match its index.");
        }
        return bytes;
    }

    private sealed record BethesdaPack(string Name, string Platform, string Game, int Folders, int Count,
        string Content, BethesdaMember[] Files);
    private sealed record ArchiveChunk(long Offset, int Stored, int Length, string? Codec, int FirstMip, int LastMip);
    private sealed record ArchiveTexture(int Width, int Height, int Mips, int ChunkCount, string FormatName);
    private sealed record BethesdaMember(string Name, string Folder, int Stored, bool Compressed,
        int Start, int Length, int DdsStart, int DdsLength, string? Source, string? Listing, ArchiveTexture? Texture, long Offset, ArchiveChunk[]? Chunks)
    {
        public string Path => Folder.Length == 0 ? Name : Folder + "/" + Name;
        public bool HasTexture => Texture is not null || DdsLength > 0;
        public byte[] ReadTexture(byte[] data) => DdsLength > 0
            ? data.AsSpan(DdsStart, DdsLength).ToArray()
            : data.AsSpan(Start, Length).ToArray();
    }
    private sealed class BethesdaMemberRow(BethesdaMember item) : ThumbnailTile
    {
        public BethesdaMember Entry => item;
        public string Result { get; set; } = "";
        public override string Caption => Entry.Folder;
        public override string Badge => "";
    }

    private CancellationTokenSource? _bsaJob;
    private Task _bsaWork = Task.CompletedTask;

    private FrameworkElement BethesdaArchiveSample()
    {
        var model = PrivateModel<ReviewPack<BethesdaPack>>("bethesda-archives/index");
        if (model is null) { return TableSample("archive", "Archive Extractor"); }
        var rows = new FileRows<BethesdaMemberRow>();
        var table = new ItemTable();
        _tables.Add(table);
        var binding = table.Bind<BethesdaMemberRow>(
        [
            new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, r => r.Entry.Name) { Width = 55, Sortable = false },
            new("name", "Gallery.Column.FileName", TableColumnKind.Text, r => r.Entry.Name)
                { Star = true, MinWidth = 160, ToolTip = r => r.Entry.Path },
            new("folder", "Gallery.Column.Folder", TableColumnKind.Text, r => r.Entry.Folder)
                { Width = 172, ToolTip = r => r.Entry.Folder },
            new("size", "Gallery.Column.Size", TableColumnKind.Bytes, r => r.Entry.Stored) { Width = 95 },
            new("compressed", "Gallery.Column.Compressed", TableColumnKind.Text, r => r.Entry.Compressed ? "Yes" : "") { Width = 116 },
            new("result", "Gallery.Column.Status", TableColumnKind.Text, r => r.Result) { Width = 108, ToolTip = r => r.Result }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["mark"] = _assets.FileMarkTemplate });
        var header = Label("", "ExploreSectionHeadingStyle");
        var info = Label("", "ExploreMetadataStyle");
        var selection = Label("", "ExploreMetadataStyle");
        var feedback = Label("", "ExploreMetadataStyle");
        var filter = new TextBox { PlaceholderText = "Filter folders" };
        var type = Options("BSA.Extension", "Extension", ["All types"]);
        var convert = new CheckBox { Content = "Convert Xbox 360 files", IsChecked = true };
        var outputHint = Label("", "ExploreMetadataStyle");
        var inspect = Label("");
        var chunks = new Expander { HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(chunks, "BSA.Chunks");
        AutomationProperties.SetAutomationId(selection, "BSA.Selection");
        AutomationProperties.SetAutomationId(header, "BSA.Name");
        var script = Column();
        var progress = new ProgressBar { Visibility = Visibility.Collapsed };
        var run = new Button { Content = "Extract selected", Style = StyleFor("AccentButtonStyle") };
        var stop = Command("Cancel", () => _bsaJob?.Cancel());
        var checks = new HashSet<BethesdaMemberRow>();
        BethesdaMemberRow[] all = [], visible = [];
        bool opening = false;

        void Apply()
        {
            if (opening) { return; }
            visible = all.Where(r => (type.SelectedIndex <= 0 || string.Equals(Path.GetExtension(r.Entry.Name),
                    type.SelectedItem as string, StringComparison.OrdinalIgnoreCase))
                && r.Entry.Folder.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            rows.Show(visible);
            binding.SelectedItem = visible.FirstOrDefault();
        }

        type.SelectionChanged += (_, _) => Apply();
        filter.TextChanged += (_, _) => Apply();
        Button picker = null!, markAll = null!, none = null!;
        picker = SampleBrowse("BSA.Picker", "Open archive", model.Sources.Select(s =>
            ($"{s.Name} · {s.Game} · {s.Platform}", (Action)(() => Open(s)))));
        markAll = Command("Select all", () => Mark(visible, true));
        none = Command("Select none", () => Mark(visible, false));

        AutomationProperties.SetAutomationId(markAll, "BSA.All");
        AutomationProperties.SetAutomationId(none, "BSA.None");
        AutomationProperties.SetAutomationId(filter, "BSA.Filter");

        void Sync()
        {
            int count = visible.Count(checks.Contains);
            selection.Text = $"{visible.Length} of {all.Length} files · {count} selected · " +
                $"{visible.Where(checks.Contains).Sum(r => (long)r.Entry.Stored):N0} B" +
                (checks.Count == count ? "" : $" · {checks.Count - count} hidden " +
                    (checks.Count - count == 1 ? "check" : "checks") + " excluded");
            picker.IsEnabled = type.IsEnabled = filter.IsEnabled = convert.IsEnabled = table.IsEnabled = _bsaJob is null;
            markAll.IsEnabled = count < visible.Length && _bsaJob is null;
            none.IsEnabled = count > 0 && _bsaJob is null;
            run.Content = $"Extract selected ({count})";
            run.IsEnabled = count > 0 && _bsaJob is null;
            progress.Visibility = stop.Visibility = _bsaJob is null ? Visibility.Collapsed : Visibility.Visible;
        }

        void Mark(IEnumerable<BethesdaMemberRow> targets, bool value)
        {
            foreach (var r in targets)
            {
                if (value) { checks.Add(r); } else { checks.Remove(r); }
                r.RefreshExportCheck();
            }
            Sync();
        }

        void Open(BethesdaPack archive)
        {
            opening = true;
            header.Text = archive.Name;
            convert.Visibility = archive.Files.Any(f => f.DdsLength > 0) ? Visibility.Visible : Visibility.Collapsed;
            outputHint.Text = archive.Files.Any(f => f.Texture != null)
                ? "Extract DDS files with all mip levels. Existing files are skipped."
                : "Existing files are skipped.";
            info.Text = $"{archive.Game} · {archive.Platform} · {archive.Folders:N0} folders · {archive.Count:N0} files · {archive.Content}";
            filter.Text = "";
            all = archive.Files.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
                .Select(f => new BethesdaMemberRow(f) { DisplayName = f.Name }).ToArray();
            type.ItemsSource = new[] { "All types" }.Concat(all.Select(r => Path.GetExtension(r.Entry.Name))
                .Distinct().Order(StringComparer.OrdinalIgnoreCase)).ToArray();
            type.SelectedIndex = 0;
            checks.Clear();
            foreach (var row in all)
            {
                checks.Add(row);
                row.BindExportCheck(() => checks.Contains(row), value => Mark([row], value));
            }
            feedback.Text = archive.Count == all.Length ? "Complete archive" : $"Sample of {all.Length} files from this archive";
            opening = false;
            Apply();
            Sync();
        }

        type.SelectionChanged += (_, _) => Sync();
        filter.TextChanged += (_, _) => Sync();
        binding.SelectionChanged += (_, r) =>
        {
            script.Children.Clear();
            chunks.IsExpanded = false;
            chunks.Content = null;
            chunks.Visibility = Visibility.Collapsed;
            inspect.Text = r?.Entry is { } entry
                ? $"{entry.Path}\n0x{entry.Offset:X} · {entry.Stored:N0} B stored · {entry.Length:N0} B extracted"
                : "";
            if (r?.Entry.Texture is { } texture)
            {
                inspect.Text += $"\n{texture.Width} × {texture.Height} · {texture.FormatName}" +
                    $"\nMip levels  {texture.Mips}    Chunks  {texture.ChunkCount}";
            }
            if (r?.Entry.Chunks is { Length: > 0 } parts)
            {
                var section = Column();
                foreach (var part in parts)
                {
                    string range = part.FirstMip == part.LastMip
                        ? $"Mip {part.FirstMip}" : $"Mips {part.FirstMip}–{part.LastMip}";
                    section.Children.Add(Label($"{range} · {part.Stored:N0} B", "BodyStrongTextBlockStyle"));
                    section.Children.Add(Label($"0x{part.Offset:X} · {part.Codec ?? "Stored"} · {part.Length:N0} B unpacked",
                        "ExploreMetadataStyle"));
                }
                chunks.Header = parts.Length == 1 ? "1 chunk" : $"{parts.Length} chunks";
                chunks.Content = section;
                chunks.Visibility = Visibility.Visible;
            }
            if (r?.Entry.Source is not string source) { return; }
            var text = new TextBox { IsReadOnly = true, Text = source, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
            script.Children.Add(ToolButtons(Command("Source", () => text.Text = source),
                Command("VM listing", () => text.Text = r.Entry.Listing ?? "")));
            script.Children.Add(text);
        };
        async Task SaveAsync()
        {
            using var job = _bsaJob = new CancellationTokenSource();
            var batch = visible.Where(checks.Contains).ToArray();
            Sync();
            progress.Maximum = batch.Length;
            progress.Value = 0;
            int written = 0, skipped = 0, failed = 0;
            try
            {
                var folder = await _picker.PickFolderAsync();
                if (folder == null) { return; }
                var pack = await LoadReviewPackAsync("bethesda-archives", model);
                foreach (var r in batch)
                {
                    job.Token.ThrowIfCancellationRequested();
                    var f = r.Entry;
                    bool dds = convert.IsChecked == true && f.DdsLength > 0;
                    var path = dds ? Path.ChangeExtension(f.Path, ".dds") : f.Path;
                    var bytes = dds ? pack.AsMemory(f.DdsStart, f.DdsLength) : pack.AsMemory(f.Start, f.Length);
                    try
                    {
                        if (await SaveOriginalAsync(folder, path, bytes, false, job.Token))
                        {
                            written++;
                            r.Result = dds ? "Converted" : "Extracted";
                        }
                        else { skipped++; r.Result = "Skipped"; }
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        failed++;
                        r.Result = e.Message;
                    }
                    progress.Value++;
                    feedback.Text = $"{written} written · {skipped} skipped · {failed} failed";
                    binding.RefreshCells();
                }
            }
            catch (OperationCanceledException) { feedback.Text = $"Canceled · {written} written"; }
            catch (Exception e) { feedback.Text = e.Message; }
            finally { _bsaJob = null; Sync(); }
        }
        run.Click += (_, _) => _bsaWork = SaveAsync();
        Open(model.Sources[0]);
        Sync();
        return ArchivePane("Gallery.Bsa", header, info, picker, filter, type, markAll, none, table,
            Column(selection, progress, feedback, ToolBar(run, stop)),
            Column(convert, outputHint, Label("File details", "BodyStrongTextBlockStyle"), inspect, chunks, script));
    }
}
