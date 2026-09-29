// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>One point of the display-blend domain, every coordinate a display-encoded value in [0, 1].</summary>
/// <param name="SourceColor">The source color component Cs.</param>
/// <param name="SourceAlpha">The source alpha As.</param>
/// <param name="Destination">The destination color component Cd.</param>
internal readonly record struct BlendDisplayPoint(double SourceColor, double SourceAlpha, double Destination);
