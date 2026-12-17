// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Code;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Slfx77.Multitool.WinUI.Code;

/// <summary>The colors of code in an element's theme; a contrast theme keeps the system's own text and link colors.</summary>
internal sealed class CodeColors
{
    private static readonly Dictionary<CodeTokenKind, (uint Dark, uint Light)> Palette = new()
    {
        [CodeTokenKind.Comment] = (0x7FB36A, 0x3B6E22),
        [CodeTokenKind.String] = (0xCE9178, 0xA31515),
        [CodeTokenKind.Number] = (0xB5CEA8, 0x096B48),
        [CodeTokenKind.Keyword] = (0xC792EA, 0x8A1FB0),
        [CodeTokenKind.Type] = (0x4EC9B0, 0x1B6B7E),
        [CodeTokenKind.Command] = (0xDCDCAA, 0x73561F),
        [CodeTokenKind.Variable] = (0x9CDCFE, 0x0B3D91),
        [CodeTokenKind.Reference] = (0x99EBFF, 0x005A9E),
        [CodeTokenKind.Argument] = (0xE6E6E6, 0x2B2B2B),
        [CodeTokenKind.Operator] = (0xD4D4D4, 0x3A3A3A)
    };

    private readonly Dictionary<CodeTokenKind, SolidColorBrush> _brushes = [];

    internal CodeColors(FrameworkElement element)
    {
        if (new AccessibilitySettings().HighContrast)
        {
            return;
        }
        bool dark = element.ActualTheme == ElementTheme.Dark;
        foreach (var (kind, (onDark, onLight)) in Palette)
        {
            uint color = dark ? onDark : onLight;
            _brushes[kind] = new SolidColorBrush(Color.FromArgb(255, (byte)(color >> 16), (byte)(color >> 8), (byte)color));
        }
    }

    internal SolidColorBrush? Of(CodeTokenKind kind) => _brushes.GetValueOrDefault(kind);
}
