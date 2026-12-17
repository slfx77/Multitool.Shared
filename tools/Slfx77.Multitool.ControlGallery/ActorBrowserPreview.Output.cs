// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ActorBrowserPreview
{
    private readonly CheckBox _named = new() { Content = "Named only", IsChecked = true };
    private readonly StackPanel _output = new() { Spacing = 8 };
    private readonly ComboBox _scope = Choice("Actors to include", "Current actor", "Checked in view", "All NPCs");
    private readonly ComboBox _format = Choice("Output format", "PNG", "GLB (.glb)", "Blender (.blend)");
    private readonly ComboBox _perspective = Choice("Perspective", "Front", "Isometric", "Side", "Trimetric");
    private readonly Slider _elevation = new() { Minimum = -90, Maximum = 90, StepFrequency = 1 };
    private readonly NumberBox _size = new()
    {
        Value = 512,
        Minimum = 64,
        Maximum = 4096,
        SmallChange = 16,
        LargeChange = 64,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        HorizontalAlignment = HorizontalAlignment.Stretch
    };
    private readonly CheckBox[] _appearanceOptions = new[] { "Full body", "Armor", "Weapon", "Idle pose" }
        .Select(label => new CheckBox { Content = label, IsChecked = true, MinWidth = 0 }).ToArray();
    private readonly TextBlock _angle = Description();
    private readonly TextBlock _planStatus = Description();
    private readonly TextBlock _planSummary = Description();
    private readonly TextBlock _planRows = Description();
    private readonly TextBlock _planNote = Description();
    private readonly StackPanel _pngOptions = new() { Spacing = 6 };
    private readonly Button _copyPlan = new() { Content = "Copy plan" };
    private readonly Button _portrait = new() { Content = "Save portrait" };
    private readonly Button _render = new() { Content = "Save render" };
    private const string BlenderRequirement = "Creating .blend files requires Blender 5.0 or later. Check the path in Settings.";
    private readonly TextBlock _blenderHint = Description(BlenderRequirement);
    private readonly Button _glb = new() { Content = "Save GLB" };
    private readonly Button _blender = new() { Content = "Plan Blender (.blend)" };
    private readonly TextBlock _saveStatus = Description();
    private readonly StackPanel _files = new() { Spacing = 6 };
    private string? _planText;
    private string? _assembledImage;
    private string? _assembledModel;
    private bool _retired;

    private static ComboBox Choice(string name, params string[] values)
    {
        var box = new ComboBox { ItemsSource = values, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(box, name);
        return box;
    }

    private static TextBlock Description(string text = "") => new()
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources["ExploreMetadataStyle"]
    };

    private void ConfigureOutput()
    {
        var options = new Grid { ColumnSpacing = 6 };
        options.ColumnDefinitions.Add(new ColumnDefinition());
        options.ColumnDefinitions.Add(new ColumnDefinition());
        options.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        options.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var i = 0; i < _appearanceOptions.Length; ++i)
        {
            var box = _appearanceOptions[i];
            Grid.SetColumn(box, i % 2);
            Grid.SetRow(box, i / 2);
            options.Children.Add(box);
            box.Click += (_, _) => UpdatePlan();
        }
        _output.Children.Add(Heading("ExploreSectionHeadingStyle", "Output plan"));
        _output.Children.Add(options);
        _output.Children.Add(Description("Actors to include"));
        _output.Children.Add(_scope);
        _output.Children.Add(Description("Output format"));
        _output.Children.Add(_format);
        _output.Children.Add(_blenderHint);
        _pngOptions.Children.Add(Description("Perspective"));
        _pngOptions.Children.Add(_perspective);
        _pngOptions.Children.Add(_angle);
        _pngOptions.Children.Add(_elevation);
        _pngOptions.Children.Add(Description("Resolution (px)"));
        _pngOptions.Children.Add(_size);
        _output.Children.Add(_pngOptions);
        _output.Children.Add(_planSummary);
        _output.Children.Add(_planNote);
        _output.Children.Add(new Expander
        {
            Header = "Review actors",
            Content = _planRows,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        });
        _output.Children.Add(_copyPlan);
        _output.Children.Add(_planStatus);
        _output.Children.Add(Description("Planning only. Saved samples keep their original appearance."));
        _planRows.IsTextSelectionEnabled = true;
        AutomationProperties.SetName(_elevation, "Elevation in degrees");
        AutomationProperties.SetName(_size, "Resolution in pixels");
        foreach (var (control, key) in new (FrameworkElement, string)[] {
            (_scope, "Scope"), (_format, "Format"), (_perspective, "Perspective"),
            (_elevation, "Elevation"), (_size, "Size"), (_copyPlan, "Copy"),
            (_planSummary, "Summary"), (_planNote, "Note"), (_named, "NamedOnly"),
            (_portrait, "Portrait"), (_render, "Render"), (_glb, "Glb"), (_blender, "Blender")
        })
        {
            AutomationProperties.SetAutomationId(control, "Actors.Output." + key);
        }
        _scope.SelectionChanged += (_, _) => UpdatePlan();
        _format.SelectionChanged += (_, _) => UpdatePlan();
        _perspective.SelectionChanged += (_, _) => UpdatePlan();
        _size.ValueChanged += (_, _) => UpdatePlan();
        _elevation.ValueChanged += (_, _) => UpdatePlan();
        _copyPlan.Click += (_, _) =>
        {
            UpdatePlan();
            if (_planText is null)
            {
                return;
            }
            try
            {
                var package = new DataPackage();
                package.SetText(_planText);
                Clipboard.SetContent(package);
                _planStatus.Text = "Plan copied.";
            }
            catch (Exception ex) { _planStatus.Text = ex.Message; }
        };
        _files.Children.Add(_portrait);
        _files.Children.Add(_render);
        _files.Children.Add(_glb);
        _files.Children.Add(_blender);
        _files.Children.Add(_saveStatus);
        _portrait.Click += async (_, _) => await SaveSampleAsync(SelectedActor?.PortraitPath, "portrait");
        _render.Click += async (_, _) => await SaveSampleAsync(_assembledImage, "render");
        _glb.Click += async (_, _) => await SaveSampleAsync(_assembledModel, "assembled");
        _blender.Click += (_, _) =>
        {
            _scope.SelectedIndex = 0;
            _format.SelectedIndex = 2;
            UpdatePlan();
            _format.Focus(FocusState.Programmatic);
            _output.StartBringIntoView();
        };
    }

    private ActorRow? SelectedActor => View.Gallery.ItemsView.SelectedItem as ActorRow;

    private void UpdateFiles(ActorRow? row, string? image)
    {
        _saveStatus.Text = "";
        _assembledImage = image;
        _assembledModel = row is null ? null : SampleFile($"demo/portraits/{row.Reference}.glb");
        _portrait.Visibility = row?.PortraitPath is null ? Visibility.Collapsed : Visibility.Visible;
        _render.Visibility = _assembledImage is null ? Visibility.Collapsed : Visibility.Visible;
        _blender.Visibility = _glb.Visibility = _assembledModel is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async Task SaveSampleAsync(string? path, string suffix)
    {
        if (path is null || SelectedActor is not { } actor || View.XamlRoot is null)
        {
            return;
        }
        try
        {
            _portrait.IsEnabled = _render.IsEnabled = _glb.IsEnabled = false;
            var extension = Path.GetExtension(path);
            var picker = new Microsoft.Windows.Storage.Pickers.FileSavePicker(View.XamlRoot.ContentIslandEnvironment.AppWindowId)
            {
                SuggestedFileName = actor.Record.Editor + "-" + suffix + extension,
                DefaultFileExtension = extension
            };
            picker.FileTypeChoices.Add(extension == ".png" ? "PNG image" : "GLB model", new[] { extension });
            var destination = await picker.PickSaveFileAsync();
            if (_retired || destination is null || !ReferenceEquals(actor, SelectedActor))
            {
                return;
            }
            if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(destination.Path), StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("Choose a different location from the sample file.");
            }
            File.Copy(path, destination.Path, true);
            _saveStatus.Text = "Saved " + Path.GetFileName(destination.Path);
        }
        catch (Exception ex)
        {
            if (!_retired) { _saveStatus.Text = ex.Message; }
        }
        finally
        {
            if (!_retired) { _portrait.IsEnabled = _render.IsEnabled = _glb.IsEnabled = true; }
        }
    }

    private void UpdatePlan()
    {
        var display = _sections.SelectedItem == _sections.Items[0];
        var npcs = _kinds.SelectedItem == _kinds.Items[0];
        _files.Visibility = display ? Visibility.Visible : Visibility.Collapsed;
        _output.Visibility = display && npcs && SelectedActor is not null ? Visibility.Visible : Visibility.Collapsed;
        _planText = null;
        _planStatus.Text = "";
        _copyPlan.IsEnabled = false;
        if (!display || !npcs)
        {
            return;
        }
        var png = _format.SelectedIndex == 0;
        var blender = _format.SelectedIndex == 2;
        _blenderHint.Visibility = blender ? Visibility.Visible : Visibility.Collapsed;
        var preset = _perspective.SelectedIndex;
        var angle = preset switch { 2 => 0d, 3 => 25.65891, _ => _elevation.Value };
        _angle.Text = $"Elevation   {angle:0.##}°" + (preset > 1 ? " (fixed)" : "");
        _elevation.IsEnabled = preset <= 1;
        _elevation.Visibility = preset <= 1 ? Visibility.Visible : Visibility.Collapsed;
        _pngOptions.Visibility = png ? Visibility.Visible : Visibility.Collapsed;
        var visible = _filter.VisibleItems.Where(r => r.Record.Kind == "NPC").ToArray();
        var marked = visible.Where(r => _checked.Contains(r.Reference)).ToArray();
        var hidden = _checked.Count - marked.Length;
        var all = _rows.Where(r => r.Record.Kind == "NPC").ToArray();
        ActorRow[] actors = _scope.SelectedIndex switch
        {
            1 => marked,
            2 => all,
            _ => SelectedActor is { } row && visible.Contains(row) ? [row] : []
        };
        _planRows.Text = string.Join(Environment.NewLine, actors.Select(r => r.Reference + "   " + r.DisplayName));
        _planNote.Text = _scope.SelectedIndex == 2 ? "Includes NPCs outside the current filter." :
            _scope.SelectedIndex == 1 && hidden > 0 ? $"{hidden} hidden checks excluded." : "";
        if (actors.Length == 0)
        {
            _planSummary.Text = _scope.SelectedIndex == 1 ? "Check a visible NPC or choose All NPCs." : "Select a visible NPC.";
            return;
        }
        if (png && (!double.IsFinite(_size.Value) || _size.Value != Math.Truncate(_size.Value) || _size.Value is < 64 or > 4096))
        {
            _planSummary.Text = "Enter a whole number from 64 to 4096.";
            return;
        }
        var files = actors.Length * (png && preset > 0 ? 4 : 1);
        var format = png ? "PNG" : blender ? "Blender (.blend)" : "GLB";
        _planSummary.Text = $"{actors.Length} NPC{(actors.Length == 1 ? "" : "s")} · {files} {format} file{(files == 1 ? "" : "s")}";
        if (png)
        {
            _planSummary.Text += $" · {_size.Value} px";
        }
        var view = png ? $"{_perspective.SelectedItem} · {angle:0.##}°" : "Assembled model";
        if (blender)
        {
            view += Environment.NewLine + BlenderRequirement;
        }
        _planText = string.Join(Environment.NewLine, "FalloutNV.esm · " + _scope.SelectedItem, _planSummary.Text, view,
            string.Join(" · ", _appearanceOptions.Select(box => $"{box.Content} {(box.IsChecked == true ? "on" : "off")}")), _planRows.Text);
        _copyPlan.IsEnabled = true;
    }
}
