// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>A clamped linear opacity ramp over the normal/view dot product; the script builds a Layer Weight ramp from it.</summary>
/// <param name="StartCosine">The dot product at the start opacity.</param>
/// <param name="StopCosine">The dot product at the stop opacity; either direction is allowed.</param>
/// <param name="StartOpacity">The finite opacity multiplier at the start endpoint.</param>
/// <param name="StopOpacity">The finite opacity multiplier at the stop endpoint.</param>
/// <param name="AbsoluteDot">Whether the input is the absolute dot product.</param>
/// <param name="Enabled">Whether the ramp is active.</param>
/// <param name="DegenerateSpanTolerance">The span magnitude below which the degenerate weight is used.</param>
/// <param name="DegenerateWeight">The interpolation weight for a degenerate span, in [0, 1].</param>
/// <param name="Provenance">The <c>SceneValueProvenance</c> member name for the interpretation.</param>
/// <param name="Evidence">The reader's exact evidence, or null.</param>
public sealed record BlenderPackageViewAngleOpacityManifest(
    double StartCosine,
    double StopCosine,
    double StartOpacity,
    double StopOpacity,
    bool AbsoluteDot,
    bool Enabled,
    double DegenerateSpanTolerance,
    double DegenerateWeight,
    string Provenance,
    string? Evidence);
