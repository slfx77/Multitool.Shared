// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Workflows;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery.Worlds;

internal sealed class AweReviewChapters
{
    private sealed record Reference(int Index, string Path, bool Start, string? World, string State);
    private sealed record Chapter(string Path, string Report, Reference[] Rows);
    private sealed record Failure(string Path, string Message);
    private sealed record Catalog(Chapter[] Chapters, Failure[] Failures);
    private sealed record Room(string Id, string Path);
    private readonly string _directory;
    private readonly WindowWorkflowServices _picker;
    private readonly Func<WorldViewerHost?> _world;
    private readonly ComboBox _indexes = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel _rows = new() { Spacing = 2 };
    private readonly StackPanel _failures = new();
    private readonly TextBlock _summary = new();
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _single = new() { Content = "Export chapter report" };
    private readonly Button _all = new() { Content = "Original scene and chapter samples (ZIP)" };
    private readonly Button _cancel = new() { Content = "Cancel export", IsEnabled = false };
    private readonly Flyout _flyout = new();
    private Catalog? _catalog;
    private CancellationTokenSource? _export;

    internal Button Button { get; } = new() { Content = "Chapter indexes", Visibility = Visibility.Collapsed };

    internal AweReviewChapters(string directory, WindowWorkflowServices picker, Func<WorldViewerHost?> world)
    {
        _directory = directory;
        _picker = picker;
        _world = world;
        AutomationProperties.SetAutomationId(Button, "Map.Chapters.Open");
        AutomationProperties.SetAutomationId(_indexes, "Map.Chapters.Index");
        AutomationProperties.SetName(_indexes, "Chapter index");
        AutomationProperties.SetAutomationId(_summary, "Map.Chapters.Summary");
        _indexes.SelectionChanged += (_, _) => RefreshRows();
        _single.Click += async (_, _) => await SaveAsync(false);
        _all.Click += async (_, _) => await SaveAsync(true);
        _cancel.Click += (_, _) => _export?.Cancel();
        var body = new StackPanel { MaxWidth = 460, MinWidth = 295, Spacing = 8 };
        body.Children.Add(new TextBlock { Text = "Chapter indexes", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        body.Children.Add(_indexes);
        body.Children.Add(_summary);
        body.Children.Add(new ScrollViewer { MaxHeight = 330, Content = _rows });
        body.Children.Add(_failures);
        var export = new StackPanel { Spacing = 4 };
        foreach (var control in new FrameworkElement[] { _single, _all, _cancel, _status }) export.Children.Add(control);
        body.Children.Add(new Expander { Header = "Export", Content = export, HorizontalAlignment = HorizontalAlignment.Stretch });
        _flyout.Content = body;
        Button.Click += (_, _) =>
        {
            if (_catalog is null)
            {
                _catalog = Read<Catalog>("chapters.json");
                _indexes.ItemsSource = _catalog.Chapters.Select(c => c.Path).ToArray();
                _indexes.SelectedIndex = 0;
                foreach (var error in _catalog.Failures)
                    _failures.Children.Add(new TextBlock { Text = error.Path + " · " + error.Message, TextWrapping = TextWrapping.Wrap });
            }
            RefreshRows();
            _flyout.ShowAt(Button);
        };
    }

    internal void SetActive(bool active)
    {
        Button.Visibility = active && File.Exists(Path.Combine(_directory, "chapters.json")) ? Visibility.Visible : Visibility.Collapsed;
        if (Button.Visibility == Visibility.Collapsed) { _flyout.Hide(); _export?.Cancel(); }
    }

    private T Read<T>(string filename)
    {
        using var stream = File.OpenRead(Path.Combine(_directory, filename));
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web) ?? throw new InvalidDataException(filename);
    }

    private void RefreshRows()
    {
        if (_catalog is null || _indexes.SelectedIndex < 0) return;
        var chapter = _catalog.Chapters[_indexes.SelectedIndex];
        _rows.Children.Clear();
        _status.Text = "";
        var starts = chapter.Rows.Count(r => r.Start);
        _summary.Text = $"{chapter.Rows.Length} entries · {starts} start {(starts == 1 ? "scene" : "scenes")} · {chapter.Rows.Count(r => r.World is not null)} linked";
        foreach (var row in chapter.Rows)
        {
            var text = $"{row.Index}   {row.Path}" + (row.Start ? "   ·   Start" : "");
            if (row.World is not { } id)
            {
                _rows.Children.Add(new TextBlock { Text = text + "   ·   " + row.State, TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(9, 6, 9, 6), Opacity = .75 });
                continue;
            }
            var open = new Button { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
            AutomationProperties.SetAutomationId(open, "Map.Chapters.Scene." + id);
            AutomationProperties.SetName(open, text);
            open.Click += async (_, _) =>
            {
                if (_world() is not { } host) return;
                try
                {
                    if (await host.SelectEntryAsync(id)) _flyout.Hide();
                    else _status.Text = "The scene could not be opened.";
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { _status.Text = error.Message; }
            };
            _rows.Children.Add(open);
        }
    }

    private async Task SaveAsync(bool all)
    {
        if (_export is not null || _catalog is null || _indexes.SelectedIndex < 0) return;
        var chapter = _catalog.Chapters[_indexes.SelectedIndex];
        using var job = _export = new CancellationTokenSource();
        var token = job.Token;
        _single.IsEnabled = _all.IsEnabled = _indexes.IsEnabled = false;
        _cancel.IsEnabled = true;
        string? temporary = null;
        try
        {
            var filename = all ? "Lights Camera Pants scenes and chapters.zip" : Path.GetFileName(chapter.Path) + ".txt";
            var path = await _picker.PickSaveFileAsync(filename, all ? "ZIP archive" : "Chapter report", [all ? ".zip" : ".txt"], token);
            if (path is null) return;
            temporary = Path.Combine(Path.GetDirectoryName(path)!, Path.GetRandomFileName());
            var files = all
                ? _catalog.Chapters.Select(c => (Source: c.Report, Name: c.Path + ".txt")).Concat(Read<Room[]>("catalog.json")
                    .Select(r => (Source: r.Id + "/room.png", Name: Path.ChangeExtension(r.Path, ".png")))).ToArray()
                : [(Source: chapter.Report, Name: filename)];
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 65536, useAsync: true))
            {
                using var archive = all ? new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true) : null;
                foreach (var (source, name) in files)
                {
                    token.ThrowIfCancellationRequested();
                    using var part = archive?.CreateEntry(name.Replace('\\','/'), CompressionLevel.NoCompression).Open();
                    await using var input = File.OpenRead(Path.Combine(_directory, source));
                    await input.CopyToAsync(part ?? output, token);
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
            temporary = null;
            _status.Text = all ? $"{files.Length} files exported." : "Chapter report exported.";
        }
        catch (OperationCanceledException) { _status.Text = "Export canceled."; }
        catch (Exception error) { _status.Text = error.Message; }
        finally
        {
            if (temporary is not null) File.Delete(temporary);
            _export = null;
            _single.IsEnabled = _all.IsEnabled = _indexes.IsEnabled = true;
            _cancel.IsEnabled = false;
        }
    }
}
