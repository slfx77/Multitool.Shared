// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>The four authored bytes of a packed WORLD normal, without normalization.</summary>
/// <param name="X">The signed first component.</param>
/// <param name="Y">The signed second component.</param>
/// <param name="Z">The signed third component.</param>
/// <param name="FourthLane">The unmodified fourth byte; its meaning belongs to the caller.</param>
public readonly record struct RenderWarePackedNormal(sbyte X, sbyte Y, sbyte Z, byte FourthLane);
