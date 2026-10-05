// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains inverse-bind cancellation in already admitted native SSE skin position images.</summary>
/// <remarks>Only the exact-real point reference is reassociated. The original palette reductions,
/// skin dots, actual stored byte weights and two-pair reduction retain their separate binary64 evaluation
/// and Float32 store allowances. Work and scratch storage are constant for four original slots.
/// This helper neither encloses upstream world production nor changes any source sample.</remarks>
internal static class SceneGranny2SkinImages
{
    /// <summary>Intersects completed source images with optional bind-correlated position evidence.</summary>
    /// <param name="position">The already validated stored source point.</param>
    /// <param name="indices">Four validated original palette slots.</param>
    /// <param name="weights">The four unchanged source weight bytes.</param>
    /// <param name="pose">The exact owner of the original worlds, palettes and native frame dispatch.</param>
    /// <param name="skinIndex">The validated original skin identity.</param>
    /// <param name="original">Three completed original bounds, changed only after all optional evidence succeeds.</param>
    /// <param name="token">Cancels each slot and before publishing any smaller bounds.</param>
    /// <remarks>Unsupported dispatch or nonfinite optional arithmetic retains the complete original image.</remarks>
    internal static void Refine(Vector3 position, ReadOnlySpan<int> indices, ReadOnlySpan<byte> weights,
        SceneSourcePoseEnclosure pose, int skinIndex, Span<Bound> original, CancellationToken token)
    {
        var skin = pose.Document.Skins[skinIndex];
        if (!Supports(pose, skin, indices, token)) return;
        try
        {
            Span<Node> contributions = stackalloc Node[12];
            for (var slot = 0; slot < 4; slot++)
            {
                token.ThrowIfCancellationRequested();
                FillContribution(position, pose, skin, indices[slot], weights[slot], contributions.Slice(slot * 3, 3));
            }

            Span<Bound> refined = stackalloc Bound[3];
            for (var axis = 0; axis < 3; axis++)
            {
                var first = Stored(contributions[axis].Add(contributions[3 + axis]));
                var second = Stored(contributions[6 + axis].Add(contributions[9 + axis]));
                var result = Stored(second.Add(first));
                var low = result.LowInclusive > original[axis].Low ? result.LowInclusive : original[axis].Low;
                var high = result.HighInclusive < original[axis].High ? result.HighInclusive : original[axis].High;
                if (low > high) return;
                refined[axis] = Bound.FromBounds(low, high);
            }
            token.ThrowIfCancellationRequested();
            refined.CopyTo(original);
        }
        catch (NotSupportedException)
        {
            // Optional finite-domain failure cannot revoke the already completed original proof.
        }
    }

    /// <summary>Checks every original slot for the native SSE inverse-bind dispatch, including zero-weight slots.</summary>
    /// <param name="pose">The original synchronized world and frame owner.</param>
    /// <param name="skin">The original skin definition.</param>
    /// <param name="indices">Four validated original joint indices.</param>
    /// <param name="token">Cancels each dispatch check.</param>
    /// <returns>Whether all four contributions use the modeled palette schedule.</returns>
    private static bool Supports(SceneSourcePoseEnclosure pose, SceneSkin skin, ReadOnlySpan<int> indices,
        CancellationToken token)
    {
        if (skin.BindMode != SceneSkinBindMode.InverseBind) return false;
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            var frame = pose.NativeFrames[skin.JointNodeIndices[indices[slot]]];
            if (frame is null || (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0) return false;
        }
        return true;
    }

    /// <summary>Contracts one slot's three exact-real point references after charging its complete original execution.</summary>
    /// <param name="position">The finite stored source point.</param>
    /// <param name="pose">The source world and dispatch owner.</param>
    /// <param name="skin">The original inverse-bind skin.</param>
    /// <param name="joint">The already validated joint ordinal.</param>
    /// <param name="rawWeight">This slot's unchanged source byte.</param>
    /// <param name="result">Three private contribution lanes before the native pair reduction.</param>
    private static void FillContribution(Vector3 position, SceneSourcePoseEnclosure pose, SceneSkin skin,
        int joint, byte rawWeight, Span<Node> result)
    {
        var inverse = skin.InverseBindMatrices[joint];
        ReadOnlySpan<float> bind = [inverse.M11, inverse.M12, inverse.M13, inverse.M14,
            inverse.M21, inverse.M22, inverse.M23, inverse.M24,
            inverse.M31, inverse.M32, inverse.M33, inverse.M34,
            inverse.M41, inverse.M42, inverse.M43, inverse.M44];
        var world = pose.WorldMatrices[skin.JointNodeIndices[joint]].Components;
        Span<Bound> bindPoint = stackalloc Bound[3];
        BindPoint(position, bind, bindPoint);
        var weight = StoredWeight(rawWeight);
        for (var axis = 0; axis < 3; axis++)
        {
            var execution = Contribution(position, bind, world, axis, weight);
            var reference = world[12 + axis];
            for (var lane = 0; lane < 3; lane++)
                reference += bindPoint[lane] * world[lane * 4 + axis];
            reference *= Bound.Exact(weight);
            var correlated = new Node(reference, default, default, execution.Error);
            correlated.RequireFinite();
            result[axis] = correlated;
        }
    }

