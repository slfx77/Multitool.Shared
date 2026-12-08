// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>One pair of colors the hex view draws: what, on what, and the WCAG floor it must keep.</summary>
/// <param name="Name">What the pair is, for a test's message.</param>
/// <param name="Foreground">The text or mark color.</param>
/// <param name="Background">The opaque color it is drawn on.</param>
/// <param name="Floor">
///     <see cref="HexViewPalette.TextFloor" /> for text (WCAG 1.4.3) or <see cref="HexViewPalette.MarkFloor" /> for a
///     non-text mark (WCAG 1.4.11).
/// </param>
public sealed record HexViewPair(string Name, ArgbColor Foreground, ArgbColor Background, double Floor)
{
    /// <summary>The contrast ratio of the two colors.</summary>
    public double Ratio => WcagContrast.Ratio(Foreground, Background);

    /// <summary>Whether the ratio meets the floor.</summary>
    public bool Passes => Ratio >= Floor;

    /// <summary>The name, both colors, the ratio and the floor.</summary>
    /// <returns>For example "byte text: #D4D4D4 on #1E1E1E = 11.25, needs 4.5".</returns>
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"{Name}: {Foreground} on {Background} = {Ratio:F2}, needs {Floor:F1}");
}
