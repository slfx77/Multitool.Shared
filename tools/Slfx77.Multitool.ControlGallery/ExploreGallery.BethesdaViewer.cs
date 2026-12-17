// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private FrameworkElement ModelTool(ToolCatalog data, BrowserWorkspace converter, Dictionary<string, CheckBox> options,
        StackPanel settings, TextBlock status)
    {
        ModelBatch(data, converter, options, settings, status);

        var viewer = Workspace("ModelTools", "Meshes", "Model details", .48, .75);
        var choices = data.Meshes.Where(m => m.Platform == "PC").OrderBy(m => m.Path).ToArray();
        var source = Options("Models.Source", "Source", ["Fallout - Meshes.bsa", "Review / meshes", "No source"]);
        var filter = new TextBox { PlaceholderText = "Find a model" };
        var picker = new ListView();
        MeshEntry[] visible = [];
        MeshEntry? Current() => picker.SelectedIndex >= 0 && picker.SelectedIndex < visible.Length
            ? visible[picker.SelectedIndex] : null;
        var panels = new Dictionary<string, AssetInspectorView>();
        var inspector = _modelInspector = new ModelInspector(this, data.Meshes);
        viewer.InspectorContent = inspector.Root;
        void Display()
        {
            _shownScene?.SetActive(false);
            _shownScene = null;
            inspector.Select(Current());
            if (Current() is not MeshEntry entry)
            {
                viewer.PreviewContent = null;
                return;
            }
            string file = Path.GetFileName(entry.Path);
            if (!panels.TryGetValue(file, out var panel))
            {
                panel = new AssetInspectorView("Mesh", file);
                string path = Path.Combine(_artwork!, Media + Path.ChangeExtension(file, ".glb"));
                _toolScenes.Add(file, new AssetMeshPreview(panel, path, Label("Opening " + file)));
                panels.Add(file, panel);
            }
            viewer.PreviewContent = panel;
            _shownScene = _toolScenes[file];
            _shownScene.SetActive(_toolViewer);
        }
        void Filter()
        {
            filter.IsEnabled = source.SelectedIndex != 2;
            visible = source.SelectedIndex == 2 ? [] : choices.Where(m => m.Path.Contains(filter.Text.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
            picker.ItemsSource = visible.Select(m => Path.GetFileName(m.Path)).ToArray();
            if (picker.Items.Count > 0) picker.SelectedIndex = Math.Max(0, Array.FindIndex(visible,
                m => m.Path.EndsWith("jukeboxclean01.nif", StringComparison.OrdinalIgnoreCase)));
            else Display();
        }
        filter.TextChanged += (_, _) => Filter();
        source.SelectionChanged += (_, _) => { filter.Text = ""; Filter(); };
        picker.SelectionChanged += (_, _) => Display();
        viewer.BrowserContent = WithToolbar(Column(source, filter), picker);
        var tabs = new SelectorBar();
        tabs.Items.Add(new SelectorBarItem { Text = "Viewer" });
        tabs.Items.Add(new SelectorBarItem { Text = "Batch Convert" });
        AutomationProperties.SetAutomationId(tabs.Items[0], "Models.Viewer");
        AutomationProperties.SetAutomationId(tabs.Items[1], "Models.Batch");
        var grid = new Grid();
        viewer.Visibility = Visibility.Collapsed;
        grid.Children.Add(converter);
        grid.Children.Add(viewer);
        void SetMode()
        {
            _toolViewer = tabs.SelectedItem == tabs.Items[0];
            converter.Visibility = _toolViewer ? Visibility.Collapsed : Visibility.Visible;
            viewer.Visibility = _toolViewer ? Visibility.Visible : Visibility.Collapsed;
            if (_toolViewer) _cancelModelPreview?.Invoke();
            if (_toolViewer && picker.ItemsSource is null) Filter();
            if (!_toolViewer) inspector.Deactivate();
            _shownScene?.SetActive(_toolViewer);
        }
        tabs.SelectedItem = tabs.Items[0];
        SetMode();
        tabs.SelectionChanged += (_, _) => SetMode();
        return WithToolbar(tabs, grid);
    }
}