    /// <summary>Encloses the exact-real bind-space point without introducing another executed source transform.</summary>
    /// <param name="position">The unchanged stored local point.</param>
    /// <param name="bind">The exact authored row-major inverse-bind coefficients.</param>
    /// <param name="result">Three outward exact-real reference components.</param>
    private static void BindPoint(Vector3 position, ReadOnlySpan<float> bind, Span<Bound> result)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var value = Bound.Exact(bind[12 + axis]);
            for (var row = 0; row < 3; row++)
                value += Bound.Exact(position[row]) * Bound.Exact(bind[row * 4 + axis]);
            result[axis] = value;
        }
    }

    /// <summary>Charges the native palette rows and original ordered point, translation and weight operations.</summary>
    /// <param name="position">The stored source point.</param>
    /// <param name="bind">The unchanged authored inverse-bind lanes.</param>
    /// <param name="world">The already enclosed actual stored world lanes.</param>
    /// <param name="axis">One output column, from zero through two.</param>
    /// <param name="weight">The actual stored source byte-times-reciprocal result.</param>
    /// <returns>The original exact-real contribution with all native rounding carried separately.</returns>
    private static Node Contribution(Vector3 position, ReadOnlySpan<float> bind, IReadOnlyList<Bound> world,
        int axis, double weight)
    {
        var value = Stored(Node.Constant(position.X).Multiply(PaletteLane(bind, world, 0, axis)));
        value = Stored(PaletteLane(bind, world, 3, axis).Add(value));
        value = Stored(value.Add(Stored(Node.Constant(position.Y).Multiply(PaletteLane(bind, world, 1, axis)))));
        value = Stored(value.Add(Stored(Node.Constant(position.Z).Multiply(PaletteLane(bind, world, 2, axis)))));
        return Stored(value.Multiply(Node.Constant(weight)));
    }

    /// <summary>Retains the original five-operation basis or six-operation translation SSE palette reduction.</summary>
    /// <param name="bind">The original exact inverse-bind coefficients.</param>
    /// <param name="world">Actual stored world images, seeded without recharging upstream hierarchy errors.</param>
    /// <param name="row">The source inverse-bind row, from zero through three.</param>
    /// <param name="axis">The output column, from zero through two.</param>
    /// <returns>One exact-real palette reference and its original execution's rounding allowance.</returns>
    private static Node PaletteLane(ReadOnlySpan<float> bind, IReadOnlyList<Bound> world, int row, int axis)
    {
        var first = Stored(Node.Constant(bind[row * 4]).Multiply(SceneGranny2ImageRefinement.ExactImage(world[axis])));
        var second = Stored(Node.Constant(bind[row * 4 + 1]).Multiply(SceneGranny2ImageRefinement.ExactImage(world[4 + axis])));
        var third = Stored(Node.Constant(bind[row * 4 + 2]).Multiply(SceneGranny2ImageRefinement.ExactImage(world[8 + axis])));
        var value = Stored(first.Add(second));
        if (row == 3) value = Stored(value.Add(SceneGranny2ImageRefinement.ExactImage(world[12 + axis])));
        return Stored(value.Add(third));
    }

    /// <summary>Reads the exact native rounded byte weight, including the stored reciprocal's deviation from one over 255.</summary>
    /// <param name="weight">The unchanged source byte.</param>
    /// <returns>The actual finite Float32 result, represented exactly as binary64.</returns>
    /// <remarks>A byte times a Float32 reciprocal is exact in binary64; the cast retains the original explicit store.</remarks>
    private static double StoredWeight(byte weight) => (float)(weight * (double)BitConverter.Int32BitsToSingle(0x3b808081));

    /// <summary>Charges one binary64 operation followed by its separate native Float32 store.</summary>
    /// <param name="value">The exact-real operation and previously carried rounding allowance.</param>
    /// <returns>A finite stored operation image with gradual underflow covered at both boundaries.</returns>
    /// <exception cref="NotSupportedException">The optional enlarged domain cannot be enclosed finitely.</exception>
    private static Node Stored(Node value)
    {
        var result = SceneGranny2ImageRefinement.Round(value, SceneGranny2Precision.Pc53).StoreFloat32();
        result.RequireFinite();
        return result;
    }
}
