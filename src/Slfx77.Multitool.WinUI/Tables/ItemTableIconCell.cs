// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Tables;

/// <summary>
///     An icon column's cell, as BMT's Details name cell draws its picture: a 20-DIP picture over a 14-DIP glyph. The
///     column's value is a thumbnail tile, whose picture shows once it has arrived and whose placeholder glyph shows
///     until then; a glyph's text; or an image. Anything else shows nothing.
/// </summary>
/// <remarks>
///     The cell is decorative: the row's name carries its meaning, so neither part is exposed to assistive technology.
///     A tile's picture is drawn while the table requests thumbnails for list rows
///     (<see cref="Browsing.ThumbnailGallery.RequestsThumbnailsInList" />); the cell is read again when the row's object
///     reports a change, so a tile that is itself the row redraws when its picture arrives. Use on the UI thread.
/// </remarks>
internal static class ItemTableIconCell
{
    /// <summary>Creates an empty icon cell.</summary>
    /// <param name="styles">The table's look.</param>
    /// <returns>The cell: a holder with the glyph, then the picture.</returns>
    internal static Grid Create(ItemTableStyles styles)
    {
        var glyph = new FontIcon { Style = styles.IconGlyph, Visibility = Visibility.Collapsed };
        var picture = new Image { Style = styles.IconImage };
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
        AutomationProperties.SetAccessibilityView(picture, AccessibilityView.Raw);
        var cell = new Grid { Style = styles.IconCell };
        cell.Children.Add(glyph);
        cell.Children.Add(picture);
        return cell;
    }

    /// <summary>Shows a value in an icon cell.</summary>
    /// <param name="cell">A cell from <see cref="Create" />.</param>
    /// <param name="value">The column's value for the row.</param>
    internal static void Show(Grid cell, object? value)
    {
        if (cell.Children.Count < 2 || cell.Children[0] is not FontIcon glyph || cell.Children[1] is not Image picture)
        {
            return;
        }

        switch (value)
        {
            case ThumbnailTile tile:
                picture.Source = tile.Thumbnail;
                glyph.Glyph = tile.PlaceholderGlyph;
                glyph.Visibility = tile.PlaceholderVisibility;
                break;
            case string { Length: > 0 } text:
                picture.Source = null;
                glyph.Glyph = text;
                glyph.Visibility = Visibility.Visible;
                break;
            case ImageSource image:
                picture.Source = image;
                glyph.Visibility = Visibility.Collapsed;
                break;
            default:
                picture.Source = null;
                glyph.Visibility = Visibility.Collapsed;
                break;
        }
    }
}
