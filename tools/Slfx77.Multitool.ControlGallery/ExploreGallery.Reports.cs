// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Core.Presentation.Reports;
using Slfx77.Multitool.WinUI.Data;
using Slfx77.Multitool.WinUI.Reports;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ReviewReport(string Name, string Type, long Size, string Path);
    private readonly List<ReportPane> _reportPanes = [];

    private sealed class ReportPane : IAsyncDisposable
    {
        private readonly ExploreGallery _gallery;
        private BrowserSession _session = new();
        private readonly Dictionary<string, ReviewReport[]> _catalog;
        private readonly ReportsView _view;
        private readonly TextBlock _message = Label("");
        private readonly string _directory;
        private string? _source;
        private string? _loaded;
        private int _version;
        private Task _load = Task.CompletedTask;
        private bool _onPage, _onTab, _disposed;

        public string Page { get; }
        public Grid Content { get; } = new();
        public DataTabSpec Tab => new("Reports", "Data.Tab.Reports", () => Content);

        public ReportPane(ExploreGallery gallery, string page)
        {
            _gallery = gallery;
            Page = page;
            _directory = Path.Combine(gallery._artwork ?? "", "demo", "models", "reports");
            _catalog = gallery.PrivateModel<Dictionary<string, ReviewReport[]>>("reports/catalog") ?? [];
            _view = new ReportsView(gallery._localization, ExportAsync, useReader: true) { ExportFocusedWhenUnchecked = page != "oregon-catalog" };
            Content.Children.Add(_view);
            _message.Margin = new Thickness(16);
            _message.Visibility = Visibility.Collapsed;
            Content.Children.Add(_message);
        }

        public void Attach(DataTabHost tabs)
        {
            _onTab = tabs.SelectedKey == "Reports";
            tabs.SelectionChanged += (_, key) => { _onTab = key == "Reports"; Refresh(); };
        }
        public void SetPageActive(bool active) { _onPage = active; Refresh(); }

        public void Open(string? source)
        {
            _source = source;
            _loaded = "";
            ++_version;
            Refresh();
        }

        private void Refresh()
        {
            if (_disposed) return;
            bool active = _onPage && _onTab;
            _view.SetPresentationActive(active);
            if (_source != _loaded && (active || _session.Current is not null))
            {
                _loaded = _source;
                var latest = LoadAsync(_source, ++_version);
                _load = _load.IsCompleted ? latest : Task.WhenAll(_load, latest);
            }
        }

        private async Task LoadAsync(string? source, int version)
        {
            try
            {
                await _view.SetReportsAsync(null, []);
                if (_disposed || version != _version) return;
                if (source is null || !_catalog.TryGetValue(source, out var rows) || rows.Length == 0)
                {
                    var previous = _session;
                    _session = new BrowserSession();
                    Message("No reports available for this source.");
                    await previous.DisposeAsync();
                    return;
                }
                var folder = Path.GetFullPath(Path.Combine(_directory, source));
                await _session.ReplaceAsync(new FolderAssetSource(folder));
                if (_disposed || version != _version) return;
                string Payload(ReviewReport row)
                {
                    var path = Path.GetFullPath(Path.Combine(_directory, row.Path));
                    if (!string.Equals(Path.GetDirectoryName(path), folder, StringComparison.OrdinalIgnoreCase)
                        || Path.GetFileName(row.Name) != row.Name)
                        throw new InvalidDataException("Invalid report path.");
                    return path;
                }
                var entries = rows.Select(row =>
                {
                    string path = Payload(row);
                    return new ReportEntry(row.Path, row.Name, row.Type, (writer, token) =>
                    {
                        using var packed = File.OpenRead(path);
                        using var gzip = new GZipStream(packed, CompressionMode.Decompress);
                        using var text = new StreamReader(gzip, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
                        var buffer = new char[16384];
                        int count;
                        while ((count = text.Read(buffer)) > 0)
                        {
                            token.ThrowIfCancellationRequested();
                            writer.Write(buffer, 0, count);
                        }
                    }) { SizeBytes = row.Size };
                }).ToArray();
                var first = entries.FirstOrDefault(r => r.FileName is "summary.txt" or "resource-summary.csv") ?? entries[0];
                _message.Visibility = Visibility.Collapsed;
                _view.Visibility = Visibility.Visible;
                await _view.SetReportsAsync(_session.Current, entries, first);
            }
            catch (Exception error) { if (!_disposed && version == _version) Message(error.Message); }
        }

        private void Message(string text)
        {
            _view.Visibility = Visibility.Collapsed;
            _message.Text = text;
            _message.Visibility = Visibility.Visible;
        }

        private async Task ExportAsync(BrowserSnapshot snapshot, IReadOnlyList<ReportEntry> entries, CancellationToken token)
        {
            bool single = entries.Count == 1;
            var target = single
                ? await _gallery._picker.PickSaveFileAsync(entries[0].FileName, entries[0].Type, [Path.GetExtension(entries[0].FileName)])
                : await _gallery._picker.PickFolderAsync();
            if (string.IsNullOrEmpty(target)) return;
            foreach (var entry in entries)
            {
                token.ThrowIfCancellationRequested();
                var output = single ? target : Path.Combine(target, entry.FileName);
                await StagedStreamExport.WriteGeneratedAsync(output, async (stream, current) =>
                {
                    using var packed = File.OpenRead(Path.Combine(_directory, entry.Key));
                    using var raw = new GZipStream(packed, CompressionMode.Decompress);
                    await raw.CopyToAsync(stream, current);
                }, overwrite: single, cancellationToken: token);
            }
        }

        public async ValueTask DisposeAsync()
        {
            _disposed = true;
            await _load;
            await _view.DisposeAsync();
            await _session.DisposeAsync();
        }
    }

    private ReportPane ReportSample(string page, DataTabHost tabs)
    {
        var pane = new ReportPane(this, page);
        _reportPanes.Add(pane);
        pane.Attach(tabs);
        return pane;
    }
}
