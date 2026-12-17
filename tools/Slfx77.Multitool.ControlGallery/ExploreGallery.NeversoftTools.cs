// SPDX-License-Identifier: 0BSD
using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Tables;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private CancellationTokenSource? _preJob;
    private Task _preWork = Task.CompletedTask, _hashLoad = Task.CompletedTask;
    private ImagePreviewControl? _hashImage;

    private static StackPanel ToolButtons(params UIElement[] children)
    {
        var row = Column(children);
        row.Orientation = Orientation.Horizontal;
        return row;
    }

    private sealed record WadMember(string Path, int Offset, string Hash);
    private sealed record WadSample(int Count, string Catalog, WadMember[] Files);

    private sealed class PreRow(CdEntry file, string relative) : ThumbnailTile
    {
        public CdEntry File => file;
        public string Path => relative;
        public WadMember? Index { get; init; }
        public bool Marked { get; set; }
        public string Result { get; set; } = "Ready";
        public override string Caption => Path.Contains('/') ? Path[..Path.LastIndexOf('/')] : "";
        public override string Badge => "";
    }

    private FrameworkElement PreExtraction()
    {
        var catalog = PrivateModel<CdCatalog>("neversoft-files/catalog");
        if (catalog == null || _artwork is null) { return MissingModel(); }
        var directory = Path.Combine(_artwork, "demo", "models", "neversoft-files");
        var archives = catalog.Files.Where(f => f.Kind == "Archive").ToArray();
        var index = PrivateModel<WadSample>("neversoft-cd-index");
        var wadRows = index?.Catalog == catalog.Sha256
            ? index.Files.Select(m =>
            {
                var file = catalog.Files.Single(f => f.Path == m.Path);
                return new PreRow(file, file.Name) { Index = m, DisplayName = file.Name };
            }).ToArray()
            : Array.Empty<PreRow>();
        bool wad = false;
        PreRow? parent = null;
        string previousFilter = "";
        var current = archives.First(f => f.Name == "equipsel.pre");
        PreRow[] entries = [], visible = [];
        var rows = new FileRows<PreRow>();
        var table = new ItemTable();
        _tables.Add(table);
        var binding = table.Bind<PreRow>(
        [
            new("mark", "Gallery.Column.Mark", TableColumnKind.Custom, r => r.File.Name) { Width = 55, Sortable = false },
            new("name", "Gallery.Column.FileName", TableColumnKind.Text, r => r.File.Name)
                { Star = true, MinWidth = 160, ToolTip = r => r.Path },
            new("folder", "Gallery.Column.Folder", TableColumnKind.Text, r => r.Caption)
                { Width = 172, ToolTip = r => r.Caption },
            new("size", "Gallery.Column.Size", TableColumnKind.Bytes, r => r.File.Size) { Width = 95 },
            new("status", "Gallery.Column.Status", TableColumnKind.Text, r => r.Result)
                { Width = 120, ToolTip = r => r.Result }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["mark"] = _assets.FileMarkTemplate });
        var query = new TextBox { PlaceholderText = "Search file names and folders" };
        var destination = new TextBox { IsReadOnly = true, PlaceholderText = "Choose an output folder" };
        var header = Label("", "ExploreSectionHeadingStyle");
        var info = Label("", "ExploreMetadataStyle");
        var detail = Label("");
        var summary = Label("", "ExploreMetadataStyle");
        var status = Label("", "ExploreMetadataStyle");
        var bar = new ProgressBar();
        var run = new Button { Style = StyleFor("AccentButtonStyle") };
        var stop = Command("Cancel", () => _preJob?.Cancel());
        var output = new Button { Content = "Browse…" };
        var all = new Button { Content = "Select all" };
        var none = new Button { Content = "Select none" };
        var clear = new Button { Content = "Clear checks" };
        var one = new Button { Content = "Save file" };
        var save = new Button { Content = "Save checked" };
        var original = new Button { Content = "Save archive" };
        var enter = new Button { Content = "Open PRE", Visibility = Visibility.Collapsed };
        var back = new Button { Content = "Back to CD.WAD", Visibility = Visibility.Collapsed };
        var explanation = Label("", "ExploreMetadataStyle");
        Button input = null!;
        var choices = archives.Select(f => (f.Name, (Action)(() => { parent = null; Select(f); }))).ToList();
        if (wadRows.Length > 0) { choices.Insert(0, ("CD.WAD", () => OpenWad(false))); }
        input = SampleBrowse("Nmt.Archive.Input", "Open archive", choices);
        all.Click += (_, _) => Mark(visible, true);
        none.Click += (_, _) => Mark(visible, false);
        clear.Click += (_, _) => Mark(entries, false);
        AutomationProperties.SetAutomationId(enter, "Nmt.Archive.Enter");
        AutomationProperties.SetAutomationId(back, "Nmt.Archive.Back");
        AutomationProperties.SetAutomationId(query, "Nmt.Archive.Query");
        AutomationProperties.SetAutomationId(all, "Nmt.Archive.All");
        AutomationProperties.SetAutomationId(none, "Nmt.Archive.None");
        AutomationProperties.SetAutomationId(clear, "Nmt.Archive.Clear");
        AutomationProperties.SetAutomationId(summary, "Nmt.Archive.Count");
        AutomationProperties.SetAutomationId(save, "Nmt.Archive.Checked");
        AutomationProperties.SetAutomationId(run, "Nmt.Archive.Extract");

        void Sync()
        {
            bool busy = _preJob != null;
            int count = entries.Count(r => r.Marked);
            int shown = visible.Count(r => r.Marked);
            enter.IsEnabled = back.IsEnabled = !busy;
            int hidden = count - shown;
            summary.Text = $"{visible.Length} of {entries.Length} shown · {count} checked" +
                (hidden == 0 ? "" : $" · {hidden} hidden " + (hidden == 1 ? "check" : "checks") + " included");
            all.IsEnabled = !busy && shown < visible.Length;
            none.IsEnabled = !busy && shown > 0;
            save.IsEnabled = clear.IsEnabled = !busy && count > 0;
            original.IsEnabled = input.IsEnabled = output.IsEnabled = table.IsEnabled = query.IsEnabled = !busy;
            one.IsEnabled = !busy && binding.SelectedItem != null;
            stop.Visibility = bar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            run.IsEnabled = !busy && destination.Text.Length > 0 && entries.Length > 0;
        }
        void Mark(PreRow[] targets, bool value)
        {
            foreach (var r in targets)
            {
                r.Marked = value;
                r.RefreshExportCheck();
            }
            Sync();
        }
        void Apply()
        {
            var term = query.Text.Trim();
            var previous = binding.SelectedItem;
            visible = entries.Where(r => r.Path.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
            rows.Show(visible);
            binding.SelectedItem = previous != null && visible.Contains(previous) ? previous : visible.FirstOrDefault();
            Sync();
        }
        void OpenWad(bool returning)
        {
            wad = true;
            entries = wadRows;
            if (!returning)
            {
                foreach (var r in entries) { r.Marked = false; }
            }
            SetUp();
            header.Text = "CD.WAD";
            ToolTipService.SetToolTip(header, "CD.HED");
            info.Text = $"Tony Hawk’s Pro Skater 2 · PlayStation · CD.HED · {entries.Length} of {index!.Count:N0} files sampled";
            run.Content = $"Extract sample ({entries.Length})";
            status.Text = "Only sample files are available. Existing files are skipped.";
            explanation.Text = "Open a PRE to browse its contents or save checked files as a ZIP.";
            query.Text = returning ? previousFilter : "";
            Apply();
            binding.SelectedItem = returning ? parent : entries.FirstOrDefault(r => r.File.Name == "equipsel.pre");
            parent = null;
        }
        void Select(CdEntry archive)
        {
            wad = false;
            current = archive;
            string prefix = archive.Path + "/";
            entries = catalog.Files.Where(f => f.Path.StartsWith(prefix, StringComparison.Ordinal))
                .Select(f => new PreRow(f, f.Path[prefix.Length..]) { DisplayName = f.Name }).ToArray();
            SetUp();
            explanation.Text = "Save checked includes hidden checks in a separate ZIP.";
            header.Text = archive.Name;
            info.Text = $"Tony Hawk’s Pro Skater 2 · PlayStation · PRE · {entries.Length} files";
            ToolTipService.SetToolTip(header, archive.Path);
            run.Content = $"Extract all ({entries.Length})";
            status.Text = "Extract all includes hidden files and skips existing files.";
            query.Text = "";
            Apply();
        }
        void SetUp()
        {
            foreach (var r in entries)
            {
                r.BindExportCheck(() => r.Marked, value => { r.Marked = value; Sync(); });
            }
            bar.Value = 0;
            bar.Maximum = Math.Max(1, entries.Length);
            original.Visibility = wad ? Visibility.Collapsed : Visibility.Visible;
            back.Visibility = parent != null && !wad ? Visibility.Visible : Visibility.Collapsed;
        }
        enter.Click += (_, _) =>
        {
            if (wad && binding.SelectedItem is { File.Kind: "Archive" } row)
            {
                previousFilter = query.Text;
                parent = row;
                Select(row.File);
            }
        };
        back.Click += (_, _) => OpenWad(true);
        query.TextChanged += (_, _) => Apply();
        binding.SelectionChanged += (_, r) =>
        {
            enter.Visibility = wad && r?.File.Kind == "Archive" ? Visibility.Visible : Visibility.Collapsed;
            detail.Text = r is null ? "No file selected" :
                $"{r.Path}\nOffset  0x{r.Index?.Offset ?? (r.File.Offset - current.Offset):X}\nStored  {r.File.Size:N0} B";
            if (r?.Index != null) { detail.Text += $"\nHED hash  0x{r.Index.Hash}"; }
            Sync();
        };
        output.Click += async (_, _) =>
        {
            try
            {
                if (await _picker.PickFolderAsync() is string folder) { destination.Text = folder; }
                Sync();
            }
            catch (Exception e) { status.Text = e.Message; }
        };

        async Task SaveAsync(CdEntry? single)
        {
            if (_preJob != null) { return; }
            // Snapshot the archive in its original order, independently of the filtered table.
            var chosen = entries.Where(r => r.Marked).ToArray();
            if (single is null && chosen.Length == 0) { return; }
            using var job = _preJob = new CancellationTokenSource();
            bar.Value = 0;
            bar.Maximum = single is null ? chosen.Length : 1;
            Sync();
            try
            {
                string stem = wad ? "CD-sample" : Path.GetFileNameWithoutExtension(current.Name);
                string name = single?.Name ?? stem + "-checked.zip";
                var path = await _picker.PickSaveFileAsync(name, "Archive sample", [Path.GetExtension(name)], job.Token);
                if (path == null) { return; }
                var bytes = await ReadCdBytesAsync(directory, catalog);
                job.Token.ThrowIfCancellationRequested();
                if (single != null)
                {
                    await File.WriteAllBytesAsync(path, bytes.AsMemory(single.Offset, single.Size), job.Token);
                }
                else
                {
                    using var buffer = new MemoryStream();
                    using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
                    {
                        foreach (var row in chosen)
                        {
                            job.Token.ThrowIfCancellationRequested();
                            using var entry = zip.CreateEntry(row.Path).Open();
                            await entry.WriteAsync(bytes.AsMemory(row.File.Offset, row.File.Size), job.Token);
                            bar.Value++;
                        }
                    }
                    await File.WriteAllBytesAsync(path, buffer.ToArray(), job.Token);
                    foreach (var row in chosen) { row.Result = "In ZIP"; }
                    binding.RefreshCells();
                }
                status.Text = $"Saved {Path.GetFileName(path)}";
            }
            catch (OperationCanceledException) { status.Text = "Save canceled"; }
            catch (Exception e) { status.Text = e.Message; }
            finally { _preJob = null; Sync(); }
        }

        async Task ExtractAsync()
        {
            if (_preJob != null) { return; }
            using var job = _preJob = new CancellationTokenSource();
            bar.Maximum = Math.Max(1, entries.Length);
            bar.Value = 0;
            foreach (var row in entries) { row.Result = "Pending"; }
            binding.RefreshCells();
            Sync();
            int saved = 0, skipped = 0, failed = 0;
            try
            {
                status.Text = "Checking the sample files…";
                var data = await ReadCdBytesAsync(directory, catalog);
                foreach (var row in entries)
                {
                    job.Token.ThrowIfCancellationRequested();
                    try
                    {
                        if (await SaveOriginalAsync(destination.Text, row.Path,
                            data.AsMemory(row.File.Offset, row.File.Size), false, job.Token))
                        {
                            row.Result = "Extracted";
                            saved++;
                        }
                        else { row.Result = "Already exists"; skipped++; }
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                    {
                        row.Result = e.Message;
                        failed++;
                    }
                    status.Text = $"{saved} extracted · {skipped} skipped · {failed} failed";
                    bar.Value++;
                    binding.RefreshCells();
                }
            }
            catch (OperationCanceledException) { status.Text = $"Canceled · {saved} extracted"; }
            catch (Exception e) { status.Text = e.Message; }
            finally
            {
                foreach (var row in entries.Where(r => r.Result == "Pending"))
                {
                    row.Result = job.IsCancellationRequested ? "Canceled" : "Failed";
                }
                binding.RefreshCells();
                _preJob = null;
                Sync();
            }
        }
        run.Click += (_, _) => _preWork = ExtractAsync();
        original.Click += (_, _) => _preWork = SaveAsync(current);
        save.Click += (_, _) => _preWork = SaveAsync(null);
        one.Click += (_, _) =>
        {
            if (binding.SelectedItem is { } row) { _preWork = SaveAsync(row.File); }
        };
        Select(current);
        return ArchivePane("Gallery.Pre", header, info, input, query, null, all, none, table,
            Column(summary, bar, status, PathField("Output", destination, output), ToolBar(clear, save, run, stop)),
            Column(explanation, back, original, Label("File details", "BodyStrongTextBlockStyle"), detail, ToolBar(one, enter)));
    }

    private sealed record ReviewSource(Dictionary<string, ReviewItem> Hashes);
    private sealed record ReviewItem(string Type, string[] Files, ReviewCandidate[] Candidates, string? Raw = null);
    private sealed record ReviewCandidate(string Name, int Score, int Length);
    private sealed record ReviewImages(HashTextureFile[] Files);
    private sealed record HashTextureFile(string Path, int Offset, int Size, ReviewTexture[]? Textures);
    private sealed record ReviewTexture(string Hash, int Width, int Height, int Colors, int Pitch, int Palette, int Start);

    private static DecodedImage ReviewPixels(ReadOnlySpan<byte> bytes, ReviewTexture t)
    {
        var pixels = new byte[checked(t.Width * t.Height * 4)];
        for (int i = 0; i < pixels.Length / 4; i++)
        {
            int x = i % t.Width, row = t.Start + i / t.Width * t.Pitch;
            int index = t.Colors == 16 ? (bytes[row + x / 2] >> (x % 2 * 4)) & 15 : bytes[row + x];
            int color = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(t.Palette + 2 * index)..]);
            if ((color & 32767) == 31775) { continue; }
            for (int j = 0; j < 3; j++) { pixels[i * 4 + j] = (byte)(((color >> (5 * j)) & 31) * 255 / 31); }
            pixels[i * 4 + 3] = 255;
        }
        return new DecodedImage(t.Width, t.Height, pixels);
    }

    private static string ReviewKey(string name)
    {
        uint value = uint.MaxValue;
        foreach (char c in name)
        {
            value ^= (byte)c;
            for (int i = 0; i < 8; i++) { value = (value >> 1) ^ ((value & 1) == 0 ? 0u : 0xedb88320u); }
        }
        return $"0x{value:X8}";
    }

    private FrameworkElement HashReview()
    {
        var catalog = PrivateModel<CdCatalog>("neversoft-files/catalog");
        var images = PrivateModel<ReviewImages>("neversoft-files/catalog");
        var source = PrivateModel<ReviewSource>("neversoft-files/review_candidates");
        if (catalog == null || images == null || source == null) { return TableSample("hash", "Hash Reviewer"); }
        var view = Workspace("Hash", "Texture preview", "", hasInspector: false);
        view.InitialBrowserWidth = new GridLength(300);
        view.HasCollapsiblePreview = false;
        var picture = _hashImage = new ImagePreviewControl();
        picture.SetLocalization(_localization);
        var imageInfo = Label("", "ExploreMetadataStyle");
        view.BrowserContent = WithToolbar(imageInfo, picture);
        var title = Label("", "ExploreSectionHeadingStyle");
        var progress = Label("", "BodyStrongTextBlockStyle");
        var paths = Label("", "ExploreMetadataStyle");
        var hint = Label("", "ExploreMetadataStyle");
        var search = new TextBox { PlaceholderText = "Search candidate names" };
        AutomationProperties.SetName(search, search.PlaceholderText);
        AutomationProperties.SetAutomationId(search, "Nmt.Hash.Search");
        AutomationProperties.SetAutomationId(title, "Nmt.Hash.Current");
        var manual = new TextBox { PlaceholderText = "Enter a name to verify" };
        var heading = Label("", "BodyStrongTextBlockStyle");
        var list = new StackPanel { MinWidth = 356 };
        var ranked = new ScrollViewer
        {
            Content = list,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        AutomationProperties.SetAutomationId(heading, "Nmt.Hash.Count");
        AutomationProperties.SetAutomationId(manual, "Nmt.Hash.Manual");
        var notice = Label("", "ExploreMetadataStyle");
        var pending = new Button { Content = "Pending hashes" };
        AutomationProperties.SetAutomationId(pending, "Nmt.Hash.Queue");
        var position = Label("");
        var bar = new ProgressBar();
        var buildPath = new TextBox { IsReadOnly = true, Text = "Tony Hawk’s Pro Skater 2 · PS1 CD" };
        var sourcePath = new TextBox { IsReadOnly = true, Text = "Practice · Generated aliases" };
        var practice = new ReviewQueue("practice", sourcePath.Text, source.Hashes, generated: true);
        var original = new ReviewQueue("cd", "Original CD keys · Manual review", source.Hashes.ToDictionary(
            row => row.Key, row => row.Value with { Candidates = [] }));
        var aliases = source.Hashes.SelectMany(r => r.Value.Candidates.Select(c => (r.Key, c.Name))).ToHashSet();
        var local = new Dictionary<string, ReviewQueue>();
        var active = practice;
        string directory = active.Folder;
        var answers = active.Answers;
        var knownPath = Path.Combine(_artwork!, "demo", "models", "neversoft-files", "known-keys.bin");
        byte[] known = File.Exists(knownPath) ? File.ReadAllBytes(knownPath) : [];
        var resolved = new HashSet<string>();
        var queue = new List<string>();
        byte[] data = [];
        int index = 0, page = 0;
        var prev = new Button { Content = "Previous hash" };
        var next = new Button { Content = "Next hash" };
        var skip = new Button { Content = "Skip" };
        var back = new Button { Content = "Prev 10" };
        var more = new Button { Content = "Next 10" };
        var accept = new Button { Content = "Accept" };
        NameCommand(accept, "Accept manual entry", "Nmt.Hash.Accept");
        NameCommand(next, "Next hash", "Nmt.Hash.Next");
        NameCommand(prev, "Previous hash", "Nmt.Hash.Previous");
        AutomationProperties.SetAutomationId(more, "Nmt.Hash.More");
        AutomationProperties.SetAutomationId(back, "Nmt.Hash.Back");
        var export = Command("Export dictionary", () =>
        {
            try
            {
                var clipboard = new DataPackage();
                var header = active.Practice ? "// Practice only. Generated aliases.\r\n" : "// Reviewed names\r\n";
                clipboard.SetText(header + string.Join("\r\n", answers.Where(a => a.Value != "").OrderBy(a => a.Value)
                    .Select(a => $"        [{a.Key}] = {System.Text.Json.JsonSerializer.Serialize(a.Value)},")));
                Clipboard.SetContent(clipboard);
                hint.Text = "Dictionary copied.";
            }
            catch (Exception e) { hint.Text = e.Message; }
        });
        pending.Click += (_, _) => GoToHash();
        prev.Click += (_, _) => { index--; Show(); };
        next.Click += (_, _) => { index++; Show(); };
        skip.Click += (_, _) => Finish("");
        back.Click += (_, _) => { page--; Candidates(); };
        more.Click += (_, _) => { page++; Candidates(); };
        accept.Click += (_, _) => VerifyManual();
        manual.KeyDown += (_, args) =>
        {
            if (args.Key == Windows.System.VirtualKey.Enter)
            {
                args.Handled = true;
                VerifyManual();
            }
        };
        void VerifyManual()
        {
            if (string.IsNullOrWhiteSpace(manual.Text))
            {
                hint.Text = "Enter a name first.";
                return;
            }
            Finish(manual.Text.Trim().ToLowerInvariant());
        }
        async void GoToHash()
        {
            var target = active;
            try
            {
                if (queue.Count == 0)
                {
                    return;
                }
                string? key = await PickPendingHashAsync(view.XamlRoot, target, queue, index);
                if (target == active && key != null && key != active.Current && queue.Contains(key))
                {
                    Show(key);
                }
            }
            catch (Exception error)
            {
                hint.Text = error.Message;
            }
        }
        void Candidates()
        {
            list.Children.Clear();
            var all = queue.Count == 0 ? Array.Empty<ReviewCandidate>() :
                active.Rows[queue[index]].Candidates;
            var matches = all.Where(c => c.Name.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            int pages = Math.Max(1, (matches.Length + 9) / 10);
            page = Math.Clamp(page, 0, pages - 1);
            heading.Text = matches.Length > 0 ? $"Candidates ({page * 10 + 1}–{Math.Min(matches.Length, page * 10 + 10)} of {matches.Length})"
                : all.Length == 0 ? "No candidates" : "No matches";
            void Choose(string name) => Finish(name, suggestion: true);
            ranked.Visibility = matches.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (matches.Length > 0)
            {
                list.Children.Add(HashRank(null, Choose));
                foreach (var item in matches.Skip(10 * page).Take(10))
                {
                    list.Children.Add(HashRank(item, Choose));
                }
            }
            if (matches.Length != all.Length)
            {
                heading.Text += $" · {all.Length} total";
            }
            back.IsEnabled = page > 0;
            more.IsEnabled = page + 1 < pages;
            position.Text = $"Page {page + 1} of {pages}";
        }
        void Preview()
        {
            picture.Clear();
            imageInfo.Text = "";
            if (queue.Count == 0) { return; }
            var hash = queue[index];
            var file = images.Files.FirstOrDefault(f => f.Path.StartsWith(directory, StringComparison.Ordinal)
                && f.Textures?.Any(t => "0x" + t.Hash == hash) == true);
            if (file == null)
            {
                imageInfo.Text = active.Rows[hash].Type == "mesh" ? "Mesh key · No texture preview" : "No matching texture in this source.";
                return;
            }
            var tex = file.Textures?.FirstOrDefault(t => "0x" + t.Hash == hash);
            if (tex == null) { imageInfo.Text = "Mesh key · No texture preview"; return; }
            if (data.Length == 0) { imageInfo.Text = "Loading textures…"; return; }
            picture.SetSource(ReviewPixels(data.AsSpan(file.Offset, file.Size), tex));
            imageInfo.Text = $"{tex.Width} × {tex.Height} · {tex.Colors} colors";
        }
        void Show(string? resume = null)
        {
            queue = active.Rows.Where(a => !answers.ContainsKey(a.Key) && !resolved.Contains(a.Key))
                .OrderByDescending(a => a.Value.Type is "texture" or "both")
                .ThenByDescending(a => a.Value.Candidates.FirstOrDefault()?.Score ?? -999)
                .ThenByDescending(a => a.Value.Candidates.Length)
                .Select(a => a.Key).ToList();
            if (resume != null) { index = queue.IndexOf(resume); }
            index = Math.Clamp(index, 0, Math.Max(0, queue.Count - 1));
            active.Current = queue.Count == 0 ? null : queue[index];
            int confirmed = answers.Count(a => a.Value != "");
            int total = answers.Count + queue.Count;
            progress.Text = $"Confirmed {confirmed} · Reviewed {answers.Count} of {total}" +
                (resolved.Count > 0 ? $" · {resolved.Count} known" : "");
            bar.Maximum = Math.Max(total, 1);
            bar.Value = answers.Count;
            pending.IsEnabled = queue.Count > 0;
            pending.Content = queue.Count == 0 ? "No pending hashes" : $"Pending hashes · {index + 1} of {queue.Count}";
            prev.IsEnabled = index > 0;
            next.IsEnabled = index + 1 < queue.Count;
            manual.IsEnabled = accept.IsEnabled = skip.IsEnabled = search.IsEnabled = queue.Count > 0;
            export.IsEnabled = confirmed > 0;
            title.Text = queue.Count == 0 ? active.Rows.Count == 0 ? "No entries" : "Review complete" :
                queue[index] + " · " + active.Rows[queue[index]].Type;
            paths.Text = queue.Count == 0 ? "Use Reviewed to reopen an entry." :
                active.Rows[queue[index]].Files.Length == 0 ? "No source files listed." :
                string.Join("\n", active.Rows[queue[index]].Files);
            hint.Text = "";
            notice.Text = active.Practice ? "Practice aliases match the checksum. Original names remain unknown." :
                active.Mode == "cd" ? "Review the original CD keys without suggestions." :
                known.Length == 0 ? "Known-name index unavailable." : "Local candidates · Known keys omitted.";
            manual.Text = search.Text = "";
            page = 0;
            Candidates();
            Preview();
        }
        void Finish(string name, bool suggestion = false)
        {
            if (queue.Count == 0)
            {
                return;
            }
            string key = queue[index];
            if (!active.Practice && aliases.Contains((key, name)))
            {
                hint.Text = "Generated aliases belong in Practice.";
                return;
            }
            if (!suggestion && name != "" && ReviewKey(name) != key) { hint.Text = $"Computed {ReviewKey(name)} · Expected {key}"; return; }
            answers[key] = name;
            Show();
            hint.Text = name.Length == 0 ? $"Skipped {key}." : $"Confirmed {key} · {name}";
        }
        search.TextChanged += (_, _) => { page = 0; Candidates(); };
        var folders = FullReviewSource.Concat(images.Files.Where(f => f.Textures is { Length: > 0 })
            .Select(f => f.Path[..(f.Path.LastIndexOf('/') + 1)]).Distinct()).ToArray();
        var buildPicker = SampleBrowse("Nmt.Hash.Source", "Select build source",
            folders.Select(name => (name, (Action)(() =>
            {
                directory = active.Folder = name;
                buildPath.Text = name == "t2/" ? "Tony Hawk’s Pro Skater 2 · PS1 CD" : name;
                Preview();
            }))));
        void Switch(ReviewQueue target)
        {
            active = target;
            answers = active.Answers;
            resolved = active.Rows.Keys.Where(key => IsKnownKey(known, key) && !answers.ContainsKey(key)).ToHashSet();
            directory = target.Folder;
            buildPath.Text = directory == "t2/" ? "Tony Hawk’s Pro Skater 2 · PS1 CD" : directory;
            sourcePath.Text = target.Title;
            index = 0;
            Show(target.Current);
        }
        async Task<byte[]?> PickJsonAsync(Action<string> selected)
        {
            string? path = await _picker.PickFileAsync([".json"]);
            if (path == null) { return null; }
            if (new FileInfo(path).Length > 8 * 1024 * 1024)
            {
                throw new InvalidDataException("Choose a JSON file up to 8 MB.");
            }
            selected(Path.GetFileName(path));
            return await File.ReadAllBytesAsync(path);
        }
        async void OpenLocal()
        {
            try
            {
                string file = "";
                var bytes = await PickJsonAsync(name => file = name);
                if (bytes == null) { return; }
                var target = await Task.Run(() => OpenReviewQueue(bytes, file));
                if (!local.TryGetValue(target.Digest!, out var existing))
                {
                    local[target.Digest!] = existing = target;
                }
                Switch(existing);
            }
            catch (Exception e) { hint.Text = e.Message; }
        }
        var sourcePicker = SampleBrowse("Nmt.Hash.Candidates", "Select candidates",
            [("Practice", () => Switch(practice)), ("Original CD keys", () => Switch(original)), ("Open local JSON…", OpenLocal)]);
        async void Save()
        {
            try
            {
                var snapshot = active.Snapshot();
                var name = active.Practice ? "practice_session.json" : "review_session.json";
                var path = await _picker.PickSaveFileAsync(name, "Review session", [".json"], CancellationToken.None);
                if (path == null) { return; }
                var bytes = JsonSerializer.SerializeToUtf8Bytes(snapshot, ReviewSessionJson);
                await SaveOriginalAsync(Path.GetDirectoryName(path)!, Path.GetFileName(path), bytes, true, CancellationToken.None);
                hint.Text = "Session saved.";
            }
            catch (Exception e) { hint.Text = e.Message; }
        }
        async void Restore()
        {
            var target = active;
            try
            {
                var bytes = await PickJsonAsync(_ => { });
                if (bytes == null || target != active) { return; }
                var session = JsonSerializer.Deserialize<HashReviewState>(ReviewJsonContent(bytes).Span) ?? throw new InvalidDataException("Empty session.");
                var draft = active.Validate(session, aliases);
                var key = session.CurrentHash is null ? null : CanonicalKey(session.CurrentHash);
                string Display(Dictionary<string, string> map, string hash) =>
                    map.TryGetValue(hash, out var name) ? name.Length > 0 ? name : "Skipped" : "Pending";
                var changes = answers.Keys.Union(draft.Keys)
                    .Where(hash => answers.GetValueOrDefault(hash) != draft.GetValueOrDefault(hash))
                    .Select(hash => $"{hash}    {Display(answers, hash)}  →  {Display(draft, hash)}").ToArray();
                int accepted = draft.Count(a => a.Value.Length > 0);
                var preview = new ListView { MaxHeight = 260, ItemsSource = changes, SelectionMode = ListViewSelectionMode.None };
                var dialog = new ContentDialog
                {
                    XamlRoot = view.XamlRoot,
                    Title = "Restore review session?",
                    Content = Column(Label(target.Title), Label($"{accepted} confirmed · {draft.Count - accepted} skipped"),
                        Label(changes.Length == 0 ? "Your decisions match this file." : "Current → Restored"), preview,
                        Label("Restoring replaces the decisions in this queue only.", "ExploreMetadataStyle")),
                    PrimaryButtonText = "Restore",
                    CloseButtonText = "Cancel"
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary || active != target) { return; }
                answers.Clear();
                foreach (var entry in draft) { answers.Add(entry.Key, entry.Value); }
                active.Current = key;
                var folder = session.BuildsDir?.TrimEnd('/') + "/";
                if (folders.Contains(folder)) { active.Folder = folder; }
                Switch(active);
            }
            catch (Exception e) { hint.Text = e.Message; }
        }
        async void Decisions()
        {
            var target = active;
            try
            {
                var keys = answers.Keys.ToArray();
                var rows = new ListView
                {
                    MaxHeight = 360,
                    ItemsSource = keys.Select(key =>
                    key + " · " + (answers[key].Length == 0 ? "Skipped" : answers[key])).ToArray()
                };
                var dialog = new ContentDialog
                {
                    XamlRoot = view.XamlRoot,
                    Title = "Reviewed",
                    Content = keys.Length == 0 ? Label("No decisions yet.") : rows,
                    PrimaryButtonText = "Reopen",
                    IsPrimaryButtonEnabled = false,
                    SecondaryButtonText = keys.Length == 0 ? "" : "Reset decisions",
                    CloseButtonText = "Close"
                };
                rows.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = rows.SelectedIndex >= 0;
                var result = await dialog.ShowAsync();
                if (target != active) { return; }
                if (result == ContentDialogResult.Primary && rows.SelectedIndex >= 0)
                {
                    active.Current = keys[rows.SelectedIndex];
                    answers.Remove(active.Current);
                    Switch(active);
                }
                else if (result == ContentDialogResult.Secondary)
                {
                    var confirm = new ContentDialog
                    {
                        Title = "Reset decisions?",
                        XamlRoot = view.XamlRoot,
                        Content = target.Title,
                        PrimaryButtonText = "Reset",
                        CloseButtonText = "Cancel"
                    };
                    if (await confirm.ShowAsync() != ContentDialogResult.Primary || target != active) { return; }
                    answers.Clear();
                    active.Current = null;
                    Switch(active);
                }
            }
            catch (Exception e) { hint.Text = e.Message; }
        }
        var sourceFiles = Scroll(paths);
        sourceFiles.MaxHeight = 86;
        paths.IsTextSelectionEnabled = title.IsTextSelectionEnabled = true;
        var review = Column(ToolBar(title, pending), HashField("Source files", sourceFiles), search, heading, ranked,
            ToolBar(back, position, more), HashField("Manual entry", manual, accept), hint);
        view.PreviewContent = Scroll(review);
        var top = Column(HashField("Builds", buildPath, buildPicker), HashField("Candidates", sourcePath, sourcePicker),
            ToolBar(progress, Command("Reviewed", Decisions), export), notice, bar);
        var layout = JobLayout(top, view, ToolBar(prev, skip, next, Command("Save session", Save), Command("Load session", Restore)));
        layout.Padding = new Thickness(16, 10, 16, 10);
        Switch(practice);
        async Task LoadAsync()
        {
            try
            {
                data = await ReadCdBytesAsync(Path.Combine(_artwork!, "demo", "models", "neversoft-files"), catalog);
                Preview();
            }
            catch (Exception e) { imageInfo.Text = e.Message; }
        }
        _hashLoad = LoadAsync();
        return layout;
    }
}
