// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Media.Blender.BlendArmatureChannelPointBounds.Scalar;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Contracts the modifier input inverse through exact true-rest channels and the complete stored displacement
///     graph.
/// </summary>
/// <remarks>
///     Up to four original positive groups are eligible when their stored total is certainly active. Every original
///     operation still runs first.
///     The optional reference preserves the inverse's common reciprocal, both homogeneous-one resets and all runtime
///     losses. It does not cancel the input/output matrices algebraically or change either inverse profile.
///     Borrowed owners plus the base wrapper fit in 256 retained bytes. An optional complete cover reserves at most
///     67,072 additional retained bytes; branches execute sequentially. Its outer four three-lane spans, bounded
///     diagnostic values and one nested point query together fit in the existing 16 KiB scratch reservation.
/// </remarks>
internal sealed class BlendArmatureInputPointBounds
{
    internal const int RetainedBytes = 256;
    internal const int MaximumBranches = 32;
    internal const int MaximumBranchBytes = MaximumBranches * 2048 + (int)BlendMatrixInverseWitness.RetainedBytes;
    private readonly Factors[] _branches;
    private readonly BlendArmatureRestChannels _channels;
    private readonly BlendMatrixInverseWitness _inverse;
    private readonly BlendMatrixEnvelope _output;

    /// <summary>Retains the exact measured channel owner, input inverse witness and original output transform.</summary>
    internal BlendArmatureInputPointBounds(BlendArmatureRestChannels channels, BlendMatrixInverseWitness inverse,
        BlendMatrixEnvelope output) : this(channels, inverse, output, [])
    {
    }

    /// <summary>Retains a complete finite reciprocal cover alongside the unchanged original factor owner.</summary>
    private BlendArmatureInputPointBounds(BlendArmatureRestChannels channels, BlendMatrixInverseWitness inverse,
        BlendMatrixEnvelope output, Factors[] branches)
    {
        _channels = channels;
        _inverse = inverse;
        _output = output;
        _branches = branches;
    }

    /// <summary>Additional bounded retained owners; the temporary first inverse witness fits the fixed allowance.</summary>
    internal int AdditionalRetainedBytes => _branches.Length == 0
        ? 0
        : _branches.Length * 2048 + (int)BlendMatrixInverseWitness.RetainedBytes;

    /// <summary>Charges every branch in addition to the existing complete input contraction.</summary>
    internal int QueryWorkItems => 1 + _branches.Length;

    /// <summary>Retains an exhaustive stored reciprocal cover of the same root inverse, product and second inverse graph.</summary>
    internal BlendArmatureInputPointBounds WithObjectInverse(BlendMatrixEnvelope world,
        BlendMatrixInverseWitness worldInverse, Action<int>? chargeWork, CancellationToken token)
    {
        return WithObjectInverse(world, worldInverse, BlendInverseReciprocalSchedule.Admitted, chargeWork, token);
    }

    /// <summary>Retains an exhaustive stored reciprocal cover under the binding's own reciprocal schedule.</summary>
    /// <remarks>
    ///     Every second determinant is recomputed from its conditioned product. No ideal inverse or identity
    ///     replacement is used. Non-singleton roots, excessive reciprocal domains and any incomplete branch retain
    ///     the original proof. Work is charged before branch allocation and is never caught as numerical fallback.
    ///     A single stored reciprocal replays exactly the original inverse, product and second witness, so after the
    ///     product check the original proof is returned without branches.
    /// </remarks>
    internal BlendArmatureInputPointBounds WithObjectInverse(BlendMatrixEnvelope world,
        BlendMatrixInverseWitness worldInverse, BlendInverseReciprocalSchedule schedule, Action<int>? chargeWork,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!ReferenceEquals(world, worldInverse.Source) || !ReferenceEquals(_output, _inverse.Source))
        {
            throw new ArgumentException(
                "A correlated modifier requires its exact original world and second inverse input owners.",
                nameof(worldInverse));
        }

        if (world.Components.Any(static lane =>
            {
                var lowBits = BitConverter.DoubleToInt64Bits(lane.Low);
                var highBits = BitConverter.DoubleToInt64Bits(lane.High);
                // Outward arithmetic followed by a Float32 store can enclose exact zero as [-0,+0].
                // Keep both original signs: only that numerical singleton may differ in endpoint bits.
                return (lowBits != highBits && ((lowBits | highBits) & long.MaxValue) != 0) ||
                       lowBits != BitConverter.DoubleToInt64Bits((float)lane.Low) ||
                       highBits != BitConverter.DoubleToInt64Bits((float)lane.High);
            }))
        {
            return this;
        }

