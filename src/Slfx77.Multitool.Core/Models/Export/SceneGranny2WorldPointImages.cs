// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Contracts a point through admitted native ancestors while retaining every world-composition rounding loss.</summary>
/// <remarks>The result encloses the exact-real point times the actual stored world, not a newly executed point
/// transform. Each edge reassociates only the reference and adds its matrix-store error in the unchanged world
/// coordinate axes. Traversal uses constant scratch, stops after 256 visited ancestors, and borrows the original
/// pose's validated parent owner. An admitted SSE edge may also contract its point dot through at most two
/// complete quaternion graphs, constant work within the already charged visit. Unsupported composition cuts
/// retain the complete existing world image.</remarks>
internal static class SceneGranny2WorldPointImages
{
    internal const int MaximumAncestors = 256;

    /// <summary>Intersects complete point images at supported ancestor cuts without modifying original world matrices.</summary>
    /// <param name="pose">The original completed pose, with its validated parent ownership.</param>
    /// <param name="nodeIndex">The original node whose actual stored world is being applied.</param>
    /// <param name="point">Three finite exact-real point ranges, with an implicit homogeneous component of one.</param>
    /// <param name="result">At least three result lanes, published together; trailing lanes remain unchanged.</param>
    /// <param name="chargeWork">Optional shared work owner, charged before every visited ancestor including a cut.</param>
    /// <param name="token">Cancels visits, native-basis evaluation and final publication.</param>
    /// <returns>Whether at least one finite complete image was established; false leaves result unchanged.</returns>
    /// <exception cref="ArgumentNullException">The source pose is null.</exception>
    /// <exception cref="ArgumentException">The point or output lane count is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The original node index is outside the pose.</exception>
    /// <exception cref="OperationCanceledException">Cancellation preserves the complete caller destination.</exception>
    /// <remarks>Original pose and source-kernel admission remain caller premises. Work-owner exceptions are never
    /// caught. Optional proof failure, unsupported dispatch and the depth ceiling retain the best complete cut;
    /// no truncated hierarchy is treated as an identity. Per-query time is O(min(depth, 256)), with O(1) storage.</remarks>
    internal static bool TryEnclose(SceneSourcePoseEnclosure pose, int nodeIndex, ReadOnlySpan<Bound> point,
        Span<Bound> result, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegative(nodeIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(nodeIndex, pose.WorldMatrices.Count);
        if (point.Length != 3 || result.Length < 3)
            throw new ArgumentException("A native world point requires three input and output lanes.");
        Span<Bound> current = stackalloc Bound[3];
        Span<Bound> next = stackalloc Bound[3];
        Span<Bound> best = stackalloc Bound[3];
        Span<double> losses = stackalloc double[3];
        Span<double> nextLosses = stackalloc double[3];
        losses.Clear();
        point.CopyTo(current);
        var hasImage = false;
        for (var depth = 0; depth < MaximumAncestors; depth++)
        {
            token.ThrowIfCancellationRequested();
            chargeWork?.Invoke(1);
            token.ThrowIfCancellationRequested();
            if (!IncludeCut(current, pose.WorldMatrices[nodeIndex].Components, losses, best, hasImage)) break;
            hasImage = true;
            var parent = pose.GetParentIndex(nodeIndex);
            if (!TryStep(pose, nodeIndex, current, losses, next, nextLosses, token)) break;
            if (parent < 0)
            {
                IncludeIdentity(next, nextLosses, best);
                break;
            }
            next.CopyTo(current);
            nextLosses.CopyTo(losses);
            nodeIndex = parent;
        }
        token.ThrowIfCancellationRequested();
        if (hasImage) best.CopyTo(result);
        return hasImage;
    }

    /// <summary>Adds the complete actual-world box at one ancestor cut to the already proved intersections.</summary>
    /// <param name="point">The exact-real transformed point at this cut.</param>
    /// <param name="world">The complete actual stored world at the cut.</param>
    /// <param name="losses">All already traversed matrix-rounding losses in final world axes.</param>
    /// <param name="best">Three privately retained original-node images.</param>
    /// <param name="intersect">Whether best already contains a complete earlier cut.</param>
    /// <returns>Whether this entire cut is finite and consistent, publishing no partial axes on failure.</returns>
    private static bool IncludeCut(ReadOnlySpan<Bound> point, IReadOnlyList<Bound> world,
        ReadOnlySpan<double> losses, Span<Bound> best, bool intersect)
    {
        Span<Bound> candidate = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var value = world[12 + axis];
            for (var row = 0; row < 3; row++) value += point[row] * world[row * 4 + axis];
            candidate[axis] = value + Bound.Around(0, losses[axis]);
        }
        return Intersect(candidate, best, intersect);
    }

