// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Dialogs;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>One tool's sample page: the shared page, its table, and a run that steps through rows and writes nothing.</summary>
internal sealed class WorkspaceTool : IAsyncDisposable
{
    private readonly Button _cancel = Command("Cancel");
    private readonly Button _run;
    private CancellationTokenSource? _running;

    /// <param name="localization">The window's display language.</param>
    /// <param name="key">The tool's entry in the rail.</param>
    /// <param name="run">The command that starts the tool.</param>
    /// <param name="hasOptions">Whether the page has a panel at the right.</param>
    internal WorkspaceTool(LocalizationController localization, string key, string run, bool hasOptions = true)
    {
        Key = key;
        Page = new ToolWorkspace(localization, key, hasOptions);
        _run = Command(run, main: true);
        _run.Click += async (_, _) =>
        {
            if (Asks is null) await RunAsync();
            else await Asks().ShowAsync(_run.XamlRoot);
        };
        _cancel.Click += (_, _) => _running?.Cancel();
        _cancel.Visibility = Visibility.Collapsed;
        Page.Actions.Children.Add(_cancel);
        Page.Actions.Children.Add(_run);
    }

    internal string Key { get; }
    internal ToolWorkspace Page { get; }
    internal WorkspaceToolTable? Table { get; private set; }

    /// <summary>Further tables on the page's other tabs, closed with it.</summary>
    internal List<WorkspaceToolTable> Others { get; } = [];

    /// <summary>The run command's text, which can hold a count.</summary>
    internal string RunText { set => _run.Content = value; }

    internal bool CanRun { set => _run.IsEnabled = value; }

    /// <summary>Creates the question that starts the run when it is answered, for a tool that asks first.</summary>
    internal Func<DialogFrame>? Asks { get; set; }

    /// <summary>Takes one step of a run and returns the footer's line and progress, or null when the run is done.</summary>
    internal Func<int, (string State, double Progress)?>? Step { get; set; }

    /// <summary>Writes the footer's line after a run; the argument tells whether it was canceled.</summary>
    internal Action<bool>? Finished { get; set; }

    internal async Task RunAsync()
    {
        if (Step is null || _running is not null) return;
        using var running = _running = new CancellationTokenSource();
        (_cancel.Visibility, _run.Visibility) = (Visibility.Visible, Visibility.Collapsed);
        for (int step = 0; !running.IsCancellationRequested && Step(step) is { } at; step++)
        {
            (Page.Status.Text, Page.Progress) = at;
            Table?.Binding.RefreshCells();
            await Task.Delay(120);
        }
        (_running, Page.Progress) = (null, null);
        (_cancel.Visibility, _run.Visibility) = (Visibility.Collapsed, Visibility.Visible);
        Finished?.Invoke(running.IsCancellationRequested);
        Table?.Binding.RefreshCells();
    }

    /// <summary>Steps through the checked rows, or every row, and writes each one's state into a cell.</summary>
    internal void RunRows(int cell, string working, string done, Func<bool, int, string> result, bool all = false)
    {
        IReadOnlyList<ToolRow> rows = [];
        int finished = 0;
        Step = step =>
        {
            if (step == 0) rows = all ? Table!.Rows : Table!.Checks!.CaptureCheckedRows();
            if (step > 0) rows[step - 1].Cells[cell] = done;
            finished = step;
            if (step >= rows.Count) return null;
            rows[step].Cells[cell] = working;
            return (string.Create(CultureInfo.CurrentCulture, $"{working} {rows[step].Cells[0]} ({step + 1:N0} of {rows.Count:N0})"), (double)step / rows.Count);
        };
        Finished = canceled =>
        {
            if (canceled && finished < rows.Count) rows[finished].Cells[cell] = string.Empty;
            Page.Status.Text = result(canceled, finished);
        };
    }

    /// <summary>A path the user picks; the sample keeps the one it shows.</summary>
    internal TextBox AddPath(string label, string path, string command = "Browse…")
    {
        var box = new TextBox { Text = path, IsReadOnly = true, MinWidth = 0 };
        Page.AddField(label, _ => label, box, Command(command));
        return box;
    }

