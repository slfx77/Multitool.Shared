// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.Core.Presentation.Reports;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Operations;
using Slfx77.Multitool.WinUI.Reports;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record FolderReportOutput(string Path, long Size, string OutputName);
    private sealed record FolderReport(string Key, string Name, string Kind, string Path, long Size,
        string OutputName, FolderReportOutput? Json);
    private sealed record FolderCounts(string Title, ArchiveCount[] Rows, bool Spanning);
    private sealed record FolderData(ArchiveFact[] Facts, FolderCounts[] Groups, FolderReport[] Reports);
    private sealed record FolderCatalog(Dictionary<string, FolderData> Sources);
    private sealed record DialogueScope(string Id, bool HasDialogue, string? Model);
    private sealed record DialogueScopes(DialogueScope[] Sources);

    private sealed partial class AweScriptsPane
    {
        private readonly DataTabHost _folderTabs = new();
        private OverviewSample _folderOverview = null!;
        private FolderCatalog? _folderCatalog;
        private DialogueScopes? _dialogueScopes;
        private AweFolderReportPane _folderReports = null!;
        private AweFolderDialogue _folderDialogue = null!;
        private AweActorPane? _folderActors;

        private void InitializeFolderData()
        {
            _folderCatalog = _gallery.PrivateModel<FolderCatalog>("awe-folder-data/catalog");
            if (_folderCatalog is not null && _gallery.PrivateModel<FolderCatalog>("awe-folder-data/catalog.additions") is { } installs)
                foreach (var (id,data) in installs.Sources) _folderCatalog.Sources.Add(id,data);
            _dialogueScopes = _gallery.PrivateModel<DialogueScopes>("awe-folder-dialogue/index");
            _folderOverview = new OverviewSample(_gallery._localization);
            _folderReports = new AweFolderReportPane(_gallery);
            _folderDialogue = new AweFolderDialogue(_gallery, ShowVoice);
            _folderTabs.Initialize(_gallery._localization);
            _folderTabs.SelectionChanged += (_, _) => Presentation();
            _pageHost.Children.Add(_folderTabs);
        }

        private void SetFolderData(AweScriptSource source)
        {
            var scope = _dialogueScopes?.Sources.FirstOrDefault(item => item.Id == source.Id && item.HasDialogue);
            _folderDialogue.Open(scope);
            _folderTabs.Visibility = Visibility.Visible;
            var tabs = new List<DataTabSpec>();
            if (_folderCatalog?.Sources.TryGetValue(source.Id, out var data) == true)
            {
                _folderOverview.SetSource(data.Facts.Select(f => new OverviewFact(DocumentText.Raw(f.Label), f.Value)).ToArray(),
                    data.Groups.Select(g => new OverviewGroup(DocumentText.Raw(g.Title),
                        g.Rows.Select(r => new OverviewCount(DocumentText.Raw(r.Label), r.Value)).ToArray(), g.Spanning)).ToArray());
                _folderReports.Open(data.Reports);
                tabs.Add(new("Overview", "Data.Tab.Overview", () => _folderOverview.View));
            }
            tabs.Add(new("Records", "Data.Tab.Records", () => _folderView));
            if (scope is not null) tabs.Add(new("Dialogue", "Data.Tab.Dialogue", () => _folderDialogue.View));
            if (source.HasActors)
            {
                tabs.Add(new("Actors", "Data.Tab.Actors", () =>
                {
                    if (_folderActors is not null) return _folderActors.View;
                    _folderActors = new AweActorPane(_gallery);
                    _folderActors.Open(source.Id);
                    return _folderActors.View;
                }));
            }
            _folderActors?.Open(source.HasActors ? source.Id : null);
            if (tabs[0].Key == "Overview") tabs.Add(new("Reports", "Data.Tab.Reports", () => _folderReports.View));
            _folderTabs.SetTabs(tabs);
            Presentation();
        }
    }

    private sealed class AweFolderReportPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly ReportsView _reports;
        private readonly OutputFolderControl _output = new();
        private readonly ComboBox _format = new();
        private readonly CheckBox _replace = new() { Content = "Overwrite existing files" };
        private readonly Button _cancel = new() { Content = "Cancel", Visibility = Visibility.Collapsed };
        private readonly TextBlock _status = Label("");
        private readonly ProgressBar _progress = new() { Visibility = Visibility.Collapsed };
        private readonly BrowserSession _session = new();
        private readonly string _models;
        private Dictionary<string, FolderReport> _rows = [];
        private Task _changing = Task.CompletedTask;
        private CancellationTokenSource? _export;
        private bool _disposed;
        private int _generation;
        public Grid View { get; }

        public AweFolderReportPane(ExploreGallery gallery)
        {
            _gallery = gallery;
            _models = Path.Combine(gallery._artwork ?? "", "demo", "models");
            _reports = new ReportsView(gallery._localization, ExportAsync, useReader: true);
            _output.Initialize(gallery._localization, "AweFolderReports.Output");
            _output.BrowseRequested += async (_, _) =>
            {
                try { await _output.PickAsync(gallery._picker.PickFolderAsync, () => !_disposed); }
                catch (Exception e) { _status.Text = e.Message; }
            };
            _format.Items.Add("Text"); _format.Items.Add("JSON where available"); _format.SelectedIndex = 0;
            AutomationProperties.SetAutomationId(_format, "AweFolderReports.Format");
            AutomationProperties.SetAutomationId(_status, "AweFolderReports.Status");
            _cancel.Click += (_, _) => _export?.Cancel();
            var options = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            options.Children.Add(_format); options.Children.Add(_replace); options.Children.Add(_cancel);
            var controls = new StackPanel { Spacing = 4, Margin = new Thickness(12, 6, 12, 4) };
            controls.Children.Add(_output); controls.Children.Add(options); controls.Children.Add(_progress);
            View = JobLayout(controls, _reports, _status);
        }

        public void SetActive(bool active) => _reports.SetPresentationActive(active);

        public void Open(FolderReport[] rows)
        {
            _export?.Cancel();
            var generation = ++_generation;
            _changing = LoadAsync(_changing);
            async Task LoadAsync(Task prior)
            {
                try
                {
                    await prior;
                    if (_disposed || generation != _generation) return;
                    await _reports.SetReportsAsync(null, []);
                    if (_disposed || generation != _generation) return;
                    _rows = rows.ToDictionary(r => r.Key, StringComparer.Ordinal);
                    _status.Text = "";
                    if (rows.Length == 0) return;
                    await _session.ReplaceAsync(new FolderAssetSource(_models));
                    if (_disposed || generation != _generation) return;
                    await _reports.SetReportsAsync(_session.Current, rows.Select(row =>
                        new ReportEntry(row.Key, row.Name, row.Kind, (writer, token) =>
                        {
                            using var input = new StreamReader(OpenPayload(row.Path), Encoding.UTF8, detectEncodingFromByteOrderMarks:false);
                            var buffer = new char[8192];
                            int read;
                            while ((read = input.Read(buffer)) > 0)
                            {
                                token.ThrowIfCancellationRequested();
                                writer.Write(buffer, 0, read);
                            }
                        })).ToArray());
                }
                catch (Exception e) { if (!_disposed && generation == _generation) _status.Text = e.Message; }
            }
        }

        private Stream OpenPayload(string path) =>
            new GZipStream(File.OpenRead(Path.Combine(_models, path)), CompressionMode.Decompress);

        private async Task ExportAsync(BrowserSnapshot snapshot, IReadOnlyList<ReportEntry> entries, CancellationToken token)
        {
            if (_export is not null) return;
            var generation = _generation;
            var outputs = entries.Select(e => _rows[e.Key]).Select(r =>
                _format.SelectedIndex == 1 && r.Json is not null ? r.Json : new FolderReportOutput(r.Path, r.Size, r.OutputName)).ToArray();
            bool replace = _replace.IsChecked == true;
            using var owner = CancellationTokenSource.CreateLinkedTokenSource(token);
            _export = owner;
            try
            {
                var dest = await _output.CaptureAsync(_gallery._picker.PickFolderAsync, () => !_disposed && generation == _generation && !owner.IsCancellationRequested);
                if (dest is null) return;
                _cancel.Visibility = _progress.Visibility = Visibility.Visible;
                _progress.Maximum = outputs.Length; _progress.Value = 0;
                _output.IsEnabled = _format.IsEnabled = _replace.IsEnabled = false;
                foreach (var item in outputs)
                {
                    owner.Token.ThrowIfCancellationRequested();
                    // The six native report catalogs have unique portable destinations in both formats.
                    var target = Path.GetFullPath(item.OutputName, dest);
                    var relative = Path.GetRelativePath(dest, target);
                    if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar))
                        throw new InvalidDataException("Report destination is outside the output folder.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    await StagedStreamExport.WriteGeneratedAsync(target, async (stream, current) =>
                    {
                        using var raw = OpenPayload(item.Path);
                        await raw.CopyToAsync(stream, current);
                    }, overwrite:replace, cancellationToken:owner.Token);
                    _progress.Value++;
                }
                _status.Text = outputs.Length + (outputs.Length == 1 ? " report exported" : " reports exported");
            }
            catch (OperationCanceledException) { if (generation == _generation) _status.Text = "Export canceled"; }
            catch (Exception e) { if (generation == _generation) _status.Text = e.Message; }
            finally
            {
                _export = null;
                _cancel.Visibility = _progress.Visibility = Visibility.Collapsed;
                _output.IsEnabled = _format.IsEnabled = _replace.IsEnabled = true;
            }
        }

        public async ValueTask DisposeAsync()
        {
            _disposed = true;
            _export?.Cancel();
            await _changing;
            await _reports.DisposeAsync();
            await _session.DisposeAsync();
        }
    }
}
