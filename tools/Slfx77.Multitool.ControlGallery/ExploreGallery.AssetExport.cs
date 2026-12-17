// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private Asset[]? _exportSelection;
    private ArchiveAssets? _exportSource;
    private string[] _exportContainers = [];
    private bool _splitAssetMips, _buildAssetAtlas;
    private string? _assetDestination;
    private AssetRun? _previousRun;
    private StackPanel? _clipHost;
    private AssetVideoPreview? _exportClip;
    private double _clipStart, _clipEnd = ExcerptSeconds;
    private const double ExcerptSeconds = 4; // Duration of the review MP4, not the complete BIK.

    private void ShowExport()
    {
        // Search, navigation and view changes must not reset an unchanged plan or detach a running export.
        if (_assetOutput != null) return;
        var selection = BrowseFiles.Where(_checkedFiles.Contains).ToArray();
        if (_exportSelection != null && ReferenceEquals(_exportSource, _assetSource) &&
            _exportSelection.SequenceEqual(selection) && _checkedContainers.SetEquals(_exportContainers)) return;

        ReleaseExportClip();
        _exportSource = _assetSource;
        _exportSelection = selection;
        _exportContainers = [.. _checkedContainers];
        var panel = new AssetInspectorView("Archive extraction", "Export selection", "\uE74E");
        _exportHost.Children.Clear();
        _exportHost.Children.Add(panel);
        var body = panel.Body.Children;
        if (selection.Length == 0)
        {
            body.Add(Label("Check files in Details or Thumbnails to include them in the export."));
            if (_previousRun != null) body.Add(AssetRunResults(_previousRun));
            return;
        }

        if (_zoneAssets is not null)
        {
            ShowZoneExport(panel, selection);
            return;
        }
        var archive = _assetSource;
        var groups = selection.GroupBy(file => file.Kind).ToArray();
        var count = Label($"{selection.Length} {(selection.Length == 1 ? "item" : "items")} · " +
            $"{groups.Length} {(groups.Length == 1 ? "category" : "categories")}", "ExploreMetadataStyle");
        AutomationProperties.SetAutomationId(count, "Assets.Extract.Count");
        body.Add(count);
        if (archive != null) body.Add(Label(archive.Source.Name, "BodyStrongTextBlockStyle"));

        var plan = new StackPanel { Spacing = 6 };
        AutomationProperties.SetAutomationId(plan, "Assets.Extract.Plan");
        var controls = new Dictionary<string, ComboBox>();
        var formats = new StackPanel { Spacing = 6 };
        body.Add(formats);
        foreach (var group in groups)
        {
            var kind = group.Key;
            string[] choices = kind switch
            {
                "Texture" => ["Original", "DDS", "PNG"],
                "Papyrus" when group.All(f => f.Member?.Source != null && f.Member.Listing != null) =>
                    ["Original", "Source", "VM listing"],
                "Mesh" => ["Original", "GLB", "Blender", "Render PNG", "Turntable GIF"],
                "Image" => ["Original", "PNG", "DDS"],
                "Audio" => ["Original", "WAV", "MP3", "FLAC"],
                "Video" => ["Original", "MP4"],
                _ => ["Original"]
            };
            var caption = $"{kind} ({group.Count()})";
            var field = Options("Assets.Extract.Format." + kind, caption, choices);
            string key = (archive is null ? "plan." : "member.") + kind;
            if (_formats.TryGetValue(key, out var previous) && choices.Contains(previous)) field.SelectedItem = previous;
            controls.Add(kind, field);
            formats.Children.Add(AssetInspectorView.Option(caption, field));
        }

        CheckBox Switch(string title, string id, bool value, Action<bool> change)
        {
            var box = ToolCheck(title, value);
            AutomationProperties.SetAutomationId(box, "Assets.Extract." + id);
            box.Click += (_, _) =>
            {
                change(box.IsChecked == true);
                Refresh();
            };
            return box;
        }

        var clip = new StackPanel { Spacing = 6, Visibility = Visibility.Collapsed };
        var textureOptions = new StackPanel { Spacing = 2 };
        var paths = Switch("Keep folder paths", "KeepPaths", _keepPaths, value => _keepPaths = value);
        ToolTipService.SetToolTip(paths, "Turn off to put every output in one folder. Existing files are skipped.");
        var handling = new StackPanel { Spacing = 2 };
        handling.Children.Add(paths);
        if (_checkedContainers.Count > 0)
            handling.Children.Add(Switch("Expand nested containers", "Expand", _expandArchives, value => _expandArchives = value));
        panel.AddSection("Archive handling", handling, true);

        var mip = Switch("Separate mip levels", "Mips", _splitAssetMips, value => _splitAssetMips = value);
        var atlas = Switch("Build atlas", "Atlas", _buildAssetAtlas, value => _buildAssetAtlas = value);
        textureOptions.Children.Add(mip);
        textureOptions.Children.Add(atlas);
        if (selection.Any(f => f.Kind == "Texture" && (f.Member == null || AssetMipCount(archive!, f.Member) > 1)))
            panel.AddSection("Texture options", textureOptions, true);

        foreach (var (kind, field) in controls)
        {
            string key = (archive is null ? "plan." : "member.") + kind;
            field.SelectionChanged += (_, _) =>
            {
                if (field.SelectedItem is string choice) _formats[key] = choice;
                Refresh();
            };
        }

        if (selection is [{ Kind: "Video" }])
        {
            _clipHost = new StackPanel { Spacing = 4, Visibility = Visibility.Collapsed };
            clip.Children.Add(_clipHost);
            AddAssetClip(clip, () => plan.Children.Clear());
            body.Add(clip);
        }

        void Refresh()
        {
            plan.Children.Clear();
            foreach (var group in groups)
            {
                var field = controls[group.Key];
                field.IsEnabled = field.Items.Count > 1 && group.Any(f => !KeepContainer(f));
            }
            bool converting = controls.TryGetValue("Texture", out var textures) &&
                textures.IsEnabled && textures.SelectedIndex > 0;
            foreach (var control in textureOptions.Children.OfType<CheckBox>()) control.IsEnabled = converting;
            clip.Visibility = controls.TryGetValue("Video", out var movie) && movie.SelectedIndex > 0
                ? Visibility.Visible : Visibility.Collapsed;
            if (_clipHost != null) _clipHost.Visibility = clip.Visibility;
            UpdateExportPlayback();
        }

        bool KeepContainer(Asset file) => !_expandArchives && _checkedContainers.Contains(file.Parent);
        string Format(Asset file) => controls[file.Kind].SelectedItem as string ?? "Original";

        AssetWrite[] Outputs()
        {
            var planned = new List<AssetWrite>();
            var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in selection)
            {
                if (KeepContainer(file))
                {
                    if (kept.Add(file.Parent)) planned.Add(new(file, file.Parent, "Original archive"));
                    continue;
                }
                string path = !_keepPaths ? file.DisplayName : file.Member?.Path ??
                    (file.Parent == Sample ? file.DisplayName : file.Parent + "/" + file.DisplayName);
                string format = Format(file);
                string extension = format switch
                {
                    "Blender" => "blend", "Source" => "psc", "VM listing" => "txt",
                    "Render PNG" => "png", "Turntable GIF" => "gif", _ => format.ToLowerInvariant()
                };
                if (format != "Original") path = Path.ChangeExtension(path, extension);
                string? note = null;
                if (file == selection[0] && selection.Length == 1 && format == "MP4")
                    note = $"Excerpt {_clipStart:0.##}–{_clipEnd:0.##} s";
                if (archive == null && file.Kind == "Texture" && format != "Original")
                    note = string.Join(" · ", new[] { _splitAssetMips ? "Separate mip levels" : "",
                        _buildAssetAtlas ? "Atlas" : "" }.Where(s => s.Length > 0));
                planned.Add(new(file, path, format, Note: note));
                if (file.Member is not { HasTexture: true } member || format == "Original") continue;
                int levels = AssetMipCount(archive!, member);
                if (levels <= 1) continue;
                var stem = path[..path.LastIndexOf('.')];
                if (_splitAssetMips)
                    for (int i = 0; i < levels; i++) planned.Add(new(file, $"{stem}_mip{i:D2}.{extension}", format, i));
                if (_buildAssetAtlas) planned.Add(new(file, $"{stem}_atlas.{extension}", format, Atlas: true));
            }
            return [.. planned];
        }

        var preview = Command("Preview export plan", () =>
        {
            plan.Children.Clear();
            var outputs = Outputs();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rows = AssetResultList("Assets.Extract.PlannedFiles");
            int duplicates = 0;
            foreach (var item in outputs)
            {
                bool repeated = !used.Add(item.Path);
                if (repeated) duplicates++;
                string detail = string.IsNullOrEmpty(item.Note) ? item.Format : item.Format + " · " + item.Note;
                rows.Items.Add(Label(item.Path + "\n" + (repeated ? "Duplicate path" : detail)));
            }
            var heading = Label(duplicates > 0 ? $"{duplicates} duplicate paths · keep folder paths to separate files" :
                $"{outputs.Length} planned {(outputs.Length == 1 ? "output" : "outputs")}", "BodyStrongTextBlockStyle");
            AutomationProperties.SetAutomationId(heading, "Assets.Extract.PlanSummary");
            plan.Children.Add(heading);
            plan.Children.Add(rows);
        });
        AutomationProperties.SetAutomationId(preview, "Assets.Extract.Preview");
        if (archive == null)
        {
            preview.Style = StyleFor("AccentButtonStyle");
            body.Add(Label("Sample plan · no files written", "ExploreMetadataStyle"));
        }
        body.Add(preview);
        body.Add(plan);
        if (archive != null) ArchiveOutput(panel, archive, Outputs);
        Refresh();
    }

    private static ListView AssetResultList(string id)
    {
        var list = new ListView
        {
            SelectionMode = ListViewSelectionMode.None, MaxHeight = 220,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetAutomationId(list, id);
        return list;
    }

    private void AddAssetClip(StackPanel clip, Action invalidate)
    {
        clip.Children.Add(Label("Clip range · 4 s preview", "BodyStrongTextBlockStyle"));
        var start = new NumberBox { Minimum = 0, Maximum = ExcerptSeconds, SmallChange = 0.1, Value = _clipStart };
        var end = new NumberBox { Minimum = 0, Maximum = ExcerptSeconds, SmallChange = 0.1, Value = _clipEnd };
        AutomationProperties.SetAutomationId(start, "Assets.Extract.ClipStart");
        AutomationProperties.SetAutomationId(end, "Assets.Extract.ClipEnd");
        clip.Children.Add(AssetInspectorView.Option("Start (s)", start));
        clip.Children.Add(AssetInspectorView.Option("End (s)", end));
        bool updating = false;
        void Change(bool left, double value)
        {
            if (updating) return;
            updating = true;
            try
            {
                if (!double.IsFinite(value)) value = left ? 0 : ExcerptSeconds;
                if (left) start.Value = _clipStart = Math.Clamp(value, 0, Math.Max(0, _clipEnd - 0.01));
                else end.Value = _clipEnd = Math.Clamp(value, Math.Min(ExcerptSeconds, _clipStart + 0.01), ExcerptSeconds);
                invalidate();
                _exportClip?.Seek(left ? _clipStart : _clipEnd);
            }
            finally { updating = false; }
        }
        start.ValueChanged += (_, args) => Change(true, args.NewValue);
        end.ValueChanged += (_, args) => Change(false, args.NewValue);
    }

    private void UpdateExportPlayback()
    {
        bool active = _explore.IsHostActive && _explore.SelectedView == "assets" && !_assets.IsPreviewCollapsed &&
            ReferenceEquals(_assets.OpenRailPage, _exportPage) && _clipHost?.Visibility == Visibility.Visible;
        if (active && _exportClip == null && HasArtwork)
            _exportClip = new AssetVideoPreview(this, _clipHost!, Path.Combine(_artwork!, Media + "intro.mp4"), clip: true);
        _exportClip?.SetActive(active);
    }

    private void ReleaseExportClip()
    {
        _clipHost = null;
        if (_exportClip == null) return;
        _releasePreview = Task.WhenAll(_releasePreview, _exportClip.DisposeAsync().AsTask());
        _exportClip = null;
    }
}
