// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Tables;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private sealed partial class RecordInspector
    {
        private static readonly Lazy<Dictionary<string, string>> HairColors =
            new(() => Read<Dictionary<string, string>>("RecordHairColors"));
        private readonly Dictionary<string, TableSort> _detailOrder = [];
        private bool _changingView;
        private int _order;
        internal bool Simple { get; private set; }
        internal Action<Table> BindGrid { private get; set; } = null!;

        internal Row[] OrderRows(Table table)
        {
            string? Key(Row row) => _order switch
            {
                1 when table.Label == "Globals" => row.Cells[0],
                1 => row.Fields.FirstOrDefault(f => f[0] == "Editor ID")?[1],
                2 => row.Fields.FirstOrDefault(f => f[0] == "Form ID")?[1],
                _ => row.Title
            };
            // The source uses fixed-width, eight-digit hexadecimal Form IDs.
            return table.Rows.OrderBy(r => string.IsNullOrEmpty(Key(r)))
                .ThenBy(Key, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.Title, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private FrameworkElement ViewControls(Grid search)
        {
            var mode = new SelectorBar();
            var simple = new SelectorBarItem { Text = "Simple list", Style = StyleFor("ExploreInlineTabStyle") };
            var detailed = new SelectorBarItem { Text = "Detailed view", Style = StyleFor("ExploreInlineTabStyle") };
            AutomationProperties.SetAutomationId(simple, "Records.View.Simple");
            AutomationProperties.SetAutomationId(detailed, "Records.View.Detailed");
            mode.Items.Add(simple);
            mode.Items.Add(detailed);
            mode.SelectedItem = detailed;
            var order = new ComboBox
            {
                ItemsSource = new[] { "By Name", "By Editor ID", "By Form ID" }, SelectedIndex = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch, Visibility = Visibility.Collapsed, MinWidth = 0
            };
            AutomationProperties.SetName(mode, "Record view");
            AutomationProperties.SetAutomationId(mode, "Records.View");
            AutomationProperties.SetName(order, "Sort records");
            AutomationProperties.SetAutomationId(order, "Records.Sort");
            var options = new Grid();
            options.ColumnDefinitions.Add(new ColumnDefinition());
            options.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            options.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            options.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            order.Width = 136;
            Grid.SetColumn(order, 1);
            options.Children.Add(mode);
            options.Children.Add(order);
            options.SizeChanged += (_, args) =>
            {
                bool stacked = args.NewSize.Width < 348;
                Grid.SetRow(order, stacked ? 1 : 0);
                Grid.SetColumn(order, stacked ? 0 : 1);
                order.Width = stacked ? double.NaN : 136;
                order.Margin = stacked ? new Thickness(0, 4, 0, 0) : new Thickness(0);
            };
            var stack = new StackPanel { Spacing = 6 };
            stack.Children.Add(search);
            stack.Children.Add(options);

            mode.SelectionChanged += (_, _) =>
            {
                if (mode.SelectedItem is null || Simple == (mode.SelectedItem == simple)) return;
                if (!Simple) _detailOrder[_table.Label] = _binding.Sort;
                Simple = mode.SelectedItem == simple;
                order.Visibility = Simple ? Visibility.Visible : Visibility.Collapsed;
                WorkspacePanel.InitialPreviewWidth = new GridLength(Simple ? .55 : 1, GridUnitType.Star);
                WorkspacePanel.InitialInspectorWidth = new GridLength(Simple ? .95 : .5, GridUnitType.Star);
                Rebind();
            };
            order.SelectionChanged += (_, _) =>
            {
                if (order.SelectedIndex < 0 || _order == order.SelectedIndex) return;
                _order = order.SelectedIndex;
                if (Simple) Rebind();
            };
            return stack;
        }

        private void Rebind()
        {
            // A view change isn't record navigation. Keep the current inspector and its history.
            _changingView = true;
            try
            {
                BindGrid(_table);
                if (!Simple && _detailOrder.TryGetValue(_table.Label, out var sort)) _binding.SetSort(sort);
                _binding.SelectedItem = _row;
                UpdateStatus();
                Reveal();
            }
            finally { _changingView = false; }
        }

        private void DrawFields(StackPanel body, Row row, string id)
        {
            var actor = _table.Label == "Actors";
            foreach (var pair in row.Fields)
            {
                var name = pair[0];
                if (actor && name is ("Strength" or "Perception" or "Endurance" or "Charisma" or
                    "Intelligence" or "Agility" or "Luck") && int.TryParse(pair[1], out var score))
                {
                    var value = new Grid { ColumnSpacing = 8 };
                    value.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                    value.ColumnDefinitions.Add(new ColumnDefinition());
                    var meter = new ProgressBar
                    {
                        Minimum = 0, Maximum = 10, Value = Math.Clamp(score, 0, 10),
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Stretch
                    };
                    AutomationProperties.SetName(meter, $"{name}, {score} of 10");
                    AutomationProperties.SetAutomationId(meter, "Records." + name);
                    Grid.SetColumn(meter, 1);
                    value.Children.Add(Label(pair[1]));
                    value.Children.Add(meter);
                    body.Children.Add(new ExplorePropertyRow(name, value));
                }
                else body.Children.Add(ExplorePropertyRow.Text(name, pair[1]));
            }
            if (!actor || !HairColors.Value.TryGetValue(id, out var color)) return;
            var rgb = Convert.ToUInt32(color[1..], 16);
            var swatch = new Border
            {
                Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, (byte)(rgb >> 16),
                    (byte)(rgb >> 8), (byte)rgb)),
                BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(110, 180, 180, 180)),
                BorderThickness = new Thickness(1), Width = 18, Height = 18
            };
            var hair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            AutomationProperties.SetAutomationId(hair, "Records.HairColor");
            hair.Children.Add(swatch);
            var hex = Label(color);
            hex.IsTextSelectionEnabled = true;
            hair.Children.Add(hex);
            body.Children.Add(new ExplorePropertyRow("Hair color", hair));
        }
    }
}
