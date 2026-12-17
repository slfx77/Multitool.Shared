// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     Source vertex-color routing, neutral scaling and alpha interpretation; the script routes the attribute node
///     from it.
/// </summary>
/// <param name="Source">
///     The <c>SceneVertexColorSource</c> member name: <c>Ignore</c>, <c>Emissive</c> or
///     <c>AmbientDiffuse</c>.
/// </param>
/// <param name="Lighting">The <c>SceneVertexLightingMode</c> member name.</param>
/// <param name="NeutralScale">Exact per-component multipliers (r, g, b, a) applied after the attribute interpretation.</param>
/// <param name="UseAlphaForOpacity">Whether vertex alpha affects opacity.</param>
public sealed record BlenderPackageVertexColorUseManifest(
    string Source,
    string Lighting,
    IReadOnlyList<float> NeutralScale,
    bool UseAlphaForOpacity);
