// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     The document's source-basis declaration as the script stores it in <c>mt_basis</c>; no conversion is applied
///     here.
/// </summary>
/// <param name="Up">The exact source up direction (x, y, z), or null when unknown.</param>
/// <param name="Forward">The exact source forward direction, or null together with up.</param>
/// <param name="Right">The optional authored right direction, never reconstructed.</param>
/// <param name="Handedness">The <c>SceneHandedness</c> member name.</param>
/// <param name="NormalizedByReader">Whether the reader reports that it already normalized the source basis.</param>
/// <param name="Provenance">The <c>SceneValueProvenance</c> member name for the declaration.</param>
/// <param name="Evidence">The reader's exact evidence text, or null.</param>
/// <param name="Declared">Whether the document carried a basis declaration at all.</param>
public sealed record BlenderPackageBasisManifest(
    IReadOnlyList<float>? Up,
    IReadOnlyList<float>? Forward,
    IReadOnlyList<float>? Right,
    string Handedness,
    bool NormalizedByReader,
    string Provenance,
    string? Evidence,
    bool Declared);
