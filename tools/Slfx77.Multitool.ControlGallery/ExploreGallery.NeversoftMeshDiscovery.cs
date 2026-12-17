// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;
internal sealed record NmtBankChoice(string Id, string Kind, string Path);
internal sealed record NmtBankClip(string Name, string Duration, bool Matches, bool Pose, string? MediaId);
internal sealed record NmtBank(NmtBankClip[] Clips, int[] Initial, Dictionary<string, int[]> Pickers);
internal sealed record NmtDiscoveryRow(bool Discoverable, int? TargetBones, string Status, string? Model, string? ExportDiagnostic);
internal sealed record NmtDiscovery(NmtBankChoice[] Choices, Dictionary<string, NmtDiscoveryRow> Rows);
internal sealed partial class ExploreGallery
{
    private sealed partial class NmtMeshPane
    {
        private sealed class BankState(NmtBank bank)
        {
            public NmtBank Bank { get; } = bank;
            public SortedSet<int> Admitted { get; } = new(bank.Initial);
            public HashSet<int> Checked { get; } = bank.Initial.Where(i => bank.Clips[i].Matches).ToHashSet();
            public int? Active { get; set; }
            public string Query { get; set; } = "";
            public int Page { get; set; }
        }

        private readonly Dictionary<string, BankState> _banks = [];
        private readonly NmtDiscovery _discovery;
        private NmtDiscoveryRow? Discovery(NmtMeshRow? row) => row is null ? null : _discovery.Rows.GetValueOrDefault(row.Reference);
        private BankState? BankFor(NmtMeshRow row)
        {
            if (_banks.TryGetValue(row.Reference, out var existing))
                return existing;
            if (Discovery(row)?.Model is not string model)
                return null;
            using var file = File.OpenRead(Path.Combine(_root, "neversoft-mesh-discovery", model));
            using var stream = new GZipStream(file, CompressionMode.Decompress);
            var bank = JsonSerializer.Deserialize<NmtBank>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Could not open the animation bank.");
            if (row.Reference == Skater)
            {
                // These loose files only received header probes. All seven decode to 11 bones.
                foreach (int index in bank.Pickers["crowd-folder"])
                    bank.Clips[index] = bank.Clips[index] with { Matches = false };
            }
            return _banks[row.Reference] = new BankState(bank);
        }

        private IEnumerable<int> ExportIndices(BankState bank) =>
            bank.Checked.Where(i => !_hidePoses || !bank.Bank.Clips[i].Pose).Order();

