// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using static Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains the native fast-normalization graph while enclosing correlated input errors through its Jacobian.</summary>
/// <remarks>
///     For f_i(q) = q_i (3 - sum(q_j squared)) / 2, the diagonal derivative is
///     (3 - 3 q_i squared - sum(j != i, q_j squared)) / 2; the other derivatives are -q_i q_j.
///     The mean-value theorem bounds the carried input perturbation over a box containing both reference and runtime
///     inputs. A separate execution of the same operation/store graph, with zero initial errors over that entire box,
///     bounds newly introduced rounding. Their sum and the original operation-by-operation bound are independently
///     valid, so their minimum is valid. The reference polynomial and its derivative enclosures are never replaced.
///     This uses only four-lane fixed-size scratch; no sampled errors, unit projection or new precision assumption is
///     used.
/// </remarks>
internal static class SceneGranny1SrtCertificateNormalization
{
    /// <summary>Encloses the curve/local quaternion step with its original XYZW sum order.</summary>
    /// <param name="rotation">Four XYZW nodes, replaced after capturing all original operands.</param>
    internal static void Apply(Span<Node> rotation)
    {
        Apply(rotation, [0, 1, 2, 3]);
    }

    /// <summary>Encloses composition's quaternion step with its original WZYX sum order.</summary>
    /// <param name="rotation">Four XYZW nodes after the xyz stores and before the un-stored w is normalized.</param>
    internal static void ApplyComposed(Span<Node> rotation)
    {
        Apply(rotation, [3, 2, 1, 0]);
    }

    /// <summary>Intersects two valid runtime-error bounds without changing the original reference or derivative graph.</summary>
    /// <param name="rotation">Four captured operands and the destination for their normalized nodes.</param>
    /// <param name="order">The fixed native squared-component reduction order.</param>
    private static void Apply(Span<Node> rotation, ReadOnlySpan<int> order)
    {
        Span<Node> input = stackalloc Node[4];
        rotation.CopyTo(input);
        Evaluate(input, rotation, order);

        Span<Bound> runtime = stackalloc Bound[4];
        Span<Node> roundingInput = stackalloc Node[4];
        Span<Node> roundingOutput = stackalloc Node[4];
        for (var lane = 0; lane < 4; lane++)
        {
            runtime[lane] = Node.Enclose(input[lane].LowInclusive, input[lane].HighInclusive);
            roundingInput[lane] = new Node(runtime[lane], Bound.Exact(0), Bound.Exact(0), 0);
        }

        try
        {
            Evaluate(roundingInput, roundingOutput, order);
        }
        catch (NotSupportedException)
        {
            // The widened box may be too loose for this optional proof. The original finite bound remains valid.
            return;
        }

        for (var lane = 0; lane < 4; lane++)
        {
            var carried = InputError(input, runtime, lane);
            var refined = (Bound.Exact(carried) + Bound.Exact(roundingOutput[lane].Error)).High;
            if (!double.IsFinite(refined) || refined < 0)
            {
                continue;
            }

            var original = rotation[lane];
            rotation[lane] = new Node(original.Value, original.First, original.Second,
                Math.Min(original.Error, refined));
        }
    }

    /// <summary>Executes the unchanged PC53 arithmetic and four final Float32 stores.</summary>
    /// <param name="input">Four original XYZW operands with their incoming error bounds.</param>
    /// <param name="output">Four separate normalized outputs.</param>
    /// <param name="order">The fixed native squared-component reduction order.</param>
    private static void Evaluate(ReadOnlySpan<Node> input, Span<Node> output, ReadOnlySpan<int> order)
    {
        var sum = Add(Add(Add(Multiply(input[order[0]], input[order[0]]), Multiply(input[order[1]], input[order[1]])),
            Multiply(input[order[2]], input[order[2]])), Multiply(input[order[3]], input[order[3]]));
        var factor = Multiply(Subtract(Node.Constant(3), sum), Node.Constant(.5));
        for (var lane = 0; lane < 4; lane++)
        {
            output[lane] = Store(Multiply(input[lane], factor));
        }
    }

    /// <summary>Bounds a complete polynomial output perturbation using every input's retained absolute error.</summary>
    /// <param name="input">The reference input nodes and their independently valid error magnitudes.</param>
    /// <param name="runtime">A box containing every reference-to-runtime line segment.</param>
    /// <param name="lane">The output component whose Jacobian row is bounded.</param>
    /// <returns>An outward absolute input-error bound, or a nonfinite bound that cannot tighten the original.</returns>
    private static double InputError(ReadOnlySpan<Node> input, ReadOnlySpan<Bound> runtime, int lane)
    {
        var diagonal = Bound.Exact(3) - Bound.Exact(3) * runtime[lane].Square();
        for (var other = 0; other < 4; other++)
        {
            if (other != lane)
            {
                diagonal -= runtime[other].Square();
            }
        }

        diagonal *= Bound.Exact(.5);
        var error = Bound.Exact(diagonal.Magnitude()) * Bound.Exact(input[lane].Error);
        for (var other = 0; other < 4; other++)
        {
            if (other == lane)
            {
                continue;
            }

            var derivativeMagnitude = (runtime[lane] * runtime[other]).Magnitude();
            error += Bound.Exact(derivativeMagnitude) * Bound.Exact(input[other].Error);
        }

        return error.High;
    }
}
