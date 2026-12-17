// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Opens the sample of the tool an address names, with the concept's own addresses.</summary>
internal static class WorkspaceTools
{
    /// <summary>Creates the tool's page, or returns null for an address of the Explore view.</summary>
    internal static async Task<WorkspaceTool?> CreateAsync(string site, LocalizationController localization, string route) => route.Split('/') switch
    {
        ["#tools", "nv", "archive", ..] => await WorkspaceArchiveTools.BethesdaAsync(site, localization),
        ["#tools", "t2", "archive", ..] => await WorkspaceArchiveTools.NeversoftAsync(site, localization),
        ["#tools", "t2", "unpack", ..] => await WorkspaceArchiveTools.UnpackerAsync(site, localization),
        ["#tools", "jimmy", "setup", ..] => await SetupAsync(site, localization, route.EndsWith("/preview", StringComparison.Ordinal)),
        ["#repack", ..] => await WorkspaceConversionTools.RepackerAsync(site, localization,
            route.EndsWith("/menus", StringComparison.Ordinal) ? "Menus" : route.EndsWith("/ini", StringComparison.Ordinal) ? "Ini" : null),
        ["#ddx", ..] => await WorkspaceConversionTools.TexturesAsync(site, localization),
        ["#dmp", ..] => await WorkspaceConversionTools.DumpAsync(site, localization, route.EndsWith("/log", StringComparison.Ordinal)),
        ["#batch", ..] => await BatchAsync(site, localization),
        _ => null
    };

