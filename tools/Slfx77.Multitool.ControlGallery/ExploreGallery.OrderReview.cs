// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Tables;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record Writer(string Slot, string File, PhysicalVersion Header)
    {
        public string Flags => $"0x{Header.Flags:X8}";
        public string Offset => $"0x{Header.Offset:X8}";
        public string Editor => Header.Editor.Length > 0 ? Header.Editor : "—";
    }

    // Only physical versions of base-game records present in at least two selected plugins.
    // These verified headers have no repeated definitions, clamped IDs or type conflicts.
    private sealed record Overlap(string Id, string Owner, string Local, string Type, Writer[] Versions)
    {
        public Writer Winner => Versions[^1];
        public bool Deleted => (Winner.Header.Flags & 32) != 0;
        public string Status => Deleted ? "Set" : "Clear";
        public bool Matches(string term) =>
            Id.Contains(term, StringComparison.OrdinalIgnoreCase) || Type.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            Versions.Any(v => v.File.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                v.Header.Editor.Contains(term, StringComparison.OrdinalIgnoreCase));

        public IEnumerable<string> Csv()
        {
            foreach (var writer in Versions)
            {
                var editor = "\"" + writer.Header.Editor.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
                yield return string.Join(",", "0x" + Id, Owner, Winner.File, Status, writer.File, "0x00" + Local, Type,
                    editor, writer.Flags, writer.Header.Offset.ToString(CultureInfo.InvariantCulture),
                    writer == Winner ? "true" : "false", writer.Header.Onam ? "true" : "false");
            }
        }
    }

    private static Overlap[] OrderOverlaps(PluginCatalog catalog, OrderPreview preview)
    {
        if (preview.Order is not { } order || preview.Missing is not { } missing) { return []; }
        var slots = order.Concat(missing).ToArray();
        var result = new List<Overlap>();
        foreach (var group in catalog.Overlaps)
        {
            if (group.Records is null) { continue; }
            int owner = Array.IndexOf(slots, group.Owner);
            var files = order.Select((file, index) => (File: file, Slot: $"{index:X2}", At: Array.IndexOf(group.Files, file)))
                .Where(x => x.At >= 0).ToArray();
            if (owner < 0 || files.Length < 2) { continue; }
            foreach (var record in group.Records)
            {
                var writers = files.Select(v => new Writer(v.Slot, v.File, record.Versions[v.At])).ToArray();
                // Bethesda PluginLoadOrder.Map keeps the engine's reserved low IDs unchanged.
                bool reserved = Convert.ToUInt32(record.Local, 16) < 0x800;
                result.Add(new Overlap((reserved ? "00" : $"{owner:X2}") + record.Local,
                    reserved ? "Engine reserved" : group.Owner, record.Local, record.Type, writers));
            }
        }
        return result.OrderBy(r => r.Id, StringComparer.Ordinal).ToArray();
    }

    private sealed class OrderReview : IDisposable
    {
        private readonly ItemTable _records = new() { Height = 210 };
        private readonly ItemTable _versions = new() { Height = 155 };
        private readonly FileRows<Overlap> _items = new();
        private readonly FileRows<Writer> _history = new();
        private readonly TextBlock _detail = Label("", "BodyStrongTextBlockStyle");
        private readonly TextBlock _count = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _status = Label("", "ExploreMetadataStyle");
        private readonly Button _save = new() { Content = "Export CSV" };
        private readonly ExploreGallery _owner;
        private bool _disposed;
        private readonly ItemTableBinding<Overlap> _binding;
        public bool Saving { get; private set; }
        public ScrollViewer View { get; }

        public OrderReview(ExploreGallery owner, Overlap[] data, NewForm[] examples, string[] order)
        {
            _owner = owner;
            var query = new TextBox { PlaceholderText = "Find a Form ID, Editor ID or plugin", MinWidth = 0 };
            var state = Options("Order.Filter", "Deleted flag on last header", ["All records", "Flag clear", "Flag set"]);
            AutomationProperties.SetAutomationId(query, "Order.Find");
            AutomationProperties.SetName(query, "Find a Form ID, Editor ID or plugin");
            AutomationProperties.SetAutomationId(_count, "Order.Count");
            AutomationProperties.SetAutomationId(_detail, "Order.Winner");
            AutomationProperties.SetAutomationId(_save, "Order.Export");
            AutomationProperties.SetAutomationId(_records, "Order.Records");
            AutomationProperties.SetAutomationId(_versions, "Order.Versions");
            var fields = new Grid { ColumnSpacing = 8 };
            fields.ColumnDefinitions.Add(new ColumnDefinition());
            fields.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(state, 1);
            fields.Children.Add(query);
            fields.Children.Add(state);
            _binding = _records.Bind<Overlap>(
            [
                new("id", "Gallery.Column.FormID", TableColumnKind.Text, r => r.Id) { Width = 108 },
                new("type", "Gallery.Column.Type", TableColumnKind.Text, r => r.Type) { Width = 74 },
                new("editor", "Gallery.Column.EditorID", TableColumnKind.Text, r => r.Winner.Editor)
                    { MinWidth = 145, Star = true, ToolTip = r => r.Winner.Editor },
                new("winner", "Gallery.Column.Winner", TableColumnKind.Text, r => r.Winner.File) { Width = 182 },
                new("status", "Gallery.Column.DeletedBit", TableColumnKind.Text, r => r.Status) { Width = 124 }
            ], _items, new TableOptions(), owner._localization);
            _versions.Bind<Writer>(
            [
                new("slot", "Gallery.Column.Slot", TableColumnKind.Text, v => v.Slot) { Width = 58, Sortable = false },
                new("plugin", "Gallery.Column.Plugin", TableColumnKind.Text, v => v.File) { Width = 182, Sortable = false },
                new("editor", "Gallery.Column.EditorID", TableColumnKind.Text, v => v.Editor)
                    { MinWidth = 145, Star = true, Sortable = false, ToolTip = v => v.Editor },
                new("onam", "Gallery.Column.Onam", TableColumnKind.Text, v => v.Header.Onam ? "Yes" : "No") { Width = 75, Sortable = false },
                new("offset", "Gallery.Column.Offset", TableColumnKind.Text, v => v.Offset) { Width = 115, Sortable = false },
                new("flags", "Gallery.Column.Flags", TableColumnKind.Text, v => v.Flags) { Width = 115, Sortable = false }
            ], _history, new TableOptions(), owner._localization);
            _binding.SelectionChanged += (_, item) => Inspect(item);
            void Update()
            {
                var queryText = query.Text.Trim();
                if (queryText.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { queryText = queryText[2..]; }
                var visible = data.Where(r => (state.SelectedIndex == 0 || r.Deleted == (state.SelectedIndex == 2))
                    && r.Matches(queryText)).ToArray();
                var previous = _binding.SelectedItem;
                _items.Show(visible);
                var selected = previous != null && visible.Contains(previous) ? previous : visible.FirstOrDefault();
                _binding.SelectedItem = selected;
                Inspect(selected);
                _count.Text = $"{visible.Length:N0} of {data.Length:N0} overlaps · {visible.Count(r => r.Deleted):N0} flagged";
                _status.Text = "";
                _save.IsEnabled = visible.Length > 0 && !Saving;
            }
            query.TextChanged += (_, _) => Update();
            state.SelectionChanged += (_, _) => Update();
            _save.Click += async (_, _) => await ExportAsync();
            var mapping = Column(Label("Each of these DLC files lists FalloutNV.esm as its only master. Its own records use 01 in the file. The mapped prefix follows the plugin slot.", "ExploreMetadataStyle"));
            foreach (var file in order)
            {
                var example = examples.FirstOrDefault(r => r.File == file);
                if (example is null) { continue; }
                var slot = Array.IndexOf(order, file);
                var pair = Label($"{file} · {example.Editor}\nFile {example.Stored} → Mapped {slot:X2}{example.Stored[2..]}");
                AutomationProperties.SetAutomationId(pair, "Order.Mapping." + file);
                mapping.Children.Add(pair);
            }
            var explanation = new Expander
            {
                Header = "Form ID mapping", Content = mapping, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(6),
                Visibility = mapping.Children.Count > 1 ? Visibility.Visible : Visibility.Collapsed
            };
            AutomationProperties.SetAutomationId(explanation, "Order.Mapping");
            View = Scroll(Column(explanation, fields, _count, _records, _detail, _versions,
                Label("Deleted is bit 0x20 on the last header. ONAM shows membership in each file’s header list. CSV includes all filtered versions. Game state is unverified.",
                    "ExploreMetadataStyle"), ToolBar(_save, _status)));
            View.MaxHeight = 560;
            Update();
        }

        private void Inspect(Overlap? selected)
        {
            if (_disposed) { return; }
            _detail.Text = selected is null ? "No matching records" :
                $"File 00{selected.Local} · {selected.Owner} · Last {selected.Winner.File} · Deleted flag {selected.Status}";
            _history.Show(selected?.Versions ?? []);
        }

        private async Task ExportAsync()
        {
            if (Saving || _disposed) { return; }
            Saving = true;
            View.IsEnabled = false;
            try
            {
                var rows = _binding.Projection.Rows.SelectMany(r => r.Item.Csv()).Prepend(
                    "LoadOrderFormID,OwnerPlugin,LastPlugin,DeletedFlag,VersionPlugin,FileLocalFormID,Signature,EditorID,Flags,Offset,IsLastPlugin,InONAM").ToArray();
                var file = await _owner._picker.PickSaveFileAsync("load-order-overlaps.csv", "CSV", [".csv"]);
                if (_disposed) { return; }
                if (file is null) { _status.Text = "Export canceled."; return; }
                await File.WriteAllLinesAsync(file, rows);
                if (!_disposed) { _status.Text = $"Saved {rows.Length - 1:N0} versions."; }
            }
            catch (Exception ex)
            {
                if (!_disposed) { _status.Text = ex.Message; }
            }
            finally
            {
                Saving = false;
                if (!_disposed) { View.IsEnabled = true; }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _binding.Dispose();
            _records.Dispose();
            _versions.Dispose();
        }
    }
}
