// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record DdxSampleFolder(string Key, string Title, string Description, DdxSampleFile[] Files);
    private sealed record DdxSampleFile(string Path, int Size, string Format, int Offset, int Length,
        int Width, int Height, int Mips, int[]? Thumbnail, string? Error);
    private sealed class DdxSampleRow(DdxSampleFile file) : ThumbnailTile
    {
        public DdxSampleFile File => file;
        public string Result { get; set; } = "Pending";
        public override string Caption => File.Format;
        public override string Badge => "";
    }

    private CancellationTokenSource? _ddxJob;
    private Task _ddxWork = Task.CompletedTask;

    private FrameworkElement DdxSample()
    {
        var scopes = PrivateModel<DdxSampleFolder[]>("bethesda-ddx/index");
        if (scopes is not { Length: > 0 } || _artwork is null) return MissingModel();
        var packPath = Path.Combine(_artwork, "demo", "models", "bethesda-ddx", "outputs.gz");
        var workspace = BrowserWorkspace.CreateExploreWorkspace();
        workspace.HasPreview = false;
        workspace.FillPanel = BrowserWorkspaceFillPanel.Browser;
        workspace.InitialBrowserWidth = new GridLength(1, GridUnitType.Star);
        workspace.InitialInspectorWidth = new GridLength(270);
        workspace.BrowserMinimumWidth = 200;
        workspace.InspectorMinimumWidth = 170;
        workspace.Initialize(_localization, "Gallery.Ddx.Title", "Gallery.Ddx.Options", "Gallery.DDX");
        _workspaces.Add(workspace);

        var input = new TextBox { IsReadOnly = true };
        var output = new TextBox();
        var keep = new CheckBox { Content = "Preserve folder structure", IsChecked = true };
        var replace = new CheckBox { Content = "Overwrite existing files" };
        var verbose = new CheckBox { Content = "Verbose output" };
        var summary = Label("", "ExploreMetadataStyle");
        var status = Label("", "ExploreMetadataStyle");
        var info = Label("", "ExploreMetadataStyle");
        var image = new Image { MaxHeight = 140 };
        var log = Label("", "ExploreMetadataStyle");
        var logPanel = new Expander { Header = "Conversion log", Content = log, Visibility = Visibility.Collapsed };
        var progress = new ProgressBar { Visibility = Visibility.Collapsed };
        var convert = new Button { Content = "Convert selected" };
        var cancel = Command("Cancel", () => _ddxJob?.Cancel());
        var rows = new FileRows<DdxSampleRow>();
        var table = new ItemTable();
        _tables.Add(table);
        var binding = table.Bind<DdxSampleRow>(
        [
            new("check", "Gallery.Column.Mark", TableColumnKind.Custom, row => row.File.Format)
                { Width = 59, MinWidth = 55, Sortable = false },
            new("path", "Gallery.Ddx.Path", TableColumnKind.Text, row => row.File.Path)
                { Star = true, MinWidth = 185, ToolTip = row => row.File.Path },
            new("size", "Gallery.Column.Size", TableColumnKind.Bytes, row => row.File.Size) { Width = 88 },
            new("format", "Gallery.Column.Format", TableColumnKind.Text, row => row.File.Format) { Width = 80 },
            new("status", "Gallery.Column.Status", TableColumnKind.Text, row => row.Result)
                { Width = 155, ToolTip = row => row.Result }
        ], rows, new TableOptions(), _localization, new Dictionary<string, DataTemplate> { ["check"] = _assets.FileMarkTemplate });

        var scope = scopes[0];
        DdxSampleRow[] files = [];
        var checks = new HashSet<DdxSampleRow>();
        int generation = 0;
        byte[]? pack = null;
        Task<byte[]>? loading = null;
        async Task<byte[]> ReadPackAsync()
        {
            if (pack is not null) return pack;
            loading ??= Task.Run(() =>
            {
                using var file = File.OpenRead(packPath);
                using var archive = new GZipStream(file, CompressionMode.Decompress);
                using var bytes = new MemoryStream();
                archive.CopyTo(bytes);
                return bytes.ToArray();
            });
            try { return pack = await loading; }
            catch { loading = null; throw; }
        }
        void Sync()
        {
            summary.Text = $"{checks.Count} of {files.Length} selected";
            convert.IsEnabled = _ddxJob is null && checks.Count > 0 && Path.IsPathFullyQualified(output.Text);
            cancel.IsEnabled = _ddxJob is not null;
        }
        void CheckRows(IEnumerable<DdxSampleRow> targets, bool selected)
        {
            foreach (var row in targets)
            {
                if (selected) checks.Add(row); else checks.Remove(row);
                row.RefreshExportCheck();
            }
            Sync();
        }
        void Open(DdxSampleFolder folder)
        {
            generation++;
            scope = folder;
            input.Text = Path.Combine("Review", scope.Key);
            output.Text = Path.Combine(Path.GetTempPath(), "Multitool.ControlGallery", "DDX", scope.Key, "converted_dds");
            log.Text = "";
            checks.Clear();
            files = folder.Files.Select(f => new DdxSampleRow(f) { DisplayName = f.Path }).ToArray();
            foreach (var row in files)
            {
                if (row.File.Format != "Invalid") checks.Add(row);
                row.BindExportCheck(() => checks.Contains(row), value => CheckRows([row], value));
            }
            info.Text = "";
            image.Source = null;
            rows.Show(files);
            binding.SelectedItem = files.FirstOrDefault();
            status.Text = files.Length == 0 ? "No DDX files in this folder." : folder.Description;
            Sync();
        }
        binding.SelectionChanged += async (_, row) =>
        {
            image.Source = null;
            if (row is null) { info.Text = ""; return; }
            var file = row.File;
            info.Text = file.Path + (file.Thumbnail is null ? "" : $"\n{file.Width} × {file.Height} · {file.Mips} mip levels");
            if (file.Thumbnail is not [var start, var length]) return;
            try
            {
                var bytes = await ReadPackAsync();
                using var stream = new MemoryStream(bytes, start, length, writable: false);
                using var source = stream.AsRandomAccessStream();
                var bitmap = new BitmapImage();
                await bitmap.SetSourceAsync(source);
                if (binding.SelectedItem == row) image.Source = bitmap;
            }
            catch (Exception error) { if (binding.SelectedItem == row) info.Text = error.Message; }
        };
        async Task ConvertAsync()
        {
            if (_ddxJob is not null || checks.Count == 0) return;
            using var job = new CancellationTokenSource();
            _ddxJob = job;
            var epoch = generation;
            var snapshot = files.Where(checks.Contains).ToArray();
            var destination = output.Text;
            bool nested = keep.IsChecked == true, overwrite = replace.IsChecked == true, details = verbose.IsChecked == true;
            int written = 0, skipped = 0, failed = 0, unsupported = 0;
            progress.Value = 0;
            progress.Maximum = snapshot.Length;
            progress.Visibility = Visibility.Visible;
            log.Text = "";
            foreach (var row in files) row.Result = checks.Contains(row) ? "Queued" : "Skipped (not selected)";
            binding.RefreshCells();
            Sync();
            try
            {
                var bytes = await ReadPackAsync();
                foreach (var row in snapshot)
                {
                    job.Token.ThrowIfCancellationRequested();
                    var f = row.File;
                    var path = Path.ChangeExtension(nested ? f.Path : Path.GetFileName(f.Path), ".dds");
                    try
                    {
                        if (!overwrite && File.Exists(Path.Combine(destination, path))) { row.Result = "Skipped (exists)"; skipped++; }
                        else if (f.Error == "Unsupported") { row.Result = "Unsupported"; unsupported++; }
                        else if (f.Error is not null) { row.Result = "Failed: " + f.Error; failed++; }
                        else if (await SaveOriginalAsync(destination, path, bytes.AsMemory(f.Offset, f.Length), overwrite, job.Token))
                        { row.Result = "Converted"; written++; }
                        else { row.Result = "Skipped (exists)"; skipped++; }
                    }
                    catch (Exception error) when (error is not OperationCanceledException)
                    { row.Result = "Failed: " + error.Message; failed++; }
                    if (epoch == generation)
                    {
                        progress.Value++;
                        status.Text = row.File.Path + " · " + row.Result;
                        if (details) log.Text += row.File.Path + " → " + path + " · " + row.Result + Environment.NewLine;
                        binding.RefreshCells();
                    }
                    await Task.Yield();
                }
                if (epoch == generation)
                    status.Text = $"Finished · {written} converted · {skipped} skipped · {failed} failed · {unsupported} unsupported";
            }
            catch (OperationCanceledException) when (job.IsCancellationRequested)
            {
                foreach (var row in snapshot.Where(row => row.Result == "Queued")) row.Result = "Canceled";
                if (epoch == generation) status.Text = "Conversion canceled.";
            }
            catch (Exception error) { if (epoch == generation) status.Text = error.Message; }
            finally
            {
                _ddxJob = null;
                progress.Visibility = Visibility.Collapsed;
                binding.RefreshCells();
                Sync();
            }
        }
        var picker = SampleBrowse("Gallery.DDX.Open", "Open a review folder", scopes.Select(s => (s.Title, (Action)(() => Open(s)))));
        var chooseOutput = new Button { Content = "Browse…" };
        chooseOutput.Click += async (_, _) =>
        {
            var epoch = generation;
            var selected = await _picker.PickFolderAsync();
            if (selected is not null && epoch == generation) output.Text = selected;
        };
        output.TextChanged += (_, _) => Sync();
        verbose.Click += (_, _) => logPanel.Visibility = verbose.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        convert.Click += (_, _) => _ddxWork = ConvertAsync();
        var selection = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        selection.Children.Add(Command("Select all", () => CheckRows(files, true)));
        selection.Children.Add(Command("Select none", () => CheckRows(files, false)));
        selection.Children.Add(summary);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        buttons.Children.Add(convert); buttons.Children.Add(cancel);
        workspace.BrowserContent = JobLayout(Column(PathField("Input folder", input, picker), selection), table,
            Column(PathField("Output folder", output, chooseOutput), progress, status, buttons));
        workspace.InspectorContent = Scroll(Column(keep, replace, verbose, image, info, logPanel));
        Open(scopes[0]);
        return workspace;
    }
}
