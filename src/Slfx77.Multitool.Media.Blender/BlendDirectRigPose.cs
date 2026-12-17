// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Provides true source-rest pose components once; clips carry only differing or animated properties.</summary>
internal sealed record BlendDirectRigPose(IReadOnlyList<float> Location, IReadOnlyList<float> RotationQuaternion,
    IReadOnlyList<float> Scale);
