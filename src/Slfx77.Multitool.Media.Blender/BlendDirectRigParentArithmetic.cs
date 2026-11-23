// SPDX-License-Identifier: 0BSD

using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the FULL, inherited-rotation, local-location branch of native bone parenting.</summary>
/// <remarks>Blender 5.1.1 armature.cc BKE_bone_parent_transform_apply uses a four-by-four product and then
/// separately overwrites XYZ translation with mul_v3_m4v3; post_scale is one in this branch. Fresh direct
/// armatures have zero cyclic offset, no constraints, no connected bones or IK. All sixteen product lanes
/// are retained. This uses the existing Windows x64 pair-product and optional scalar-contraction profile.
/// https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/armature.cc .</remarks>
internal static class BlendDirectRigParentArithmetic
{
    /// <summary>Applies the already composed rest/parent matrix without changing native operation order.</summary>
    internal static BlendMatrixEnvelope Pose(BlendMatrixEnvelope local, BlendMatrixEnvelope parentTransform,
        bool root, CancellationToken token)
    {
        var lanes = A.Product(local, parentTransform, token).Components.ToArray();
        Span<B> position = stackalloc B[3];
        Span<B> translated = stackalloc B[3];
        for (var axis = 0; axis < 3; axis++)
        {
            position[axis] = local.Components[12 + axis];
        }
        // This ordered reduction includes the native scalar reduction; its harmless initial +0 only widens it.
        A.Transform(parentTransform, position, translated);
        for (var axis = 0; axis < 3; axis++)
        {
            lanes[12 + axis] = root ? A.Store(A.Sum(A.Input(translated[axis]), B.Exact(0))) : translated[axis];
        }
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                lanes[row * 4 + column] = A.Store(A.Multiply(A.Input(lanes[row * 4 + column]), B.Exact(1)));
            }
        }
        token.ThrowIfCancellationRequested();
        return new BlendMatrixEnvelope(lanes);
    }
}
