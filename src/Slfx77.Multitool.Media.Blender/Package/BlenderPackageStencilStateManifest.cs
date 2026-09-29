// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The projected face winding the source draws and its optional stencil test.</summary>
/// <param name="DrawMode">
///     The <c>SceneStencilDrawMode</c> member name: <c>CounterClockwise</c>, <c>Clockwise</c> or
///     <c>Both</c>.
/// </param>
/// <param name="Test">The explicit stencil test state, or null when none is declared.</param>
public sealed record BlenderPackageStencilStateManifest(string DrawMode, BlenderPackageStencilTestManifest? Test);
