// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>The family a file's kind belongs to, which gives its badge a color.</summary>
public enum FileKindTone
{
    /// <summary>Text, sound and everything without a color of its own.</summary>
    Plain,

    /// <summary>A paged document.</summary>
    Document,

    /// <summary>A picture or a database.</summary>
    Data,

    /// <summary>A file that holds other files.</summary>
    Archive
}

/// <summary>A row of a file list that shows its kind, such as PDF, in the place of a picture.</summary>
public interface IFileKindRow
{
    /// <summary>The family of the kind.</summary>
    FileKindTone KindTone { get; }
}

/// <summary>A file's kind in a small colored box; the row's <see cref="ThumbnailTile.TypeLabel" /> is its text.</summary>
public sealed partial class FileKindBadge : UserControl
{
    private readonly Border _box = new() { Width = 36, Height = 28, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3) };
    private readonly TextBlock _label = new()
    {
        FontSize = 10,
        FontWeight = FontWeights.SemiBold,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };
    private FileKindTone? _tone;

    /// <summary>Creates an empty badge.</summary>
    public FileKindBadge()
    {
        _box.Child = _label;
        AutomationProperties.SetAccessibilityView(_label, AccessibilityView.Raw);
        Content = _box;
    }

    /// <summary>The row it belongs to; a recycled row sets it again.</summary>
    public ThumbnailTile? Row
    {
        get;
        set
        {
            field = value;
            _label.Text = value?.TypeLabel ?? string.Empty;
            var tone = (value as IFileKindRow)?.KindTone ?? FileKindTone.Plain;
            if (tone == _tone)
            {
                return;
            }
            _tone = tone;
            _box.Background = ThemeBrush.Create(_box, $"FileKind{tone}Brush");
            _box.BorderBrush = ThemeBrush.Create(_box, $"FileKind{tone}BorderBrush");
            _label.Foreground = ThemeBrush.Create(_label, $"FileKind{tone}TextBrush");
        }
    }
}
