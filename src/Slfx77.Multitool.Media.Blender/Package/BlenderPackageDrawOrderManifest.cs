// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Authored draw priority and requested depth sorting, stored by the script as <c>mt_draw_order</c>.</summary>
/// <param name="Priority">The relative draw priority; lower values precede higher values.</param>
/// <param name="Sort">The <c>SceneDrawSort</c> member name: <c>Authored</c>, <c>FrontToBack</c> or <c>BackToFront</c>.</param>
public sealed record BlenderPackageDrawOrderManifest(int Priority, string Sort);
