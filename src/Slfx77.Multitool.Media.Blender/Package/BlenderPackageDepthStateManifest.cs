// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Independent depth-test, depth-write, comparison and bias declarations in the source's own units.</summary>
/// <param name="Test">Whether the depth comparison is enabled.</param>
/// <param name="Write">Whether depth writes are requested, independent of the test.</param>
/// <param name="Compare">The <c>SceneCompareFunction</c> member name between incoming and stored depth.</param>
/// <param name="ConstantBias">The exact constant bias, retained without unit conversion.</param>
/// <param name="SlopeBias">The exact slope bias, retained without unit conversion.</param>
public sealed record BlenderPackageDepthStateManifest(
    bool Test,
    bool Write,
    string Compare,
    double ConstantBias,
    double SlopeBias);