    internal void Show(WorkspaceToolTable table)
    {
        Table = table;
        Page.Body = table.View;
    }

    /// <summary>Adds the commands that check and clear every row, and what follows each change.</summary>
    internal void AddSelection(Action changed)
    {
        var (all, none) = (Command("Select all"), Command("Select none"));
        Page.Bar.Add(all);
        Page.Bar.Add(none);
        all.Click += (_, _) => Table!.Checks!.SelectAll();
        none.Click += (_, _) => Table!.Checks!.SelectNone();
        Table!.Checks!.Changed += (_, _) => Update();
        Update();

        void Update()
        {
            int count = Table.Checks.SelectedCount;
            all.IsEnabled = count < Table.Rows.Count;
            none.IsEnabled = CanRun = count > 0;
            changed();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _running?.Cancel();
        Page.Dispose();
        if (Table is not null) await Table.DisposeAsync();
        foreach (var table in Others) await table.DisposeAsync();
    }

    internal static Button Command(string text, bool main = false)
    {
        var button = new Button { Content = text };
        if (main) button.Style = (Style)Application.Current.Resources["AccentButtonStyle"];
        return button;
    }

    internal static CheckBox Check(string text, bool on = false, string? hint = null) => PanelRow.Check(text, on, hint);

    internal static ComboBox Choice(params string[] items) =>
        new() { ItemsSource = items, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>A local picture of a scene that only an application draws, or null without it; the pictures stay beside the site and out of Git.</summary>
    internal static Image? Still(string site, string name)
    {
        string path = Path.GetFullPath(Path.Combine(site, "..", "native-pictures", name + ".png"));
        return File.Exists(path) ? new Image { Source = new BitmapImage(new Uri(path)), Stretch = Stretch.UniformToFill } : null;
    }

    internal static TextBlock Text(string text, bool strong = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true, VerticalAlignment = VerticalAlignment.Center,
        Style = (Style)Application.Current.Resources[strong ? "BodyStrongTextBlockStyle" : "BodyTextBlockStyle"]
    };

    /// <summary>Text to read, on lines of 21 pixels.</summary>
    internal static TextBlock Prose(string text)
    {
        var prose = Text(text);
        prose.LineHeight = 21;
        return prose;
    }

    /// <summary>A row of commands that takes another row when the pane is too narrow.</summary>
    internal static ResponsiveCommandPanel Row(params UIElement[] items)
    {
        var row = new ResponsiveCommandPanel { Gap = WorkspaceMetrics.Gap };
        foreach (var item in items) row.Children.Add(item);
        return row;
    }

    internal static HyperlinkButton Link(string text) => PanelRow.Jump(text, static () => { });

    internal static StackPanel Line(params UIElement[] items)
    {
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
        foreach (var item in items) line.Children.Add(item);
        return line;
    }

    /// <summary>A format or platform badge and the line of facts after it.</summary>
    internal static Grid Detected(string badge, string facts)
    {
        var mark = new Border
        {
            Style = (Style)Application.Current.Resources["WorkspaceBadgeStyle"],
            Child = new TextBlock { Text = badge, Style = (Style)Application.Current.Resources["ExploreMetadataStyle"] }
        };
        var line = PanelRow.Note(facts);
        (line.TextWrapping, line.TextTrimming, line.VerticalAlignment) = (TextWrapping.NoWrap, TextTrimming.CharacterEllipsis, VerticalAlignment.Center);
        Grid.SetColumn(line, 1);
        return new Grid
        {
            ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition() }, Children = { mark, line }
        };
    }

    internal static async Task<JsonElement> ReadAsync(string site, params string[] path)
    {
        await using var stream = File.OpenRead(Path.Combine([site, .. path]));
        using var json = await JsonDocument.ParseAsync(stream);
        return json.RootElement.Clone();
    }
}
