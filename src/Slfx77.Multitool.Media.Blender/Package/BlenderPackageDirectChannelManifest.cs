// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Prepared editable pose controls, with original knot times and native Bezier handles when needed.</summary>
/// <param name="Joint">Original palette index of the keyed bone.</param>
/// <param name="Property">Native location, rotation_quaternion or scale property.</param>
/// <param name="Times">Float32 times in source seconds, one scalar per knot.</param>
/// <param name="Values">Float32 key values, with three or four components per knot.</param>
/// <param name="SegmentInterpolations">One BEZIER, LINEAR or CONSTANT mode per interval.</param>
/// <param name="HandleLeftTimes">Float32 left-handle seconds, present when any interval uses Bezier.</param>
/// <param name="HandleRightTimes">Float32 right-handle seconds on the same knot grid.</param>
/// <param name="HandleLeftValues">Complete left-handle component values, preserving quaternion amplitude.</param>
/// <param name="HandleRightValues">Complete right-handle component values.</param>
public sealed record BlenderPackageDirectChannelManifest(int Joint, string Property,
    BlenderPackageStreamManifest Times, BlenderPackageStreamManifest Values,
    IReadOnlyList<string> SegmentInterpolations, BlenderPackageStreamManifest? HandleLeftTimes,
    BlenderPackageStreamManifest? HandleRightTimes, BlenderPackageStreamManifest? HandleLeftValues,
    BlenderPackageStreamManifest? HandleRightValues);
