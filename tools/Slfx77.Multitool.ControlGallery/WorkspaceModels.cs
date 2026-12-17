// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using Windows.Graphics.Imaging;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Model Tools in the shared model page: eleven models with the concept's own facts, and the batch converter.</summary>
internal sealed class WorkspaceModels : IAsyncDisposable
{
    private static readonly string[] Views = ["Front (single view)", "Isometric (4 views)", "Side (4 views)", "Trimetric (4 views)"];
    private readonly Dictionary<string, StackPanel> _pages = new() { ["Info"] = new(), ["Display"] = new(), ["Export"] = new(), ["Render"] = new(), ["Animation"] = new() };
    private readonly Image _picture = new() { Stretch = Stretch.Uniform };
    private readonly Button _compare = WorkspaceTool.Command("Compare with Xbox 360");
    private readonly Grid _scene = new();
    private ModelComparison? _comparison;
    private LocalizationController _localization = null!;
    private JsonElement _model;
    private readonly string _site;
    private readonly ComboBox _sequence = WorkspaceTool.Choice("No sequence (rest pose)").Named("Sequence");
    private readonly TextBlock _keys = PanelRow.Note(string.Empty), _length = PanelRow.Note(string.Empty);
    private readonly Slider _position = new() { MinWidth = 120, IsEnabled = false };
    private WorkspaceTool _batch = null!;
    private JsonElement _data;
    private WorkspaceToolTable _files = null!;
    private ModelWorkspace _view = null!;

    private WorkspaceModels(string site) => _site = site;

    /// <summary>Builds both tabs and opens the one the address names.</summary>
    internal static async Task<(WorkspaceModels Owner, UIElement Page)> CreateAsync(string site, LocalizationController localization, string route)
    {
        var owner = new WorkspaceModels(site) { _data = await WorkspaceTool.ReadAsync(site, "model-tools", "models.json") };
        await owner.BuildViewerAsync(localization);
        await owner.BuildBatchAsync(localization);
        var tabs = new DataTabHost();
        tabs.Initialize(localization);
        tabs.SetTabs([new("viewer", "Workspace.Viewer", () => owner._view), new("batch", "Workspace.BatchConvert", () => owner._batch.Page)]);
        string[] parts = route.Split('/');
        await owner.OpenAsync(parts is [_, _, "viewer", var name, ..] ? name : "hamradio");
        if (parts is [_, _, "viewer", _, "compare"]) await owner.ToggleComparisonAsync();
        else if (parts is [_, _, "viewer", _, var page]) owner._view.ShowPage(page);
        if (parts is [_, _, "batch", ..]) tabs.TrySelect("batch");
        return (owner, tabs);
    }

    public async ValueTask DisposeAsync()
    {
        _view.Dispose();
        await _files.DisposeAsync();
        await _batch.DisposeAsync();
    }