        private void AnimationsPanel(NmtMeshRow? row)
        {
            var source = Discovery(row);
            var state = row is null ? null : BankFor(row);
            _options.Children.Add(_surfaces.Panel);
            _options.Children.Add(Label("Character animations", "ExploreSectionHeadingStyle"));
            if (source?.Discoverable != true)
            {
                _options.Children.Add(Label(source?.Status ?? "Select a character to inspect its clips."));
                return;
            }
            var clips = state?.Bank.Clips ?? [];
            var admitted = state?.Admitted ?? [];
            int matches = admitted.Count(i => clips[i].Matches);
            int mismatches = admitted.Count - matches;
            string status = $"{matches:N0} matching";
            if (mismatches > 0)
                status += $" · {mismatches:N0} incompatible" + (_showAll ? " shown dimmed" : " hidden");
            _options.Children.Add(Label(status));
            if (source?.TargetBones is int bones)
                _options.Children.Add(Label($"{bones} bones"));
            foreach (string kind in new[]
            {
                "folder",
                "archive"
            }

            )
            {
                var picker = new Button
                {
                    Content = "Add " + kind + "…",
                    IsEnabled = state is not null && _job is null
                };
                picker.Click += (_, _) =>
                {
                    var menu = new MenuFlyout();
                    foreach (var choice in _discovery.Choices.Where(c => c.Kind == kind))
                    {
                        var item = new MenuFlyoutItem
                        {
                            Text = choice.Path
                        };
                        item.Click += (_, _) =>
                        {
                            foreach (var index in state!.Bank.Pickers[choice.Id])
                                if (state.Admitted.Add(index) && clips[index].Matches)
                                    state.Checked.Add(index);
                            state.Query = "";
                            state.Page = 0;
                            Panel();
                        };
                        menu.Items.Add(item);
                    }

                    menu.ShowAt(picker);
                };
                _options.Children.Add(picker);
            }

            var filter = Options("NMT.Mesh.Clips.Filter", "Animation filter", ["All animations", "Hide single-frame poses"]);
            filter.SelectedIndex = _hidePoses ? 1 : 0;
            filter.SelectionChanged += (_, _) =>
            {
                _hidePoses = filter.SelectedIndex == 1;
                if (state is not null)
                    state.Page = 0;
                Panel();
            };
            _options.Children.Add(filter);
            var showAll = new CheckBox
            {
                Content = "Show all",
                IsChecked = _showAll
            };
            showAll.Click += (_, _) =>
            {
                _showAll = showAll.IsChecked == true;
                if (state is not null)
                    state.Page = 0;
                Panel();
            };
            var shot = new CheckBox
            {
                Content = "One shot",
                IsChecked = _oneShot
            };
            shot.Click += (_, _) =>
            {
                _oneShot = shot.IsChecked == true;
            };
            showAll.IsEnabled = shot.IsEnabled = filter.IsEnabled = _job == null;
            _options.Children.Add(ToolBar(showAll, shot));
            if (state is not null)
            {
                var search = new AutoSuggestBox { PlaceholderText = "Find a clip", Text = state.Query, QueryIcon = new SymbolIcon(Symbol.Find) };
                search.QuerySubmitted += (_, args) =>
                {
                    state.Query = args.QueryText.Trim();
                    state.Page = 0;
                    Panel();
                };
                _options.Children.Add(search);
                var summary = Label($"{ExportIndices(state).Count()} checked for export");
                if (state.Query.Length > 0)
                {
                    var clearChecks = Command("Clear checks", () =>
                    {
                        state.Checked.Clear();
                        Sync();
                        Panel();
                    });
                    clearChecks.IsEnabled = _job == null && state.Checked.Count > 0;
                    ToolTipService.SetToolTip(clearChecks, "Clear every clip check, including filtered results.");
                    _options.Children.Add(ToolBar(summary, clearChecks));
                }
                else _options.Children.Add(summary);
                if (row?.Reference == Skater && state.Admitted.Any(i => !clips[i].Matches && clips[i].Name.StartsWith("Crowd_A", StringComparison.Ordinal)))
                    _options.Children.Add(Label("Crowd clips have 11 bones. This skater uses 29.", "ExploreMetadataStyle"));
            }
            var visible = admitted.Where(i => (_showAll || clips[i].Matches) && (!_hidePoses || !clips[i].Pose) &&
                clips[i].Name.Contains(state?.Query ?? "", StringComparison.OrdinalIgnoreCase)).ToArray();
            var all = new Button
            {
                Content = "Select all",
                IsEnabled = visible.Any(i => clips[i].Matches) && _job is null
            };
            var none = new Button
            {
                Content = "Select none",
                IsEnabled = state != null && visible.Any(state.Checked.Contains) && _job is null
            };
            all.Click += (_, _) =>
            {
                state!.Checked.UnionWith(visible.Where(i => clips[i].Matches));
                Sync();
                Panel();
            };
            none.Click += (_, _) =>
            {
                state!.Checked.ExceptWith(visible);
                Sync();
                Panel();
            };
            _options.Children.Add(ToolBar(all, none));
            const int pageSize = 32;
            int page = Math.Min(state?.Page ?? 0, Math.Max(0, (visible.Length - 1) / pageSize));
            if (visible.Length > pageSize)
            {
                var previous = new Button
                {
                    Content = "Previous",
                    IsEnabled = page > 0
                };
                var next = new Button
                {
                    Content = "Next",
                    IsEnabled = (page + 1) * pageSize < visible.Length
                };
                previous.Click += (_, _) =>
                {
                    state!.Page = page - 1;
                    Panel();
                };
                next.Click += (_, _) =>
                {
                    state!.Page = page + 1;
                    Panel();
                };
                _options.Children.Add(ToolBar(previous, next));
                _options.Children.Add(Label($"{page * pageSize + 1}–{Math.Min(visible.Length, (page + 1) * pageSize)} of {visible.Length}"));
            }

            foreach (var index in visible.Skip(page * pageSize).Take(pageSize))
            {
                var c = clips[index];
                var box = new CheckBox
                {
                    Content = row?.Reference == Skater ? c.Duration : c.Name + "   " + c.Duration,
                    IsEnabled = c.Matches && _job is null,
                    IsChecked = state!.Checked.Contains(index)
                };
                box.Click += (_, _) =>
                {
                    if (box.IsChecked == true)
                        state.Checked.Add(index);
                    else
                        state.Checked.Remove(index);
                    Sync();
                    Panel();
                };
                if (row?.Reference == Skater)
                {
                    var active = state.Active == index || (state.Active == null && c.MediaId != null);
                    var preview = new Button
                    {
                        Content = Label(Path.GetFileNameWithoutExtension(c.Name).Replace("skater_m_", "", StringComparison.Ordinal) +
                            (c.Name.Contains("::", StringComparison.Ordinal) ? " · archive" : " · folder")),
                        IsEnabled = c.Matches && _job is null,
                        HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch
                    };
                    if (active) preview.Style = StyleFor("AccentButtonStyle");
                    ToolTipService.SetToolTip(preview, c.Name);
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, "Export " + c.Name);
                    preview.Click += (_, _) =>
                    {
                        state.Active = c.MediaId == null ? index : null;
                        SelectionChanged();
                    };
                    box.MinWidth = 0;
                    var line = new Grid { ColumnSpacing = 4 };
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = Microsoft.UI.Xaml.GridLength.Auto });
                    line.ColumnDefinitions.Add(new ColumnDefinition());
                    Grid.SetColumn(preview, 1);
                    line.Children.Add(box);
                    line.Children.Add(preview);
                    _options.Children.Add(line);
                }
                else _options.Children.Add(box);
            }

            bool external = row?.Reference == Skater && state != null &&
                ExportIndices(state).Any(i => clips[i].MediaId == null);
            if (external)
                _options.Children.Add(Label("For external clips, import the GLB into Blender.", "ExploreMetadataStyle"));
            foreach (var(format, name)in new[]
            {
                ("glb", "Export animated GLB"),
                ("blend", "Export animated Blender")
            }

            )
            {
                var button = new Button
                {
                    Content = name,
                    IsEnabled = state is not null && ExportIndices(state).Any() && _job is null &&
                                !(external && format == "blend")
                };
                button.Click += (_, _) => Start(async token =>
                {
                    if (source?.ExportDiagnostic is string diagnostic)
                        throw new InvalidDataException(diagnostic);
                    if (row is not null && ExportTracks(row, format) is { } tracks)
                    {
                        var target = await _gallery._picker.PickSaveFileAsync(SkaterOutput, "GLB", [".glb"], token);
                        if (target is null) return;
                        await SaveSkaterAsync(row, tracks, target, true, token);
                        _feedback.Text = $"Saved {tracks.Length} clips in {Path.GetFileName(target)}";
                        return;
                    }
                    if (row is null || AnimatedOutput(row, format)is not { } selected)
                        throw new InvalidDataException("For external clips, export GLB and import it in Blender. Direct Blender conversion requires Neversoft Multitool.");
                    var path = await _gallery._picker.PickSaveFileAsync(selected.File, format, ["." + format], token);
                    if (path is not null)
                    {
                        await SaveAnimatedAsync(selected, path, true, token);
                        _feedback.Text = "Saved " + Path.GetFileName(path);
                    }
                });
                _options.Children.Add(button);
            }
        }
    }
}
