// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record ScriptEntry(string Id, string Editor, string Type, int Variables, int References,
        int Size, Dictionary<string, int[]> Ranges, string[][] Facts);
    private sealed record ScriptIndex(string Report, string Sha256, ScriptEntry[] Rows);
    private ScriptIndex? _scriptIndex;
    private Task<string>? _scriptText;
    private Action<string>? _openScriptRecord;

    private Table[] ScriptTables(Table[] tables)
    {
        _scriptIndex = PrivateModel<ScriptIndex>("new-vegas-scripts");
        if (_scriptIndex is null) { return tables; }
        var rows = _scriptIndex.Rows.Select(s => new Row(
            [s.Editor, s.Type, s.Variables.ToString(CultureInfo.CurrentCulture),
                s.References.ToString(CultureInfo.CurrentCulture), s.Size.ToString("N0", CultureInfo.CurrentCulture), s.Id],
            s.Editor, $"{s.Type} script · {s.Id}",
            [["Editor ID", s.Editor], ["Form ID", s.Id]])).ToArray();
        return [.. tables, new Table("Scripts", ["Editor ID", "Type", "Variables", "References", "Bytes", "Form ID"], rows)];
    }

    private Task<string> ScriptReport()
    {
        if (_scriptText is { IsFaulted: false } task) { return task; }
        var index = _scriptIndex!;
        var file = Path.Combine(_artwork!, "demo", "models", "reports", index.Report);
        return _scriptText = Task.Run(() =>
        {
            using var packed = File.OpenRead(file);
            using var gzip = new GZipStream(packed, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            var data = output.GetBuffer().AsSpan(0, (int)output.Length);
            if (!Convert.ToHexString(SHA256.HashData(data)).Equals(index.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("The script report does not match this index.");
            }
            return Encoding.UTF8.GetString(data).Replace("\r\n", "\n", StringComparison.Ordinal);
        });
    }

    private sealed partial class RecordInspector
    {
        private void ScriptLink(StackPanel body, string id)
        {
            if (Owner._scriptIndex?.Rows.Any(s => s.Id == id) != true) { return; }
            var open = Command("Open script", () => Owner._openScriptRecord?.Invoke(id));
            AutomationProperties.SetAutomationId(open, "Records.OpenScript");
            body.Children.Add(open);
        }

        private void ScriptDetails(StackPanel body, string id, bool links)
        {
            var script = Owner._scriptIndex!.Rows.First(s => s.Id == id);
            var panel = new StackPanel { Spacing = 6 };
            body.Children.Add(panel);
            var parent = WorkspacePanel.InspectorContent;
            async Task LoadAsync()
            {
                panel.Children.Clear();
                panel.Children.Add(Label("Opening script…", "ExploreMetadataStyle"));
                try
                {
                    var report = await Owner.ScriptReport();
                    if (!ReferenceEquals(WorkspacePanel.InspectorContent, parent)) { return; }
                    panel.Children.Clear();
                    string ReadBlock(string key)
                    {
                        if (!script.Ranges.TryGetValue(key, out var range)) { return ""; }
                        var lines = report[range[0]..range[1]].Split('\n');
                        return string.Join("\r\n", lines.Select(line => key switch
                        {
                            "compiled" => line[8..57].TrimEnd().Replace("  ", " ", StringComparison.Ordinal),
                            "external" => line["External Variable: ".Length..],
                            _ => line[2..]
                        }));
                    }
                    if (links)
                    {
                        foreach (var (actor, edges) in Catalog.Links)
                        {
                            if (edges.Any(e => e[0] == "Script" && e[1] == id) &&
                                Catalog.Records.GetValueOrDefault(actor)?.Type == "NPC_")
                            {
                                panel.Children.Add(Command("Open actor record · " + Catalog.Name(actor),
                                    () => Owner._openActorRecord?.Invoke(actor)));
                            }
                        }
                        var objects = ReadBlock("objects");
                        panel.Children.Add(Label($"Referenced objects · {script.References}", "ExploreSectionHeadingStyle"));
                        if (objects.Length == 0) { panel.Children.Add(Label("No referenced objects.")); }
                        else
                        {
                            var list = Label(objects);
                            list.IsTextSelectionEnabled = true;
                            panel.Children.Add(list);
                        }
                        return;
                    }
                    var variables = script.Variables == 1 ? "1 variable" : $"{script.Variables} variables";
                    var references = script.References == 1 ? "1 reference" : $"{script.References} references";
                    panel.Children.Add(Label($"{variables} · {references} · {script.Size:N0} bytes",
                        "ExploreMetadataStyle"));
                    void Block(string key, string name, bool expanded = false)
                    {
                        string value = ReadBlock(key);
                        if (value.Length == 0) { return; }
                        var count = value.TrimEnd('\r', '\n').Count(c => c == '\n') + 1;
                        string unit = key == "compiled" ? $"{script.Size:N0} bytes" : count == 1 ? "1 line" : $"{count:N0} lines";
                        var copy = Command("Copy", () => Copy(name, value));
                        AutomationProperties.SetName(copy, "Copy " + name);
                        AutomationProperties.SetAutomationId(copy, "Records.Script." + key + ".Copy");
                        var text = new TextBlock
                        {
                            Text = value,
                            IsTextSelectionEnabled = true,
                            FontFamily = new FontFamily("Consolas"),
                            FontSize = 14,
                            LineHeight = 20,
                            TextWrapping = TextWrapping.NoWrap
                        };
                        var menu = new MenuFlyout();
                        var item = new MenuFlyoutItem { Text = "Copy " + name };
                        item.Click += (_, _) => Copy(name, value);
                        menu.Items.Add(item);
                        var scroller = new ScrollViewer
                        {
                            Content = text,
                            HorizontalScrollMode = ScrollMode.Auto,
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                            VerticalScrollMode = key == "compiled" ? ScrollMode.Auto : ScrollMode.Disabled,
                            VerticalScrollBarVisibility = key == "compiled" ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
                            MaxHeight = key == "compiled" ? 416 : double.PositiveInfinity,
                            ContextFlyout = menu,
                            Padding = new Thickness(12, 8, 12, 8)
                        };
                        AutomationProperties.SetName(scroller, name);
                        AutomationProperties.SetAutomationId(scroller, "Records.Script." + key);
                        var section = new Microsoft.UI.Xaml.Controls.Primitives.ToggleButton
                        {
                            IsChecked = expanded,
                            HorizontalAlignment = HorizontalAlignment.Stretch,
                            HorizontalContentAlignment = HorizontalAlignment.Left
                        };
                        void Update()
                        {
                            bool show = section.IsChecked == true;
                            section.Content = Label($"{(show ? "⌄" : "›")}  {name} · {unit}");
                            scroller.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                        }
                        section.Click += (_, _) => Update();
                        Update();
                        AutomationProperties.SetAutomationId(section, "Records.Script." + key + ".Toggle");
                        AutomationProperties.SetName(section, name);
                        var row = new Grid { ColumnSpacing = 6 };
                        row.ColumnDefinitions.Add(new ColumnDefinition());
                        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                        Grid.SetColumn(copy, 1);
                        copy.VerticalAlignment = VerticalAlignment.Center;
                        row.Children.Add(section);
                        row.Children.Add(copy);
                        panel.Children.Add(row);
                        panel.Children.Add(scroller);
                    }
                    Block("source", "Source (SCTX)", true);
                    Block("decompiled", "Decompiled (SCDA)");
                    Block("compiled", "Compiled bytes (SCDA)");
                    Block("variables", "Variables");
                    Block("objects", "Referenced objects");
                    Block("external", "External variables");
                    foreach (var pair in script.Facts) { panel.Children.Add(ExplorePropertyRow.Text(pair[0], pair[1])); }
                }
                catch (Exception ex)
                {
                    panel.Children.Clear();
                    panel.Children.Add(Label(ex.Message));
                    panel.Children.Add(Command("Retry", () => _ = LoadAsync()));
                }
            }
            _ = LoadAsync();
        }
    }
}
