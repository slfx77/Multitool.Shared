// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains inverse-bind cancellation in already admitted native SSE skin position images.</summary>
/// <remarks>
///     Only the exact-real point reference is reassociated. The original palette reductions,
///     skin dots, actual stored byte weights and two-pair reduction retain their separate binary64 evaluation
///     and Float32 store allowances, with exact stored-value identities adding no new error. Optional ancestor
///     contraction visits the original parent chains under the caller's work budget; each contribution otherwise
///     uses constant scratch storage. No source sample changes.
/// </remarks>
internal static class SceneGranny2SkinImages
{
    /// <summary>Intersects completed source images with optional bind-correlated position evidence.</summary>
    /// <param name="position">The already validated stored source point.</param>
    /// <param name="indices">Four validated original palette slots.</param>
    /// <param name="weights">The four unchanged source weight bytes.</param>
    /// <param name="pose">The exact owner of the original worlds, palettes and native frame dispatch.</param>
    /// <param name="skinIndex">The validated original skin identity.</param>
    /// <param name="original">Three completed original bounds, changed only after all optional evidence succeeds.</param>
    /// <param name="chargeWork">Optional persistent work owner charged by ancestor queries before each visited node.</param>
    /// <param name="token">Cancels each slot and before publishing any smaller bounds.</param>
    /// <remarks>
    ///     Unsupported dispatch or nonfinite optional arithmetic retains the complete original image.
    ///     Work-owner exceptions propagate unchanged and cannot be mistaken for an optional numerical refusal.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Preserves original source slots and pose ownership while adding the caller's persistent hierarchy work budget.")]
    internal static void Refine(Vector3 position, ReadOnlySpan<int> indices, ReadOnlySpan<byte> weights,
        ISceneSourcePoseImages pose, int skinIndex, Span<Bound> original, Action<int>? chargeWork,
        CancellationToken token)
    {
        var skin = pose.Document.Skins[skinIndex];
        if (!Supports(pose, skin, indices, token))
        {
            return;
        }

        Span<Node> contributions = stackalloc Node[12];
        Span<Bound> bindPoint = stackalloc Bound[3];
        Span<Bound> worldPoint = stackalloc Bound[3];
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            var contribution = contributions.Slice(slot * 3, 3);
            if (weights[slot] == 0)
            {
                // The complete original kernel and all four dispatch checks already ran, including this slot.
                // Its finite contribution times stored zero is exactly zero; no ancestor proof is necessary.
                contribution.Fill(Node.Constant(0));
                continue;
            }

            if (!TryFillContribution(position, pose, skin, indices[slot], weights[slot], contribution,
                    bindPoint))
            {
                return;
            }

            // A work-owner exception must escape this optional contraction unchanged, including numerical-looking exceptions.
            if (SceneGranny2WorldPointImages.TryEnclose(pose, skin.JointNodeIndices[indices[slot]], bindPoint,
                    worldPoint, chargeWork, token))
            {
                RefineWorldPoint(worldPoint, weights[slot], contribution);
            }
        }

