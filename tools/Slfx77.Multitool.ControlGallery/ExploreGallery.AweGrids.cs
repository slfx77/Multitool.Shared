// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Worlds;
using Item = Slfx77.Multitool.ControlGallery.Worlds.AweReviewWorldSource.Item;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private GridPanels? _gridPanels;

    /// <summary>The shared world host supplies layer toggles and the inspection card, including cell picks.</summary>
    private sealed class GridPanels : IWorldViewerPanelProvider, IDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly WorldViewerHost _host;
        private readonly string _folder;
        private readonly Item[] _catalog;
        private StackPanel? _settings;
        private string? _entry;
        private CancellationTokenSource? _export;

        public GridPanels(ExploreGallery gallery, WorldViewerHost host, string folder)
        {
            _gallery = gallery;
            _host = host;
            _folder = folder;
            _catalog = AweReviewWorldSource.Read<Item[]>(Path.Combine(folder, "catalog.json"))
                .Where(i => i.Source == "nightmare").ToArray();
            host.Map.DocumentChanged += OnDocumentChanged;
            host.EntryChanged += OnEntryChanged;
        }

        public void Cancel()
        {
            var pending = _export;
            _export = null;
            pending?.Cancel();
        }

        public void Dispose()
        {
            Cancel();
            _host.Map.DocumentChanged -= OnDocumentChanged;
            _host.EntryChanged -= OnEntryChanged;
            _host.SetPanelProvider(null);
        }

        private void OnEntryChanged(object? sender, WorldEntryChangedEventArgs args) => Cancel();

        public FrameworkElement? GetInspectionContent(WorldViewerSelectionEventArgs selection) => null;

        public FrameworkElement? GetPanel(WorldViewerPanelSlot slot, WorldViewerMode mode, WorldEntry? entry)
        {
            if (_catalog.FirstOrDefault(i => i.Id == entry?.Id) is not { } item) return null;
            if (slot == WorldViewerPanelSlot.Export) return ExportPanel(item);
            if (slot != WorldViewerPanelSlot.Settings) return null;
            _entry = item.Id;
            _settings = new StackPanel { Spacing = 8 };
            OnDocumentChanged(this, EventArgs.Empty);
            return _settings;
        }

        private void OnDocumentChanged(object? sender, EventArgs args)
        {
            if (_settings is null) return;
            _settings.Children.Clear();
            if (_host.MapPresentation is not { Inspection: AweGridInspection grid } map ||
                map.Entry.Id != _entry || map.Document != _host.Map.Document) return;

            var search = new TextBox { PlaceholderText = "Find objects" };
            AutomationProperties.SetName(search, "Find objects by name, class, code, offset or property");
            var count = Label("", "ExploreMetadataStyle");
            var list = new ListView { MaxHeight = 260, DisplayMemberPath = "Label" };
            AutomationProperties.SetName(list, "Level objects");
            var summary = Label("Select an object to see its properties in Inspection.", "ExploreMetadataStyle");
            void Filter()
            {
                string term = search.Text.Trim();
                var results = grid.Objects.Where(o => o.Search.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
                list.ItemsSource = results;
                count.Text = $"{results.Length:N0} of {grid.Objects.Length:N0} objects · {grid.MarkerCount:N0} markers";
            }
            search.TextChanged += (_, _) => Filter();
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedItem is not AweGridInspection.Entity obj ||
                    !ReferenceEquals(_host.MapPresentation, map) ||
                    !grid.TryGetTarget((ulong)obj.Offset, out var target)) return;
                _host.Map.Select(target);
                summary.Text = $"{obj.Label}\n{obj.Class}\n{obj.Properties.Count} properties in Inspection";
            };
            _settings.Children.Add(Label(grid.Counts));
            if (!_catalog.Any(i => i.Id == _entry && i.Marked > 0))
                _settings.Children.Add(Label("No marked cells. Objects and reports are available.", "ExploreMetadataStyle"));
            _settings.Children.Add(search);
            _settings.Children.Add(count);
            _settings.Children.Add(list);
            _settings.Children.Add(summary);
            Filter();
        }

        private StackPanel ExportPanel(Item item)
        {
            var panel = new StackPanel { Spacing = 8 };
            var format = new ComboBox
            {
                Header = "Format", HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = new[] { "Collision grid (PNG)", "Grid with markers (PNG)", "Object report (TXT)", "Object data (JSON)" },
                SelectedIndex = item.Marked == 0 ? 2 : 0
            };
            var scope = new ComboBox
            {
                Header = "Scope", HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = new[] { "Selected world", "All worlds in source" }, SelectedIndex = 0
            };
            var overwrite = new CheckBox { Content = "Overwrite existing files" };
            var preview = Label("", "ExploreMetadataStyle");
            var status = Label("");
            var run = new Button { Content = "Export" };
            var cancel = new Button { Content = "Cancel", IsEnabled = false };
            Item[] Eligible() => (scope.SelectedIndex == 1 ? _catalog : [item])
                .Where(i => format.SelectedIndex >= 2 || i.Marked > 0).ToArray();

            void Refresh()
            {
                bool all = scope.SelectedIndex == 1;
                int eligible = Eligible().Length;
                preview.Text = eligible == 0 ? "This grid is empty. Choose TXT or JSON to export its objects."
                    : $"{eligible} of {(all ? _catalog.Length : 1)} files" + (all ? " · Search does not limit export." : "");
                overwrite.Visibility = all ? Visibility.Visible : Visibility.Collapsed;
                run.IsEnabled = eligible != 0 && _export is null;
            }

            format.SelectionChanged += (_, _) => Refresh();
            scope.SelectionChanged += (_, _) => Refresh();
            cancel.Click += (_, _) => Cancel();
            run.Click += async (_, _) =>
            {
                if (_export is not null) return;
                using var operation = _export = new CancellationTokenSource();
                var token = operation.Token;
                var selected = Eligible();
                int kind = format.SelectedIndex;
                string suffix = kind switch { 2 => ".txt", 3 => ".json", _ => ".png" };
                bool all = scope.SelectedIndex == 1;
                bool replace = !all || overwrite.IsChecked == true;
                run.IsEnabled = scope.IsEnabled = format.IsEnabled = overwrite.IsEnabled = false;
                cancel.IsEnabled = true;
                int written = 0;
                try
                {
                    string? destination = all ? await _gallery._picker.PickFolderAsync() :
                        await _gallery._picker.PickSaveFileAsync(item.Id + suffix, (string)format.SelectedItem, [suffix], token);
                    token.ThrowIfCancellationRequested();
                    if (destination is null) { status.Text = "Export canceled."; return; }
                    foreach (var file in selected)
                    {
                        token.ThrowIfCancellationRequested();
                        var input = Path.Combine(_folder, file.Id, kind == 1 ? "markers.png" : file.Id + suffix);
                        var bytes = await File.ReadAllBytesAsync(input, token);
                        if (await SaveOriginalAsync(all ? destination : Path.GetDirectoryName(destination)!,
                                all ? file.Path + suffix : Path.GetFileName(destination), bytes, replace, token))
                            written++;
                    }
                    status.Text = $"Saved {written} · Skipped {selected.Length - written}";
                }
                catch (OperationCanceledException) { status.Text = $"Canceled · Saved {written}"; }
                catch (Exception e) { status.Text = e.Message; }
                finally
                {
                    if (ReferenceEquals(_export, operation)) _export = null;
                    scope.IsEnabled = format.IsEnabled = overwrite.IsEnabled = true;
                    cancel.IsEnabled = false;
                    Refresh();
                }
            };
            foreach (var control in new FrameworkElement[] { format, scope, preview, overwrite, run, cancel, status })
                panel.Children.Add(control);
            Refresh();
            return panel;
        }
    }
}