    private async Task BuildViewerAsync(LocalizationController localization)
    {
        ToolRow[] folders =
        [
            .. _data.GetProperty("models").EnumerateArray().GroupBy(model => model.GetProperty("folder").GetString()!).Select(folder =>
                new ToolRow(folder.Key, folder.Key["meshes\\".Length..], null)
                {
                    Children =
                    [
                        .. folder.Select(model => new ToolRow(model.GetProperty("name").GetString()!, model.GetProperty("name").GetString() + ".nif",
                            Pc(model).GetProperty("bytes").GetInt64()))
                    ]
                })
        ];
        _files = await WorkspaceToolTable.CreateAsync(_site, localization, [new("File") { Least = 60 }, new("Size", 52, TableColumnKind.Bytes) { Minor = true }], folders);
        _files.Binding.ShowsHeader = false;
        _files.Binding.SelectionChanged += async (_, row) =>
        {
            if (row is { Children.Count: 0 }) await OpenAsync(row.Id);
        };

        var renderer = PanelRow.Note("Direct3D 12");
        var camera = WorkspaceTool.Choice("Front", "Isometric", "Side", "Back", "Top").Named("View");
        camera.Width = 104;
        var animation = new Grid { RowSpacing = 8, ColumnSpacing = WorkspaceMetrics.Gap };
        for (int row = 0; row < 3; row++) animation.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int column = 0; column < 4; column++)
            animation.ColumnDefinitions.Add(new ColumnDefinition { Width = column == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        var label = new TextBlock
        {
            Text = "Sequence", Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center
        };
        Place(label, 0, 0);
        Place(_sequence, 0, 1);
        Place(WorkspaceTool.Command("Play"), 0, 2);
        Place(WorkspaceTool.Check("Loop", on: true), 0, 3);
        Place(_position, 1, 0, 3);
        Place(_length, 1, 3);
        Place(_keys, 2, 0, 4);
        _sequence.SelectionChanged += (_, _) => ShowSequence();

        // The color chosen under Display, behind the model.
        (_scene.Background, _localization) = (new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0x1A, 0x1A, 0x2E)), localization);
        _scene.Children.Add(_picture);
        var stage = new ModelStage(_scene,
        [
            [
                camera, WorkspaceTool.Command("Frame"), Toggle("Wireframe", false), Toggle("Grid", true),
                _compare
            ]
        ], animation, new HyperlinkButton { Content = "Open in Assets", Style = (Style)Application.Current.Resources["WorkspaceLinkStyle"] }, renderer)
        {
            Status = "Drag to orbit · Scroll to zoom"
        };
        _compare.Click += async (_, _) => await ToggleComparisonAsync();
        FillDisplay();
        _view = new ModelWorkspace(localization, _files.View, stage,
            [.. _pages.Select(page => new WorkspacePage(page.Key, page.Key == "Export" ? "Workspace.ModelExport" : "Workspace." + page.Key, page.Value))], "Workspace.Models")
        {
            Status = $"{folders.Sum(folder => folder.Children.Count)} files"
        };
        _view.Search.TextChanged += (_, _) => _files.Binding.Projection.SetSearch(_view.Search.Text);
        _view.AddField("Source", _ => "Source", Path("Fallout New Vegas/Data/Fallout - Meshes.bsa"), WorkspaceTool.Command("Open file"), WorkspaceTool.Command("Open folder"));
        _view.AddField("Detected", _ => "Detected", Game("Fallout: New Vegas", "PC"));
        _view.AddField("Textures", _ => "Textures", Path("Fallout - Textures.bsa, Fallout - Textures2.bsa"), WorkspaceTool.Command("Browse…"));

