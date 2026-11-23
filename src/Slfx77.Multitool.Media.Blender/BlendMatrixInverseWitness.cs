// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models.Export;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains the actual packet inverse's common reciprocal and its final per-lane store residuals.</summary>
/// <remarks>
///     This evidence is restricted to BlendMatrixInverseBounds' pinned Windows x86 graph. Eigen 8a1083e9
///     LU/arch/InverseSize4.h broadcasts determinant lane zero before preciprocal, then multiplies all four
///     numerator packets by that same reciprocal with a fixed sign mask. Division and the admitted uniform
///     RCPPS/FMA schedule preserve identical reciprocal lanes. This is not an ideal adjugate identity.
///     After input flushing, the actual inverse is r*N+E; E covers only the final multiply's rounding and
///     output flushing. Pulling the normal r through exact-real point products preserves correlation while
///     the caller separately retains every later runtime product residual. Two sixteen-lane arrays, this
///     owner and both retained input/output matrices fit within 1536 bytes; query scratch fits within the channel proof's
///     16 KiB reservation.
/// </remarks>
internal sealed class BlendMatrixInverseWitness
{
    internal const long RetainedBytes = 1536;
    private readonly B[] _numerator;
    private readonly B _reciprocal;
    private readonly B[] _residual;

    /// <summary>Owns fixed operands tied to the exact unchanged inverse envelope.</summary>
    private BlendMatrixInverseWitness(BlendMatrixEnvelope source, BlendMatrixEnvelope inverse, B[] numerator,
        B[] residual, B reciprocal)
    {
        Source = source;
        Inverse = inverse;
        _numerator = numerator;
        _residual = residual;
        _reciprocal = reciprocal;
    }

    /// <summary>The exact original inverse whose packet operands supplied this witness.</summary>
    internal BlendMatrixEnvelope Inverse { get; }

    /// <summary>The exact stored input whose predicate, packet numerator and reciprocal produced this evidence.</summary>
    internal BlendMatrixEnvelope Source { get; }

    /// <summary>
    ///     Enumerates every stored reciprocal outcome, or refuses the whole cover when the fixed destination cannot hold
    ///     it.
    /// </summary>
    internal bool TryGetReciprocals(Span<float> values, out int count, CancellationToken token)
    {
        count = 0;
        var value = (float)_reciprocal.Low;
        if (value < _reciprocal.Low)
        {
            value = MathF.BitIncrement(value);
        }

        while (value <= _reciprocal.High)
        {
            token.ThrowIfCancellationRequested();
            if (count == values.Length)
            {
                count = 0;
                return false;
            }

            values[count++] = value;
            value = MathF.BitIncrement(value);
        }

        token.ThrowIfCancellationRequested();
        return count > 0;
    }

    /// <summary>Replays all sixteen original final packet products for one covered actual stored reciprocal operand.</summary>
    internal BlendMatrixEnvelope EncloseAtReciprocal(float reciprocal, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(reciprocal) || reciprocal < _reciprocal.Low || reciprocal > _reciprocal.High)
        {
            throw new ArgumentOutOfRangeException(nameof(reciprocal));
        }

        var lanes = new B[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            lanes[lane] = A.Store(A.Multiply(_numerator[lane], B.Exact(reciprocal)));
        }

        var result = new BlendMatrixEnvelope(lanes);
        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Contracts an original homogeneous point with the stored inverse numerator and final-store residual.</summary>
    /// <remarks>
    ///     The returned common reciprocal multiplies only the numerator result. A transform_point consumer
    ///     uses the first three coordinates and supplies a fresh homogeneous one at its next transform.
    /// </remarks>
    internal B TransformPointReference(ReadOnlySpan<B> point, Span<B> numerator, Span<B> residual,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 4 || numerator.Length != 3 || residual.Length != 3)
        {
            throw new ArgumentException(
                "An input inverse contraction requires a homogeneous point and three consumed output coordinates.");
        }

