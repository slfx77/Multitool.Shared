// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>One swatch and label of the legend bar.</summary>
/// <param name="Label">The text beside the swatch.</param>
/// <param name="BaseColor">The base color of the regions it stands for; the palette fits it to the theme.</param>
/// <param name="Kind">How those regions are drawn, which decides the swatch's color and edge.</param>
public sealed record HexLegendEntry(string Label, ArgbColor BaseColor, HexRegionKind Kind = HexRegionKind.Data);
