// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves the qualified LCP Granny 2.4.0.10 aligned four-weight SSE skin arithmetic.</summary>
/// <remarks>
///     This explicit policy preserves four ordered byte weights and separately rounded binary32 operations
///     with nearest-even rounding, gradual underflow, and signed zero.
///     It does not normalize weights or directions, merge duplicate joints, select host SIMD instructions,
///     or change the floating-point environment. The unaligned native fallback and other vertex kernels are
///     not qualified. Each call uses constant time and stack space, with no per-vertex heap allocation.
/// </remarks>
public static class SceneGranny2SkinMath
{
    /// <summary>Transforms a source position with the original four ordered byte-weight contributions.</summary>
    /// <param name="position">The finite source position.</param>
    /// <param name="jointIndices">Exactly four ordered indices into the supplied skin palette.</param>
    /// <param name="rawWeights">Exactly four source bytes; their sum need not be 255.</param>
    /// <param name="palette">The skin palette; every referenced matrix must be finite and affine.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and before publication.</param>
    /// <returns>The finite weighted position without weight normalization.</returns>
    /// <exception cref="ArgumentException">The vector, lane counts, or a referenced matrix are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Any index, including a zero-weight slot, leaves the palette.</exception>
    /// <exception cref="ArithmeticException">A required operation cannot remain finite in binary32.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <remarks>Each contribution starts with translation, then adds the separately stored x, y, and z products.</remarks>
    public static Vector3 TransformPosition(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights, ReadOnlySpan<Matrix4x4> palette, CancellationToken cancellationToken = default)
    {
        return Transform(position, jointIndices, rawWeights, palette, true, cancellationToken);
    }

    /// <summary>Transforms a direction by the same palette upper blocks used by the native normal path.</summary>
    /// <param name="direction">The finite source direction, including its authored amplitude.</param>
    /// <param name="jointIndices">Exactly four ordered indices into the supplied skin palette.</param>
    /// <param name="rawWeights">Exactly four source bytes; their sum need not be 255.</param>
    /// <param name="palette">The skin palette; every referenced matrix must be finite and affine.</param>
    /// <param name="cancellationToken">Cancels before arithmetic and before publication.</param>
    /// <returns>The finite weighted direction without inverse transpose or normalization.</returns>
    /// <exception cref="ArgumentException">The vector, lane counts, or a referenced matrix are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Any index, including a zero-weight slot, leaves the palette.</exception>
    /// <exception cref="ArithmeticException">A required operation cannot remain finite in binary32.</exception>
    /// <exception cref="OperationCanceledException">The operation is canceled.</exception>
    /// <remarks>Each contribution starts with the x product, then adds y and z products; translation is excluded.</remarks>
    public static Vector3 TransformDirection(Vector3 direction, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights, ReadOnlySpan<Matrix4x4> palette, CancellationToken cancellationToken = default)
    {
        return Transform(direction, jointIndices, rawWeights, palette, false, cancellationToken);
    }

    /// <summary>Evaluates four contributions and the native two-pair reduction without skipping zero slots.</summary>
    /// <param name="value">The source tuple.</param>
    /// <param name="jointIndices">The four palette indices.</param>
    /// <param name="rawWeights">The four source bytes.</param>
    /// <param name="palette">The referenced skin matrices.</param>
    /// <param name="position">Whether each contribution begins with translation.</param>
    /// <param name="cancellationToken">Cancellation before work and publication.</param>
    /// <returns>The finite tuple after the second pair is added to the first stored pair.</returns>
    private static Vector3 Transform(Vector3 value, ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> rawWeights,
        ReadOnlySpan<Matrix4x4> palette, bool position, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneValidation.IsFinite(value))
        {
            throw new ArgumentException("A finite source tuple is required.", nameof(value));
        }

        if (jointIndices.Length != 4)
        {
            throw new ArgumentException("Exactly four ordered joint indices are required.", nameof(jointIndices));
        }

        if (rawWeights.Length != 4)
        {
            throw new ArgumentException("Exactly four original byte weights are required.", nameof(rawWeights));
        }

        for (var index = 0; index < 4; index++)
        {
            if ((uint)jointIndices[index] >= (uint)palette.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(jointIndices),
                    "Every source slot must address the palette.");
            }

            if (!SceneValidation.IsFiniteAffine(palette[jointIndices[index]]))
            {
                throw new ArgumentException("Every referenced skin matrix must be finite and affine.", nameof(palette));
            }
        }

        Span<Vector3> contributions = stackalloc Vector3[4];
        for (var index = 0; index < 4; index++)
        {
            var matrix = palette[jointIndices[index]];
            var weight = Multiply(rawWeights[index], BitConverter.Int32BitsToSingle(0x3b808081));
            contributions[index] = new Vector3(
                Contribution(value, matrix.M11, matrix.M21, matrix.M31, matrix.M41, weight, position),
                Contribution(value, matrix.M12, matrix.M22, matrix.M32, matrix.M42, weight, position),
                Contribution(value, matrix.M13, matrix.M23, matrix.M33, matrix.M43, weight, position));
        }

        var firstPair = Add(contributions[0], contributions[1]);
        var secondPair = Add(contributions[2], contributions[3]);
        var result = Add(secondPair, firstPair);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Computes one native position or direction lane, storing each primitive operation separately.</summary>
    /// <param name="value">The source tuple.</param>
    /// <param name="x">The first matrix row's lane.</param>
    /// <param name="y">The second row's lane.</param>
    /// <param name="z">The third row's lane.</param>
    /// <param name="translation">The translation lane.</param>
    /// <param name="weight">The stored native byte conversion.</param>
    /// <param name="position">Whether to add translation before the first product.</param>
    /// <returns>The finite weighted lane.</returns>
    private static float Contribution(Vector3 value, float x, float y, float z, float translation,
        float weight, bool position)
    {
        var result = Multiply(value.X, x);
        if (position)
        {
            result = Add(translation, result);
        }

        result = Add(result, Multiply(value.Y, y));
        result = Add(result, Multiply(value.Z, z));
        return Multiply(result, weight);
    }

    /// <summary>Adds each tuple lane with separate binary32 rounding.</summary>
    /// <param name="left">The first stored tuple.</param>
    /// <param name="right">The second stored tuple.</param>
    /// <returns>The finite stored sum.</returns>
    private static Vector3 Add(Vector3 left, Vector3 right)
    {
        return new Vector3(Add(left.X, right.X), Add(left.Y, right.Y), Add(left.Z, right.Z));
    }

    /// <summary>Reuses the established finite Float32 store after one unfused scalar addition.</summary>
    /// <param name="left">The first binary32 operand.</param>
    /// <param name="right">The second binary32 operand.</param>
    /// <returns>The finite binary32 sum, retaining signed zero and gradual underflow.</returns>
    private static float Add(float left, float right)
    {
        return SceneGrannyCurveArithmetic.Store((double)left + right);
    }

    /// <summary>Stores the product before a subsequent operation can add to it or contract it.</summary>
    /// <param name="left">The first binary32 factor.</param>
    /// <param name="right">The second binary32 factor.</param>
    /// <returns>The finite binary32 product, retaining signed zero and gradual underflow.</returns>
    private static float Multiply(float left, float right)
    {
        return SceneGrannyCurveArithmetic.Store((double)left * right);
    }
}