    private static async Task<WorkspaceTool> BatchAsync(string site, LocalizationController localization)
    {
        var data = await WorkspaceTool.ReadAsync(site, "models", "bethesda-tools.json");
        var dumps = await WorkspaceTool.ReadAsync(site, "models", "batch-dumps.json");
        var entries = dumps.GetProperty("files");
        ToolRow[] rows =
        [
            .. dumps.GetProperty("folders")[0].GetProperty("files").EnumerateArray().Select(at => entries[at.GetInt32()]).Select(file => new ToolRow(
                file.GetProperty("name").GetString()!, file.GetProperty("name").GetString(), file.GetProperty("size").GetInt64(), "Ready"))
        ];
        var tool = new WorkspaceTool(localization, "Workspace.Batch", "Extract selected");
        tool.AddPath("Input", "Sample / MemoryDumps");
        tool.AddPath("Output", "Review / Extracted");
        IReadOnlyList<string> order = ["FalloutNV.esm", "GunRunnersArsenal.esm", "MercenaryPack.esm"];
        var files = WorkspaceTool.Command("Load order · 3");
        WorkspaceWindows.Opens(files, () => WorkspaceWindows.DumpOrder(localization, order, names =>
        {
            order = names;
            files.Content = $"Load order · {names.Count}";
        }));
        tool.Page.Bar.Add(files);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization, [new("File name"), new("Size", 110, TableColumnKind.Bytes), new("Status", 150)], rows, checks: true));
        var checks = tool.Table!.Checks!;
        checks.SelectAll();
        tool.AddSelection(() => tool.Page.Bar.Count.Text = $"{checks.SelectedCount:N0} of {rows.Length:N0} checked · " +
                                                           WorkspaceToolTable.Size(checks.CaptureCheckedRows().Sum(row => (long)row.Cells[1]!)));
        tool.Page.Status.Text = "Ready";
        tool.RunRows(2, "Extracting", "Done", (canceled, done) => canceled ? "Extraction canceled" : $"Extracted {done:N0} dumps");

        var types = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() } };
        foreach (var type in data.GetProperty("types").EnumerateArray())
        {
            int at = types.Children.Count;
            if (at % 2 == 0) types.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var check = WorkspaceTool.Check(type.GetString()!, on: true);
            Grid.SetRow(check, at / 2);
            Grid.SetColumn(check, at % 2);
            types.Children.Add(check);
        }
        CheckBox[] options = [.. data.GetProperty("options").GetProperty("batch").EnumerateArray().Select(WorkspaceConversionTools.Option)];
        WorkspaceConversionTools.AddOptions(tool,
        [
            new PanelSection("File types", types), new PanelSection("Conversion", options[..2]),
            new PanelSection("Processing", [PanelRow.Above("Threads", new NumberBox { Value = 2, Minimum = 1, Maximum = Environment.ProcessorCount }), .. options[2..]])
        ]);
        return tool;
    }

    private static async Task<WorkspaceTool> SetupAsync(string site, LocalizationController localization, bool previewed)
    {
        var folder = (await WorkspaceTool.ReadAsync(site, "models", "operation-samples.json")).GetProperty("installations")[0].GetProperty("folder").GetString()!;
        ToolRow[] rows =
        [
            new("Neutron.exe", "Neutron.exe", "Patched", "Original backup retained"), new("NeutronSW.exe", "NeutronSW.exe", "Patched", "Original backup retained"),
            new("ddraw.dll", "ddraw.dll", "Missing component", "Optional file not supplied"), new("dinput8.dll", "dinput8.dll", "Missing component", "Optional file not supplied"),
            new("Play Jimmy Neutron.bat", "Play Jimmy Neutron.bat", "Written", "Default configuration"), new("DDrawCompat.ini", "DDrawCompat.ini", "Written", "Default configuration"),
            new("controls.ini", "controls.ini", "Written", "Default configuration")
        ];
        var tool = new WorkspaceTool(localization, "Workspace.Setup", "Apply setup");
        tool.AddPath("Game folder", folder);
        tool.Page.AddField("Action", _ => "Action", WorkspaceTool.Choice("Apply setup", "Restore installation"));
        tool.AddPath("DDrawCompat", string.Empty).PlaceholderText = "Optional";
        tool.AddPath("JimmyHook", string.Empty).PlaceholderText = "Optional";
        var title = WorkspacePane.Title("Planned setup changes");
        title.Margin = new Thickness(0);
        tool.Page.Bar.Add(title);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization, [new("File", 200), new("Outcome"), new("Detail", 211)], rows));
        var shown = tool.Table!.Binding.Projection;
        tool.Table.Binding.ShowsNoMatches = false;
        shown.SetPredicate(static _ => false);
        var preview = WorkspaceTool.Command("Preview changes");
        preview.Click += (_, _) => Preview();
        tool.Page.Actions.Children.Insert(0, preview);
        tool.Step = step =>
        {
            shown.SetPredicate(row => Array.IndexOf(rows, row) < step);
            if (step < rows.Length && (string)rows[step].Cells[1]! is "Would be patched") rows[step].Cells[1] = "Patched";
            if (step < rows.Length && (string)rows[step].Cells[1]! is "Would be written") rows[step].Cells[1] = "Written";
            return step < rows.Length ? ($"Setting up {rows[step].Id}", (double)step / rows.Length) : null;
        };
        tool.Finished = canceled =>
        {
            title.Text = "Game setup results";
            tool.Page.Status.Text = canceled ? "Setup canceled" : "Setup finished";
        };
        WorkspaceConversionTools.AddOptions(tool,
        [
            PanelSection.Untitled(PanelRow.Above("Selected steps", WorkspaceTool.Choice("Complete setup", "Disc check only", "Launcher/configuration only")),
                WorkspaceTool.Check("Force unknown builds and replace existing support files"))
        ]);
        tool.Asks = () => WorkspaceWindows.Setup(folder, [.. rows.Where(row => (string)row.Cells[1]! is not "Missing component")
            .Select(row => (row.Id, (string)row.Cells[1]! is "Would be patched" or "Patched" ? "Patched" : "Written"))], () => _ = tool.RunAsync());
        if (previewed) Preview();
        return tool;

        void Preview()
        {
            foreach (var row in rows)
            {
                if ((string)row.Cells[1]! is "Patched" or "Written") row.Cells[1] = $"Would be {((string)row.Cells[1]!).ToLowerInvariant()}";
            }
            shown.SetPredicate(static _ => true);
            title.Text = "Planned setup changes";
            tool.Page.Status.Text = "Preview complete · 0 files changed";
        }
    }
}
