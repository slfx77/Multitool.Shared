// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>An independently timed editable channel bound by source node and component identity.</summary>
/// <param name="SourceDomain">The original ordered track collection.</param>
/// <param name="SourceTrack">The original track index.</param>
/// <param name="Node">The source node, never a name lookup.</param>
/// <param name="Property">Translation, Rotation, Scale, EulerRotation, MorphWeights, LocalMatrix or PostTransform.</param>
/// <param name="ComponentOffset">The first axis or shape ordinal driven by this channel.</param>
/// <param name="Width">Numeric components per key value.</param>
/// <param name="Interpolation">Step, Linear or CubicSpline; cubic derivatives are per second.</param>
/// <param name="Times">Scalar Float32 source seconds.</param>
/// <param name="Values">Scalar Float32 flattened key-major components; cubic keys contain incoming/value/outgoing vectors.</param>
/// <param name="SegmentInterpolations">Optional outgoing interval policies, retaining cubic layout for mixed-policy curves.</param>
/// <param name="RotationCurve">ComponentPolynomial preserves raw quaternion curve amplitudes and signs; null retains shortest-path converted keys.</param>
public sealed record BlenderPackageAnimationChannelManifest(string SourceDomain, int SourceTrack, int Node,
    string Property, int ComponentOffset, int Width, string Interpolation,
    BlenderPackageStreamManifest Times, BlenderPackageStreamManifest Values,
    IReadOnlyList<string>? SegmentInterpolations = null, string? RotationCurve = null);
