// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using S = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using F = Slfx77.Multitool.Media.Blender.BlendDirectRigCurveMotion;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Propagates direct pose motion through Blender's quaternion, bone parenting and deformation matrices.</summary>
internal static class BlendDirectRigPoseMotion
{
    internal static bool IsConstant(BlendMatrixEnvelope basis) =>
        basis.Components.All(static lane => lane.Low.Equals(lane.High));

    internal static S[] Local(ReadOnlySpan<S> properties, BlendMatrixEnvelope runtime, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (IsConstant(runtime))
        {
            // The native basis is constant throughout this same complete window, including its endpoints.
            return SceneGranny2SkinMotion.BlenderConstant(runtime.Components);
        }
        Span<S> rotation = stackalloc S[4];
        // Stored properties are XYZ location, WXYZ quaternion, XYZ scale. Native norm reduces W first.
        for (var lane = 0; lane < 4; lane++)
        {
            rotation[lane] = F.Store(properties[3 + lane]);
        }
        var squared = F.Optional(rotation[0].Multiply(rotation[0]));
        for (var lane = 1; lane < 4; lane++)
        {
            squared = F.Optional(squared.Add(F.Optional(rotation[lane].Multiply(rotation[lane]))));
        }
        var reciprocal = F.Store(squared).ReciprocalSquareRoot(S.Float32RoundingUnit);
        reciprocal.RequireFinite();
        for (var lane = 0; lane < 4; lane++)
        {
            rotation[lane] = Double(F.Store(rotation[lane].Multiply(reciprocal)).Multiply(S.Constant(Math.Sqrt(2))));
        }
        var matrix = new S[16];
        for (var row = 0; row < 3; row++)
        {
            var next = (row + 1) % 3;
            var other = (row + 2) % 3;
            var firstSquare = row == 0 ? 2 : 1;
            var secondSquare = row == 2 ? 2 : 3;
            var firstTerm = Double(rotation[firstSquare].Multiply(rotation[firstSquare]));
            var secondTerm = Double(rotation[secondSquare].Multiply(rotation[secondSquare]));
            var diagonal = Double(S.Constant(1).Subtract(firstTerm));
            matrix[row * 4 + row] = F.Store(Double(diagonal.Subtract(secondTerm)));
            var cross = Double(rotation[1 + row].Multiply(rotation[1 + next]));
            var scalar = Double(rotation[0].Multiply(rotation[1 + other]));
            matrix[row * 4 + next] = F.Store(Double(cross.Add(scalar)));
            matrix[next * 4 + row] = F.Store(Double(cross.Subtract(scalar)));
        }
        for (var row = 0; row < 3; row++)
        {
            var factor = F.Store(properties[7 + row]);
            for (var column = 0; column < 3; column++)
            {
                matrix[row * 4 + column] = F.Store(matrix[row * 4 + column].Multiply(factor));
            }
            matrix[12 + row] = F.Store(properties[row]);
        }
        matrix[15] = S.Constant(1);
        SceneMotionRuntimeImages.ContractErrors(matrix, runtime.Components, token);
        return matrix;
    }

    internal static S[] Pose(S[] local, S[] transform, bool root, CancellationToken token)
    {
        var pose = SceneGranny2SkinMotion.BlenderProduct(local, transform, token);
        for (var axis = 0; axis < 3; axis++)
        {
            var sum = S.Constant(0);
            for (var lane = 0; lane < 3; lane++)
            {
                sum = F.Optional(sum.Add(F.Optional(local[12 + lane].Multiply(transform[lane * 4 + axis]))));
            }
            var translated = F.Store(sum.Add(transform[12 + axis]));
            pose[12 + axis] = root ? F.Store(translated.Add(S.Constant(0))) : translated;
        }
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            pose[row * 4 + column] = F.Store(pose[row * 4 + column].Multiply(S.Constant(1)));
        }
        return pose;
    }

    private static S Double(S value) => value.Round(Math.ScaleB(1d, -53), double.Epsilon);
}
