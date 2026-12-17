// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Game Repacker and the texture and dump converters over the concept's samples.</summary>
internal static class WorkspaceConversionTools
{
    private static readonly (string Key, string Name, string Work)[] Categories =
    [
        ("video", "Video files", "Copy BIK video"), ("music", "Music files", "XMA to MP3 · 192 kbps, 48 kHz"),
        ("archives", "BSA archives", "Extract, convert and repack"), ("menus", "Interface menus", "Unpack final_master_xml.dat"),
        ("masters", "ESM master files", "Convert master byte order"), ("plugins", "ESP plug-in files", "Convert plug-in byte order"),
        ("ini", "INI configuration", "Generate Fallout_default.ini")
    ];

    internal static async Task<WorkspaceTool> RepackerAsync(string site, LocalizationController localization, string? page)
    {
        var source = (await WorkspaceTool.ReadAsync(site, "models", "bethesda-tools.json")).GetProperty("installs")[0];
        var index = await WorkspaceTool.ReadAsync(site, "models", "bethesda-repack", "index.json");
        string title = source.GetProperty("title").GetString()!;
        var build = index.GetProperty("sources").EnumerateArray().First(item => item.GetProperty("title").GetString() == title);
        ToolRow[] archives = [.. build.GetProperty("archives").EnumerateArray().Select(Archive)];
        int[] counts = [.. Categories.Select(category => source.GetProperty(category.Key).GetArrayLength())];
        ToolRow[] rows =
        [
            .. Categories.Select((category, at) => category.Key == "archives"
                ? new ToolRow("archives", category.Name, string.Empty, category.Work) { Children = archives }
                : new ToolRow(category.Key, category.Name, counts[at].ToString("N0", CultureInfo.CurrentCulture), category.Work))
        ];
        int files = counts.Sum();

        var tool = new WorkspaceTool(localization, "Workspace.Repacker", "Repack");
        tool.AddPath("Source", title);
        tool.AddPath("Output", "Review / New Vegas");
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization, [new("Category", 350), new("Files", 108), new("Operation")], rows, checks: true));
        var table = tool.Table!;
        var tabs = new PanelTabs(localization, "Workspace.Repacker");
        tool.Page.Body = null;
        tabs.Add("Categories", _ => "Categories", table.View, scrolls: false);
        tabs.Add("Menus", _ => "Menu files", await WorkspaceRepackTabs.MenusAsync(tool, site, localization, index, build), scrolls: false);
        tabs.Add("Ini", _ => "INI changes", WorkspaceRepackTabs.Settings(tool), scrolls: false);
        if (page is not null) tabs.Select(page);
        tool.Page.Bar.Show(tabs);
        tool.Page.Bar.Count.Text = $"Valid Xbox 360 installation · {files:N0} source files";
        tool.Page.Body = tabs.Pages;
        table.Checks!.SelectAll();
        table.Checks.Changed += (_, _) => Update();
        Update();
        int done = 0;
        tool.Step = step => (done = step) < files ? ($"{step + 1:N0} / {files:N0}", (double)step / files) : null;
        var left = WorkspaceTool.Command("2 unconverted");
        left.Visibility = Visibility.Collapsed;
        WorkspaceWindows.Opens(left, WorkspaceWindows.Unconverted);
        tool.Page.Actions.Children.Insert(0, left);
        tool.Finished = canceled =>
        {
            tool.Page.Status.Text = canceled ? "Repacking canceled" : $"{done:N0} files repacked";
            left.Visibility = canceled ? Visibility.Collapsed : Visibility.Visible;
        };
        var (dependency, needed) = (WorkspaceTool.Choice("Available", "Missing"), Warning("The selected audio needs FFmpeg."));
        needed.Visibility = Visibility.Collapsed;
        dependency.SelectionChanged += (_, _) => needed.Visibility = dependency.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        AddOptions(tool,
        [
            new PanelSection("Dependencies", PanelRow.Above("FFmpeg", dependency), PanelRow.Note("154 music tracks · 59,159 archived XMA files")),
            new PanelSection("Interface menus",
                PanelRow.Above("PC menu donor", WorkspaceTool.Choice("None · Xbox only", "PC / Data", "PC / Data / Fallout - Misc.bsa", "PC / Data / menus")),
                PanelRow.Note("41 Xbox menus · No PC archive")),
            new PanelSection("Configuration", WorkspaceTool.Check("Update Fallout.ini and keep a backup")),
            new PanelSection("Output", PanelRow.Note("41 menus · 1 configuration file"), needed, Warning("6 console menus are incompatible with the PC game. 9 PC menus are missing."))
        ]);
        return tool;

        void Update()
        {
            int chosen = archives.Count(row => table.Checks.GetState(row) == true);
            rows[Array.FindIndex(Categories, category => category.Key == "archives")].Cells[1] = $"{chosen} / {archives.Length}";
            int total = chosen + rows.Select((row, at) => row.Children.Count == 0 && table.Checks.GetState(row) == true ? counts[at] : 0).Sum();
            tool.Page.Status.Text = $"{total:N0} of {files:N0} files selected";
            tool.CanRun = total > 0;
            table.Binding.RefreshCells();
        }
    }

    internal static async Task<WorkspaceTool> TexturesAsync(string site, LocalizationController localization)
    {
        var scope = (await WorkspaceTool.ReadAsync(site, "models", "bethesda-ddx", "index.json"))[0];
        var files = scope.GetProperty("files").EnumerateArray().ToDictionary(file => new ToolRow(file.GetProperty("path").GetString()!,
            file.GetProperty("path").GetString(), file.GetProperty("size").GetInt64(), file.GetProperty("format").GetString(), "Pending"));
        var tool = new WorkspaceTool(localization, "Workspace.Ddx", "Convert selected");
        tool.AddPath("Input", @"Review\Fallout_Debug.xex");
        tool.AddPath("Output", @"Review\Fallout_Debug.xex\converted_dds");
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization,
            [new("File path"), new("Size", 84, TableColumnKind.Bytes), new("Format", 84), new("Status", 73)], [.. files.Keys], checks: true));
        var table = tool.Table!;
        table.Checks!.SelectAll();
        tool.Page.Status.Text = "Ready";
        tool.AddSelection(() => tool.Page.Bar.Count.Text = $"{table.Checks.SelectedCount:N0} of {files.Count:N0} selected");
        tool.RunRows(3, "Converting", "Converted", (canceled, done) => $"{(canceled ? "Canceled" : "Finished")} · {done:N0} converted");
        var details = PanelSection.Untitled();
        AddOptions(tool,
        [
            PanelSection.Untitled(WorkspaceTool.Check("Preserve folder structure", on: true), WorkspaceTool.Check("Overwrite existing files"), WorkspaceTool.Check("Verbose output")),
            details
        ]);
        table.Binding.SelectionChanged += async (_, row) => await ShowAsync(row);
        table.Binding.SelectedItem = files.Keys.First();
        await ShowAsync(files.Keys.First());
        return tool;

        async Task ShowAsync(ToolRow? row)
        {
            details.Items.Clear();
            if (row is null) return;
            var file = files[row];
            string path = file.GetProperty("path").GetString()!;
            var picture = new Image { Stretch = Stretch.Uniform };
            details.Items.Add(WorkspaceTool.Text(path[(path.LastIndexOf('/') + 1)..], strong: true));
            details.Items.Add(PanelRow.Note(path));
            details.Items.Add(new Border
            {
                Height = 124, Child = picture, BorderThickness = new Thickness(1)
            }.Paint(Border.BackgroundProperty, "ExploreCanvasBrush").Paint(Border.BorderBrushProperty, "ExploreDividerBrush"));
            details.Items.Add(PanelRow.Facts(("Dimensions", $"{file.GetProperty("width").GetInt32()} × {file.GetProperty("height").GetInt32()}"),
                ("Mip levels", file.GetProperty("mips").GetInt32().ToString(CultureInfo.CurrentCulture)), ("Format", file.GetProperty("format").GetString()!),
                ("Output", Path.ChangeExtension(path, ".dds"))));
            string encoded = file.GetProperty("thumbnail").GetString()!;
            using var bytes = new MemoryStream(Convert.FromBase64String(encoded[(encoded.IndexOf(',') + 1)..]));
            var bitmap = new BitmapImage();
            picture.Source = bitmap;
            await bitmap.SetSourceAsync(bytes.AsRandomAccessStream());
        }
    }

    internal static async Task<WorkspaceTool> DumpAsync(string site, LocalizationController localization, bool finished)
    {
        var data = await WorkspaceTool.ReadAsync(site, "models", "bethesda-tools.json");
        var dump = data.GetProperty("dmp");
        string result = dump.GetProperty("result").GetString()!;
        var start = new DateTime(2026, 12, 16, 9, 41, 7, 120, DateTimeKind.Local);
        ToolRow[] log = [.. dump.GetProperty("log").EnumerateArray().Select((line, at) => Event(line, at, start.AddMilliseconds(at * 137)))];
        var tool = new WorkspaceTool(localization, "Workspace.DumpEsm", "Convert");
        tool.AddPath("Dump", dump.GetProperty("recorded").GetString()!);
        tool.AddPath("PC Data", "New Vegas / Data");
        tool.Page.AddField("Master", _ => "Master", PanelRow.Note($"FalloutNV.esm · {WorkspaceToolTable.Size(data.GetProperty("masterBytes").GetInt64())}"));
        tool.AddPath("Output ESM", "NewVegas-Recovered.esm").IsReadOnly = false;
        var (pack, target) = (WorkspaceTool.Check("Pack missing assets into a BSA"), new TextBox { MinWidth = 0 }.Named("Output BSA"));
        pack.Checked += (_, _) => target.Text = target.Text.Length == 0 ? "NewVegas-Recovered.bsa" : target.Text;
        Grid.SetColumn(target, 1);
        var archive = new Grid
        {
            ColumnSpacing = 12, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() }, Children = { pack, target }
        };
        tool.Page.AddField("Output BSA", _ => "Output BSA", archive, WorkspaceTool.Command("Browse…"));
        tool.Page.AddField("Also read", _ => "Also read", WorkspaceTool.Row(WorkspaceTool.Command("Add secondary folder"), WorkspaceTool.Command("Add dialogue CSV")));

        var title = WorkspacePane.Title("Conversion log");
        title.Margin = new Thickness(0, 0, 6, 0);
        var levels = WorkspaceTool.Choice("All", "Decisions+", "Warnings+", "Errors only").Named("Level");
        levels.Width = 170;
        var clear = WorkspaceTool.Command("Clear log");
        foreach (FrameworkElement item in new FrameworkElement[] { title, levels, WorkspaceTool.Command("Copy log"), clear }) tool.Page.Bar.Add(item);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization,
        [
            new("Time", 108), new("Level", 72, TableColumnKind.Status), new("Phase", 150), new("Type", 56), new("Form ID", 92), new("Message") { Wrap = true }
        ], log));
        int shown = finished ? log.Length : 0;
        levels.SelectionChanged += (_, _) => Filter();
        clear.Click += (_, _) => ShowEvents(0);
        Filter();
        tool.Page.Status.Text = finished ? result : "Ready";
        tool.Step = step =>
        {
            ShowEvents(step);
            return step < log.Length ? ("Converting…", (double)step / log.Length) : null;
        };
        tool.Finished = canceled => tool.Page.Status.Text = canceled ? "Conversion canceled" : result;

        var description = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 56 };
        var options = data.GetProperty("options").GetProperty("dmp").EnumerateArray().ToDictionary(option => option.GetProperty("key").GetString()!, Option);
        AddOptions(tool,
        [
            new PanelSection("Plugin", PanelRow.Above("Author", new TextBox()), PanelRow.Above("Description", description)),
            new PanelSection("Record handling", options["CompressRecords"], options["RecoverGaps"]),
            new PanelSection("Validation", options["ValidateOutput"], options["VerboseDecisions"]),
            new PanelSection("Asset packing", options["WriteMissingList"], options["IncludeUnboundAudio"], options["OverrideVanilla"], options["RefrEditorIdRemap"], options["ReplaceCellTemporaries"])
        ]);
        return tool;

        void ShowEvents(int count)
        {
            shown = count;
            Filter();
        }

        void Filter()
        {
            HashSet<ToolRow> held = [.. log.Take(shown).Where(row => levels.SelectedIndex switch
            {
                0 => true, 1 => Level(row) != "Info", 2 => Level(row) is "Warning" or "Error", _ => Level(row) == "Error"
            })];
            tool.Table!.Binding.ShowsNoMatches = shown > 0;
            tool.Table.Binding.Projection.SetPredicate(held.Contains);
            tool.Page.Bar.Count.Text = $"{held.Count:N0} of {shown:N0} events";
        }

        static string Level(ToolRow row) => ((TableStatus)row.Cells[1]!).Text;
    }

    internal static void AddOptions(WorkspaceTool tool, IReadOnlyList<PanelSection> sections)
    {
        foreach (var section in sections) tool.Page.Options.Children.Add(section);
    }

    /// <summary>An option of the concept's list with its own text and hint.</summary>
    internal static CheckBox Option(JsonElement option) =>
        WorkspaceTool.Check(option.GetProperty("title").GetString()!, option.GetProperty("checked").GetBoolean(), option.GetProperty("tip").GetString());

    private static ToolRow Archive(JsonElement archive)
    {
        string name = archive.GetProperty("name").GetString()!;
        var parts = new[] { ("xma", "XMA"), ("ddx", "DDX"), ("models", "models and animations") }
            .Select(part => (Count: Count(archive, part.Item1), Name: part.Item2)).Where(part => part.Count > 0).Select(part => $"{part.Count:N0} {part.Name}");
        return new ToolRow("archives/" + name, name, Count(archive, "count").ToString("N0", CultureInfo.CurrentCulture), string.Join(" · ", parts));
    }

    private static int Count(JsonElement archive, string name) =>
        archive.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;

    private static ToolRow Event(JsonElement line, int at, DateTime time)
    {
        string level = line[0].GetString()!;
        var severity = level switch { "Warning" => TableStatusSeverity.Warning, "Error" => TableStatusSeverity.Error, _ => TableStatusSeverity.None };
        return new ToolRow($"log/{at:D4}", time.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), new TableStatus(level, severity),
            line[1].GetString(), line[2].GetString(), line[3].GetString(), line[4].GetString());
    }

    private static Border Warning(string text) => new Border
    {
        BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(8, 0, 0, 0),
        Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 13 }.Paint(TextBlock.ForegroundProperty, "ExploreMarkBrush")
    }.Paint(Border.BorderBrushProperty, "ExploreMarkBrush");
}
