// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Operations;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class AweActorPane
    {
        private Action? _refreshSourcePlan;

        // The gallery owns no game reader or external tools. Keep planning separate from the real preview exports.
        private Expander SourcePlanner()
        {
            const string prefix = "Awe.Meshes.Source";
            var task = Options(prefix + ".Action", "Source action",
                ["Convert source", "Convert checked models", "Prepare Blender package", "Source JSON"]);
            var clip = Options(prefix + ".Clip", "Animation for export", ["Rest pose"]);
            clip.Header = "Animation for export";
            var units = new NumberBox { Header = "Meters per source unit", MinWidth = 0, PlaceholderText = "Unknown" };
            AutomationProperties.SetAutomationId(units, prefix + ".Units");
            var options = new ModelConversionOptionsControl();
            options.Initialize(new ModelWriterRegistry([new ModelGlbWriter(), new ModelBlendWriter()]),
                _gallery._localization, prefix);
            var native = new CheckBox { Content = "Include native data", MinWidth = 0 };
            var replace = new CheckBox { Content = "Replace existing JSON", MinWidth = 0 };
            var json = Column(native, replace);
            var scope = Label("", "ExploreMetadataStyle");
            var hint = Label("", "ExploreMetadataStyle");
            var result = Label("", "ExploreMetadataStyle");
            result.IsTextSelectionEnabled = true;
            AutomationProperties.SetAutomationId(result, prefix + ".Result");
            var review = Command("Review plan", Review);
            AutomationProperties.SetAutomationId(review, prefix + ".Review");
            var discard = Command("Discard plan", () => result.Text = "");
            Row? previous = null;
            _refreshSourcePlan = Refresh;
            task.SelectionChanged += (_, _) => Refresh();
            clip.SelectionChanged += (_, _) => result.Text = "";
            units.ValueChanged += (_, _) => result.Text = "";
            native.Click += (_, _) => result.Text = "";
            replace.Click += (_, _) => result.Text = "";
            Refresh();
            var panel = new Expander
            {
                Header = "Original model source",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = Column(task, scope, clip, options, json, units, hint, review, result, discard,
                    Label("Sample plans only. No source conversion runs here.", "ExploreMetadataStyle"))
            };
            AutomationProperties.SetAutomationId(panel, prefix);
            return panel;

            void Refresh()
            {
                bool batch = task.SelectedIndex == 1, dump = task.SelectedIndex == 3;
                var idle = Selected?.Media?.IdlePath;
                bool paired = !string.IsNullOrEmpty(idle) && _rows.Length > 1;
                if (previous != Selected)
                {
                    previous = Selected;
                    clip.ItemsSource = paired ? new[] { "Rest pose", Path.GetFileName(idle!) } : new[] { "Rest pose" };
                    clip.SelectedIndex = paired ? 1 : 0;
                }
                result.Text = "";
                clip.Visibility = paired && !batch ? Visibility.Visible : Visibility.Collapsed;
                json.Visibility = dump ? Visibility.Visible : Visibility.Collapsed;
                options.Visibility = dump ? Visibility.Collapsed : Visibility.Visible;
                int hidden = _checked.Count - _filter.VisibleItems.Count(r => _checked.Contains(r.Reference.Id));
                scope.Text = batch
                    ? $"{_checked.Count} checked · {hidden} hidden · Granny uses rest pose."
                    : (Selected?.DisplayName ?? "Select a model") + (paired ? " · Companion clip" : " · Rest pose");
                hint.Text = task.SelectedIndex switch
                {
                    2 => "Import ZIP uses scale and overwrite only. No Blender installation needed.",
                    3 => "Blank units preserve unknown scale. Replace files only outside the source folder.",
                    _ => "Physical units are unknown. Enter a positive assumption. Direct BLEND needs Blender."
                };
                review.IsEnabled = (batch ? _checked.Count > 0 : Selected != null) && _exporting == null;
            }

            void Review()
            {
                int mode = task.SelectedIndex;
                bool dump = mode == 3;
                double factor = units.Value;
                if (!(dump && double.IsNaN(factor)) && (!double.IsFinite(factor) || factor <= 0))
                {
                    result.Text = "Enter positive meters per source unit. Only JSON allows blank units.";
                    return;
                }
                try
                {
                    var conversion = dump ? null : options.CaptureOptions();
                    string source = mode == 1
                        ? string.Join(", ", _rows.Where(r => _checked.Contains(r.Reference.Id)).Select(r => r.DisplayName))
                        : Selected!.DisplayName;
                    string pose = clip.Visibility == Visibility.Visible ? clip.SelectedItem?.ToString() ?? "Rest pose" : "Rest pose";
                    string target = mode switch
                    {
                        2 => source + ".blender.zip",
                        3 => native.IsChecked == true ? "JSON with native data" : "JSON",
                        _ => conversion!.Format.ToUpperInvariant()
                    };
                    bool overwrite = conversion?.Overwrite ?? (replace.IsChecked == true);
                    string scale = double.IsNaN(factor) ? "Unknown units" : $"{factor:G} m/unit";
                    if (conversion != null)
                    {
                        scale += $" × {conversion.Scale:G}";
                    }
                    string policy = overwrite ? "Replace previous exports" : "Keep existing files";
                    result.Text = $"Reviewed snapshot\n{source}\n{pose} → {target}\n{scale} · {policy}";
                    if (pose != "Rest pose")
                    {
                        result.Text += "\nVerify the clip in the source folder and check playback.";
                    }
                }
                catch (Exception e) when (e is ArgumentOutOfRangeException or InvalidOperationException)
                {
                    result.Text = e.Message;
                }
            }
        }
    }
}
