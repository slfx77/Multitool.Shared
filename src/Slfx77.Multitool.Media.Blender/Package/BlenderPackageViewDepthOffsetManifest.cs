// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Exact source view-depth terms retained as metadata; the Blender importer does not execute this adjustment.</summary>
/// <param name="PerspectiveScale">Strictly positive scale of forward view distance before perspective depth projection.</param>
/// <param name="PerspectiveOffset">Additive distance in the original evaluated view-coordinate units.</param>
/// <param name="OrthographicOffset">Independent additive normalized orthographic test-depth offset in [-1,1].</param>
public sealed record BlenderPackageViewDepthOffsetManifest(
    double PerspectiveScale,
    double PerspectiveOffset,
    double OrthographicOffset);
