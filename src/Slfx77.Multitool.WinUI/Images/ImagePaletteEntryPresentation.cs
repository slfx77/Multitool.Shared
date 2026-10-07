// SPDX-License-Identifier: 0BSD

using System.ComponentModel;
using System.Globalization;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Windows.UI;
using WinRT;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Presents one source-ordered palette entry without changing its color or transparency declaration.</summary>
[GeneratedWinRTExposedType]
public sealed partial class ImagePaletteEntryPresentation : INotifyPropertyChanged
{
    private readonly ScenePaletteEntry _entry;
    private readonly bool _transparent;
    private IStringCatalog _strings;

    /// <summary>Retains small immutable source values; swatch brushes are created only by realized native rows.</summary>
    /// <param name="index">The original zero-based palette index.</param>
    /// <param name="entry">The reader-expanded source color, before separate transparency processing.</param>
    /// <param name="transparent">Whether the reader explicitly declares this index transparent.</param>
    /// <param name="strings">The shared display catalog.</param>
    internal ImagePaletteEntryPresentation(int index, ScenePaletteEntry entry, bool transparent, IStringCatalog strings)
    {
        Index = index;
        _entry = entry;
        _transparent = transparent;
        _strings = strings;
    }

    /// <summary>The original palette index; duplicate colors remain distinct entries.</summary>
    public int Index { get; }

    /// <summary>The invariant numeric index shown beside the swatch.</summary>
    public string IndexLabel => Index.ToString(CultureInfo.InvariantCulture);

    /// <summary>The exact reader-expanded RGBA bytes, written in that order.</summary>
    public string RgbaHex => string.Create(CultureInfo.InvariantCulture, $"#{_entry.R:X2}{_entry.G:X2}{_entry.B:X2}{_entry.A:X2}");

    /// <summary>The opaque RGB swatch; alpha and transparent-index facts are conveyed explicitly in text.</summary>
    public SolidColorBrush Swatch => new(Color.FromArgb(255, _entry.R, _entry.G, _entry.B));

    /// <summary>Complete accessible metadata, independent of the swatch's visible color.</summary>
    public string Description => _strings.Format("Image.PaletteEntry", Index, _entry.R, _entry.G, _entry.B, _entry.A,
        _strings.GetString(_transparent ? "Image.PaletteTransparent" : "Image.PaletteNotTransparent"));

    /// <summary>Notifies realized rows when display language changes without replacing selection.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Refreshes metadata in place; source values and row identity stay unchanged.</summary>
    /// <param name="strings">The replacement shared display catalog.</param>
    internal void RefreshStrings(IStringCatalog strings)
    {
        _strings = strings;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Description)));
    }
}
