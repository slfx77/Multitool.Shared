// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Media.Blender.BlendArmatureChannelPointBounds.Scalar;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Contracts the modifier's weighted movement through its shared stored coefficient without measured data.</summary>
/// <remarks>
///     Blender 5.1.1 armature_deform.cc moves the armature-space point q to q + s*sum(w*(y - q)), where s is the
///     stored reciprocal of the stored weight total and each y is a stored channel image. Replaying that with intervals
///     counts the width of q roughly 1 + 2*s*sum(w) times. Each actual execution equals (1 - s*sum(w))*q + s*sum(w*y)
///     plus its subtraction, product, accumulation and movement losses, which are bounded separately in the original
///     operation order, so this form counts q once. It uses only operands that the original enclosure computed in the
///     same call: q, each refined channel image and armature_to_target. It needs no measured channel and no inverse
///     witness, so it serves animated windows and unmeasured rest alike. The original enclosure stays authoritative:
///     an inactive or threshold-crossing total, or any incomplete axis, publishes nothing. Its fixed spans fit in the
///     existing query scratch reservation.
/// </remarks>
internal static class BlendArmatureModifierContraction
{
    /// <summary>Intersects the original output with the shared-coefficient enclosure of the same execution.</summary>
    /// <param name="position">The emitted stored mesh position.</param>
    /// <param name="groups">The groups the original enclosure used, in their original order.</param>
    /// <param name="input">The original enclosure of transform_point(target_to_armature, position).</param>
    /// <param name="images">Each group slot's refined channel image, three lanes per slot.</param>
    /// <param name="output">The palette's armature_to_target.</param>
    /// <param name="destination">The original output enclosure, narrowed in place only after every axis completes.</param>
    /// <param name="diagnostic">Receives the operands, reference and runtime-loss enclosures.</param>
    /// <param name="token">Cancels before publication; a numerical failure keeps the original output.</param>
    [SuppressMessage("Sonar", "S107", Justification =
        "Fixed spans from the original enclosure keep this query allocation-free and tied to that same execution.")]
    internal static void Refine(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups, ReadOnlySpan<B> input,
        ReadOnlySpan<B> images, BlendMatrixEnvelope output, Span<B> destination,
        out BlendArmatureInputPointDiagnostic diagnostic, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(output);
        token.ThrowIfCancellationRequested();
        if (input.Length != 3 || groups.Length > 4 || images.Length < groups.Length * 3 || destination.Length < 3)
        {
            throw new ArgumentException(
                "A modifier contraction requires the original input, every group image and three output lanes.");
        }

        var context = new BlendArmatureInputPointDiagnostic
        {
            Position = position, PositiveGroups = BlendArmatureInputPointBounds.PositiveGroupCount(groups),
            InputX = input[0], InputY = input[1], InputZ = input[2],
            BeforeX = destination[0], BeforeY = destination[1], BeforeZ = destination[2],
            AfterX = destination[0], AfterY = destination[1], AfterZ = destination[2]
        };
        try
        {
            Span<B> moved = stackalloc B[3];
            Span<B> runtime = stackalloc B[3];
            Span<B> error = stackalloc B[3];
            var active = TryMove(groups, input, images, moved, runtime, error, out var total, out var scale, token);
            context = context with { TotalWeight = total, NormalizationScale = scale };
            if (active)
            {
                Span<B> reference = stackalloc B[3];
                Span<B> residual = stackalloc B[3];
                Span<B> candidate = stackalloc B[3];
                var complete = true;
                for (var axis = 0; axis < 3; axis++)
                {
                    token.ThrowIfCancellationRequested();
                    // transform_point consumes three coordinates; the translation never multiplies a homogeneous lane.
                    reference[axis] = BlendArmatureInputPointBounds.Linear(moved, output, axis) +
                                      output.Components[12 + axis];
                    var finalError = BlendArmatureInputPointBounds.Transform(runtime, output, axis).Error;
                    residual[axis] = BlendArmatureInputPointBounds.Linear(error, output, axis) +
                                     B.FromBounds(-finalError, finalError);
                    var value = reference[axis] + residual[axis];
                    var low = Math.Max(destination[axis].Low, value.Low);
                    var high = Math.Min(destination[axis].High, value.High);
                    if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
                    {
                        complete = false;
                    }
                    else
                    {
                        candidate[axis] = B.FromBounds(low, high);
                    }
                }

                context = context with
                {
                    ReferenceX = reference[0], ReferenceY = reference[1], ReferenceZ = reference[2],
                    ResidualX = residual[0], ResidualY = residual[1], ResidualZ = residual[2]
                };
                token.ThrowIfCancellationRequested();
                if (complete)
                {
                    candidate.CopyTo(destination);
                    context = context with
                    {
                        Completed = true, AfterX = candidate[0], AfterY = candidate[1], AfterZ = candidate[2]
                    };
                }
            }
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
        }

        diagnostic = context;
    }

