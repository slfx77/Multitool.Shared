using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private const string Revised = "boards/revised/img/";
    private const string Media = "boards/assets/media/";
    private sealed record Map(string Image, Mark[] Marks);
    private sealed record Mark(string Name, double X, double Y, string? Image);

    private static SelectorBar Choices(string[] labels, Action<int> select)
    {
        var bar = new SelectorBar();
        foreach (var label in labels)
            bar.Items.Add(new SelectorBarItem { Text = label, Style = StyleFor("ExploreChoiceStyle") });
        bar.SelectionChanged += (_, _) =>
        {
            if (bar.SelectedItem is { } item) select(bar.Items.IndexOf(item));
        };
        bar.SelectedItem = bar.Items[0];
        return bar;
    }

    private Border Stage(Asset file, double height) => new()
    {
        Style = StyleFor("ExploreStageStyle"), Height = height, Child = Picture(file.Reference, file.DisplayName)
    };

    private ListView? _models;

    private BrowserWorkspace Mesh()
    {
        var view = Workspace("Mesh", "Meshes", "File details");
        var models = _files.Where(asset => asset.Kind == "Mesh").ToArray();
        _models = Picker(models.Select(file => file.DisplayName), index =>
        {
            var file = models[index];
            var stage = Stage(file, 460);
            var scale = new Slider { Minimum = .5, Maximum = 2, Value = 1, StepFrequency = .1 };
            AutomationProperties.SetName(scale, "Zoom");
            var transform = new ScaleTransform();
            stage.Child.RenderTransform = transform;
            stage.Child.RenderTransformOrigin = new Windows.Foundation.Point(.5, .5);
            scale.ValueChanged += (_, args) => transform.ScaleX = transform.ScaleY = args.NewValue;
            var center = new StackPanel { Spacing = 12 };
            view.PreviewHeader = Label(file.DisplayName, "ExploreSectionHeadingStyle");
            center.Children.Add(new ScrollViewer { Content = stage, Height = stage.Height });
            center.Children.Add(Label("Zoom"));
            center.Children.Add(scale);
            center.Children.Add(Command("Frame", () => scale.Value = 1));
            view.PreviewContent = Scroll(center);
            Inspect(view, "File details", file.DisplayName,
                [["Type", file.Kind], ["Size", file.Size], ["View", "Isometric"], ["Source", "Fallout - Meshes.bsa"]]);
        });
        view.BrowserContent = _models;
        _models.SelectedIndex = 1;
        return view;
    }
}