        Span<float> reciprocals = stackalloc float[MaximumBranches];
        if (!worldInverse.TryGetReciprocals(reciprocals, out var count, token))
        {
            return this;
        }

        chargeWork?.Invoke(checked(1 + (count == 1 ? 0 : count * 3)));
        token.ThrowIfCancellationRequested();
        try
        {
            var originalProduct = A.Product(world, worldInverse.Inverse, token);
            for (var lane = 0; lane < 16; lane++)
            {
                if (BitConverter.DoubleToInt64Bits(originalProduct.Components[lane].Low) !=
                    BitConverter.DoubleToInt64Bits(_output.Components[lane].Low) ||
                    BitConverter.DoubleToInt64Bits(originalProduct.Components[lane].High) !=
                    BitConverter.DoubleToInt64Bits(_output.Components[lane].High))
                {
                    throw new ArgumentException("A correlated modifier requires its original world/inverse product.",
                        nameof(worldInverse));
                }
            }

            if (count == 1)
            {
                return this;
            }

            var branches = new Factors[count];
            for (var index = 0; index < count; index++)
            {
                token.ThrowIfCancellationRequested();
                var inverse = worldInverse.EncloseAtReciprocal(reciprocals[index], token);
                var output = A.Product(world, inverse, token);
                _ = BlendMatrixInverseBounds.Enclose(output, schedule, out var witness, token);
                if (witness is null)
                {
                    return this;
                }

                branches[index] = new Factors(witness, output);
            }

            token.ThrowIfCancellationRequested();
            return new BlendArmatureInputPointBounds(_channels, _inverse, _output, branches);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return this;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return this;
        }
    }

    /// <summary>Requires the exact original inverse, output and measured channel references before attaching this proof.</summary>
    internal void RequirePalette(BlendArmatureDestinationPalette palette, CancellationToken token)
    {
        if (!ReferenceEquals(_inverse.Inverse, palette.TargetToArmature) ||
            !ReferenceEquals(_output, palette.ArmatureToTarget) ||
            _channels.Matrices.Count != palette.Channels.Count)
        {
            throw new ArgumentException("Input contraction requires its exact original modifier and channel owners.",
                nameof(palette));
        }

        for (var joint = 0; joint < palette.Channels.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_channels.Matrices[joint], palette.Channels[joint]))
            {
                throw new ArgumentException("Input contraction cannot exchange a measured channel.", nameof(palette));
            }
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Counts actual positive destination groups without merging slots or changing their stored weights.</summary>
    internal static int PositiveGroupCount(ReadOnlySpan<BlendNativeSkinGroup> groups)
    {
        var count = 0;
        foreach (var group in groups)
        {
            if (group.Weight > 0)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     Intersects the original completed output only after every reference, runtime loss and cancellation check
    ///     succeeds.
    /// </summary>
    internal void Refine(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups, Span<B> destination,
        out BlendArmatureInputPointDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (destination.Length < 3)
        {
            throw new ArgumentException("An input contraction requires three output lanes.", nameof(destination));
        }

        Span<B> original = stackalloc B[3];
        destination[..3].CopyTo(original);
        Span<B> completed = stackalloc B[3];
        original.CopyTo(completed);
        Refine(position, groups, completed, out var context, new Factors(_inverse, _output), token);
        if (_branches.Length > 0)
        {
            Span<B> union = stackalloc B[3];
            Span<B> branch = stackalloc B[3];
            BlendArmatureInputPointDiagnostic? combined = null;
            var allCompleted = true;
            foreach (var factors in _branches)
            {
                token.ThrowIfCancellationRequested();
                original.CopyTo(branch);
                Refine(position, groups, branch, out var branchContext, factors, token);
                if (!branchContext.Completed)
                {
                    allCompleted = false;
                    break;
                }

                for (var axis = 0; axis < 3; axis++)
                {
                    union[axis] = combined is null ? branch[axis] : A.Union(union[axis], branch[axis]);
                }

                combined = combined is { } previous ? Combine(previous, branchContext) : branchContext;
            }

            if (allCompleted && combined is { } evidence)
            {
                var valid = true;
                for (var axis = 0; axis < 3; axis++)
                {
                    var low = Math.Max(completed[axis].Low, union[axis].Low);
                    var high = Math.Min(completed[axis].High, union[axis].High);
                    if (low > high)
                    {
                        valid = false;
                        break;
                    }

                    branch[axis] = B.FromBounds(low, high);
                }

                if (valid)
                {
                    branch.CopyTo(completed);
                    context = evidence with
                    {
                        ReciprocalBranches = _branches.Length,
                        AfterX = completed[0], AfterY = completed[1], AfterZ = completed[2]
                    };
                }
            }
        }

        token.ThrowIfCancellationRequested();
        completed.CopyTo(destination);
        diagnostic = context;
    }

    /// <summary>Encloses one complete factor domain with the unchanged input, channel, normalization and output arithmetic.</summary>
    private void Refine(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups, Span<B> destination,
        out BlendArmatureInputPointDiagnostic diagnostic, Factors factors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (destination.Length < 3)
        {
            throw new ArgumentException("An input contraction requires three output lanes.", nameof(destination));
        }

        var context = new BlendArmatureInputPointDiagnostic
        {
            Position = position, PositiveGroups = PositiveGroupCount(groups), InputWitness = true,
            BeforeX = destination[0], BeforeY = destination[1], BeforeZ = destination[2],
            AfterX = destination[0], AfterY = destination[1], AfterZ = destination[2]
        };
        try
        {
            Span<B> original = stackalloc B[4];
            original[0] = B.Exact(position.X);
            original[1] = B.Exact(position.Y);
            original[2] = B.Exact(position.Z);
            original[3] = B.Exact(1);
            Span<B> numerator = stackalloc B[3];
            Span<B> inverseResidual = stackalloc B[3];
            var reciprocal = factors.Inverse.TransformPointReference(original, numerator, inverseResidual, token);
            Span<B> input = stackalloc B[3];
            Span<B> inputError = stackalloc B[3];
            for (var axis = 0; axis < 3; axis++)
            {
                var value = Transform(original[..3], factors.Inverse.Inverse, axis);
                input[axis] = value.Runtime;
                inputError[axis] = B.FromBounds(-value.Error, value.Error);
            }

            context = context with { InputX = input[0], InputY = input[1], InputZ = input[2] };
            Span<B> moved = stackalloc B[3];
            Span<B> moveError = stackalloc B[3];
            Span<B> effective = stackalloc B[12];
            var active = TryMove(input, groups, effective, moved, moveError, out var total, out var scale, token);
            context = context with { TotalWeight = total, NormalizationScale = scale };
            if (!active)
            {
                token.ThrowIfCancellationRequested();
                diagnostic = context;
                return;
            }

            Span<B> channelNumerator = stackalloc B[3];
            Span<B> channelResidual = stackalloc B[3];
            Span<B> channelError = stackalloc B[3];
            for (var axis = 0; axis < 3; axis++)
            {
                channelNumerator[axis] = Linear(numerator, effective, axis);
                channelResidual[axis] = Linear(inverseResidual, effective, axis) + effective[9 + axis];
                channelError[axis] = Linear(inputError, effective, axis) + moveError[axis];
            }

            Span<B> reference = stackalloc B[3];
            Span<B> errors = stackalloc B[3];
            Span<B> candidate = stackalloc B[3];
            var complete = true;
            for (var axis = 0; axis < 3; axis++)
            {
                token.ThrowIfCancellationRequested();
                // Each transform consumes three coordinates; translations never multiply the discarded homogeneous lane.
                reference[axis] = reciprocal * Linear(channelNumerator, factors.Output, axis) +
                                  Linear(channelResidual, factors.Output, axis) + factors.Output.Components[12 + axis];
                var finalError = Transform(moved, factors.Output, axis).Error;
                errors[axis] = Linear(channelError, factors.Output, axis) + B.FromBounds(-finalError, finalError);
                var value = reference[axis] + errors[axis];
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
                ResidualX = errors[0], ResidualY = errors[1], ResidualZ = errors[2]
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

    /// <summary>Unions bounded diagnostic operands only after retaining every reciprocal branch.</summary>
    private static BlendArmatureInputPointDiagnostic Combine(BlendArmatureInputPointDiagnostic left,
        BlendArmatureInputPointDiagnostic right)
    {
        return left with
        {
            InputX = A.Union(left.InputX, right.InputX), InputY = A.Union(left.InputY, right.InputY),
            InputZ = A.Union(left.InputZ, right.InputZ),
            ReferenceX = A.Union(left.ReferenceX, right.ReferenceX),
            ReferenceY = A.Union(left.ReferenceY, right.ReferenceY),
            ReferenceZ = A.Union(left.ReferenceZ, right.ReferenceZ),
            ResidualX = A.Union(left.ResidualX, right.ResidualX), ResidualY = A.Union(left.ResidualY, right.ResidualY),
            ResidualZ = A.Union(left.ResidualZ, right.ResidualZ)
        };
    }

    /// <summary>Builds the shared exact-real input coefficient and replays every ordered contribution and movement store.</summary>
    /// <remarks>
    ///     The stored reciprocal scale is an actual operand of the reference, not an ideal normalized weight.
    ///     Its interval includes division rounding and flushing. Input weight flushing and total accumulation likewise
    ///     run in their original order. Keeping these operands shared in the coefficient preserves repeated-input
    ///     cancellation without removing subtraction, weighted-product, accumulation or final movement losses.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Fixed-size spans keep the complete modifier reference and runtime residual separate without retained allocations.")]
    private bool TryMove(ReadOnlySpan<B> input, ReadOnlySpan<BlendNativeSkinGroup> groups,
        Span<B> effective, Span<B> moved, Span<B> error, out B total, out B scale, CancellationToken token)
    {
        total = B.Exact(0);
        scale = B.Exact(0);
        Span<B> weights = stackalloc B[4];
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0)
            {
                continue;
            }

            weights[index] = A.Input(B.Exact(groups[index].Weight));
            total = A.Store(total + weights[index]);
        }

        // The original complete enclosure remains authoritative for inactive or crossing-threshold domains.
        if (total.Low <= BlendArmatureDestinationBounds.ContributionThreshold)
        {
            return false;
        }

        scale = A.Store(B.Exact(1) / total);
        var scaleOperand = Scalar.Exact(scale);
        Span<Scalar> delta = stackalloc Scalar[3];
        delta.Clear();
        effective.Clear();
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0)
            {
                continue;
            }

            var weight = weights[index];
            var weightOperand = Scalar.Exact(weight);
            var channel = _channels.Matrices[groups[index].Joint];
            for (var axis = 0; axis < 3; axis++)
            {
                var transformed = Transform(input, channel, axis);
                var difference = Scalar.Subtract(transformed, Scalar.Exact(input[axis])).Optional();
                delta[axis] = Scalar.Add(delta[axis], Scalar.Multiply(weightOperand, difference).Optional()).Store();
                for (var component = 0; component < 3; component++)
                {
                    effective[component * 3 + axis] += weight *
                                                       (channel.Components[component * 4 + axis] -
                                                        B.Exact(component == axis ? 1 : 0));
                }

                effective[9 + axis] += weight * channel.Components[12 + axis];
            }
        }

        for (var axis = 0; axis < 3; axis++)
        {
            var value = Scalar.Add(Scalar.Exact(input[axis]), Scalar.Multiply(delta[axis], scaleOperand).Optional())
                .Store();
            moved[axis] = value.Runtime;
            error[axis] = B.FromBounds(-value.Error, value.Error);
            for (var component = 0; component < 3; component++)
            {
                effective[component * 3 + axis] =
                    B.Exact(component == axis ? 1 : 0) + scale * effective[component * 3 + axis];
            }

            effective[9 + axis] *= scale;
        }

        return true;
    }

    /// <summary>Replays the original transform_point stores and flushing while tracking only local absolute loss.</summary>
    internal static Scalar Transform(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, int axis)
    {
        var sum = Scalar.Exact(B.Exact(0));
        for (var component = 0; component < 3; component++)
        {
            sum = Scalar.Add(sum, Scalar.Multiply(Scalar.Input(point[component]),
                Scalar.Input(matrix.Components[component * 4 + axis])).Optional()).Optional();
        }

        return Scalar.Add(sum, Scalar.Input(matrix.Components[12 + axis])).Store();
    }

    /// <summary>Applies only the three-coordinate linear part to an exact-real reference or residual vector.</summary>
    internal static B Linear(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, int axis)
    {
        var value = B.Exact(0);
        for (var component = 0; component < 3; component++)
        {
            value += point[component] * matrix.Components[component * 4 + axis];
        }

        return value;
    }

    /// <summary>Applies the shared three-by-three weighted movement coefficient without its separate translation.</summary>
    private static B Linear(ReadOnlySpan<B> point, ReadOnlySpan<B> effective, int axis)
    {
        var value = B.Exact(0);
        for (var component = 0; component < 3; component++)
        {
            value += point[component] * effective[component * 3 + axis];
        }

        return value;
    }

    /// <summary>Preserves the exact owner pair for one conditionally recomputed modifier input/output graph.</summary>
    private readonly record struct Factors(BlendMatrixInverseWitness Inverse, BlendMatrixEnvelope Output);
}
