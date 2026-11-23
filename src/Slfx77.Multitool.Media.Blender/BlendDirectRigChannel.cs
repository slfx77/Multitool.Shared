// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns an editable bone channel in source seconds; quaternion values use Blender WXYZ order.</summary>
internal sealed record BlendDirectRigChannel(int Joint, string Property, int Width,
    IReadOnlyList<float> Times, IReadOnlyList<float> Values, IReadOnlyList<string> SegmentInterpolations,
    IReadOnlyList<float> HandleLeftTimes, IReadOnlyList<float> HandleRightTimes,
    IReadOnlyList<float> HandleLeftValues, IReadOnlyList<float> HandleRightValues)
{
    /// <summary>True only for the bounded original-quadratic chord candidate.</summary>
    internal bool UsesLinearChords { get; init; }

    /// <summary>Whole-span raw component deviation against mapped source controls, excluding runtime arithmetic.</summary>
    internal double MaximumLinearChordDeviation { get; init; }
}