        Span<B> completeNumerator = stackalloc B[4];
        Span<B> completeResidual = stackalloc B[4];
        Transform(point, _numerator, completeNumerator);
        Transform(point, _residual, completeResidual);
        token.ThrowIfCancellationRequested();
        completeNumerator[..3].CopyTo(numerator);
        completeResidual[..3].CopyTo(residual);
        return _reciprocal;
    }

    /// <summary>Checks all final packet images before retaining optional common-reciprocal evidence.</summary>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact interval identity and singleton detection are required for runtime correspondence and rounding bounds; a tolerance would be unsound.")]
    internal static BlendMatrixInverseWitness? TryCreate(BlendMatrixEnvelope source, BlendMatrixEnvelope inverse,
        ReadOnlySpan<B> numerator, B reciprocal, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            var minimum = BlendGrannySrtDestinationArithmetic.MinimumNormal;
            // A normal reciprocal cannot acquire independent per-use DAZ choices when it is factored out.
            if (!(reciprocal.Low >= minimum || reciprocal.High <= -minimum))
            {
                return null;
            }

            var inputReciprocal = A.Input(reciprocal);
            var inputs = new B[16];
            var residuals = new B[16];
            for (var lane = 0; lane < 16; lane++)
            {
                token.ThrowIfCancellationRequested();
                inputs[lane] = A.Input(numerator[lane]);
                var exact = A.Multiply(inputs[lane], inputReciprocal);
                var actual = A.Store(exact);
                if (!actual.Low.Equals(inverse.Components[lane].Low) ||
                    !actual.High.Equals(inverse.Components[lane].High))
                {
                    return null;
                }

                var rounded = B.FromBounds((float)exact.Low, (float)exact.High);
                var roundoff = exact.Low.Equals(exact.High)
                    ? (B.Exact((float)exact.Low) - exact).Magnitude()
                    : Float32RoundingBound.MaximumRoundoff(exact.Low, exact.High);
                // Flush-to-zero may act on the unrounded product even where nearest-even storage is normal.
                var domain = A.Union(exact, rounded);
                var flush = domain.Low < minimum && domain.High > -minimum
                    ? Math.Min(minimum, domain.Magnitude())
                    : 0;
                var error = (B.Exact(roundoff) + B.Exact(flush)).High;
                if (!double.IsFinite(error))
                {
                    return null;
                }

                residuals[lane] = B.FromBounds(-error, error);
            }

            token.ThrowIfCancellationRequested();
            return new BlendMatrixInverseWitness(source, inverse, inputs, residuals, inputReciprocal);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    /// <summary>Intersects the exact-real factor reference, retaining all four coordinates and later runtime residuals.</summary>
    internal void RefineReference(ReadOnlySpan<B> point, BlendMatrixEnvelope helper,
        BlendMatrixEnvelope jointWorld, BlendMatrixEnvelope armatureInverse, Span<B> reference,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (point.Length != 4 || reference.Length != 4)
        {
            throw new ArgumentException("An inverse witness requires all four point coordinates.");
        }

        try
        {
            Span<B> numerator = stackalloc B[4];
            Span<B> residual = stackalloc B[4];
            Span<B> next = stackalloc B[4];
            Transform(point, _numerator, numerator);
            Transform(point, _residual, residual);
            Apply(numerator, helper, jointWorld, armatureInverse, next);
            Apply(residual, helper, jointWorld, armatureInverse, next);
            Span<B> candidate = stackalloc B[4];
            for (var axis = 0; axis < 4; axis++)
            {
                token.ThrowIfCancellationRequested();
                var value = A.Sum(A.Multiply(numerator[axis], _reciprocal), residual[axis]);
                var low = Math.Max(reference[axis].Low, value.Low);
                var high = Math.Min(reference[axis].High, value.High);
                if (!double.IsFinite(low) || !double.IsFinite(high) || low > high)
                {
                    return;
                }

                candidate[axis] = B.FromBounds(low, high);
            }

            token.ThrowIfCancellationRequested();
            candidate.CopyTo(reference);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
        }
    }

    /// <summary>Applies three retained factors without storing or dropping the homogeneous coordinate.</summary>
    private static void Apply(Span<B> point, BlendMatrixEnvelope helper, BlendMatrixEnvelope jointWorld,
        BlendMatrixEnvelope armatureInverse, Span<B> scratch)
    {
        Transform(point, helper.Components, scratch);
        Transform(scratch, jointWorld.Components, point);
        Transform(point, armatureInverse.Components, scratch);
        scratch.CopyTo(point);
    }

    /// <summary>Evaluates one complete exact-real four-by-four reference product with outward interval operations.</summary>
    private static void Transform(ReadOnlySpan<B> point, IReadOnlyList<B> matrix, Span<B> result)
    {
        for (var column = 0; column < 4; column++)
        {
            var value = B.Exact(0);
            for (var row = 0; row < 4; row++)
            {
                value = A.Sum(value, A.Multiply(point[row], matrix[row * 4 + column]));
            }

            result[column] = value;
        }
    }
}