        void Place(FrameworkElement item, int row, int column, int span = 1)
        {
            Grid.SetRow(item, row);
            Grid.SetColumn(item, column);
            Grid.SetColumnSpan(item, span);
            item.VerticalAlignment = VerticalAlignment.Center;
            animation.Children.Add(item);
        }
    }

    private async Task OpenAsync(string name)
    {
        var model = _data.GetProperty("models").EnumerateArray().First(entry => entry.GetProperty("name").GetString() == name);
        var file = Pc(model);
        _view.Stage.ShowName(name + ".nif", file.GetProperty("path").GetString());
        _picture.Source = await CellAsync(model, "side_back");
        _model = model;
        await CompareAsync();
        _files.Binding.SelectedItem = _files.Rows.SelectMany(folder => folder.Children).First(row => row.Id == name);
        FillInfo(file);
        FillExport(file);
        await FillRenderAsync(model);
        FillAnimation(file);
    }

    /// <summary>Opens or closes the comparison in the place of the one model.</summary>
    private async Task ToggleComparisonAsync()
    {
        if (_comparison is null)
        {
            _comparison = new ModelComparison(_localization, "PC", "Xbox 360");
            await CompareAsync();
        }
        else
        {
            _comparison = null;
        }
        _view.Stage.Comparison = _comparison;
        _compare.Content = _comparison is null ? "Compare with Xbox 360" : "Close comparison";
    }

    /// <summary>Puts the open model's two files beside each other, while the comparison is open.</summary>
    private async Task CompareAsync()
    {
        if (_comparison is null) return;
        var (pc, xbox) = (Pc(_model), _model.GetProperty("platforms").GetProperty("x360"));
        _comparison.Show(await ViewAsync(), Caption("PC", pc), await ViewAsync(), Caption("Xbox 360", xbox),
        [
            Value("File size", file => Size(file)), Value("Byte order", file => file.GetProperty("byteOrder").GetString()!), Value("Blocks", file => Number(file, "blocks")),
            Value("Typed / native-only", file => $"{file.GetProperty("coverage").GetProperty("typed").GetInt32()} / {file.GetProperty("coverage").GetProperty("nativeOnly").GetInt32()}"),
            Value("Vertices", file => Number(file, "vertices")), Value("Faces", file => Number(file, "faces")), Value("Textures", Textures), Value("Geometry blocks", Geometry),
            Value("Sequences", Sequences), Value("GLB export", file => file.GetProperty("glb").GetProperty("ok").GetBoolean() ? $"Available · {Size(file.GetProperty("glb"))}" : "Refused")
        ]);

        // The sample has one picture of each model, so both sides show it.
        async Task<UIElement> ViewAsync() => new Image { Source = await CellAsync(_model, "side_back"), Stretch = Stretch.Uniform };

        ComparedValue Value(string name, Func<JsonElement, string> read) => new(name, read(pc), read(xbox));

        static string Caption(string platform, JsonElement file) => $"{platform} · {Size(file)} · {Number(file, "vertices")} vertices";

        static string Number(JsonElement file, string key) => file.GetProperty(key).GetInt32().ToString("N0", CultureInfo.CurrentCulture);

        static string Size(JsonElement file) => WorkspaceToolTable.Size(file.GetProperty("bytes").GetInt64());

        static string Textures(JsonElement file)
        {
            var textures = file.GetProperty("textures").EnumerateArray().ToList();
            return $"{textures.Count} · " + string.Join(", ", textures.Select(texture => texture.GetProperty("container").GetString() +
                (texture.TryGetProperty("layout", out var layout) && layout.GetString() is { Length: > 0 } name and not "linear" ? $" ({name})" : string.Empty)).Distinct());
        }

        static string Geometry(JsonElement file) => string.Join(", ", file.GetProperty("blockTypes").EnumerateArray()
            .Where(block => new[] { "TriStrips", "TriShape", "Packed" }.Any(kind => block[0].GetString()!.Contains(kind, StringComparison.Ordinal))).Select(block => $"{block[1].GetInt32()} {block[0].GetString()}"));

        static string Sequences(JsonElement file) => string.Join(", ", file.GetProperty("animations").EnumerateArray().Select(clip => clip.GetProperty("name").GetString())) is { Length: > 0 } names ? names : "None";
    }

    /// <summary>The chosen sequence's length and the marks it holds, such as its sounds.</summary>
    private void ShowSequence()
    {
        var clips = Pc(_model).GetProperty("animations").EnumerateArray().ToList();
        JsonElement? clip = _sequence.SelectedIndex > 0 ? clips[_sequence.SelectedIndex - 1] : null;
        _position.IsEnabled = clip is not null;
        double seconds = clip?.GetProperty("seconds").GetDouble() ?? 0;
        _position.Maximum = seconds > 0 ? seconds : 1;
        _length.Text = $"0.00 / {seconds:0.00} s";
        _keys.Text = clip is { } chosen
            ? string.Join(" · ", chosen.GetProperty("events").EnumerateArray().Select(mark => $"{mark[1].GetString()} @ {mark[0].GetDouble():0.00} s"))
            : clips.Count > 0 ? "No sequence selected" : "No sequences";
    }

    private void FillInfo(JsonElement file)
    {
        var coverage = file.GetProperty("coverage");
        var textures = file.GetProperty("textures").EnumerateArray().ToList();
        var blocks = file.GetProperty("blockTypes").EnumerateArray().ToList();
        Fill("Info",
            PanelSection.Untitled(PanelRow.Facts(("Format", Text("evidence")), ("Platform", "PC"), ("Author", Text("author")), ("Export script", Text("exportScript")),
                ("Process script", Text("processScript")),
                ("Blocks", $"{Number("blocks")} · {coverage.GetProperty("typed").GetInt32()} typed · {coverage.GetProperty("nativeOnly").GetInt32()} native-only · {coverage.GetProperty("dropped").GetInt32()} dropped"),
                ("Vertices", Number("vertices")), ("Faces", Number("faces")), ("Shapes", Number("meshes")), ("Materials", Number("materials")),
                ("File size", WorkspaceToolTable.Size(file.GetProperty("bytes").GetInt64())))),
            new PanelSection($"Textures ({textures.Count})", PanelRow.Facts(
            [
                .. textures.Select(texture => ($"{texture.GetProperty("w").GetInt32()} × {texture.GetProperty("h").GetInt32()} · {texture.GetProperty("fmt").GetString()}",
                    texture.GetProperty("name").GetString()!["textures\\".Length..]))
            ])),
            new PanelSection($"Block types ({blocks.Count})", folds: true, open: false,
                [.. blocks.Select(block => PanelRow.Amount(block[0].GetString()!, WorkspaceTool.Text(block[1].GetInt32().ToString("N0", CultureInfo.CurrentCulture))))]));

        string Text(string key) => file.GetProperty(key).GetString() is { Length: > 0 } value ? value : "—";
        string Number(string key) => file.GetProperty(key).GetInt32().ToString("N0", CultureInfo.CurrentCulture);
    }

    private void FillDisplay() => Fill("Display", PanelSection.Untitled(PanelRow.Backdrop("Background", Windows.UI.Color.FromArgb(255, 0x1A, 0x1A, 0x2E), "Color · #1A1A2E", "Change in Settings", () => { }),
        PanelRow.Entry("Textures", WorkspaceTool.Choice("Archive textures", "Geometry only")), PanelRow.Entry("Lighting", WorkspaceTool.Choice("Studio", "Soft"))));

    private void FillExport(JsonElement file)
    {
        var glb = file.GetProperty("glb");
        bool can = glb.GetProperty("ok").GetBoolean();
        var export = WorkspaceTool.Command("Export as GLB…", main: true);
        (export.IsEnabled, export.HorizontalAlignment) = (can, HorizontalAlignment.Stretch);
        UIElement[] first = can ? [export] : [new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Message = "This model can't be exported as GLB." }, export];
        Fill("Export", PanelSection.Untitled(first), new PanelSection("Fidelity",
            [.. glb.GetProperty("fidelity").EnumerateObject().Select(kind => PanelRow.Amount(CultureInfo.CurrentCulture.TextInfo.ToTitleCase(kind.Name), WorkspaceTool.Text(kind.Value.GetInt32().ToString("N0", CultureInfo.CurrentCulture))))]));
    }

    private async Task FillRenderAsync(JsonElement model)
    {
        var capture = WorkspaceTool.Command("Capture current native viewport…");
        var save = WorkspaceTool.Command("Export as PNG…", main: true);
        capture.HorizontalAlignment = save.HorizontalAlignment = HorizontalAlignment.Stretch;
        var perspective = WorkspaceTool.Choice(Views);
        perspective.SelectedIndex = 1;
        var strip = new Grid { ColumnSpacing = WorkspaceMetrics.Gap, RowSpacing = WorkspaceMetrics.Gap };
        for (int at = 0; at < 2; at++)
        {
            strip.ColumnDefinitions.Add(new ColumnDefinition());
            strip.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        string[] corners = ["_nw", "_ne", "_se", "_sw"];
        for (int at = 0; at < corners.Length; at++)
        {
            var label = PanelRow.Note(corners[at][1..]);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            var tile = new Border
            {
                Padding = new Thickness(4), CornerRadius = new CornerRadius(4),
                Child = new StackPanel { Children = { new Image { Source = await CellAsync(model, "iso" + corners[at]) }, label } }
            }.Paint(Border.BackgroundProperty, "ExploreSceneBrush");
            Grid.SetRow(tile, at / 2);
            Grid.SetColumn(tile, at % 2);
            strip.Children.Add(tile);
        }
        Fill("Render", new PanelSection("Viewport", capture), new PanelSection("Software sprite views", PanelRow.Entry("Perspective", perspective),
            PanelRow.Entry("Elevation: 30°", new Slider { Minimum = -90, Maximum = 90, Value = 30, IsEnabled = false }),
            PanelRow.Entry("Resolution (px)", new NumberBox { Minimum = 64, Maximum = 4096, Value = 512 }), strip,
            PanelRow.Note("4 pictures · 512 × 512"), save));
    }

    private void FillAnimation(JsonElement file)
    {
        var clips = file.GetProperty("animations").EnumerateArray().ToList();
        _sequence.ItemsSource = clips.Select(clip => $"{clip.GetProperty("name").GetString()} · {clip.GetProperty("seconds").GetDouble():0.00} s")
            .Prepend(clips.Count > 0 ? "No sequence (rest pose)" : "No sequences").ToList();
        _sequence.SelectedIndex = 0;
        _sequence.IsEnabled = clips.Count > 0;
        ShowSequence();
        UIElement rows = clips.Count == 0
            ? PanelRow.Note("No sequences")
            : PanelRow.Facts([.. clips.Select(clip => (clip.GetProperty("name").GetString()!, $"{clip.GetProperty("seconds").GetDouble():0.00} s · {clip.GetProperty("tracks").EnumerateObject().Sum(track => track.Value.GetInt32())} tracks"))]);
        Fill("Animation", PanelSection.Untitled(new TextBox { PlaceholderText = "Search animations" }), new PanelSection("Embedded sequences", rows),
            new PanelSection("Model-family KF animations", PanelRow.Note("No KF files found"),
                WorkspaceTool.Row(new Button { Content = "Load selected KF", IsEnabled = false }, WorkspaceTool.Command("Load KF…"))));
    }

    private async Task BuildBatchAsync(LocalizationController localization)
    {
        const string root = @"Fallout - New Vegas (2010-8-22, X360 - Final)\Data\";
        ToolRow[] rows =
        [
            .. _data.GetProperty("models").EnumerateArray().Select(model => model.GetProperty("batch").GetProperty("in"))
                .Select(entry => new ToolRow(entry[0].GetString()!, entry[0].GetString(), entry[1].GetInt64(), "Xbox 360", "Pending"))
        ];
        _batch = new WorkspaceTool(localization, "Workspace.Models", "Convert");
        _batch.AddPath("Input", root + "meshes");
        _batch.AddPath("Output", root + "meshes_converted");
        _batch.Show(await WorkspaceToolTable.CreateAsync(_site, localization, [new("File path"), new("Size", 90, TableColumnKind.Bytes), new("Format", 104), new("Status", 146)], rows,
            checks: true, order: "File path"));
        var checks = _batch.Table!.Checks!;
        checks.SelectAll();
        _batch.AddSelection(() => _batch.Page.Bar.Count.Text = $"{checks.SelectedCount} of {rows.Length} selected");
        _batch.Page.Status.Text = "Ready";
        _batch.RunRows(3, "Converting", "Converted", (canceled, done) => canceled ? $"Canceled · {done} of {rows.Length} converted" : $"{done} files converted");
        var log = new PanelSection("Log", PanelRow.Note(string.Empty)) { Visibility = Visibility.Collapsed };
        var verbose = WorkspaceTool.Check("Verbose output");
        verbose.Checked += (_, _) => log.Visibility = Visibility.Visible;
        verbose.Unchecked += (_, _) => log.Visibility = Visibility.Collapsed;
        _batch.Page.Options.Children.Add(PanelSection.Untitled(WorkspaceTool.Check("Preserve folder structure", on: true), WorkspaceTool.Check("Overwrite existing files"), verbose));
        _batch.Page.Options.Children.Add(log);
    }

    private void Fill(string page, params UIElement[] sections)
    {
        _pages[page].Children.Clear();
        foreach (var section in sections) _pages[page].Children.Add(section);
    }

    /// <summary>Cuts one software render out of the concept's sheet: a row per model, a column per view.</summary>
    private async Task<SoftwareBitmapSource> CellAsync(JsonElement model, string view)
    {
        int edge = _data.GetProperty("cell").GetInt32();
        int column = _data.GetProperty("columns").EnumerateArray().Select(entry => entry.GetString()!).ToList().IndexOf(view);
        int row = model.GetProperty("sprite").GetProperty("row").GetInt32();
        await using var file = File.OpenRead(System.IO.Path.Combine(_site, "model-tools", "renders.webp"));
        var decoder = await BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
        var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, new BitmapTransform
        {
            Bounds = new BitmapBounds { X = (uint)(Math.Max(0, column) * edge), Y = (uint)(row * edge), Width = (uint)edge, Height = (uint)edge }
        }, ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
        var source = new SoftwareBitmapSource();
        await source.SetBitmapAsync(bitmap);
        return source;
    }

    private static Microsoft.UI.Xaml.Controls.Primitives.ToggleButton Toggle(string text, bool on) => new() { Content = text, IsChecked = on };

    private static TextBox Path(string path) => new() { Text = path, IsReadOnly = true, MinWidth = 0 };

    private static JsonElement Pc(JsonElement model) => model.GetProperty("platforms").GetProperty("pc");

    private static StackPanel Game(string game, string platform)
    {
        var line = WorkspaceTool.Line(WorkspaceTool.Text(game), new Border
        {
            Style = (Style)Application.Current.Resources["WorkspaceBadgeStyle"], VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = platform, Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] }
        });
        line.HorizontalAlignment = HorizontalAlignment.Left;
        return line;
    }
}
