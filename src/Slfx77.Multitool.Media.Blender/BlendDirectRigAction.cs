// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Keeps original clip identity and the exact source matrix tracks consumed by this armature.</summary>
internal sealed record BlendDirectRigAction(int SourceClip, string Name, float DurationSeconds,
    IReadOnlyList<int> SourceMatrixTracks, IReadOnlyList<BlendDirectRigChannel> Channels)
{
    /// <summary>Zero retains original key placement; otherwise records the common native frame lattice spacing.</summary>
    internal double FrameLatticeStep { get; init; }

    /// <summary>Maximum displacement from the original source knots, in seconds; not a geometry certificate.</summary>
    internal double MaximumKeyTimeShiftSeconds { get; init; }
}
