// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The small windows a tool opens over its page: a question, a list to pick from or what a run left over.</summary>
internal static class WorkspaceWindows
{
    /// <summary>Creates the window the address names, or null for other addresses.</summary>
    internal static async Task<DialogFrame?> CreateAsync(string site, LocalizationController localization, string route) => route.Split('/') switch
    {
        ["#window", "nv", "animations"] => await AnimationsAsync(site, localization, static _ => { }),
        ["#window", "nv", "unconverted"] => Unconverted(),
        ["#window", "nv", "dumps"] => DumpOrder(localization, ["FalloutNV.esm", "GunRunnersArsenal.esm", "MercenaryPack.esm"], static _ => { }),
        ["#window", "nv", "extracted"] => Message("Extraction Complete", "Successfully extracted 1,142 files (2.6 MB)"),
        ["#window", "jimmy", "setup"] => Setup("Games/Jimmy Neutron", [("Neutron.exe", "Patched"), ("NeutronSW.exe", "Patched"), ("Play Jimmy Neutron.bat", "Written"),
            ("DDrawCompat.ini", "Written"), ("controls.ini", "Written")], static () => { }),
        ["#window", "ot", "bank"] => SoundBank("Windows default", static _ => { }),
        ["#window", "t2", "conversion"] => Conversion([SampleNames.Get("conversion.0"), SampleNames.Get("conversion.1")]),
        ["#window", "t2", var name] when name is "pending" or "reviewed" or "restore" or "dictionary" => await WorkspaceHashes.WindowAsync(site, localization, name),
        _ => null
    };

    /// <summary>Opens a window from a button. A second press does nothing while the first window loads or is open.</summary>
    internal static void Opens(Button button, Func<Task<DialogFrame>> create)
    {
        bool open = false;
        button.Click += async (_, _) =>
        {
            if (open) return;
            open = true;
            try
            {
                await (await create()).ShowAsync(button.XamlRoot);
            }
            finally
            {
                open = false;
            }
        };
    }

    /// <inheritdoc cref="Opens(Button, Func{Task{DialogFrame}})" />
    internal static void Opens(Button button, Func<DialogFrame> create) => Opens(button, () => Task.FromResult(create()));

    /// <summary>Says how a run ended.</summary>
    internal static DialogFrame Message(string title, params string[] lines)
    {
        var frame = new DialogFrame(480) { Title = title };
        frame.Show([.. lines.Select(line => WorkspaceTool.Text(line))]);
        frame.AddCommand("OK", primary: true).Click += (_, _) => frame.Close();
        return frame;
    }

    /// <summary>The sound bank that plays MIDI files.</summary>
    internal static DialogFrame SoundBank(string current, Action<string> apply)
    {
        string[] banks = ["Windows default", "SC-55.sf2"];
        var frame = new DialogFrame(480) { Title = "MIDI sound bank" };
        var list = WorkspaceTool.Choice(banks).Named("SoundFont (.sf2) or DLS bank");
        list.SelectedIndex = Math.Max(0, Array.IndexOf(banks, current));
        frame.Show(Beside(list, WorkspaceTool.Command("Browse…")));
        frame.AddCommand("Apply", primary: true).Click += (_, _) =>
        {
            apply((string)list.SelectedItem);
            frame.Close();
        };
        frame.AddCommand("Windows default").Click += (_, _) => list.SelectedIndex = 0;
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        return frame;
    }

    /// <summary>What a setup will change, before it starts.</summary>
    internal static DialogFrame Setup(string folder, IReadOnlyList<(string File, string Action)> files, Action run)
    {
        var frame = new DialogFrame(480) { Title = "Apply setup?" };
        var list = new StackPanel { Spacing = 4 };
        foreach (var (file, action) in files)
        {
            list.Children.Add(PanelRow.Amount(file, PanelRow.Note(action)));
        }
        frame.Show(PanelRow.Note($"{files.Count} files in {folder} will change. Each replaced file is kept beside it as .orig."), list);
        frame.AddCommand("Apply setup", primary: true).Click += (_, _) =>
        {
            frame.Close();
            run();
        };
        frame.AddCommand("Cancel").Click += (_, _) => frame.Close();
        return frame;
    }

    /// <summary>The textures a repack could not convert.</summary>
    internal static DialogFrame Unconverted()
    {
        string[][] files = [[SampleNames.Get("unconverted.0"), "Fallout - Textures.bsa"], [SampleNames.Get("unconverted.1"), "Fallout - Textures.bsa"]];
        var frame = new DialogFrame(640) { Title = "Unconverted files" };
        var table = new PanelTable(new PanelTableColumn("File"), new PanelTableColumn("Archive", 190));
        table.Show(files);
        frame.Show(table);
        frame.Status.Text = $"{files.Length} files";
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        return frame;
    }

