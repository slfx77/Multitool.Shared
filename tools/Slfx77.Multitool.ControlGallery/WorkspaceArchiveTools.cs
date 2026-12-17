// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The two archive extractors and the Game Unpacker over the concept's samples.</summary>
internal static class WorkspaceArchiveTools
{
    private const string Build = "Tony Hawk's Pro Skater 2 (2000-9-19, PSX - Final)";

    private sealed record Member(string Name, string Folder, long Offset, long Stored, string Output);

    internal static async Task<WorkspaceTool> BethesdaAsync(string site, LocalizationController localization)
    {
        var data = await WorkspaceTool.ReadAsync(site, "bmt-tools", "pc-misc.json");
        string[] folders = [.. data.GetProperty("folders").EnumerateArray().Select(folder => folder.GetString()!)];
        Dictionary<ToolRow, Member> members = [];
        foreach (var entry in data.GetProperty("entries").EnumerateArray())
        {
            string folder = folders[entry[0].GetInt32()], name = entry[1].GetString()!;
            long stored = entry[2].GetInt64(), length = entry[4].GetInt64();
            members.Add(new ToolRow($"{folder}/{name}", name, folder, stored, entry[5].GetInt32() == 1 ? "Yes" : "No", string.Empty),
                new Member(name, folder, entry[3].GetInt64(), stored, $"{Path.GetExtension(name).TrimStart('.').ToUpperInvariant()} · {WorkspaceToolTable.Size(length)}"));
        }

        var tool = new WorkspaceTool(localization, "Workspace.Archive", "Extract selected");
        tool.AddPath("Archive", "Fallout - Misc.bsa", "Open archive…");
        tool.Page.AddField("Detected", _ => "Detected",
            WorkspaceTool.Detected("PC", $"Fallout: New Vegas · 2022-5-24, Steam - Final · {folders.Length} folders · {members.Count} files"));
        tool.AddPath("Output", @"…\Fallout - New Vegas (2022-5-24, Steam - Final)\Data\Fallout - Misc");
        var types = WorkspaceTool.Choice(["All types", .. members.Values.GroupBy(member => Path.GetExtension(member.Name)).OrderBy(group => group.Key)
            .Select(group => $"{group.Key} ({group.Count()})")]).Named("File type");
        types.Width = 170;
        var search = new TextBox { PlaceholderText = "Filter folders", MinWidth = 0 };
        tool.Page.Bar.Add(types);
        tool.Page.Bar.Add(search, stretches: true);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization,
        [
            new("File name") { Order = row => row.Id }, new("Folder", 198) { Grows = true }, new("Size", 84, TableColumnKind.Bytes), new("Compressed", 104), new("Status", 72)
        ], [.. members.Keys], checks: true, order: "File name"));
        var table = tool.Table!;
        table.Checks!.SelectAll();
        types.SelectionChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        tool.AddSelection(Count);
        tool.RunRows(4, "Extracting", "Done", (canceled, done) =>
        {
            if (canceled) return "Extraction canceled";
            long size = table.Checks!.CaptureCheckedRows().Sum(row => members[row].Stored);
            _ = WorkspaceWindows.Message("Extraction Complete", string.Create(CultureInfo.CurrentCulture, $"Successfully extracted {done:N0} files ({WorkspaceToolTable.Size(size)})")).ShowAsync(tool.Page.XamlRoot);
            return string.Empty;
        });
        tool.Page.Options.Children.Add(PanelSection.Untitled(PanelRow.Facts(("Content", "Misc"), ("Compressed", "Yes"))));
        AddDetails(tool, members, WorkspaceTool.Command("Browse in Assets"));
        return tool;

        void Filter()
        {
            string type = ((string)types.SelectedItem).Split(' ')[0], term = search.Text.Trim().Replace('\\', '/');
            bool every = types.SelectedIndex == 0;
            table.Binding.Projection.SetPredicate(row => (every || row.Id.EndsWith(type, StringComparison.OrdinalIgnoreCase)) &&
                                                         members[row].Folder.Contains(term, StringComparison.OrdinalIgnoreCase));
            Count();
        }

        void Count()
        {
            int count = table.Checks.SelectedCount;
            long size = table.Checks.CaptureCheckedRows().Sum(row => members[row].Stored);
            tool.Page.Status.Text = $"{table.Binding.Projection.Count:N0} of {members.Count:N0} shown · {count:N0} selected · {WorkspaceToolTable.Size(size)}";
            tool.RunText = $"Extract selected ({count:N0})";
        }
    }

    internal static async Task<WorkspaceTool> NeversoftAsync(string site, LocalizationController localization)
    {
        var archive = (await WorkspaceTool.ReadAsync(site, "nmt-tools", "archives.json")).GetProperty("archives").GetProperty("CD.WAD");
        Dictionary<ToolRow, Member> members = [];
        foreach (var entry in archive.GetProperty("entries").EnumerateArray())
        {
            string path = entry[0].GetString()!;
            int slash = path.LastIndexOf('/');
            var (folder, name) = (slash < 0 ? string.Empty : path[..slash], path[(slash + 1)..]);
            long size = entry[1].GetInt64();
            // The number keeps two entries of one name apart.
            members.Add(new ToolRow($"{members.Count:D4}/{path}", name, folder, size, string.Empty), new Member(name, folder, entry[2].GetInt64(), size, string.Empty));
        }

        var tool = new WorkspaceTool(localization, "Workspace.Archive", $"Extract all ({members.Count:N0})");
        tool.AddPath("Archive", "CD.WAD", "Open archive…");
        tool.Page.AddField("Detected", _ => "Detected", WorkspaceTool.Detected("WAD",
            $"Tony Hawk's Pro Skater 2 · 2000-9-19, PSX - Final · CD.HED · {members.Count:N0} files · {WorkspaceToolTable.Size(archive.GetProperty("size").GetInt64())}"));
        tool.AddPath("Output", @"…\" + Build);
        var search = new TextBox { PlaceholderText = "Search file names and folders", MinWidth = 0 };
        tool.Page.Bar.Add(search, stretches: true);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization,
            [new("File name"), new("Folder", 224) { Grows = true }, new("Size", 84, TableColumnKind.Bytes), new("Status", 92)], [.. members.Keys], checks: true));
        var (save, clear) = (WorkspaceTool.Command("Save checked"), WorkspaceTool.Command("Clear checks"));
        var table = tool.Table!;
        search.TextChanged += (_, _) =>
        {
            table.Binding.Projection.SetSearch(search.Text);
            Count();
        };
        clear.Click += (_, _) => table.Checks!.SelectNone();
        tool.AddSelection(Count);
        tool.RunRows(3, "Extracting", "OK", (canceled, done) => canceled ? "Extraction canceled" : $"Extracted {done:N0} files", all: true);
        tool.Page.Options.Children.Add(PanelSection.Untitled(PanelRow.Note($@"…\{Build}\CD\"), WorkspaceTool.Row(save, clear)));
        AddDetails(tool, members, WorkspaceTool.Command("Save file"),
            WorkspaceTool.Link("Open in Assets"));
        return tool;

        void Count()
        {
            int count = table.Checks!.SelectedCount;
            save.IsEnabled = clear.IsEnabled = count > 0;
            // This tool extracts the whole archive; the checks only serve Save checked.
            tool.CanRun = true;
            tool.Page.Status.Text = $"{table.Binding.Projection.Count:N0} of {members.Count:N0} shown · {count:N0} checked";
        }
    }

    internal static async Task<WorkspaceTool> UnpackerAsync(string site, LocalizationController localization)
    {
        var root = (await WorkspaceTool.ReadAsync(site, "models", "operation-samples.json")).GetProperty("roots")[0];
        ToolRow[] rows =
        [
            .. root.GetProperty("archives").EnumerateArray().Where(archive => !archive.TryGetProperty("parent", out _)).Select(archive => new ToolRow(
                archive.GetProperty("path").GetString()!, archive.GetProperty("path").GetString(), archive.GetProperty("type").GetString(),
                archive.TryGetProperty("done", out _) ? "Already done" : "Pending"))
        ];
        var tool = new WorkspaceTool(localization, "Workspace.Unpacker", "Unpack all", hasOptions: false);
        tool.AddPath("Root", root.GetProperty("folder").GetString()!);
        var search = new TextBox { PlaceholderText = "Find an archive by path or type", MinWidth = 0 };
        tool.Page.Bar.Add(search, stretches: true);
        tool.Show(await WorkspaceToolTable.CreateAsync(site, localization, [new("Archive"), new("Type", 202), new("Status", 351)], rows, order: "Archive"));
        search.TextChanged += (_, _) => tool.Table!.Binding.Projection.SetSearch(search.Text);
        Count();
        tool.Page.Status.Text = "Ready";
        tool.RunRows(2, "Unpacking", "Done", (canceled, done) =>
        {
            Count();
            return canceled ? "Unpacking canceled" : string.Create(CultureInfo.CurrentCulture, $"Unpacked {done:N0} archives");
        }, all: true);
        return tool;

        void Count()
        {
            int waiting = rows.Count(row => (string)row.Cells[2]! == "Pending");
            tool.Page.Bar.Count.Text = $"{rows.Length} archives · {waiting} to extract · {rows.Length - waiting} already done";
        }
    }

    // The open file's facts and its commands, in the panel's last group.
    private static void AddDetails(WorkspaceTool tool, Dictionary<ToolRow, Member> members, params FrameworkElement[] commands)
    {
        var section = new PanelSection("File details");
        tool.Page.Options.Children.Add(section);
        var binding = tool.Table!.Binding;
        binding.SelectionChanged += (_, row) => Show(row);
        var first = tool.Table.Rows.OrderBy(row => row.Id, StringComparer.OrdinalIgnoreCase).First();
        binding.SelectedItem = first;
        Show(first);

        void Show(ToolRow? row)
        {
            section.Items.Clear();
            if (row is null) return;
            var member = members[row];
            (string, string)[] facts = [("Folder", member.Folder.Length == 0 ? "Root" : member.Folder), ("Offset", $"0x{member.Offset:X}"), ("Stored", $"{member.Stored:N0} B")];
            section.Items.Add(new StackPanel
            {
                Children = { WorkspaceTool.Text(member.Name, strong: true), PanelRow.Facts(member.Output.Length > 0 ? [.. facts, ("Output", member.Output)] : facts) }
            });
            foreach (var command in commands) section.Items.Add(command);
        }
    }
}
