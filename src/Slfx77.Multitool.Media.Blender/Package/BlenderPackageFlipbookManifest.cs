// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>One authored flipbook membership, retained with its original double-precision period.</summary>
/// <param name="GroupIdentity">The exact ordinal group identity shared by the sequence's members.</param>
/// <param name="FrameIndex">The zero-based frame ordinal.</param>
/// <param name="FrameCount">The complete number of frames in the group.</param>
/// <param name="PeriodSeconds">The unchanged authored period of one cycle.</param>
public sealed record BlenderPackageFlipbookManifest(
    string GroupIdentity,
    int FrameIndex,
    int FrameCount,
    double PeriodSeconds);
