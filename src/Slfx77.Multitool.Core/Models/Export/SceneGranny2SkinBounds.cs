// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the qualified aligned four-byte Granny 2 SSE skin kernel over finite palette ranges.</summary>
/// <remarks>The fixed four ordered slots preserve duplicate joints, zero weights, the stored byte reciprocal,
/// separate binary32 operations and the native two-pair reduction. These ranges enclose successful finite
/// outputs; they are not proof of whole-source-domain definedness, hierarchy error, destination equivalence,
/// or support for another vertex kernel. No weights or directions are normalized and no inverse transpose is applied.
/// Each call uses constant arithmetic and stack space, independently of the palette's total size.</remarks>
public static class SceneGranny2SkinBounds
{
    private static readonly SceneGranny2BoundArithmetic Arithmetic = new(SceneGranny2Precision.Pc53);

    /// <summary>Encloses source positions after four ordered native byte-weight contributions and their stored pair sums.</summary>
    /// <param name="position">The finite original source position.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes; their sum need not be 255.</param>
    /// <param name="palette">Finite affine runtime envelopes for the original palette matrices.</param>
    /// <param name="destination">At least three result lanes; trailing lanes remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before validation and before atomic result publication.</param>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The position, lane counts, destination size or a referenced envelope is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Any of the four indices leaves the palette.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or Float32 store cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the entire destination unchanged.</exception>
    /// <remarks>Translation is added to the stored x product before the separately stored y and z products.</remarks>
    public static void TransformPosition(Vector3 position, ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        Transform(position, jointIndices, rawWeights, palette, destination, true, cancellationToken);
    }

    /// <summary>Encloses source directions using the original palette upper blocks and unnormalized byte weights.</summary>
    /// <param name="direction">The finite source direction, retaining authored amplitude.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes; their sum need not be 255.</param>
    /// <param name="palette">Finite affine runtime envelopes for the original palette matrices.</param>
    /// <param name="destination">At least three result lanes; trailing lanes remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before validation and before atomic result publication.</param>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The direction, lane counts, destination size or a referenced envelope is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Any of the four indices leaves the palette.</exception>
    /// <exception cref="ArithmeticException">A required endpoint operation or Float32 store cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the entire destination unchanged.</exception>
    /// <remarks>Each contribution begins with the stored x product, then adds the stored y and z products.
    /// Translation is excluded without substituting an inverse transpose or a unit-length projection.</remarks>
    public static void TransformDirection(Vector3 direction, ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        Transform(direction, jointIndices, rawWeights, palette, destination, false, cancellationToken);
    }

    /// <summary>Validates every slot before bounding its contribution and publishes only after the final cancellation check.</summary>
    private static void Transform(Vector3 value, ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination, bool position, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(palette);
        if (!SceneValidation.IsFinite(value)) throw new ArgumentException("A finite source tuple is required.", nameof(value));
        if (jointIndices.Length != 4) throw new ArgumentException("Exactly four ordered joint indices are required.", nameof(jointIndices));
        if (rawWeights.Length != 4) throw new ArgumentException("Exactly four original byte weights are required.", nameof(rawWeights));
        if (destination.Length < 3) throw new ArgumentException("The skin enclosure destination requires three lanes.", nameof(destination));
        for (var slot = 0; slot < 4; slot++)
        {
            if ((uint)jointIndices[slot] >= (uint)palette.Count)
                throw new ArgumentOutOfRangeException(nameof(jointIndices), "Every source slot must address the palette.");
            if (palette[jointIndices[slot]] is null)
                throw new ArgumentException("Every referenced skin matrix requires a finite affine envelope.", nameof(palette));
        }

        Span<Bound> contributions = stackalloc Bound[12];
        var reciprocal = Bound.Exact(BitConverter.Int32BitsToSingle(0x3b808081));
        for (var slot = 0; slot < 4; slot++)
        {
            var matrix = palette[jointIndices[slot]].Components;
            var weight = Multiply(Bound.Exact(rawWeights[slot]), reciprocal);
            for (var axis = 0; axis < 3; axis++)
            {
                var result = Multiply(Bound.Exact(value.X), matrix[axis]);
                if (position) result = Add(matrix[12 + axis], result);
                result = Add(result, Multiply(Bound.Exact(value.Y), matrix[4 + axis]));
                result = Add(result, Multiply(Bound.Exact(value.Z), matrix[8 + axis]));
                contributions[slot * 3 + axis] = Multiply(result, weight);
            }
        }
        Span<Bound> output = stackalloc Bound[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var firstPair = Add(contributions[axis], contributions[3 + axis]);
            var secondPair = Add(contributions[6 + axis], contributions[9 + axis]);
            output[axis] = Add(secondPair, firstPair);
        }
        token.ThrowIfCancellationRequested();
        output.CopyTo(destination);
    }

    /// <summary>Stores both extrema after one unfused addition, preserving binary32 rounding and gradual underflow.</summary>
    private static Bound Add(Bound first, Bound second) => SceneGranny2BoundArithmetic.Store(Arithmetic.Add(first, second));

    /// <summary>Stores both extrema after one unfused product before any following addition or weight reduction.</summary>
    private static Bound Multiply(Bound first, Bound second) => SceneGranny2BoundArithmetic.Store(Arithmetic.Multiply(first, second));
}
