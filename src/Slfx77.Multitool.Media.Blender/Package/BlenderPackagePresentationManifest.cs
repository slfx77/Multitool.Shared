// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>
///     A node's authored presentation rules, stored by the script as <c>mt_presentation</c>; offsets stay
///     world-space.
/// </summary>
/// <param name="IsSky">Whether the node begins a camera-centered sky subtree.</param>
/// <param name="LegacyBillboard">
///     The legacy <c>SceneBillboardMode</c> member name derived by the reader; <c>None</c> when
///     absent.
/// </param>
/// <param name="Flipbook">The exact flipbook membership inherited by descendants, or null.</param>
public sealed record BlenderPackagePresentationManifest(
    bool IsSky,
    string LegacyBillboard,
    BlenderPackageFlipbookManifest? Flipbook);
