// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The per-channel display-space fit the importer draws, member for member what <c>display_blend_math.fit_terms</c>
///     reads.
/// </summary>
/// <param name="Kind">The form: <c>exact</c>, <c>one</c>, <c>two</c> or <c>anchored</c>.</param>
/// <param name="X1">The first node in display units (<c>two</c>, <c>anchored</c>).</param>
/// <param name="X2">The second node, or the anchored node's cap (<c>two</c>, <c>anchored</c>).</param>
/// <param name="Xa">The one-node form's node (<c>one</c>).</param>
/// <param name="Tmax">
///     The largest transmission drawn (<c>two</c>, <c>anchored</c>); above one it reaches the Transparent
///     BSDF through linked Value nodes, never as a socket default.
/// </param>
/// <param name="Frac">The anchored node's fraction of the way from x1 to the saturation point (<c>anchored</c>).</param>
/// <param name="Guard">The anchored form's smallest node spacing (<c>anchored</c>).</param>
/// <remarks>Members a form does not use are null and omitted.</remarks>
public sealed record BlenderPackageBlendDisplayFitManifest(
    string Kind,
    double? X1,
    double? X2,
    double? Xa,
    double? Tmax,
    double? Frac,
    double? Guard);