    /// <summary>What each converted file became.</summary>
    internal static DialogFrame Conversion(IReadOnlyList<string> files)
    {
        var frame = new DialogFrame(480) { Title = "Conversion diagnostics" };
        var page = WorkspaceTool.Choice([.. files.Select((file, i) => $"{i + 1} · {file}")]).Named("Diagnostics page");
        var facts = new ContentPresenter { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        page.SelectionChanged += (_, _) => Show();
        frame.Show(page, facts);
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        Show();
        return frame;

        void Show() => facts.Content = PanelRow.Facts(("Input", files[page.SelectedIndex]), ("Files", Path.ChangeExtension(files[page.SelectedIndex], ".png")));
    }

    /// <summary>The supplementary files of a batch of memory dumps, in their order.</summary>
    internal static DialogFrame DumpOrder(LocalizationController localization, IReadOnlyList<string> names, Action<IReadOnlyList<string>> apply)
    {
        var frame = new DialogFrame(540, 452) { Caption = "Batch Dump Analysis", Title = "Load order" };
        var count = WorkspacePane.Title(string.Empty);
        count.Margin = default;
        var files = new OrderedList(localization, _ => "Supplementary files", _ => "No supplementary files", "DumpOrder.Files") { ShowsChecks = true };
        var body = new Grid { Padding = new Thickness(22, 16, 22, 16), RowSpacing = 10, RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition() } };
        var head = Beside(count, WorkspaceTool.Command("Add files…"));
        Grid.SetRow(files, 1);
        body.Children.Add(head);
        body.Children.Add(files);
        frame.Body.Children.Add(body);
        frame.AddCommand("Apply", primary: true).Click += (_, _) =>
        {
            apply(files.Names);
            frame.Close();
        };
        frame.AddCommand("Clear all").Click += (_, _) =>
        {
            files.SetNames([]);
            Refresh();
        };
        frame.AddCommand("Cancel").Click += (_, _) => frame.Close();
        files.Changed += (_, _) => Refresh();
        files.SetNames(names);
        Refresh();
        return frame;

        void Refresh()
        {
            count.Text = $"Supplementary files · {files.Names.Count}";
            frame.Status.Text = $"{files.CheckedNames.Count} of {files.Names.Count} files checked";
        }
    }

    /// <summary>Every animation of a model family, with a search and a field for other paths.</summary>
    internal static async Task<DialogFrame> AnimationsAsync(string site, LocalizationController localization, Action<string> pick)
    {
        const string family = @"meshes\characters\_male\";
        ToolRow[] rows = [.. (await WorkspaceTool.ReadAsync(site, "actors", "kf-index.json")).EnumerateArray().Select(path => path.GetString()!)
            .Select(path => new ToolRow(path, path.StartsWith(family, StringComparison.OrdinalIgnoreCase) ? path[family.Length..] : path))];
        var frame = new DialogFrame(720, 678) { Title = "Browse animations" };
        var search = new TextBox { PlaceholderText = "Search animations", MinWidth = 0 };
        var source = WorkspaceTool.Choice($@"Model family (characters\_male, {rows.Length.ToString("N0", CultureInfo.CurrentCulture)} clips)", "KF file…", "Havok (Skyrim and later)").Named("Animation source");
        AutomationProperties.SetName(search, search.PlaceholderText);
        var table = await WorkspaceToolTable.CreateAsync(site, localization, [new("Animation") { Monospace = true }], rows);
        table.Binding.ShowsHeader = false;
        var typed = new TextBox { AcceptsReturn = true, Height = 56, PlaceholderText = @"meshes\characters\_male\idleanims\…kf" };
        var paths = new PanelSection("Enter paths", folds: true, open: false, typed, PanelRow.Note("One archive path per line"));
        var list = new Border { Child = table.View, BorderThickness = new Thickness(1) }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush");
        Fill(frame, Beside(search, source), list, paths);
        var select = frame.AddCommand("Select", primary: true);
        select.IsEnabled = false;
        select.Click += (_, _) => Pick();
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        table.Binding.SelectionChanged += (_, row) => select.IsEnabled = row is not null;
        table.Binding.ItemActivated += (_, _) => Pick();
        search.TextChanged += (_, _) => Filter();
        source.SelectionChanged += (_, _) => Filter();
        frame.Unloaded += async (_, _) => await table.DisposeAsync();
        Filter();
        return frame;

        void Filter()
        {
            string words = search.Text.Trim();
            bool listed = source.SelectedIndex == 0;
            table.Binding.Projection.SetPredicate(row => listed && row.Id.Contains(words, StringComparison.OrdinalIgnoreCase));
            int count = table.Binding.Projection.Count;
            frame.Status.Text = count == 0 ? "No animations found" : string.Create(CultureInfo.CurrentCulture, $"{count:N0} clips");
        }

        void Pick()
        {
            if (table.Binding.SelectedItem is { } row) pick((string)row.Cells[0]!);
            frame.Close();
        }
    }

    /// <summary>A line whose first part takes the room the second leaves.</summary>
    internal static Grid Beside(FrameworkElement main, FrameworkElement command)
    {
        Grid.SetColumn(command, 1);
        main.VerticalAlignment = VerticalAlignment.Center;
        return new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, ColumnSpacing = WorkspaceMetrics.Gap, Children = { main, command } };
    }

    /// <summary>A head, a list that takes the window's room and what stands below it.</summary>
    internal static void Fill(DialogFrame frame, FrameworkElement head, FrameworkElement list, FrameworkElement? below = null)
    {
        var body = new Grid
        {
            Padding = new Thickness(22, 14, 22, below is null ? 14 : 0), RowSpacing = 10,
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } }
        };
        Grid.SetRow(list, 1);
        body.Children.Add(head);
        body.Children.Add(list);
        if (below is not null)
        {
            // The section has its own side space, so its title starts where the list does.
            below.Margin = new Thickness(-WorkspaceMetrics.Inset, 0, -WorkspaceMetrics.Inset, 0);
            Grid.SetRow(below, 2);
            body.Children.Add(below);
        }
        frame.Body.Children.Add(body);
    }
}
