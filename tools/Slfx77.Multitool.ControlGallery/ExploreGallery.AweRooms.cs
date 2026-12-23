// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.ControlGallery.Worlds;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Worlds;
using Item = Slfx77.Multitool.ControlGallery.Worlds.AweReviewWorldSource.Item;
using Format = Slfx77.Multitool.ControlGallery.Worlds.AweRoomExport.Format;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private RoomPanels? _roomPanels;

    private sealed class RoomPanels : IWorldViewerPanelProvider, IDisposable
    {
        private readonly ExploreGallery _gallery;
        private readonly WorldViewerHost _host;
        private readonly AweReviewWorldSource _source;
        private readonly AweRoomExport _rooms;
        private CancellationTokenSource? _job;
        private bool _disposed;

        internal RoomPanels(ExploreGallery gallery, WorldViewerHost host, string folder, string key, AweReviewWorldSource source)
        {
            _gallery = gallery;
            _host = host;
            _source = source;
            _rooms = new AweRoomExport(folder, key);
            host.EntryChanged += EntryChanged;
        }

        private void EntryChanged(object? sender, WorldEntryChangedEventArgs args)
        {
            Cancel();
            _job = null;
        }

        public void Cancel() => _job?.Cancel();

        public void Dispose()
        {
            _disposed = true;
            Cancel();
            _host.EntryChanged -= EntryChanged;
            _host.SetPanelProvider(null);
        }

        public FrameworkElement? GetInspectionContent(WorldViewerSelectionEventArgs selection) => null;

        public FrameworkElement? GetPanel(WorldViewerPanelSlot slot, WorldViewerMode mode, WorldEntry? entry)
        {
            if (_rooms.Find(entry?.Id) is not { } item)
            {
                return null;
            }
            return slot switch
            {
                WorldViewerPanelSlot.Export => Export(item),
                WorldViewerPanelSlot.Settings => Settings(item),
                _ => null
            };
        }

        private static ComboBox Choice(string key, string header, string[] items, int selected = 0)
        {
            var combo = new ComboBox
            {
                Header = header,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                ItemsSource = items,
                SelectedIndex = selected
            };
            AutomationProperties.SetAutomationId(combo, "Map.Room." + key);
            return combo;
        }

        private StackPanel Settings(Item item)
        {
            var model = _rooms.Model(item);
            var depth = Choice("Depth", "Depth order", ["Largest in front", "Smallest in front"], _source.Options.Reverse ? 1 : 0);
            var message = Label($"{model.Width} × {model.Height} px · {model.Layers.Length} bodies", "ExploreMetadataStyle");
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            foreach (string name in new[] { "All", "None", "Invert" })
            {
                var button = new Button { Content = name };
                AutomationProperties.SetName(button, name + " · room bodies");
                button.Click += (_, _) =>
                {
                    foreach (var layer in model.Ordered(false))
                    {
                        string id = "body-" + layer.Offset;
                        _host.Map.SetLayerVisibility(id, name == "All" || (name == "Invert" && !_host.Map.VisibleLayers.Contains(id)));
                    }
                };
                actions.Children.Add(button);
            }
            void Enable(bool enabled)
            {
                depth.IsEnabled = enabled;
                foreach (Button button in actions.Children)
                {
                    button.IsEnabled = enabled;
                }
            }
            Enable(model.Layers.Length > 0);
            bool changing = false;
            depth.SelectionChanged += async (_, _) =>
            {
                if (changing || _disposed)
                {
                    return;
                }
                changing = true;
                Enable(false);
                var previous = _source.Options;
                _source.Options = new(item.Id, depth.SelectedIndex == 1, _host.Map.VisibleLayers.ToHashSet());
                try
                {
                    if (!await _host.RefreshCurrentEntryAsync())
                    {
                        _source.Options = previous;
                    }
                }
                catch (OperationCanceledException) { _source.Options = previous; }
                catch (Exception e) { _source.Options = previous; message.Text = e.Message; }
                finally
                {
                    depth.SelectedIndex = _source.Options.Reverse ? 1 : 0;
                    Enable(true);
                    changing = false;
                }
            };
            return Column(Label("Room bodies"), actions, depth, message);
        }

        private StackPanel Export(Item item)
        {
            var format = Choice("Format", "Format", ["Room PNG", "Scene TXT", "Scene JSON", "Walk grids and tile maps"]);
            var scope = Choice("Scope", "Scope", ["Selected room", "All scenes in source"]);
            var replace = new CheckBox { Content = "Overwrite existing files" };
            var run = new Button { Content = "Export" };
            var cancel = new Button { Content = "Cancel", IsEnabled = false };
            var summary = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetAutomationId(run, "Map.Room.Export");
            AutomationProperties.SetAutomationId(status, "Map.Room.Result");
            void Update()
            {
                bool all = scope.SelectedIndex == 1;
                var plan = _rooms.Plan(item, all, (Format)format.SelectedIndex);
                string count = plan.Files.Count == 1 ? "1 file" : $"{plan.Files.Count} files";
                string skips = plan.Skipped == 1 ? "1 scene skipped" : $"{plan.Skipped} scenes skipped";
                summary.Text = $"{count} · {skips}\n" +
                    (all ? "Uses all room art in the chosen depth order. Includes available chapter reports." :
                     format.SelectedIndex == 0 ? "Visible art at room size. Camera and walk grids are excluded." :
                     "Original scene data, independent of layer visibility.");
                run.IsEnabled = plan.Files.Count > 0;
                status.Text = "";
            }
            format.SelectionChanged += (_, _) => Update();
            scope.SelectionChanged += (_, _) => Update();
            cancel.Click += (_, _) => Cancel();
            run.Click += async (_, _) =>
            {
                if (_job is not null || _disposed)
                {
                    return;
                }
                using var job = _job = new CancellationTokenSource();
                var token = job.Token;
                bool all = scope.SelectedIndex == 1;
                bool reverse = _source.Options.Reverse;
                var visible = all ? null : _host.Map.VisibleLayers.ToHashSet();
                var plan = _rooms.Plan(item, all, (Format)format.SelectedIndex);
                run.IsEnabled = replace.IsEnabled = format.IsEnabled = scope.IsEnabled = false;
                cancel.IsEnabled = true;
                int saved = 0, skipped = plan.Skipped, failed = 0;
                string? lastError = null;
                try
                {
                    var destination = await _gallery._picker.PickFolderAsync();
                    token.ThrowIfCancellationRequested();
                    if (destination is null) { status.Text = "Export canceled."; return; }
                    foreach (var file in plan.Files)
                    {
                        token.ThrowIfCancellationRequested();
                        status.Text = $"{saved + skipped + failed - plan.Skipped + 1} of {plan.Files.Count} · {file.Name}";
                        try
                        {
                            var bytes = await _rooms.RenderAsync(file, reverse, visible, token);
                            if (await SaveOriginalAsync(destination, file.Name, bytes, replace.IsChecked == true, token))
                            {
                                saved++;
                            }
                            else
                            {
                                skipped++;
                            }
                        }
                        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                        {
                            failed++;
                            lastError = file.Name + " · " + e.Message;
                        }
                    }
                    status.Text = $"Saved {saved} · Skipped {skipped} · Failed {failed}" + (lastError is null ? "" : "\n" + lastError);
                }
                catch (OperationCanceledException) { status.Text = $"Canceled · Saved {saved}"; }
                catch (Exception e) { status.Text = e.Message; }
                finally
                {
                    if (ReferenceEquals(_job, job))
                    {
                        _job = null;
                    }
                    run.IsEnabled = replace.IsEnabled = format.IsEnabled = scope.IsEnabled = true;
                    cancel.IsEnabled = false;
                }
            };
            Update();
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            actions.Children.Add(run);
            actions.Children.Add(cancel);
            return Column(format, scope, summary, replace, actions, status);
        }
    }
}
