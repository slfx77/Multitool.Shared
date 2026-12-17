// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>The Hash Reviewer on the shared tool page: one hash at a time with its candidate names and its texture.</summary>
internal sealed class WorkspaceHashes : IAsyncDisposable
{
    private readonly StackPanel _facts = new() { Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, 0) };
    private readonly LocalizationController _localization;
    private readonly TextBox _name = new() { PlaceholderText = "Type a name…", MinWidth = 0, FontFamily = new FontFamily("Cascadia Mono, Consolas") };
    private readonly ToolWorkspace _page;
    private readonly Button _pending = WorkspaceTool.Command(string.Empty);
    private readonly Button _previous = WorkspaceTool.Command("Previous hash"), _skip = WorkspaceTool.Command("Skip"), _next = WorkspaceTool.Command("Next hash");
    private readonly IReadOnlyList<Entry> _all;
    private readonly List<(string Key, string? Name)> _answers = [];
    private readonly Button _export = WorkspaceTool.Command("Export dictionary…");
    private IReadOnlyList<Entry> _queue = [];
    private readonly TextBox _search = new() { PlaceholderText = "Search candidate names", MinWidth = 0, Width = 260, HorizontalAlignment = HorizontalAlignment.Right };
    private readonly ProgressBar _reviewed = new() { Width = 110, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _shown = PanelRow.Note(string.Empty);
    private readonly string _site;
    private readonly ContentPresenter _table = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private readonly TextBlock _title = WorkspacePane.Title(string.Empty);
    private int _at;
    private WorkspaceToolTable? _names;

    private WorkspaceHashes(string site, LocalizationController localization, IReadOnlyList<Entry> all)
    {
        (_site, _localization, _all) = (site, localization, all);
        _page = new ToolWorkspace(localization, "Workspace.Hashes", panelName: _ => "Texture");
        _page.AddField("Builds", _ => "Builds", Path("Builds/Tony Hawk's Pro Skater 2 (2000-9-19, PSX - Final)"), WorkspaceTool.Command("Browse…"));
        _page.AddField("Candidates", _ => "Candidates", Path("qbkey_pipeline/thps2-full/review_candidates.json"), WorkspaceTool.Command("Browse…"));
        var (reviewed, save, load) = (WorkspaceTool.Command("Reviewed"), WorkspaceTool.Command("Save session"), WorkspaceTool.Command("Load session"));
        WorkspaceWindows.Opens(reviewed, Reviewed);
        WorkspaceWindows.Opens(load, Restore);
        WorkspaceWindows.Opens(_export, Dictionary);
        WorkspaceWindows.Opens(_pending, PendingAsync);
        save.Click += (_, _) => _page.Status.Text = "Saved review_session.json";
        foreach (var command in new[] { reviewed, save, load, _export }) _page.Bar.Add(command);
        _reviewed.Maximum = _all.Count;
        _page.Bar.Add(_reviewed);

        _previous.Click += async (_, _) => await MoveAsync(-1);
        _next.Click += async (_, _) => await MoveAsync(1);
        _skip.Click += async (_, _) => await DecideAsync(null);
        foreach (var command in new[] { _previous, _skip, _next }) _page.Actions.Children.Add(command);

        var (title, accept) = (WorkspacePane.Title("Hash"), WorkspaceTool.Command("Accept"));
        accept.IsEnabled = false;
        accept.Click += async (_, _) => await DecideAsync(_name.Text);
        _name.TextChanged += (_, _) => accept.IsEnabled = _name.Text.Length > 0;
        _search.TextChanged += (_, _) =>
        {
            _names?.Binding.Projection.SetSearch(_search.Text);
            Count();
        };
        AutomationProperties.SetName(_search, _search.PlaceholderText);
        _shown.VerticalAlignment = VerticalAlignment.Center;
        var pager = WorkspaceTool.Line(new Button { Content = "Previous 10", IsEnabled = false }, new Button { Content = "Next 10", IsEnabled = false });
        pager.Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap);
        pager.Children.Add(_shown);
        var label = new TextBlock { Text = "Name", VerticalAlignment = VerticalAlignment.Center }.Paint(TextBlock.ForegroundProperty, "ExploreMutedBrush");
        AutomationProperties.SetName(_name, label.Text);
        // The facts' label column, so the box starts where the values above it do.
        var entry = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(120) }, new ColumnDefinition { MaxWidth = 420 }, new ColumnDefinition { Width = GridLength.Auto } },
            Children = { label, _name, accept }
        };
        Grid.SetColumn(_name, 1);
        Grid.SetColumn(accept, 2);
        accept.Margin = new Thickness(WorkspaceMetrics.Gap, 0, 0, 0);
        var body = new StackPanel();
        foreach (UIElement part in new UIElement[]
                 {
                     Head(title, _pending), _facts, Head(_title, _search), _table, pager,
                     new Border { Child = entry, Padding = new Thickness(WorkspaceMetrics.Inset, WorkspaceMetrics.Gap, WorkspaceMetrics.Inset, WorkspaceMetrics.Gap), Style = (Style)Application.Current.Resources["WorkspaceRuleAboveStyle"] }
                 }) body.Children.Add(part);
        _page.Body = new ScrollViewer { Content = body };
        _page.Options.Children.Add(PanelSection.Untitled(new ZoomBar(localization, "Workspace.Hashes.Zoom") { Zoom = double.NaN, IsEnabled = false },
            new Border { Height = 180, BorderThickness = new Thickness(1) }.Paint(Border.BackgroundProperty, "ExploreSceneBrush").Paint(Border.BorderBrushProperty, "ExploreDividerBrush"),
            PanelRow.Note("Mesh only")));
    }

    private sealed record Entry(string Key, string Type, string[] Files, ToolRow[] Names);

    /// <summary>Fills the page with the concept's own candidates file, in the application's order.</summary>
    internal static async Task<(WorkspaceHashes Owner, UIElement Page)> CreateAsync(string site, LocalizationController localization)
    {
        var owner = new WorkspaceHashes(site, localization, await ReadAsync(site));
        await owner.MoveAsync(0);
        owner._page.Status.Text = $"{owner._all.Count} hashes loaded";
        return (owner, owner._page);
    }

    /// <summary>One of the page's windows on its own, with a few decisions to show.</summary>
    internal static async Task<DialogFrame> WindowAsync(string site, LocalizationController localization, string name)
    {
        var owner = new WorkspaceHashes(site, localization, await ReadAsync(site));
        if (name is "reviewed" or "dictionary") owner._answers.AddRange([(owner._all[0].Key, "rlogofv0"), (owner._all[1].Key, null), (owner._all[2].Key, owner._all[2].Names[0].Id)]);
        await owner.MoveAsync(0);
        return name switch { "reviewed" => owner.Reviewed(), "restore" => owner.Restore(), "dictionary" => owner.Dictionary(), _ => await owner.PendingAsync() };
    }

    // The application's order: textures first, then by the best candidate's score.
    private static async Task<IReadOnlyList<Entry>> ReadAsync(string site)
    {
        var data = await WorkspaceTool.ReadAsync(site, "nmt-tools", "hashes.json");
        return [.. data.GetProperty("entries").EnumerateArray().Select(entry => new Entry(entry[0].GetString()!, entry[1].GetString()!,
                [.. entry[2].EnumerateArray().Select(file => file.GetString()!)],
                [.. entry[3].EnumerateArray().Select(name => new ToolRow(name[0].GetString()!, name[0].GetString(), name[1].GetInt64(), (long)name[0].GetString()!.Length))]))
            .OrderByDescending(entry => entry.Type is "texture" or "both").ThenByDescending(entry => entry.Names.Length > 0 ? (long)entry.Names[0].Cells[1]! : -999)
            .ThenByDescending(entry => entry.Names.Length)];
    }

    public async ValueTask DisposeAsync()
    {
        _page.Dispose();
        if (_names is not null) await _names.DisposeAsync();
    }

    private async Task DecideAsync(string? name)
    {
        if (name is { Length: 0 }) return;
        string key = _queue[_at].Key;
        _answers.Add((key, name));
        await MoveAsync(0);
        _page.Status.Text = name is null ? $"{key} skipped" : $"{name} confirmed for {key}";
    }

    private async Task MoveAsync(int step)
    {
        _queue = [.. _all.Where(entry => _answers.All(answer => answer.Key != entry.Key))];
        _at = Math.Clamp(_at + step, 0, Math.Max(0, _queue.Count - 1));
        var entry = _queue.Count > 0 ? _queue[_at] : null;
        _previous.IsEnabled = _at > 0;
        _next.IsEnabled = _at + 1 < _queue.Count;
        _skip.IsEnabled = _pending.IsEnabled = _name.IsEnabled = _search.IsEnabled = entry is not null;
        _pending.Content = entry is null ? "None pending" : $"{_at + 1} of {_queue.Count} pending";
        _reviewed.Value = _answers.Count;
        int confirmed = _answers.Count(answer => answer.Name is not null);
        _export.IsEnabled = confirmed > 0;
        _page.Bar.Count.Text = $"{confirmed} confirmed · {_answers.Count} of {_all.Count} reviewed";
        (_name.Text, _search.Text) = (string.Empty, string.Empty);
        _facts.Children.Clear();
        if (entry is null) _facts.Children.Add(WorkspaceTool.Text("No hashes left to review", strong: true));
        else _facts.Children.Add(PanelRow.Facts(("Hash", entry.Key), ("Type", TypeName(entry.Type)), ("Files", string.Join('\n', entry.Files))));
        var old = _names;
        _names = await WorkspaceToolTable.CreateAsync(_site, _localization,
            [new("Candidate") { Monospace = true }, new("Score", 96, TableColumnKind.Number), new("Length", 96, TableColumnKind.Number)], entry?.Names ?? []);
        _names.Binding.SelectionChanged += (_, row) => _name.Text = row?.Id ?? _name.Text;
        _names.Binding.ItemActivated += async (_, row) => await DecideAsync(row.Id);
        _table.Content = _names.View;
        _names.View.Height = 34 + (entry?.Names.Length ?? 0) * 33;
        if (old is not null) await old.DisposeAsync();
        Count();
    }

    private static string TypeName(string type) => type switch { "mesh" => "Mesh", "texture" => "Texture", "both" => "Mesh and texture", _ => "Unknown" };

    private static DialogFrame Window(string title) => new(560) { Caption = "Hash Reviewer", Title = title };

    /// <summary>The hashes still to review, with a search and a choice of types.</summary>
    private async Task<DialogFrame> PendingAsync()
    {
        var frame = new DialogFrame(560, 600) { Caption = "Hash Reviewer", Title = "Pending hashes" };
        string[] kinds = [.. _queue.Select(entry => TypeName(entry.Type)).Distinct()];
        var search = new TextBox { PlaceholderText = "Search hashes, files or names", MinWidth = 0 };
        var type = WorkspaceTool.Choice(["All types", .. kinds]).Named("Filter by type");
        AutomationProperties.SetName(search, search.PlaceholderText);
        var entries = _queue.ToDictionary(entry => entry.Key);
        ToolRow[] rows = [.. _queue.Select(entry => new ToolRow(entry.Key, entry.Key, TypeName(entry.Type), string.Join(", ", entry.Files), (long)entry.Names.Length))];
        var table = await WorkspaceToolTable.CreateAsync(_site, _localization,
            [new("Hash", 112) { Monospace = true }, new("Type", 124), new("Files") { Least = 120 }, new("Candidates", 92, TableColumnKind.Number)], rows);
        table.Binding.SelectedItem = rows[_at];
        WorkspaceWindows.Fill(frame, WorkspaceWindows.Beside(search, type), table.View);
        var go = frame.AddCommand("Go to hash", primary: true);
        go.Click += async (_, _) => await GoAsync();
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        table.Binding.SelectionChanged += (_, row) => go.IsEnabled = row is not null;
        table.Binding.ItemActivated += async (_, _) => await GoAsync();
        search.TextChanged += (_, _) => Filter();
        type.SelectionChanged += (_, _) => Filter();
        frame.Unloaded += async (_, _) => await table.DisposeAsync();
        Filter();
        return frame;

        void Filter()
        {
            string words = search.Text.Trim(), kind = (string)type.SelectedItem;
            bool every = type.SelectedIndex == 0;
            table.Binding.Projection.SetPredicate(row => (every || (string)row.Cells[1]! == kind) &&
                (Holds(row.Id) || Holds((string)row.Cells[2]!) || entries[row.Id].Names.Any(name => Holds(name.Id))));
            int count = table.Binding.Projection.Count;
            frame.Status.Text = count == 0 ? "No matches" : count == rows.Length ? $"{count} hashes" : $"{count} of {rows.Length} hashes";

            bool Holds(string text) => text.Contains(words, StringComparison.OrdinalIgnoreCase);
        }

        async Task GoAsync()
        {
            if (table.Binding.SelectedItem is not { } row) return;
            frame.Close();
            await MoveAsync(Array.FindIndex(rows, held => held.Id == row.Id) - _at);
        }
    }

    /// <summary>The decisions so far. Each can be taken back.</summary>
    private DialogFrame Reviewed()
    {
        var frame = Window("Reviewed");
        var list = new StackPanel();
        foreach (var (key, name) in _answers)
        {
            var reopen = WorkspaceTool.Command("Reopen");
            AutomationProperties.SetName(reopen, $"Reopen {key}");
            reopen.Click += async (_, _) =>
            {
                frame.Close();
                _answers.RemoveAll(answer => answer.Key == key);
                await MoveAsync(_all.Where(entry => _answers.All(answer => answer.Key != entry.Key)).ToList().FindIndex(entry => entry.Key == key) - _at);
            };
            list.Children.Add(new Border { Child = WorkspaceWindows.Beside(WorkspaceTool.Text($"{key} · {name ?? "Skipped"}"), reopen), Padding = new Thickness(0, 6, 0, 6), BorderThickness = new Thickness(0, 0, 0, 1) }
                .Paint(Border.BorderBrushProperty, "ExploreDividerBrush"));
        }
        frame.Show(_answers.Count == 0 ? PanelRow.Note("No decisions yet.") : list);
        frame.Status.Text = _answers.Count == 1 ? "1 decision" : $"{_answers.Count} decisions";
        var (save, reset) = (frame.AddCommand("Save CSV"), frame.AddCommand("Reset decisions"));
        save.IsEnabled = reset.IsEnabled = _answers.Count > 0;
        save.Click += (_, _) => frame.Status.Text = "Saved decisions.csv";
        reset.Click += async (_, _) =>
        {
            if ((string)reset.Content == "Reset decisions")
            {
                reset.Content = "Confirm reset";
                return;
            }
            frame.Close();
            _answers.Clear();
            await MoveAsync(-_at);
        };
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        return frame;
    }

    /// <summary>What a saved session will change, before it replaces the decisions.</summary>
    private DialogFrame Restore()
    {
        (string Key, string? Name)[] saved = [.. _all.Take(3).Select(entry => (entry.Key, (string?)null))];
        string resume = _all[4].Key;
        var changed = _answers.Select(answer => answer.Key).Union(saved.Select(answer => answer.Key)).Select(key => (Key: key, Now: State(_answers, key), Then: State(saved, key))).Where(row => row.Now != row.Then).ToList();
        var frame = Window("Restore review session");
        var totals = new MetricStrip(_localization, "Workspace.Hashes.Restore");
        foreach (var (name, count) in new[] { ("Confirmed", 0), ("Skipped", saved.Length), ("Pending", _all.Count - saved.Length) })
        {
            totals.Add(name, _ => name);
            totals.Show(name, $"{count:N0}");
        }
        var table = new PanelTable(new PanelTableColumn("Hash", 160) { Monospace = true }, new PanelTableColumn("Current"), new PanelTableColumn("Restored"));
        table.Show(changed.Select(row => (IReadOnlyList<string>)[row.Key, row.Now, row.Then]));
        frame.Show(PanelRow.Note("review_session.json · qbkey_pipeline/thps2-full/review_candidates.json"), totals,
            WorkspaceTool.Text(changed.Count == 1 ? "1 changed decision" : $"{changed.Count} changed decisions", strong: true), changed.Count == 0 ? PanelRow.Note("No changes") : table);
        frame.Status.Text = $"Resume at {resume}";
        frame.AddCommand("Restore", primary: true).Click += async (_, _) =>
        {
            frame.Close();
            _answers.Clear();
            _answers.AddRange(saved);
            await MoveAsync(1 - _at);
            _page.Status.Text = $"{saved.Length} decisions restored";
        };
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        return frame;

        static string State(IEnumerable<(string Key, string? Name)> answers, string key) =>
            answers.Where(answer => answer.Key == key).Select(answer => answer.Name ?? "Skipped").FirstOrDefault("Pending");
    }

    /// <summary>The confirmed names as lines for the application's own dictionary.</summary>
    private DialogFrame Dictionary()
    {
        string[] lines = [.. _answers.Where(answer => answer.Name is not null).OrderBy(answer => answer.Name, StringComparer.Ordinal).Select(answer => $"        [{answer.Key}] = \"{answer.Name}\",")];
        var frame = Window("Export dictionary");
        var code = new TextBox
        {
            // A box that takes one line would cut the text at its first break, so this comes before the text.
            AcceptsReturn = true, Text = string.Join("\r\n", ["// Paste into QbKey.cs KnownNames dictionary:", .. lines]), IsReadOnly = true, Height = 260, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13
        };
        AutomationProperties.SetName(code, "Dictionary");
        frame.Show(code);
        string count = lines.Length == 1 ? "1 name" : $"{lines.Length} names";
        frame.Status.Text = count;
        frame.AddCommand("Copy").Click += (_, _) => frame.Status.Text = $"{count} copied";
        frame.AddCommand("Save text").Click += (_, _) => frame.Status.Text = "Saved dictionary.txt";
        frame.AddCommand("Close").Click += (_, _) => frame.Close();
        return frame;
    }

    private void Count()
    {
        int all = _names?.Rows.Count ?? 0, shown = _names?.Binding.Projection.Count ?? all;
        _shown.Text = shown == 0 ? "No matches" : $"1 – {shown} of {all}";
        _title.Text = shown == all ? $"Candidates · {all}" : $"Candidates · {shown} of {all}";
    }

    private static Grid Head(TextBlock title, FrameworkElement end)
    {
        title.Margin = new Thickness(0);
        end.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(end, 1);
        return new Grid
        {
            Style = (Style)Application.Current.Resources["WorkspaceBarStyle"], Padding = new Thickness(WorkspaceMetrics.Inset, 0, WorkspaceMetrics.Inset, 0),
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } }, Children = { title, end }
        };
    }

    private static TextBox Path(string path) => new() { Text = path, IsReadOnly = true, MinWidth = 0 };
}
