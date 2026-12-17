// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.WinUI.Tables;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Action<string>? _openActorRecord;
    private Action<string, string>? _openInventoryItem;
    private readonly ActorBrowserPreview _actorBrowser;

    private sealed partial class RecordInspector
    {
        private sealed record Visit(Table Table, Row Row, string Query, string Page, string? Target);
        private readonly List<Visit> _visits = [];
        private int _position = -1;
        private bool _restoring;
        private string? _target;
        private string _prefix = "";
        private long _lastLetter;
        private TextBox _search = null!;
        private ItemTable _grid = null!;
        private Action<Table> _chooseType = null!;
        private readonly Button _back = Direction("Back", "\uE72B", "Alt+Left");
        private readonly Button _forward = Direction("Forward", "\uE72A", "Alt+Right");
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");

        private static Button Direction(string name, string glyph, string keys)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 14 },
                IsEnabled = false,
                Width = 32,
                Height = 32,
                Padding = new Thickness(0)
            };
            AutomationProperties.SetName(button, name);
            AutomationProperties.SetAutomationId(button, "Records." + name);
            ToolTipService.SetToolTip(button, $"{name} ({keys})");
            return button;
        }

        internal void Attach(TextBox search, ItemTable table, Action<Table> chooseType)
        {
            _search = search;
            _grid = table;
            _chooseType = chooseType;
            var header = new Grid { ColumnSpacing = 4 };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var export = new Button { Content = "Export CSV" };
            AutomationProperties.SetAutomationId(export, "Records.Export");
            ToolTipService.SetToolTip(export, "Export filtered records using the columns selected for Detailed view.");
            export.Click += async (_, _) => await ExportRecordsAsync(export);
            Grid.SetColumn(export, 3);
            header.Children.Add(export);
            Grid.SetColumn(_forward, 1);
            Grid.SetColumn(search, 2);
            header.Children.Add(_back);
            header.Children.Add(_forward);
            header.Children.Add(search);
            _back.Click += (_, _) => Move(-1);
            _forward.Click += (_, _) => Move(1);
            AddShortcut(WorkspacePanel, VirtualKey.Left, VirtualKeyModifiers.Menu, () => Move(-1));
            AddShortcut(WorkspacePanel, VirtualKey.Right, VirtualKeyModifiers.Menu, () => Move(1));
            AddShortcut(table.Gallery.ItemsView, VirtualKey.C, VirtualKeyModifiers.Control, () =>
            {
                if (_row is null) { return false; }
                Copy("name", _row.Title);
                return true;
            });
            table.Gallery.ItemsView.CharacterReceived += (_, args) =>
            {
                if (char.IsLetterOrDigit(args.Character) && FindPrefix(args.Character))
                {
                    args.Handled = true;
                }
            };
            AutomationProperties.SetAutomationId(_status, "Records.Status");
            AutomationProperties.SetLiveSetting(_status, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
            var content = new Grid();
            content.RowDefinitions.Add(new RowDefinition());
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_status, 1);
            content.Children.Add(table);
            content.Children.Add(_status);
            WorkspacePanel.PreviewHeader = ViewControls(header);
            WorkspacePanel.PreviewContent = content;
            search.TextChanged += (_, _) => FilterRows();
        }

        private static void AddShortcut(UIElement scope, VirtualKey key, VirtualKeyModifiers modifiers, Func<bool> perform)
        {
            var keyBinding = new KeyboardAccelerator { Key = key, Modifiers = modifiers, ScopeOwner = scope };
            keyBinding.Invoked += (_, args) => args.Handled = perform();
            scope.KeyboardAccelerators.Add(keyBinding);
        }

        private async Task ExportRecordsAsync(Button export)
        {
            var snapshot = _binding;
            if (snapshot.Projection.Count == 0) { UpdateStatus(); return; }
            export.IsEnabled = false;
            try
            {
                // Simple list hides fields on screen only. Export the user's column choices in both modes.
                var table = _table;
                var fields = Enumerable.Range(0, table.Columns.Length)
                    .Where(i => !_hidden[table.Label].Contains(table.Columns[i])).ToArray();
                string Csv(string[] cells) => string.Join(",", fields.Select(i => "\"" + cells[i].Replace("\"", "\"\"") + "\""));
                var rows = snapshot.Projection.Rows.Select(row => Csv(row.Item.Cells)).Prepend(Csv(table.Columns)).ToArray();
                var path = await Owner._picker.PickSaveFileAsync(table.Label + "-records.csv", "CSV", [".csv"]);
                if (path is null || Owner._galleryClosing) return;
                await File.WriteAllLinesAsync(path, rows, System.Text.Encoding.UTF8);
                if (!Owner._galleryClosing && _binding == snapshot) _status.Text = $"Saved {rows.Length - 1} records.";
            }
            catch (Exception ex)
            {
                if (!Owner._galleryClosing) _status.Text = ex.Message;
            }
            finally
            {
                if (!Owner._galleryClosing) export.IsEnabled = true;
            }
        }

        private void UpdateStatus()
        {
            _status.Text = _binding.Projection.Count == 0 ? "No matching records." :
                $"{_binding.Projection.Count} of {_table.Rows.Length} records";
        }

        private void FilterRows()
        {
            if (_restoring || _binding is null || _binding.Projection.Query == _search.Text) { return; }
            _binding.Projection.SetSearch(_search.Text);
            var rows = _binding.Projection.Rows;
            var match = rows.FirstOrDefault(item => item.Item == _row) ?? rows.FirstOrDefault();
            _binding.SelectedItem = match?.Item;
            _target = null;
            _row = match?.Item;
            if (_row is null && _page != "Columns") { _page = "Details"; }
            Draw(replace: true);
            Reveal();
        }

        private bool FindPrefix(char key)
        {
            var now = Environment.TickCount64;
            if (now - _lastLetter > 850) { _prefix = ""; }
            _lastLetter = now;
            var rows = _binding.Projection.Rows;
            var index = _row is null ? -1 : _binding.Projection.IndexOfItem(_row);
            var again = _prefix.Length == 1 && char.ToUpperInvariant(key) == char.ToUpperInvariant(_prefix[0]);
            _prefix = again ? key.ToString() : _prefix + key;
            for (var offset = 0; offset < rows.Count; ++offset)
            {
                var item = rows[(Math.Max(index + (_prefix.Length == 1 ? 1 : 0), 0) + offset) % rows.Count].Item;
                if (item.Title.StartsWith(_prefix, StringComparison.OrdinalIgnoreCase))
                {
                    _binding.SelectedItem = item;
                    _row = item;
                    _target = null;
                    _page = "Details";
                    // Extend one type-ahead visit as the user completes the prefix.
                    Draw(replace: _prefix.Length > 1);
                    Reveal();
                    return true;
                }
            }
            return false;
        }

        private void Reveal()
        {
            var items = _grid.Gallery.ItemsView;
            items.DispatcherQueue.TryEnqueue(() =>
            {
                if (items.IsLoaded && items.SelectedItem is { } selected) { items.ScrollIntoView(selected); }
            });
        }

        internal void OpenRow(Table table, Row row, string? target = null)
        {
            Restore(new Visit(table, row, "", target is null ? "Details" : "Links", target));
            Remember(false);
        }

        private void Restore(Visit visit)
        {
            _restoring = true;
            try
            {
                _chooseType(visit.Table);
                _search.Text = visit.Query;
                _binding.Projection.SetSearch(visit.Query);
                _binding.SelectedItem = _row = visit.Row;
                _page = visit.Page;
                _target = visit.Target;
                _prefix = "";
                Draw();
                Reveal();
            }
            finally { _restoring = false; }
        }

        private bool Move(int direction)
        {
            var next = _position + direction;
            if (next < 0 || next >= _visits.Count) { return false; }
            _position = next;
            Restore(_visits[next]);
            return true;
        }

        private void Remember(bool replace)
        {
            if (!_restoring && _row is not null)
            {
                var visit = new Visit(_table, _row, _search.Text, _page, _target);
                if (_position < 0 || _visits[_position] != visit)
                {
                    _visits.RemoveRange(_position + 1, _visits.Count - _position - 1);
                    if (replace && _position >= 0) { _visits[_position] = visit; }
                    else
                    {
                        _visits.Add(visit);
                        if (_visits.Count > 128) { _visits.RemoveAt(0); }
                        _position = _visits.Count - 1;
                    }
                }
            }
            _back.IsEnabled = _position > 0;
            _forward.IsEnabled = _position + 1 < _visits.Count;
        }

        private void Copy(string field, string text)
        {
            try
            {
                var package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);
                _status.Text = "Copied " + field + ".";
            }
            catch (Exception error) { _status.Text = error.Message; }
        }

        private void RowMenu(object? sender, ItemTableContextRequestedEventArgs<Row> args)
        {
            var row = args.Item;
            void Entry(string field, string? value)
            {
                if (string.IsNullOrWhiteSpace(value)) { return; }
                var item = new MenuFlyoutItem { Text = "Copy " + field };
                item.Click += (_, _) => Copy(field, value);
                args.Items.Add(item);
            }
            Entry("name", row.Title);
            Entry("editor ID", _table.Label == "Globals" ? row.Cells[0] :
                row.Fields.FirstOrDefault(pair => pair[0] == "Editor ID")?[1]);
            Entry("form ID", row.Fields.FirstOrDefault(pair => pair[0] == "Form ID")?[1]);
        }
    }
}
