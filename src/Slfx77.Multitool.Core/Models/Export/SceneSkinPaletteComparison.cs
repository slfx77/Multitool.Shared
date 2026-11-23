// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Propagates a same-time world comparison through the shared exact inverse bind.</summary>
/// <remarks>Work and owned storage are O(1) per joint. No point, weight, bind inverse or mesh transform is introduced.</remarks>
internal static class SceneSkinPaletteComparison
{
    /// <summary>Bounds destination palette minus source palette after ideal output conversion.</summary>
    /// <param name="bind">The identical exact stored inverse bind used on both sides.</param>
    /// <param name="world">Completed world images and same-time difference evidence.</param>
    /// <param name="output">Already validated ideal linear output conversion, or null.</param>
    /// <returns>Sixteen finite comparison bounds, or null when optional arithmetic cannot be enclosed.</returns>
    /// <remarks>
    ///     The difference is bind times world difference plus independent palette rounding losses.
    ///     Source palette rounding precedes ideal output conversion; the difference has a zero homogeneous column.
    /// </remarks>
    internal static double[]? TryEnclose(SceneAffineMatrixEnvelope bind, SceneHierarchyNodeError world,
        SceneHierarchyOutputTransform? output)
    {
        return TryEnclose(bind, world, output, ReadOnlySpan<double>.Empty, ReadOnlySpan<double>.Empty);
    }

    /// <summary>Reuses complete raw dot bounds from the same bind and world images, with the original recomputation fallback.</summary>
    /// <param name="bind">The identical exact stored inverse bind.</param>
    /// <param name="world">The same joint evidence used to prepare the optional scratch.</param>
    /// <param name="output">Already validated ideal output conversion.</param>
    /// <param name="sourceArithmetic">
    ///     Sixteen raw source dot bounds for bind times SourceDocumentRuntimeWorld, or unavailable
    ///     scratch.
    /// </param>
    /// <param name="destinationArithmetic">Matching raw destination bounds for bind times DestinationRuntimeWorld.</param>
    /// <returns>The unchanged comparison result; malformed or incomplete scratch reruns the original dot proofs.</returns>
    /// <remarks>
    ///     The caller owns these transient spans and must retain exact operand identity. Values are raw DP
    ///     bounds, never final refined palette errors. Neither spans nor phase-dependent evidence are retained here.
    /// </remarks>
    internal static double[]? TryEnclose(SceneAffineMatrixEnvelope bind, SceneHierarchyNodeError world,
        SceneHierarchyOutputTransform? output, ReadOnlySpan<double> sourceArithmetic,
        ReadOnlySpan<double> destinationArithmetic)
    {
        var reuse = Complete(sourceArithmetic) && Complete(destinationArithmetic);
        var left = reuse ? null : SceneHierarchyArithmetic.Nodes(bind);
        var source = reuse ? null : SceneHierarchyArithmetic.Nodes(world.SourceDocumentRuntimeWorld);
        var destination = reuse ? null : SceneHierarchyArithmetic.Nodes(world.DestinationRuntimeWorld);
        var result = new double[16];
        Span<double> sourceRounding = stackalloc double[3];
        for (var row = 0; row < 4; row++)
        {
            for (var axis = 0; axis < 3; axis++)
            {
                sourceRounding[axis] = reuse
                    ? sourceArithmetic[row * 4 + axis]
                    : SceneHierarchyDotArithmetic.Enclose(left!, source!, row, axis);
            }

            for (var axis = 0; axis < 3; axis++)
            {
                var difference = 0d;
                for (var lane = 0; lane < 4; lane++)
                {
                    difference = SceneHierarchyArithmetic.Sum(difference, SceneHierarchyArithmetic.Product(
                        bind.Components[row * 4 + lane].Magnitude(), world.RuntimeComparisonErrors[lane * 4 + axis]));
                }

                var sourceError = sourceRounding[axis];
                if (output is not null)
                {
                    sourceError = 0;
                    for (var lane = 0; lane < 3; lane++)
                    {
                        sourceError = SceneHierarchyArithmetic.Sum(sourceError, SceneHierarchyArithmetic.Product(
                            sourceRounding[lane], output.IdealSourceTransform.Components[lane * 4 + axis].Magnitude()));
                    }
                }

                var destinationError = reuse
                    ? destinationArithmetic[row * 4 + axis]
                    : SceneHierarchyDotArithmetic.Enclose(left!, destination!, row, axis);
                var bound = SceneHierarchyArithmetic.Sum(difference,
                    SceneHierarchyArithmetic.Sum(sourceError, destinationError));
                if (!double.IsFinite(bound))
                {
                    return null;
                }

                result[row * 4 + axis] = bound;
            }
        }

        return result;
    }

    /// <summary>Rejects absent, partial or malformed scratch before any reused arithmetic can affect a bound.</summary>
    /// <param name="arithmetic">Caller-owned raw dot bounds, including the zero affine border.</param>
    /// <returns>Whether all sixteen lanes form one complete finite nonnegative arithmetic record.</returns>
    private static bool Complete(ReadOnlySpan<double> arithmetic)
    {
        if (arithmetic.Length != 16)
        {
            return false;
        }

        for (var lane = 0; lane < arithmetic.Length; lane++)
        {
            if (!double.IsFinite(arithmetic[lane]) || arithmetic[lane] < 0 ||
                ((lane & 3) == 3 && !arithmetic[lane].Equals(0d)))
            {
                return false;
            }
        }

        return true;
    }
}
