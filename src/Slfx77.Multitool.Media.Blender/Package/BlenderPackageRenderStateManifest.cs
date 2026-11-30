// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The exact source raster and shader state, stored verbatim by the script as <c>mt_render_state</c> and compiled
///     into nodes.
/// </summary>
/// <param name="Blend">Separate RGB/alpha blend equations, or null when undeclared.</param>
/// <param name="AlphaTest">The independent alpha test, or null.</param>
/// <param name="Depth">The depth behavior, or null.</param>
/// <param name="Stencil">The draw orientation and optional stencil test, or null.</param>
/// <param name="Cull">The <c>SceneCullMode</c> member name, or null.</param>
/// <param name="FrontFace">The <c>SceneFaceWinding</c> member name, or null.</param>
/// <param name="DrawOrder">Authored draw ordering, or null.</param>
/// <param name="VertexColorUse">Source vertex-color interpretation, or null.</param>
/// <param name="ViewAngleOpacity">Source view-angle opacity ramp, or null.</param>
/// <param name="ViewDepthOffset">Source view-depth adjustment retained as metadata without Blender execution, or null.</param>
/// <param name="BackFaceLighting">
///     The <c>SceneBackFaceLighting</c> member name, retained as metadata, or null when
///     undeclared.
/// </param>
/// <remarks>Null members are undeclared source state, not inferred engine defaults.</remarks>
public sealed record BlenderPackageRenderStateManifest(
    BlenderPackageBlendStateManifest? Blend,
    BlenderPackageAlphaTestManifest? AlphaTest,
    BlenderPackageDepthStateManifest? Depth,
    BlenderPackageStencilStateManifest? Stencil,
    string? Cull,
    string? FrontFace,
    BlenderPackageDrawOrderManifest? DrawOrder,
    BlenderPackageVertexColorUseManifest? VertexColorUse,
    BlenderPackageViewAngleOpacityManifest? ViewAngleOpacity,
    BlenderPackageViewDepthOffsetManifest? ViewDepthOffset = null,
    string? BackFaceLighting = null);
