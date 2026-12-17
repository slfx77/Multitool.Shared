// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class CartridgePane
    {
        private sealed partial class TerrainPane
        {
            private readonly CheckBox _convertGlb = new() { Content = "glTF (.glb)", IsChecked = true };
            private readonly CheckBox _convertBlend = new() { Content = "Blender (.blend)" };
            private CheckedOutputReview? _conversion;

            public StackPanel ConversionPanel()
            {
                const string prefix = "Maps.GBA.Convert";
                AutomationProperties.SetAutomationId(_convertGlb, prefix + ".Glb");
                AutomationProperties.SetAutomationId(_convertBlend, prefix + ".Blend");
                _convertGlb.Click += (_, _) => UpdateConversion();
                _convertBlend.Click += (_, _) => UpdateConversion();
                _conversion = new CheckedOutputReview(prefix, "Convert checked levels", ToolBar(_convertGlb, _convertBlend));
                UpdateConversion();
                return _conversion.Panel;
            }

            private void UpdateConversion()
            {
                if (_conversion is null) return;
                bool glb = _convertGlb.IsChecked == true, blend = _convertBlend.IsChecked == true;
                var rows = _owner._rows.Where(_owner._checked.Contains).Select(row =>
                {
                    bool current = row == _owner._selected && Showing;
                    var level = row.Level;
                    var stem = level.States[0].Stem;
                    var layers = new List<string>();
                    if (current && _entities.IsChecked == true && level.Entities.Length > 0) layers.Add("Entities");
                    if ((!current || _rails.IsChecked == true) && level.Rails.Length > 0) layers.Add("Rails");
                    if (current && _walls.IsChecked == true) layers.Add("Walls");
                    var outputs = new List<string>();
                    if (glb) outputs.Add(stem + ".glb");
                    if (blend) outputs.Add(stem + ".blend");
                    return (row.DisplayName, layers.Count > 0 ? string.Join(", ", layers) : "Terrain", string.Join(", ", outputs));
                }).ToArray();
                _conversion.Show(rows, rows.Length - _owner._shown.Count(_owner._checked.Contains), glb || blend);
            }
        }
    }
}
