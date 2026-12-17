// SPDX-License-Identifier: 0BSD
using System.IO.Compression;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Media.Models.Import;
using Slfx77.Multitool.WinUI.Direct3D12;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Tables;
using Windows.Media.Core;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed record LinkedSound(string Path, string Url);
    private sealed record LinkedForm(string Id, string Type, string Name, string Editor, string? SoundPath, LinkedSound[]? Audio);
    private sealed record LinkedFile(string Path, string? Archive, int? Stored, CheckedMeshArtifact? Model);
    private sealed record RecordLinks(Dictionary<string, LinkedForm> Records, Dictionary<string, LinkedFile> Assets,
        Dictionary<string, string[][]> Links)
    {
        internal static RecordLinks Load()
        {
            using var stream = typeof(ExploreGallery).Assembly.GetManifestResourceStream("RecordLinks")!;
            using var gzip = new GZipStream(stream, CompressionMode.Decompress);
            var catalog = JsonSerializer.Deserialize<RecordLinks>(gzip, JsonSerializerOptions.Web)!;
            foreach (var (id, form) in ActorInventorySample.Current.Value.Forms)
            {
                catalog.Records.TryAdd(id, new LinkedForm(id, form.Type, form.Name, form.Editor, null, null));
            }
            return catalog;
        }

        internal string Name(string id) => Records.TryGetValue(id, out var form)
            ? !string.IsNullOrEmpty(form.Name) ? form.Name : !string.IsNullOrEmpty(form.Editor) ? form.Editor : id
            : Path.GetFileName(id);

        internal string Group(string[] edge) => Assets.ContainsKey(edge[1]) ? "Files"
            : Records.GetValueOrDefault(edge[1])?.Type == "SOUN" ? "Sounds"
            : edge[0] switch
            {
                "Used by" => "Used by", "Placement" => "Placements", "Faction" => "Factions", "AI package" => "AI packages",
                var caption when caption.StartsWith("Inventory", StringComparison.Ordinal) => "Inventory", _ => "Record links"
            };
    }

    private readonly Lazy<RecordLinks> _recordLinks = new(RecordLinks.Load);
    private static readonly string[] RecordGroups = ["Files", "Sounds", "Record links", "Inventory", "Factions", "AI packages", "Used by", "Placements"];

    private sealed partial class RecordInspector(ExploreGallery gallery, BrowserWorkspace view)
    {
        private Table _table = null!;
        private ItemTableBinding<Row> _binding = null!;
        private readonly Dictionary<string, HashSet<string>> _hidden = [];
        private Row? _row;
        private BrowserWorkspace WorkspacePanel => view;
        private ExploreGallery Owner => gallery;
        private string _page = "Details";
        private RecordLinks Catalog => gallery._recordLinks.Value;

        public void Bind(Table table, ItemTableBinding<Row> binding)
        {
            _table = table;
            _binding = binding;
            binding.ContextRequested += RowMenu;
            _prefix = "";
            if (!_hidden.TryGetValue(table.Label, out var hidden))
            {
                string[] optional = table.Label switch
                {
                    "Weapons" => ["Editor ID", "Critical damage", "Ammo", "Range"],
                    "Actors" => ["Editor ID", "Template", "Voice type"],
                    _ => []
                };
                _hidden.Add(table.Label, hidden = [.. optional]);
            }

            if (Simple) return;
            for (var i = 0; i < table.Columns.Length; i++)
                binding.SetColumnHidden("column" + i, hidden.Contains(table.Columns[i]));
        }

        public void Select(Row? row)
        {
            if (_changingView) return;
            _row = row;
            _target = null;
            Draw();
        }

        private void Draw(bool replace = false)
        {
            Remember(replace);
            UpdateStatus();
            var tabs = new SelectorBar();
            foreach (var name in new[] { "Details", "Links", "Columns" })
            {
                var tab = new SelectorBarItem { Text = name, Style = StyleFor("ExploreInlineTabStyle") };
                AutomationProperties.SetAutomationId(tab, "Records." + name);
                tabs.Items.Add(tab);
                if (_page == name) tabs.SelectedItem = tab;
            }
            tabs.SelectionChanged += (_, _) =>
            {
                if (tabs.SelectedItem is not { } tab || _page == tab.Text) return;
                _page = tab.Text; _target = null; Draw();
            };
            view.InspectorHeader = tabs;
            var body = new StackPanel { Spacing = 6 };
            view.InspectorContent = Scroll(body);
            if (_page == "Columns") { Columns(body); return; }
            if (_row is null) { body.Children.Add(Label("Select a record to inspect it.")); return; }
            string id = _row.Fields.First(pair => pair[0] == "Form ID")[1];
            if (_target is { } target)
            {
                Target(body, target);
                return;
            }
            body.Children.Add(Label(_row.Title, "ExploreSectionHeadingStyle"));
            body.Children.Add(Label(_row.Subtitle, "ExploreMetadataStyle"));
            if (_table.Label == "Scripts")
            {
                ScriptDetails(body, id, _page == "Links");
                return;
            }
            var terminal = _table.Label == "Terminals" ? gallery.TerminalSources?["nv"].Terminals.FirstOrDefault(t => t.Id == id) : null;
            if (_page == "Links")
            {
                if (terminal is null || Catalog.Links.GetValueOrDefault(id) is { Length: > 0 }) Groups(body, id);
                if (terminal is not null) TerminalDetails(body, terminal, linksOnly: true);
                return;
            }
            if (Catalog.Links.GetValueOrDefault(id)?.FirstOrDefault(e => e[0] == "Script") is { } edge)
            {
                ScriptLink(body, edge[1]);
            }
            if (_table.Label == "Actors")
            {
                body.Children.Add(Command("Open in Actors", () =>
                {
                    if (gallery._tabs.TrySelect("Actors")) { gallery._actorBrowser.OpenActor(id); }
                }));
            }
            if (terminal is not null) body.Children.Add(TerminalLayoutLink(terminal));
            if (Catalog.Links.TryGetValue(id, out var links) && links.Length != 0)
                body.Children.Add(Command($"View linked resources ({links.Length})", () => { _page = "Links"; Draw(); }));
            if (terminal is not null) TerminalDetails(body, terminal, linksOnly: false);
            else DrawFields(body, _row, id);
        }

        private void Columns(StackPanel body)
        {
            var hidden = _hidden[_table.Label];
            var boxes = new List<CheckBox>();
            body.Children.Add(Label("Columns", "ExploreSectionHeadingStyle"));
            if (Simple) body.Children.Add(Label("These columns appear in Detailed view.", "ExploreMetadataStyle"));
            foreach (var (name, index) in _table.Columns.Select((name, index) => (name, index)))
            {
                var box = new CheckBox { Content = name, IsChecked = !hidden.Contains(name) };
                boxes.Add(box);
                box.Click += (_, _) =>
                {
                    if (box.IsChecked == true) hidden.Remove(name); else hidden.Add(name);
                    if (!Simple) _binding.SetColumnHidden("column" + index, hidden.Contains(name));
                    Enable();
                };
                body.Children.Add(box);
            }
            Enable();
            void Enable() { foreach (var box in boxes) box.IsEnabled = box.IsChecked != true || boxes.Count - hidden.Count > 1; }
        }

        private void Follow(string target) { _target = target; Draw(); }

        private void Groups(StackPanel body, string id)
        {
            var edges = Catalog.Links.GetValueOrDefault(id) ?? [];
            if (edges.Length == 0) { body.Children.Add(Label("No further references in this sample.", "ExploreMetadataStyle")); return; }
            var lookup = edges.ToLookup(Catalog.Group);
            foreach (var name in RecordGroups.Where(lookup.Contains))
            {
                var set = lookup[name].ToArray();
                var expander = new Expander { Header = $"{name} ({set.Length})", HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch };
                void Populate()
                {
                    if (expander.Content is not null) return;
                    var list = new StackPanel();
                    foreach (var edge in set)
                    {
                        var button = new HyperlinkButton { Content = Label(Catalog.Name(edge[1])), HorizontalAlignment = HorizontalAlignment.Stretch };
                        AutomationProperties.SetName(button, Catalog.Name(edge[1]));
                        button.Click += (_, _) => Follow(edge[1]);
                        string caption = name is "Used by" or "Placements" ? Catalog.Records[edge[1]].Type : edge[0];
                        list.Children.Add(new ExplorePropertyRow(caption, button));
                    }
                    expander.Content = list;
                }
                expander.Expanding += (_, _) => Populate();
                if (name is "Files" or "Sounds" or "Record links") { Populate(); expander.IsExpanded = true; }
                body.Children.Add(expander);
            }
        }

        private void Target(StackPanel body, string id)
        {
            if (_table.Label == "Terminals" && id.StartsWith(NotePrefix, StringComparison.Ordinal)
                && gallery.TerminalSources?["nv"] is { } terminals && terminals.Notes.TryGetValue(id[NotePrefix.Length..], out var note))
            {
                TerminalNoteDetails(body, terminals, note);
                return;
            }
            body.Children.Add(Label(Catalog.Name(id), "ExploreSectionHeadingStyle"));
            if (Catalog.Assets.TryGetValue(id, out var asset))
            {
                body.Children.Add(ExplorePropertyRow.Text("Path", asset.Path));
                body.Children.Add(ExplorePropertyRow.Text("Archive", asset.Archive ?? "Unresolved in the base archives"));
                if (asset.Stored is { } size) body.Children.Add(ExplorePropertyRow.Text("Stored size", $"{size:N0} bytes"));
                if (gallery.HasArtwork && asset.Model is { } model)
                    body.Children.Add(gallery.RecordModel(model));
                return;
            }
            if (_table.Label == "Actors" && ActorInventorySample.Current.Value.Forms.ContainsKey(id))
            {
                var actor = _row!.Fields.First(pair => pair[0] == "Form ID")[1];
                body.Children.Add(Command("Open actor inventory", () =>
                {
                    if (gallery._tabs.TrySelect("Actors")) { gallery._actorBrowser.OpenInventory(actor); }
                }));
            }
            var form = Catalog.Records[id];
            if (form.Type == "SCPT") { ScriptLink(body, id); }
            body.Children.Add(ExplorePropertyRow.Text("Form ID", form.Id));
            body.Children.Add(ExplorePropertyRow.Text("Record type", form.Type));
            body.Children.Add(ExplorePropertyRow.Text("Editor ID", form.Editor));
            if (form.SoundPath is { } path) body.Children.Add(ExplorePropertyRow.Text("Sound path", path));
            if (form.Audio is { Length: > 0 } sounds && gallery.HasArtwork)
            {
                var player = new MediaPlayerElement { AreTransportControlsEnabled = true, AutoPlay = false, MinHeight = 80 };
                var variants = new ComboBox { ItemsSource = sounds.Select(sound => Path.GetFileName(sound.Path)).ToArray() };
                AutomationProperties.SetName(variants, "Sound variant");
                MediaSource? source = null;
                void PlayVariant()
                {
                    player.Source = null;
                    source?.Dispose();
                    var path = Path.Combine(gallery._artwork!, "demo/models/record-links", sounds[variants.SelectedIndex].Url);
                    player.Source = source = MediaSource.CreateFromUri(new Uri(path));
                }
                variants.SelectionChanged += (_, _) => { if (variants.SelectedIndex >= 0 && player.IsLoaded) PlayVariant(); };
                variants.SelectedIndex = 0;
                player.Loaded += (_, _) => PlayVariant();
                player.Unloaded += (_, _) => { player.Source = null; source?.Dispose(); source = null; };
                body.Children.Add(variants);
                body.Children.Add(player);
            }
            Groups(body,id);
        }
    }

    private NativeScenePreview RecordModel(CheckedMeshArtifact artifact)
    {
        var preview = new NativeScenePreview { Height = 580, AutomationPrefix = "Records.Model" };
        preview.Loaded += async (_, _) =>
        {
            var owner = new CancellationTokenSource();
            var graphics = new Direct3D12Graphics();
            var presenter = new NativeScenePresenter(preview, graphics, _picker);
            presenter.SetPresentationActive(true);
            var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void Unloaded(object sender, RoutedEventArgs args) { owner.Cancel(); removed.TrySetResult(); }
            preview.Unloaded += Unloaded;
            try
            {
                await presenter.TryShowAsync(token => Task.Run<NativeScenePresentation?>(async () =>
                {
                    var bytes = await CheckedMeshOutput.ReadAsync(Path.Combine(_artwork!, "demo", "models", "record-links"), artifact, token);
                    var scene = SceneGlbImporter.Read(bytes, artifact.File, cancellationToken: token);
                    return new NativeScenePresentation(scene, scene, (bounds, aspect) => FrameReviewModel(bounds, aspect, null), scene.DefaultSceneIndex);
                },token), snapshot: null, cancellationToken: owner.Token);
                await removed.Task;
            }
            catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
            catch (Exception e) { if (!owner.IsCancellationRequested) preview.SetMessage(new Slfx77.Multitool.Core.Presentation.ScenePreviewMessage("Model unavailable", e.Message)); }
            finally
            {
                preview.Unloaded -= Unloaded;
                await presenter.DisposeAsync();
                graphics.Dispose();
                owner.Dispose();
            }
        };
        return preview;
    }
}
