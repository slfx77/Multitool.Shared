// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.WinUI.Styles;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.MemoryCards;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;
using Windows.UI;

namespace Slfx77.Multitool.WinUI.MemoryCards;

/// <summary>The facts beside a save's icon, one row each.</summary>
internal sealed partial class SaveIconFacts(LocalizationController localization) : StackPanel
{
    private static readonly string[] Corners =
        ["SaveIcon.UpperLeft", "SaveIcon.UpperRight", "SaveIcon.LowerLeft", "SaveIcon.LowerRight"];

    private static readonly (Ps2IconUses Use, string Key)[] Uses =
        [(Ps2IconUses.List, "SaveIcon.List"), (Ps2IconUses.Copy, "SaveIcon.Copy"), (Ps2IconUses.Delete, "SaveIcon.Delete")];

    /// <summary>Describes a PlayStation 2 icon and its scene.</summary>
    internal void Show(Ps2IconFile file, Ps2IconScene? scene)
    {
        Children.Clear();
        var model = file.Model;
        int vertices = model.Normals.Count, shapes = model.Shapes.Count;
        Add("SaveIcon.File", Line(Describe(localization, file)));
        Add("SaveIcon.Model", Line(shapes == 1
            ? localization.SharedFormat("SaveIcon.ModelFacts.OneShape", vertices, vertices / 3)
            : localization.SharedFormat("SaveIcon.ModelFacts", vertices, vertices / 3, shapes)));
        Add("SaveIcon.Texture", Line(model.Texture is { } texture
            ? catalog => Size(texture, catalog)
            : localization.Shared("SaveIcon.NoTexture")));
        Add("SaveIcon.Animation", Line(Ps2IconMotion.Moves(model)
            ? localization.SharedFormat("SaveIcon.AnimationFacts", model.Animation.Length, model.Animation.Speed)
            : localization.Shared("SaveIcon.NoAnimation")));
        if (scene is null)
        {
            return;
        }

        var background = new StackPanel { Spacing = 2 };
        for (var corner = 0; corner < Corners.Length; corner++)
        {
            var key = Corners[corner];
            var name = localization.Shared(key);
            background.Children.Add(Swatch(scene.BackgroundCorners[corner], (catalog, code) => $"{name(catalog)} {code}"));
        }

        background.Children.Add(Line(localization.SharedFormat("SaveIcon.Opacity", scene.BackgroundOpacity)));
        Add("SaveIcon.Background", background);
        var lights = new StackPanel { Spacing = 2 };
        foreach (var (direction, color) in scene.LightDirections.Zip(scene.LightColors))
        {
            lights.Children.Add(Swatch(color, (catalog, code) => localization.SharedFormat("SaveIcon.Light", code,
                string.Create(catalog.Culture, $"{direction.X:0.##}, {direction.Y:0.##}, {direction.Z:0.##}"))(catalog)));
        }

        Add("SaveIcon.Lights", lights);
        Add("SaveIcon.Ambient", Swatch(scene.Ambient, static (_, code) => code));
    }

    /// <summary>Names an icon file and, when the save has others, what it is for.</summary>
    internal static Func<IStringCatalog, string> Describe(LocalizationController localization, Ps2IconFile file)
    {
        if (file.Uses == Ps2IconUses.All)
        {
            return _ => file.Name;
        }

        var uses = Uses.Where(use => file.Uses.HasFlag(use.Use)).Select(use => localization.Shared(use.Key)).ToArray();
        return catalog => $"{file.Name} · {string.Join(", ", uses.Select(use => use(catalog)))}";
    }

    /// <summary>Describes the pictures of a PlayStation icon.</summary>
    internal void Show(IReadOnlyList<DecodedImage> pictures)
    {
        Children.Clear();
        Add("SaveIcon.Pictures", Line(catalog => pictures.Count.ToString("N0", catalog.Culture)));
        Add("SaveIcon.Size", Line(catalog => Size(pictures[0], catalog)));
    }

    private static string Size(DecodedImage picture, IStringCatalog catalog) =>
        string.Create(catalog.Culture, $"{picture.Width:N0} × {picture.Height:N0}");

    private void Add(string key, FrameworkElement value)
    {
        Children.Add(new ExplorePropertyRow(string.Empty, value) { LabelWidth = 100 }.Follow(localization, localization.Shared(key)));
    }

    private TextBlock Line(Func<IStringCatalog, string> text)
    {
        var line = new TextBlock { Style = (Style)Application.Current.Resources["ExplorePropertyValueStyle"], VerticalAlignment = VerticalAlignment.Center };
        localization.Bind(line, TextBlock.TextProperty, text);
        return line;
    }

    // A color's square and the text that names its code.
    private StackPanel Swatch(Vector3 color, Func<IStringCatalog, string, string> name)
    {
        var (red, green, blue) = (Byte(color.X), Byte(color.Y), Byte(color.Z));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(new Rectangle
        {
            Width = 12,
            Height = 12,
            VerticalAlignment = VerticalAlignment.Center,
            StrokeThickness = 1,
            Fill = new SolidColorBrush(Color.FromArgb(255, red, green, blue))
        }.Paint(Shape.StrokeProperty, "ExploreDividerBrush"));
        var code = $"#{red:X2}{green:X2}{blue:X2}";
        row.Children.Add(Line(catalog => name(catalog, code)));
        return row;
    }

    private static byte Byte(float value) => float.IsFinite(value) ? (byte)Math.Round(Math.Clamp(value, 0, 1) * 255d, MidpointRounding.AwayFromZero) : (byte)0;
}
