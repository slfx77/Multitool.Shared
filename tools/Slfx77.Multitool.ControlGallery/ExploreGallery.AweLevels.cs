// SPDX-License-Identifier: 0BSD
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Presentation;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private LevelPanels? _levelPanels;

    private sealed class LevelPanels : IWorldViewerPanelProvider, IDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly WorldViewerHost _host;
        private readonly AweReviewWorldSource _source;
        private readonly AweReviewLevel.Story _story;
        private readonly string _directory;
        private readonly LayerSelection _layers = new();
        private readonly LayerSelectionControl _chooser = new() { UseSharedLabels = true };
        private readonly ComboBox _progress;
        private readonly TextBlock _summary = Label("", "ExploreMetadataStyle");
        private readonly TextBlock _snapshot = Label("");
        private readonly ContentControl _settings = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        private readonly ContentControl _export = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
        private readonly TextBox _search = new() { PlaceholderText = "Find an entity", MinWidth = 0 };
        private readonly ListView _rows = new() { MaxHeight = 224, DisplayMemberPath = nameof(EntityRow.Caption) };
        private readonly TextBlock _position = Label("", "ExploreMetadataStyle");
        private readonly CheckBox _active = ToolCheck("In this story only", false);
        private CancellationTokenSource? _job;
        private bool _updating;
        private bool _disposed;

        public LevelPanels(ExploreGallery gallery, WorldViewerHost host, string folder, AweReviewWorldSource source,
            AweReviewLevel.Story story)
        {
            _gallery = gallery;
            _host = host;
            _directory = Path.Combine(folder, "level1");
            _source = source;
            _story = story;
            _progress = Options("Maps.Level.Story", "Story progress",
                ["Whole story", .. story.Gates.Select(g => $"Story {g}")]);
            _progress.Header = "Story progress";
            AutomationProperties.SetAutomationId(_summary, "Maps.Level.Count");
            AutomationProperties.SetName(_search, "Find an entity");
            AutomationProperties.SetName(_rows, "Level entities");
            RestoreOptions();
            _chooser.Initialize(_layers, gallery._localization, "Levels.Layers");
            _chooser.UserSelectionChanged += Changed;
            _progress.SelectionChanged += Changed;
            _search.TextChanged += (_, _) => FindEntities();
            _active.Click += (_, _) => FindEntities();
            _rows.SelectionChanged += (_, _) =>
            {
                if (_rows.SelectedItem is not EntityRow row) return;
                var entity = _story.Entities[row.Index];
                _position.Text = $"{entity.Name}\nPosition: {string.Join(", ", entity.Position.Select(n => $"{n:0.##}"))}\n" +
                    $"Story progress: {string.Join(", ", entity.Gates)}";
            };
            var browse = new Expander
            {
                Header = "Scenario entities", HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = Column(_search, _active, _rows, _position)
            };
            var reset = Command("Reset scenario", () =>
            {
                RestoreOptions(new AweReviewLevel());
                Changed(this, EventArgs.Empty);
            });
            _settings.Content = Column(Label("Scenario layers", "BodyStrongTextBlockStyle"), _chooser,
                _progress, _summary, reset, browse);
            _export.Content = ExportPanel();
            Display();
        }

        private sealed record EntityRow(int Index, string Caption);

        private void FindEntities()
        {
            var term = _search.Text.Trim();
            _position.Text = "";
            _rows.ItemsSource = _story.Entities.Select((entity, index) => new EntityRow(index, $"{index} · {entity.Name}"))
                .Where(row => row.Caption.Contains(term, StringComparison.OrdinalIgnoreCase) &&
                    (_active.IsChecked != true || _source.LevelOptions.Active(_story.Entities[row.Index]))).ToArray();
            if (_rows.Items.Count == 0) _position.Text = "No matching entities.";
        }

        private void RestoreOptions(AweReviewLevel? value = null)
        {
            _updating = true;
            var s = value ?? _source.LevelOptions;
            _layers.ReplaceOptions([
                new("Entities", DocumentText.Raw("Entities"), s.Entities),
                new("Icons", DocumentText.Raw("Editor icons"), s.Icons),
                new("Collision", DocumentText.Raw("Collision volumes"), s.Collision),
                new("Sky", DocumentText.Raw("Sky"), s.Sky)
            ]);
            _progress.SelectedIndex = s.Gate is int gate ? Array.IndexOf(_story.Gates, gate) + 1 : 0;
            _updating = false;
        }

        private void Display()
        {
            var current = _source.LevelOptions;
            _summary.Text = current.Summary(_story);
            var selected = new[] { ("Entities", current.Entities), ("Editor icons", current.Icons),
                ("Collision volumes", current.Collision), ("Sky", current.Sky) }.Where(x => x.Item2).Select(x => x.Item1);
            _snapshot.Text = $"Level1 · {_progress.SelectedItem}\n" +
                (_layers.SelectedCount == 0 ? "Terrain only" : string.Join(", ", selected));
            FindEntities();
        }

        private async void Changed(object? sender, object args)
        {
            if (_updating || _disposed || _progress.SelectedIndex < 0) return;
            var previous = _source.LevelOptions;
            var next = new AweReviewLevel(_layers.IsSelected("Entities"), _layers.IsSelected("Icons"),
                _layers.IsSelected("Collision"), _layers.IsSelected("Sky"),
                _progress.SelectedIndex == 0 ? null : _story.Gates[_progress.SelectedIndex - 1]);
            if (next == previous) return;
            _source.LevelOptions = next;
            _settings.IsEnabled = _export.IsEnabled = false;
            _summary.Text = "Updating level…";
            bool applied = false;
            try
            {
                applied = await _host.RefreshCurrentEntryAsync();
            }
            catch (OperationCanceledException) { }
            catch (Exception error) { System.Diagnostics.Trace.TraceError("Level preview: {0}", error); }
            finally
            {
                if (!_disposed)
                {
                    if (!applied)
                    {
                        _source.LevelOptions = previous;
                        RestoreOptions();
                    }
                    Display();
                    if (!applied) _summary.Text = "Could not apply the changes. Previous settings restored.";
                    _settings.IsEnabled = _export.IsEnabled = true;
                }
            }
        }

        private StackPanel ExportPanel()
        {
            var format = Options("Maps.Level.Output", "Output", ["Current settings (JSON)", "Prepared GLB"]);
            format.Header = "Output";
            var preserve = ToolCheck("Preserve scene and actor animations", true);
            var replace = ToolCheck("Replace existing output file", false);
            var help = Label("", "ExploreMetadataStyle");
            var status = Label("", "ExploreMetadataStyle");
            var save = new Button();
            var cancel = Command("Cancel", Cancel);
            AutomationProperties.SetAutomationId(preserve, "Maps.Level.PreserveScene");
            AutomationProperties.SetAutomationId(save, "Maps.Level.Save");
            void Update()
            {
                var plan = format.SelectedIndex == 0;
                help.Text = plan ? "Save the layer and story choices for review. No model is written."
                    : "This example uses the default layers and whole story. Changes in Settings apply to the preview only.";
                save.Content = plan ? "Save settings" : "Save example GLB";
                cancel.IsEnabled = _job is not null;
                save.IsEnabled = format.IsEnabled = preserve.IsEnabled = replace.IsEnabled = _job is null;
            }
            format.SelectionChanged += (_, _) => { status.Text = ""; Update(); };
            save.Click += async (_, _) =>
            {
                if (_job is not null || _disposed) return;
                using var pending = _job = new CancellationTokenSource();
                var token = pending.Token;
                var selection = _source.LevelOptions;
                var plan = format.SelectedIndex == 0;
                var scene = preserve.IsChecked == true;
                var overwrite = replace.IsChecked == true;
                var file = scene ? "preserved.glb" : "flat.glb";
                var name = plan ? "level1-settings.json" : "level1-" + file;
                Update();
                status.Text = "Choose an output folder…";
                try
                {
                    var destination = await _gallery._picker.PickFolderAsync();
                    token.ThrowIfCancellationRequested();
                    if (destination is null) { status.Text = "Canceled."; return; }
                    byte[] bytes = plan ? JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        source = "omt/level1.omt", scenario = "Level1.gam",
                        entities = selection.Entities, icons = selection.Icons, collision = selection.Collision,
                        sky = selection.Sky, storyProgress = selection.Gate, preserveScene = scene
                    }) : await File.ReadAllBytesAsync(Path.Combine(_directory, file), token);
                    status.Text = await SaveOriginalAsync(destination, name, bytes, overwrite, token)
                        ? $"Saved {name} · {bytes.Length:N0} bytes" : $"{name} already exists. File skipped.";
                }
                catch (OperationCanceledException) { status.Text = "Canceled."; }
                catch (Exception error) { status.Text = error.Message; }
                finally
                {
                    _job = null;
                    if (!_disposed) Update();
                }
            };
            Update();
            return Column(Label("Current preview", "BodyStrongTextBlockStyle"), _snapshot, format, preserve,
                help, replace, ToolBar(save, cancel), status);
        }

        public FrameworkElement? GetInspectionContent(WorldViewerSelectionEventArgs selection) => null;

        public FrameworkElement? GetPanel(WorldViewerPanelSlot slot, WorldViewerMode mode, WorldEntry? entry) =>
            entry?.Id == "level1" && mode == WorldViewerMode.Scene3D
                ? slot switch { WorldViewerPanelSlot.Export => _export, WorldViewerPanelSlot.Settings => _settings, _ => null }
                : null;

        public void Cancel() => _job?.Cancel();

        public void Dispose()
        {
            _disposed = true;
            Cancel();
            _chooser.UserSelectionChanged -= Changed;
            _progress.SelectionChanged -= Changed;
            _chooser.Dispose();
            _host.SetPanelProvider(null);
        }
    }
}
