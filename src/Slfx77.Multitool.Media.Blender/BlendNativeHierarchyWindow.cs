// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains independently evaluated original transforms and destination hierarchy errors for one output window.</summary>
/// <param name="Layout">The exact persistent original-node Blender layout.</param>
/// <param name="SourcePose">Complete original source worlds, native frames and palettes, before output conversion.</param>
/// <param name="Hierarchy">Original-node destination comparisons including the conditional evaluated output root.</param>
/// <param name="Output">The exact ideal-source and conditional evaluated-root association used by the same hierarchy.</param>
/// <param name="OptionScale">The unchanged package scale used to establish Output.</param>
/// <remarks>This transform-only result does not certify Blender armature execution, deformation, normals or pixels.</remarks>
internal sealed record BlendNativeHierarchyWindow(BlendNativeHierarchyLayout Layout,
    SceneSourcePoseEnclosure SourcePose, IReadOnlyList<SceneHierarchyNodeError> Hierarchy,
    SceneHierarchyOutputTransform Output, double OptionScale);
