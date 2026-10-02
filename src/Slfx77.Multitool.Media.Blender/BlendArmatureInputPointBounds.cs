// SPDX-License-Identifier: 0BSD

using System.Numerics;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Media.Blender.BlendArmatureChannelPointBounds.Scalar;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Contracts the modifier input inverse through exact true-rest channels and the complete stored displacement graph.</summary>
/// <remarks>Up to four original positive groups are eligible when their stored total is certainly active. Every original operation still runs first.
/// The optional reference preserves the inverse's common reciprocal, both homogeneous-one resets and all runtime
/// losses. It does not cancel the input/output matrices algebraically or change either inverse profile.
/// Borrowed owners plus this wrapper fit in 256 retained bytes; all query scratch fits in the existing 16 KiB.</remarks>
internal sealed class BlendArmatureInputPointBounds
{
    internal const int RetainedBytes = 256;
    private readonly BlendArmatureRestChannels _channels;
    private readonly BlendMatrixInverseWitness _inverse;
    private readonly BlendMatrixEnvelope _output;

    /// <summary>Retains the exact measured channel owner, input inverse witness and original output transform.</summary>
    internal BlendArmatureInputPointBounds(BlendArmatureRestChannels channels, BlendMatrixInverseWitness inverse,
        BlendMatrixEnvelope output)
    {
        _channels = channels;
        _inverse = inverse;
        _output = output;
    }

