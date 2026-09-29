// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Stencil-test enablement, reference, masks and outcome operations as unsigned 32-bit declarations.</summary>
/// <param name="Compare">The <c>SceneCompareFunction</c> member name between the masked reference and masked stored value.</param>
/// <param name="Reference">The exact unsigned reference.</param>
/// <param name="ReadMask">The mask applied to both comparison operands.</param>
/// <param name="WriteMask">The mask selecting which stored bits an update may change.</param>
/// <param name="FailOperation">The <c>SceneStencilOperation</c> member name when the stencil comparison fails.</param>
/// <param name="DepthFailOperation">The operation when stencil passes but an enabled depth test fails.</param>
/// <param name="PassOperation">The operation when stencil passes and depth passes or is disabled.</param>
/// <param name="Enabled">Whether stencil testing is enabled; a disabled test keeps its fields.</param>
public sealed record BlenderPackageStencilTestManifest(
    string Compare,
    uint Reference,
    uint ReadMask,
    uint WriteMask,
    string FailOperation,
    string DepthFailOperation,
    string PassOperation,
    bool Enabled);