        try
        {
            Span<Bound> refined = stackalloc Bound[3];
            for (var axis = 0; axis < 3; axis++)
            {
                var result = ReduceContributions(contributions, weights, axis);
                var low = result.LowInclusive > original[axis].Low ? result.LowInclusive : original[axis].Low;
                var high = result.HighInclusive < original[axis].High ? result.HighInclusive : original[axis].High;
                if (low > high)
                {
                    return;
                }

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

    /// <summary>
    ///     Bounds native palette and point execution against its exact-real expression over the same actual source
    ///     worlds.
    /// </summary>
    /// <param name="position">The admitted stored source point.</param>
    /// <param name="indices">Four original ordered joint slots.</param>
    /// <param name="weights">Four unchanged source bytes.</param>
    /// <param name="pose">The exact completed source owner.</param>
    /// <param name="skinIndex">Its original inverse-bind skin.</param>
    /// <param name="errors">Three document-space arithmetic errors, published together only after complete success.</param>
    /// <param name="token">Cancels every slot and final publication.</param>
    /// <returns>False for unsupported dispatch or optional nonfinite arithmetic, leaving every destination lane unchanged.</returns>
    /// <remarks>
    ///     The caller first admits the complete native four-slot point graph. Every slot then retains its
    ///     native dispatch check; admitted zero-byte contributions are exactly numerical zero. Actual source worlds
    ///     seed references without charging their preceding execution again. The existing palette, point, stored
    ///     weight and final pair-reduction graph supplies all remaining error. No interval references are subtracted.
    ///     Work and scratch storage are O(1), with no hierarchy traversal, enumeration or retained point cache.
    /// </remarks>
    internal static bool TryEncloseReferenceErrors(Vector3 position, ReadOnlySpan<int> indices,
        ReadOnlySpan<byte> weights, ISceneSourcePoseImages pose, int skinIndex, Span<double> errors,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var skin = pose.Document.Skins[skinIndex];
        if (!Supports(pose, skin, indices, token))
        {
            return false;
        }

        Span<Node> contributions = stackalloc Node[12];
        Span<Bound> bindPoint = stackalloc Bound[3];
        try
        {
            for (var slot = 0; slot < 4; slot++)
            {
                token.ThrowIfCancellationRequested();
                var contribution = contributions.Slice(slot * 3, 3);
                if (weights[slot] == 0)
                {
                    contribution.Fill(Node.Constant(0));
                }
                else if (!TryFillContribution(position, pose, skin, indices[slot], weights[slot], contribution,
                             bindPoint))
                {
                    return false;
                }
            }

            Span<double> completed = stackalloc double[3];
            for (var axis = 0; axis < completed.Length; axis++)
            {
                completed[axis] = ReduceContributions(contributions, weights, axis).Error;
            }

            token.ThrowIfCancellationRequested();
            completed.CopyTo(errors);
            return true;
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Retains both stored pairs, excluding additional error only for one stored unit-weight contribution.</summary>
    /// <param name="contributions">Four complete XYZ contribution graphs in original slot order.</param>
    /// <param name="weights">The four admitted original source bytes, before any destination normalization.</param>
    /// <param name="axis">The document-space output coordinate.</param>
    /// <returns>The complete source point graph, retaining inherited error and every nonidentity reduction allowance.</returns>
    private static Node ReduceContributions(ReadOnlySpan<Node> contributions, ReadOnlySpan<byte> weights, int axis)
    {
        var soleUnitSlot = (weights[0], weights[1], weights[2], weights[3]) switch
        {
            (255, 0, 0, 0) => 0,
            (0, 255, 0, 0) => 1,
            (0, 0, 255, 0) => 2,
            (0, 0, 0, 255) => 3,
            _ => -1
        };
        if (soleUnitSlot >= 0)
        {
            // The original graph already proved every slot finite. Each inactive contribution is numerical
            // zero, while the active contribution has already been stored as Float32. Its pair and final
            // additions of zero are exact, including subnormals. Only a zero sign can change; geometry uses
            // numerical bounds. This premise comes from the source bytes and graph, not interval endpoints.
            return contributions[soleUnitSlot * 3 + axis];
        }

        var first = Stored(contributions[axis].Add(contributions[3 + axis]));
        var second = Stored(contributions[6 + axis].Add(contributions[9 + axis]));
        return Stored(second.Add(first));
    }

    /// <summary>Checks every original slot for the native SSE inverse-bind dispatch, including zero-weight slots.</summary>
    /// <param name="pose">The original synchronized world and frame owner.</param>
    /// <param name="skin">The original skin definition.</param>
    /// <param name="indices">Four validated original joint indices.</param>
    /// <param name="token">Cancels each dispatch check.</param>
    /// <returns>Whether all four contributions use the modeled palette schedule.</returns>
    private static bool Supports(ISceneSourcePoseImages pose, SceneSkin skin, ReadOnlySpan<int> indices,
        CancellationToken token)
    {
        if (skin.BindMode != SceneSkinBindMode.InverseBind)
        {
            return false;
        }

        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            var frame = pose.GetFrame(skin.JointNodeIndices[indices[slot]]);
            if (frame is null || (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Prepares one slot's existing inverse-bind contraction and its palette and skin execution allowances.</summary>
    /// <param name="position">The finite stored source point.</param>
    /// <param name="pose">The source world and dispatch owner.</param>
    /// <param name="skin">The original inverse-bind skin.</param>
    /// <param name="joint">The already validated joint ordinal.</param>
    /// <param name="rawWeight">This slot's unchanged source byte.</param>
    /// <param name="result">Three private contribution lanes before the native pair reduction.</param>
    /// <param name="bindPoint">Receives the same exact-real bind point for optional ancestor contraction.</param>
    /// <returns>Whether the original optional finite proof completed; no work-owner callback runs here.</returns>
    private static bool TryFillContribution(Vector3 position, ISceneSourcePoseImages pose, SceneSkin skin,
        int joint, byte rawWeight, Span<Node> result, Span<Bound> bindPoint)
    {
        try
        {
            var inverse = skin.InverseBindMatrices[joint];
            ReadOnlySpan<float> bind =
            [
                inverse.M11, inverse.M12, inverse.M13, inverse.M14,
                inverse.M21, inverse.M22, inverse.M23, inverse.M24,
                inverse.M31, inverse.M32, inverse.M33, inverse.M34,
                inverse.M41, inverse.M42, inverse.M43, inverse.M44
            ];
            var world = pose.GetWorld(skin.JointNodeIndices[joint]).Components;
            BindPoint(position, bind, bindPoint);
            var weight = StoredWeight(rawWeight);
            for (var axis = 0; axis < 3; axis++)
            {
                var execution = Contribution(position, bind, world, axis, weight, rawWeight);
                var reference = world[12 + axis];
                for (var lane = 0; lane < 3; lane++)
                {
                    reference += bindPoint[lane] * world[lane * 4 + axis];
                }

                reference *= Bound.Exact(weight);
                var correlated = new Node(reference, default, default, execution.Error);
                correlated.RequireFinite();
                result[axis] = correlated;
            }

            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Intersects the existing point reference with a bound of the same point applied to actual stored ancestor
    ///     worlds.
    /// </summary>
    /// <param name="worldPoint">Three exact-real point images already including upstream world-composition roundoff.</param>
    /// <param name="rawWeight">The unchanged source byte whose actual stored weight scales this reference.</param>
    /// <param name="contribution">The existing reference and downstream palette and skin rounding allowances.</param>
    /// <remarks>
    ///     Upstream world errors belong inside the supplied image, while the existing contribution error
    ///     covers only palette and skin operations. Reusing it avoids charging world-composition losses twice.
    /// </remarks>
    private static void RefineWorldPoint(ReadOnlySpan<Bound> worldPoint, byte rawWeight, Span<Node> contribution)
    {
        var weight = Bound.Exact(StoredWeight(rawWeight));
        for (var axis = 0; axis < 3; axis++)
        {
            var candidate = worldPoint[axis] * weight;
            if (!double.IsFinite(candidate.Low) || !double.IsFinite(candidate.High))
            {
                continue;
            }

            var original = contribution[axis];
            var low = candidate.Low > original.Value.Low ? candidate.Low : original.Value.Low;
            var high = candidate.High < original.Value.High ? candidate.High : original.Value.High;
            if (low <= high)
            {
                contribution[axis] = new Node(Bound.FromBounds(low, high), default, default, original.Error);
            }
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
            {
                value += Bound.Exact(position[row]) * Bound.Exact(bind[row * 4 + axis]);
            }

            result[axis] = value;
        }
    }

    /// <summary>Charges the native palette rows and original ordered point, translation and weight operations.</summary>
    /// <param name="position">The stored source point.</param>
    /// <param name="bind">The unchanged authored inverse-bind lanes.</param>
    /// <param name="world">The already enclosed actual stored world lanes.</param>
    /// <param name="axis">One output column, from zero through two.</param>
    /// <param name="weight">The actual stored source byte-times-reciprocal result.</param>
    /// <param name="rawWeight">The unchanged source byte that produced the stored weight.</param>
    /// <returns>The original exact-real contribution with all native rounding carried separately.</returns>
    private static Node Contribution(Vector3 position, ReadOnlySpan<float> bind, IReadOnlyList<Bound> world,
        int axis, double weight, byte rawWeight)
    {
        var value = Stored(Node.Constant(position.X).Multiply(PaletteLane(bind, world, 0, axis)));
        value = Stored(PaletteLane(bind, world, 3, axis).Add(value));
        value = Stored(value.Add(Stored(Node.Constant(position.Y).Multiply(PaletteLane(bind, world, 1, axis)))));
        value = Stored(value.Add(Stored(Node.Constant(position.Z).Multiply(PaletteLane(bind, world, 2, axis)))));
        // The point sum above represents a finite Float32 store. Byte 255 times the stored reciprocal is
        // 1 + 127/2^31 before conversion, below the midpoint 1 + 128/2^31, and therefore stores exactly one.
        // Multiplying an already stored value by one is exact in PC53 and Float32, including signed zero
        // and subnormals. Preserve its existing error; the exact-real Value need not itself be Float32.
        return rawWeight == byte.MaxValue ? value : Stored(value.Multiply(Node.Constant(weight)));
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
        var second = Stored(Node.Constant(bind[row * 4 + 1])
            .Multiply(SceneGranny2ImageRefinement.ExactImage(world[4 + axis])));
        var third = Stored(Node.Constant(bind[row * 4 + 2])
            .Multiply(SceneGranny2ImageRefinement.ExactImage(world[8 + axis])));
        var value = Stored(first.Add(second));
        if (row == 3)
        {
            value = Stored(value.Add(SceneGranny2ImageRefinement.ExactImage(world[12 + axis])));
        }

        return Stored(value.Add(third));
    }

    /// <summary>Reads the exact native rounded byte weight, including the stored reciprocal's deviation from one over 255.</summary>
    /// <param name="weight">The unchanged source byte.</param>
    /// <returns>The actual finite Float32 result, represented exactly as binary64.</returns>
    /// <remarks>A byte times a Float32 reciprocal is exact in binary64; the cast retains the original explicit store.</remarks>
    internal static double StoredWeight(byte weight)
    {
        return (float)(weight * (double)BitConverter.Int32BitsToSingle(0x3b808081));
    }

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