    /// <summary>Replays the ordered stored movement for its loss and builds the shared exact-real coefficient form.</summary>
    /// <remarks>
    ///     Weight flushing, total accumulation, the stored reciprocal, each subtraction, weighted product,
    ///     accumulation and the final movement keep their original order and optional contraction. The returned moved
    ///     enclosure is (1 - s*sum(w))*q + s*sum(w*y) over the actual operand domains; runtime and error enclose the stored
    ///     moved value and its distance from that reference.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Fixed-size spans keep the shared reference, the stored movement and its loss separate without allocation.")]
    private static bool TryMove(ReadOnlySpan<BlendNativeSkinGroup> groups, ReadOnlySpan<B> input,
        ReadOnlySpan<B> images,
        Span<B> moved, Span<B> runtime, Span<B> error, out B total, out B scale, CancellationToken token)
    {
        total = B.Exact(0);
        scale = B.Exact(0);
        var sum = B.Exact(0);
        Span<B> weights = stackalloc B[4];
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0)
            {
                continue;
            }

            weights[index] = A.Input(B.Exact(groups[index].Weight));
            total = A.Store(A.Sum(total, weights[index]));
            sum = A.Sum(sum, weights[index]);
        }

        // Inactive and threshold-crossing totals keep the original union of moved and unmoved points.
        if (total.Low <= BlendArmatureDestinationBounds.ContributionThreshold)
        {
            return false;
        }

        scale = A.Store(B.Exact(1) / total);
        var scaleOperand = Scalar.Exact(scale);
        Span<Scalar> delta = stackalloc Scalar[3];
        delta.Clear();
        Span<B> weighted = stackalloc B[3];
        weighted.Clear();
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0)
            {
                continue;
            }

            var weightOperand = Scalar.Exact(weights[index]);
            for (var axis = 0; axis < 3; axis++)
            {
                var image = images[index * 3 + axis];
                var difference = Scalar.Subtract(Scalar.Exact(image), Scalar.Exact(input[axis])).Optional();
                delta[axis] = Scalar.Add(delta[axis], Scalar.Multiply(weightOperand, difference).Optional()).Store();
                weighted[axis] = A.Sum(weighted[axis], A.Multiply(weights[index], image));
            }
        }

        var coefficient = A.Difference(B.Exact(1), A.Multiply(scale, sum));
        for (var axis = 0; axis < 3; axis++)
        {
            token.ThrowIfCancellationRequested();
            var value = Scalar.Add(Scalar.Exact(input[axis]), Scalar.Multiply(delta[axis], scaleOperand).Optional())
                .Store();
            runtime[axis] = value.Runtime;
            error[axis] = B.FromBounds(-value.Error, value.Error);
            moved[axis] = A.Sum(A.Multiply(coefficient, input[axis]), A.Multiply(scale, weighted[axis]));
        }

        return true;
    }
}