    /// <summary>Requires the exact original inverse, output and measured channel references before attaching this proof.</summary>
    internal void RequirePalette(BlendArmatureDestinationPalette palette, CancellationToken token)
    {
        if (!ReferenceEquals(_inverse.Inverse, palette.TargetToArmature) || !ReferenceEquals(_output, palette.ArmatureToTarget) ||
            _channels.Matrices.Count != palette.Channels.Count)
            throw new ArgumentException("Input contraction requires its exact original modifier and channel owners.", nameof(palette));
        for (var joint = 0; joint < palette.Channels.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            if (!ReferenceEquals(_channels.Matrices[joint], palette.Channels[joint]))
                throw new ArgumentException("Input contraction cannot exchange a measured channel.", nameof(palette));
        }
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Counts actual positive destination groups without merging slots or changing their stored weights.</summary>
    internal static int PositiveGroupCount(ReadOnlySpan<BlendNativeSkinGroup> groups)
    {
        var count = 0;
        foreach (var group in groups)
            if (group.Weight > 0) count++;
        return count;
    }

    /// <summary>Intersects the original completed output only after every reference, runtime loss and cancellation check succeeds.</summary>
    internal void Refine(Vector3 position, ReadOnlySpan<BlendNativeSkinGroup> groups, Span<B> destination,
        out BlendArmatureInputPointDiagnostic diagnostic, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (destination.Length < 3) throw new ArgumentException("An input contraction requires three output lanes.", nameof(destination));
        var context = new BlendArmatureInputPointDiagnostic
        {
            Position = position, PositiveGroups = PositiveGroupCount(groups),
            BeforeX = destination[0], BeforeY = destination[1], BeforeZ = destination[2],
            AfterX = destination[0], AfterY = destination[1], AfterZ = destination[2]
        };
        try
        {
            Span<B> original = stackalloc B[4];
            original[0] = B.Exact(position.X); original[1] = B.Exact(position.Y); original[2] = B.Exact(position.Z); original[3] = B.Exact(1);
            Span<B> numerator = stackalloc B[3];
            Span<B> inverseResidual = stackalloc B[3];
            var reciprocal = _inverse.TransformPointReference(original, numerator, inverseResidual, token);
            Span<B> input = stackalloc B[3];
            Span<B> inputError = stackalloc B[3];
            for (var axis = 0; axis < 3; axis++)
            {
                var value = Transform(original[..3], _inverse.Inverse, axis);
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
                reference[axis] = reciprocal * Linear(channelNumerator, _output, axis) +
                    Linear(channelResidual, _output, axis) + _output.Components[12 + axis];
                var finalError = Transform(moved, _output, axis).Error;
                errors[axis] = Linear(channelError, _output, axis) + B.FromBounds(-finalError, finalError);
                var value = reference[axis] + errors[axis];
                var low = Math.Max(destination[axis].Low, value.Low);
                var high = Math.Min(destination[axis].High, value.High);
                if (!double.IsFinite(low) || !double.IsFinite(high) || low > high) complete = false;
                else candidate[axis] = B.FromBounds(low, high);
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
                context = context with { Completed = true, AfterX = candidate[0], AfterY = candidate[1], AfterZ = candidate[2] };
            }
        }
        catch (NotSupportedException) { token.ThrowIfCancellationRequested(); }
        catch (ArithmeticException) { token.ThrowIfCancellationRequested(); }
        diagnostic = context;
    }

    /// <summary>Builds the shared exact-real input coefficient and replays every ordered contribution and movement store.</summary>
    /// <remarks>The stored reciprocal scale is an actual operand of the reference, not an ideal normalized weight.
    /// Its interval includes division rounding and flushing. Input weight flushing and total accumulation likewise
    /// run in their original order. Keeping these operands shared in the coefficient preserves repeated-input
    /// cancellation without removing subtraction, weighted-product, accumulation or final movement losses.</remarks>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107", Justification = "Fixed-size spans keep the complete modifier reference and runtime residual separate without retained allocations.")]
    private bool TryMove(ReadOnlySpan<B> input, ReadOnlySpan<BlendNativeSkinGroup> groups,
        Span<B> effective, Span<B> moved, Span<B> error, out B total, out B scale, CancellationToken token)
    {
        total = B.Exact(0);
        scale = B.Exact(0);
        Span<B> weights = stackalloc B[4];
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0) continue;
            weights[index] = A.Input(B.Exact(groups[index].Weight));
            total = A.Store(total + weights[index]);
        }
        // The original complete enclosure remains authoritative for inactive or crossing-threshold domains.
        if (total.Low <= BlendArmatureDestinationBounds.ContributionThreshold) return false;
        scale = A.Store(B.Exact(1) / total);
        var scaleOperand = Scalar.Exact(scale);
        Span<Scalar> delta = stackalloc Scalar[3];
        delta.Clear();
        effective.Clear();
        for (var index = 0; index < groups.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (groups[index].Weight <= 0) continue;
            var weight = weights[index];
            var weightOperand = Scalar.Exact(weight);
            var channel = _channels.Matrices[groups[index].Joint];
            for (var axis = 0; axis < 3; axis++)
            {
                var transformed = Transform(input, channel, axis);
                var difference = Scalar.Subtract(transformed, Scalar.Exact(input[axis])).Optional();
                delta[axis] = Scalar.Add(delta[axis], Scalar.Multiply(weightOperand, difference).Optional()).Store();
                for (var component = 0; component < 3; component++)
                    effective[component * 3 + axis] += weight *
                        (channel.Components[component * 4 + axis] - B.Exact(component == axis ? 1 : 0));
                effective[9 + axis] += weight * channel.Components[12 + axis];
            }
        }
        for (var axis = 0; axis < 3; axis++)
        {
            var value = Scalar.Add(Scalar.Exact(input[axis]), Scalar.Multiply(delta[axis], scaleOperand).Optional()).Store();
            moved[axis] = value.Runtime;
            error[axis] = B.FromBounds(-value.Error, value.Error);
            for (var component = 0; component < 3; component++)
                effective[component * 3 + axis] = B.Exact(component == axis ? 1 : 0) + scale * effective[component * 3 + axis];
            effective[9 + axis] *= scale;
        }
        return true;
    }

    /// <summary>Replays the original transform_point stores and flushing while tracking only local absolute loss.</summary>
    private static Scalar Transform(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, int axis)
    {
        var sum = Scalar.Exact(B.Exact(0));
        for (var component = 0; component < 3; component++)
            sum = Scalar.Add(sum, Scalar.Multiply(Scalar.Input(point[component]),
                Scalar.Input(matrix.Components[component * 4 + axis])).Optional()).Optional();
        return Scalar.Add(sum, Scalar.Input(matrix.Components[12 + axis])).Store();
    }

    /// <summary>Applies only the three-coordinate linear part to an exact-real reference or residual vector.</summary>
    private static B Linear(ReadOnlySpan<B> point, BlendMatrixEnvelope matrix, int axis)
    {
        var value = B.Exact(0);
        for (var component = 0; component < 3; component++) value += point[component] * matrix.Components[component * 4 + axis];
        return value;
    }

    /// <summary>Applies the shared three-by-three weighted movement coefficient without its separate translation.</summary>
    private static B Linear(ReadOnlySpan<B> point, ReadOnlySpan<B> effective, int axis)
    {
        var value = B.Exact(0);
        for (var component = 0; component < 3; component++) value += point[component] * effective[component * 3 + axis];
        return value;
    }
}