    /// <summary>Retains the explicit identity parent only after a native root's complete composition loss was charged.</summary>
    /// <param name="point">The exact-real point after the root's native local transform.</param>
    /// <param name="losses">Complete stored-world losses in final axes.</param>
    /// <param name="best">Earlier complete cuts, unchanged if the optional identity image is unavailable.</param>
    private static void IncludeIdentity(ReadOnlySpan<Bound> point, ReadOnlySpan<double> losses, Span<Bound> best)
    {
        Span<Bound> candidate = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++) candidate[axis] = point[axis] + Bound.Around(0, losses[axis]);
        Intersect(candidate, best, true);
    }

    /// <summary>Publishes an entire finite intersection, retaining existing bits at tied bounds.</summary>
    /// <param name="candidate">Three complete independent candidate images.</param>
    /// <param name="best">The private current images and publication destination.</param>
    /// <param name="intersect">Whether best already holds valid complete images.</param>
    /// <returns>False for a nonfinite, unordered or disjoint optional candidate.</returns>
    private static bool Intersect(ReadOnlySpan<Bound> candidate, Span<Bound> best, bool intersect)
    {
        Span<Bound> completed = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var low = candidate[axis].Low;
            var high = candidate[axis].High;
            if (!double.IsFinite(low) || !double.IsFinite(high) || low > high) return false;
            if (intersect)
            {
                low = low > best[axis].Low ? low : best[axis].Low;
                high = high < best[axis].High ? high : best[axis].High;
                if (low > high) return false;
            }
            completed[axis] = Bound.FromBounds(low, high);
        }
        completed.CopyTo(best);
        return true;
    }

    /// <summary>Moves one exact-real point to its original parent while accumulating only native world-composition error.</summary>
    /// <param name="pose">Original frame, world and node ownership.</param>
    /// <param name="node">The currently visited original node.</param>
    /// <param name="point">Three current exact-real point ranges.</param>
    /// <param name="losses">Previously accumulated final-axis losses.</param>
    /// <param name="next">Receives three exact-real parent-space point ranges.</param>
    /// <param name="nextLosses">Receives complete final-axis losses after this edge.</param>
    /// <param name="token">Cancels shared native basis evaluation.</param>
    /// <returns>False at unsupported dispatch or nonfinite optional proof arithmetic.</returns>
    private static bool TryStep(SceneSourcePoseEnclosure pose, int node, ReadOnlySpan<Bound> point,
        ReadOnlySpan<double> losses, Span<Bound> next, Span<double> nextLosses, CancellationToken token)
    {
        if (pose.Document.Nodes[node].RigidSkinBinding is not null || pose.NativeFrames[node] is not { } frame ||
            (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0) return false;
        if (frame.Components == SceneGranny2TransformComponents.None)
        {
            point.CopyTo(next);
            losses.CopyTo(nextLosses);
            return true;
        }
        try
        {
            Span<Bound> parent = stackalloc Bound[16];
            CopyParent(pose, pose.GetParentIndex(node), parent);
            if (frame.Components == SceneGranny2TransformComponents.Translation)
                TranslationStep(frame, parent, point, losses, next, nextLosses);
            else
                SseStep(frame, parent, point, losses, next, nextLosses, token);
            for (var axis = 0; axis < 3; axis++)
                if (!Finite(next[axis]) || !double.IsFinite(nextLosses[axis])) return false;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
        catch (ArithmeticException)
        {
            return false;
        }
    }

    /// <summary>Checks a complete exact-real interval before it can replace the current ancestor input.</summary>
    /// <param name="value">The optional transformed point component.</param>
    /// <returns>Whether both endpoints are finite and ordered.</returns>
    private static bool Finite(Bound value) =>
        double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;

    /// <summary>Copies the already admitted actual parent image or the source producer's explicit root identity.</summary>
    /// <param name="pose">The complete original worlds.</param>
    /// <param name="parentIndex">The original parent or minus one for a root.</param>
    /// <param name="result">Sixteen private affine parent lanes.</param>
    private static void CopyParent(SceneSourcePoseEnclosure pose, int parentIndex, Span<Bound> result)
    {
        if (parentIndex >= 0)
        {
            var source = pose.WorldMatrices[parentIndex].Components;
            for (var lane = 0; lane < 16; lane++) result[lane] = source[lane];
        }
        else
        {
            result.Clear();
            result[0] = result[5] = result[10] = result[15] = Bound.Exact(1);
        }
    }

    /// <summary>Reassociates a translation-only native edge and charges its distinct original x87 reduction orders.</summary>
    /// <param name="frame">The original translation-only frame and precision.</param>
    /// <param name="parent">Actual stored parent lanes.</param>
    /// <param name="point">Exact-real point before this edge.</param>
    /// <param name="losses">Prior errors in world axes.</param>
    /// <param name="next">The exact-real point plus the stored frame translation.</param>
    /// <param name="nextLosses">Prior errors plus the newly stored world translation error.</param>
    private static void TranslationStep(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> parent,
        ReadOnlySpan<Bound> point, ReadOnlySpan<double> losses, Span<Bound> next, Span<double> nextLosses)
    {
        ReadOnlySpan<int> order = [0, 2, 1, 2, 1, 0, 0, 2, 1];
        for (var axis = 0; axis < 3; axis++)
        {
            var first = order[axis * 3];
            var second = order[axis * 3 + 1];
            var third = order[axis * 3 + 2];
            var a = NativeProduct(frame.Translation[first], parent[first * 4 + axis], frame.Precision);
            var b = NativeProduct(frame.Translation[second], parent[second * 4 + axis], frame.Precision);
            var c = NativeProduct(frame.Translation[third], parent[third * 4 + axis], frame.Precision);
            var sum = SceneGranny2ImageRefinement.Round(a.Add(b), frame.Precision);
            sum = SceneGranny2ImageRefinement.Round(sum.Add(c), frame.Precision);
            sum = SceneGranny2ImageRefinement.Round(sum.Add(SceneGranny2ImageRefinement.ExactImage(parent[12 + axis])),
                frame.Precision).StoreFloat32();
            sum.RequireFinite();
            next[axis] = point[axis] + frame.Translation[axis];
            nextLosses[axis] = (Bound.Exact(losses[axis]) + Bound.Exact(sum.Error)).High;
        }
    }

    /// <summary>Reassociates the actual SSE rotation basis and translation while charging each original world lane's stores.</summary>
    /// <param name="frame">The admitted native SSE frame, including contribution-sign alternatives.</param>
    /// <param name="parent">The already stored parent world image.</param>
    /// <param name="point">The exact-real point before the edge.</param>
    /// <param name="losses">Prior final-axis losses.</param>
    /// <param name="next">The exact-real point in parent space, with no invented point stores.</param>
    /// <param name="nextLosses">Prior errors plus point-weighted world-composition losses.</param>
    /// <param name="token">Cancels the original shared SSE basis graph.</param>
    private static void SseStep(SceneGranny2FrameBounds frame, ReadOnlySpan<Bound> parent,
        ReadOnlySpan<Bound> point, ReadOnlySpan<double> losses, Span<Bound> next, Span<double> nextLosses,
        CancellationToken token)
    {
        Span<Bound> local = stackalloc Bound[12];
        SceneGranny2TransformBounds.CopySseRotationBounds(frame, local[..9], token);
        for (var axis = 0; axis < 3; axis++) local[9 + axis] = frame.Translation[axis];
        for (var axis = 0; axis < 3; axis++)
        {
            var transformed = local[9 + axis];
            var error = Bound.Exact(losses[axis]) + Bound.Exact(SseLane(local, parent, 3, axis).Error);
            for (var row = 0; row < 3; row++)
            {
                transformed += point[row] * local[row * 3 + axis];
                error += Bound.Exact(point[row].Magnitude()) * Bound.Exact(SseLane(local, parent, row, axis).Error);
            }
            next[axis] = transformed;
            nextLosses[axis] = error.High;
        }
        // Complete every original basis and world-lane charge first; only the exact-real point image contracts.
        SceneGranny2SsePointImages.TryContract(frame, point, next, token);
    }

    /// <summary>Charges one actual native affine lane without changing its three products or reduction ordering.</summary>
    /// <param name="local">Nine actual stored SSE basis coefficients followed by three stored translation lanes.</param>
    /// <param name="parent">Sixteen actual stored parent coefficients.</param>
    /// <param name="row">The native row, from zero through three.</param>
    /// <param name="axis">The spatial output column, from zero through two.</param>
    /// <returns>The exact-real product reference with all native RN64 and Float32 losses.</returns>
    private static Node SseLane(ReadOnlySpan<Bound> local, ReadOnlySpan<Bound> parent, int row, int axis)
    {
        var a = NativeProduct(local[row * 3], parent[axis], SceneGranny2Precision.Pc53).StoreFloat32();
        var b = NativeProduct(local[row * 3 + 1], parent[4 + axis], SceneGranny2Precision.Pc53).StoreFloat32();
        var c = NativeProduct(local[row * 3 + 2], parent[8 + axis], SceneGranny2Precision.Pc53).StoreFloat32();
        var sum = Stored(a.Add(b));
        if (row == 3) sum = Stored(sum.Add(SceneGranny2ImageRefinement.ExactImage(parent[12 + axis])));
        return Stored(sum.Add(c));
    }

    /// <summary>Charges one original precision-selected product of actual stored input ranges.</summary>
    /// <param name="first">The complete first actual stored input image.</param>
    /// <param name="second">The complete second actual stored input image.</param>
    /// <param name="precision">The original x87 policy or PC53 for an SSE binary64 evaluation.</param>
    /// <returns>The exact-real product and original arithmetic loss before any separate Float32 store.</returns>
    private static Node NativeProduct(Bound first, Bound second, SceneGranny2Precision precision) =>
        SceneGranny2ImageRefinement.Round(SceneGranny2ImageRefinement.ExactImage(first).Multiply(
            SceneGranny2ImageRefinement.ExactImage(second)), precision);

    /// <summary>Charges one binary64 operation followed by its original SSE Float32 store.</summary>
    /// <param name="value">The operation reference and previously carried losses.</param>
    /// <returns>A finite stored image for optional error contraction.</returns>
    /// <exception cref="NotSupportedException">The optional enlarged operation cannot be enclosed finitely.</exception>
    private static Node Stored(Node value)
    {
        var result = SceneGranny2ImageRefinement.Round(value, SceneGranny2Precision.Pc53).StoreFloat32();
        result.RequireFinite();
        return result;
    }
}
