// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Carries smooth reference derivatives and native rounding through the original four-byte position kernel.</summary>
/// <remarks>
///     The caller must first admit the complete native skin domain and the referenced stored affine palette matrices.
///     Matrices retain the same reference parameter and occupy sixteen consecutive row-major lanes each. Every original
///     slot is evaluated, including duplicate joints and zero weights. This helper neither normalizes weights nor proves
///     upstream source definedness, temporal coverage, or destination equivalence. Work and scratch space are constant.
/// </remarks>
internal static class SceneGranny2SkinTaylor
{
    /// <summary>Propagates the original stored point through all four contributions and the two stored reduction pairs.</summary>
    /// <param name="position">The unchanged finite stored source position.</param>
    /// <param name="jointIndices">Exactly four original ordered indices, including duplicate and zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes; their sum need not be 255.</param>
    /// <param name="palette">Complete native palette certificates, packed as consecutive sixteen-lane row-major matrices.</param>
    /// <param name="destination">At least three output lanes; trailing lanes remain unchanged.</param>
    /// <param name="token">Cancels validation, each contribution, and publication without partial output.</param>
    /// <exception cref="ArgumentException">The point, slot counts, palette packing, or destination capacity is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Any original slot leaves the palette, even with zero weight.</exception>
    /// <exception cref="NotSupportedException">A referenced certificate or required operation cannot be bounded finitely.</exception>
    /// <exception cref="OperationCanceledException">The complete destination remains unchanged.</exception>
    /// <remarks>
    ///     Uses the stored reciprocal with bits 0x3b808081, then stores every product and addition independently.
    ///     Translation precedes the x, y, z reduction; the final stored sum adds the second pair to the first pair.
    ///     References omit rounding while their separate errors retain each original binary64 primitive and Float32 store.
    /// </remarks>
    internal static void TransformPosition(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        ReadOnlySpan<Node> palette, Span<Node> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!SceneValidation.IsFinite(position))
        {
            throw new ArgumentException("A finite stored source position is required.", nameof(position));
        }

        if (jointIndices.Length != 4)
        {
            throw new ArgumentException("Exactly four ordered joint indices are required.", nameof(jointIndices));
        }

        if (rawWeights.Length != 4)
        {
            throw new ArgumentException("Exactly four original byte weights are required.", nameof(rawWeights));
        }

        if (palette.Length % 16 != 0)
        {
            throw new ArgumentException("Every palette matrix requires sixteen packed lanes.", nameof(palette));
        }

        if (destination.Length < 3)
        {
            throw new ArgumentException("A native skin position requires three result lanes.", nameof(destination));
        }

        var matrixCount = palette.Length / 16;
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)jointIndices[slot] >= (uint)matrixCount)
            {
                throw new ArgumentOutOfRangeException(nameof(jointIndices),
                    "Every original slot must address the palette.");
            }

            foreach (var lane in palette.Slice(jointIndices[slot] * 16, 16))
            {
                lane.RequireFinite();
            }
        }

        Span<Node> contributions = stackalloc Node[12];
        var reciprocal = Node.Constant(BitConverter.Int32BitsToSingle(0x3b808081));
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            var matrix = palette.Slice(jointIndices[slot] * 16, 16);
            var weight = Multiply(Node.Constant(rawWeights[slot]), reciprocal);
            for (var axis = 0; axis < 3; axis++)
            {
                var value = Multiply(Node.Constant(position.X), matrix[axis]);
                value = Add(matrix[12 + axis], value);
                value = Add(value, Multiply(Node.Constant(position.Y), matrix[4 + axis]));
                value = Add(value, Multiply(Node.Constant(position.Z), matrix[8 + axis]));
                contributions[slot * 3 + axis] = Multiply(value, weight);
            }
        }

        Span<Node> result = stackalloc Node[3];
        for (var axis = 0; axis < 3; axis++)
        {
            var firstPair = Add(contributions[axis], contributions[3 + axis]);
            var secondPair = Add(contributions[6 + axis], contributions[9 + axis]);
            result[axis] = Add(secondPair, firstPair);
        }

        token.ThrowIfCancellationRequested();
        result.CopyTo(destination);
    }

    /// <summary>Retains one unfused native addition and its separately rounded Float32 result.</summary>
    /// <param name="left">The first stored operand.</param>
    /// <param name="right">The second stored operand.</param>
    /// <returns>The smooth sum and its carried and newly charged rounding error.</returns>
    private static Node Add(Node left, Node right)
    {
        return Store(left.Add(right));
    }

    /// <summary>Retains one native product and its Float32 store before any following operation.</summary>
    /// <param name="left">The first stored factor.</param>
    /// <param name="right">The second stored factor.</param>
    /// <returns>The smooth product, its derivatives, and the complete operation error.</returns>
    private static Node Multiply(Node left, Node right)
    {
        return Store(left.Multiply(right));
    }

    /// <summary>Charges the original binary64 primitive followed by its explicit Float32 storage boundary.</summary>
    /// <param name="value">The exact reference operation with its previously propagated runtime error.</param>
    /// <returns>A finite stored certificate with unchanged reference derivatives.</returns>
    /// <exception cref="NotSupportedException">The operation or store has no finite complete enclosure.</exception>
    private static Node Store(Node value)
    {
        var result = SceneGranny2ImageRefinement.Round(value, SceneGranny2Precision.Pc53).StoreFloat32();
        result.RequireFinite();
        return result;
    }
}
