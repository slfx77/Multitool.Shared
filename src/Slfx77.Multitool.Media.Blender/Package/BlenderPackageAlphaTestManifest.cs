// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>An alpha comparison retained separately from blending, with the exact threshold in the reader's alpha domain.</summary>
/// <param name="Compare">The <c>SceneCompareFunction</c> member name applied as alpha ⋄ reference.</param>
/// <param name="Reference">The exact finite threshold; the script compares the un-divided value.</param>
/// <param name="RawReference">The exact source integer threshold, or null when none was retained.</param>
/// <param name="Enabled">Whether the test is enabled; a disabled test keeps its fields.</param>
public sealed record BlenderPackageAlphaTestManifest(
    string Compare,
    double Reference,
    ulong? RawReference,
    bool Enabled);
