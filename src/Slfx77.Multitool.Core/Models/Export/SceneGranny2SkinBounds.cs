// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses the qualified aligned four-byte Granny 2 SSE skin kernel over finite palette ranges.</summary>
/// <remarks>
///     The fixed four ordered slots preserve duplicate joints, zero weights, the stored byte reciprocal,
///     separate binary32 operations and the native two-pair reduction. TransformPosition and TransformDirection retain
///     their successful-output contract. The Defined entries additionally prove every intermediate finite over the
///     supplied stored-palette box; they do not establish that source animation or hierarchy produces that palette,
///     hierarchy error, destination equivalence, or support for another vertex kernel.
///     No weights or directions are normalized and no inverse transpose is applied.
///     Palette-only calls use constant arithmetic and stack space, independently of the palette's total size.
///     The pose-aware position overload may additionally visit ancestors under its optional work budget.
/// </remarks>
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
    public static void TransformPosition(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination,
        CancellationToken cancellationToken = default)
    {
        Transform(position, jointIndices, rawWeights, palette, destination, (true, false), cancellationToken);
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
    /// <remarks>
    ///     Each contribution begins with the stored x product, then adds the stored y and z products.
    ///     Translation is excluded without substituting an inverse transpose or a unit-length projection.
    /// </remarks>
    public static void TransformDirection(Vector3 direction, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination,
        CancellationToken cancellationToken = default)
    {
        Transform(direction, jointIndices, rawWeights, palette, destination, (false, false), cancellationToken);
    }

    /// <summary>Encloses every position result and proves finite intermediates over the complete supplied stored-palette box.</summary>
    /// <param name="position">The finite original source position.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes; no normalization or slot merging is performed.</param>
    /// <param name="palette">Immutable finite affine envelopes with every referenced component inside the Float32 range.</param>
    /// <param name="destination">At least three result lanes; all lanes remain unchanged on failure.</param>
    /// <param name="cancellationToken">Cancels validation, contribution traversal and atomic result publication.</param>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The source tuple, lane counts, destination size or referenced envelope is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A slot leaves the palette or a referenced component exceeds the Float32
    ///     range.
    /// </exception>
    /// <exception cref="ArithmeticException">
    ///     A required intermediate store cannot be proved finite over its entire operand
    ///     box.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the entire destination unchanged.</exception>
    /// <remarks>
    ///     Every reached palette matrix must already be enclosed as stored binary32 data by the caller.
    ///     This proves only the four-slot skin execution, including zero-weight slots and both stored reduction pairs;
    ///     it does not prove upstream palette generation, temporal coverage or any destination equivalence.
    /// </remarks>
    public static void TransformPositionDefined(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination,
        CancellationToken cancellationToken = default)
    {
        Transform(position, jointIndices, rawWeights, palette, destination, (true, true), cancellationToken);
    }

    /// <summary>Encloses a native position using its original pose without an external ancestor-work counter.</summary>
    /// <param name="position">The unchanged finite stored source position.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes, without normalization or slot merging.</param>
    /// <param name="pose">The completed original source pose enclosure for one common time window.</param>
    /// <param name="skinIndex">The original skin identity within the pose's unchanged document.</param>
    /// <param name="destination">At least three result lanes; every lane remains unchanged on failure.</param>
    /// <param name="cancellationToken">Cancels original admission, optional refinement and atomic publication.</param>
    /// <remarks>Retains the existing call contract while delegating to the same bounded ancestor refinement.</remarks>
    public static void TransformPositionDefined(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        SceneSourcePoseEnclosure pose, int skinIndex, Span<Bound> destination,
        CancellationToken cancellationToken = default)
    {
        TransformPositionDefined(position, jointIndices, rawWeights, pose, skinIndex, destination, null,
            cancellationToken);
    }

    /// <summary>Encloses a native position using its original pose and optional inverse-bind point correlation.</summary>
    /// <param name="position">The unchanged finite stored source position.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes, without normalization or slot merging.</param>
    /// <param name="pose">The completed original source pose enclosure for one common time window.</param>
    /// <param name="skinIndex">The original skin identity within the pose's unchanged document.</param>
    /// <param name="destination">At least three result lanes; every lane remains unchanged on failure.</param>
    /// <param name="chargeWork">
    ///     Optional persistent ancestor-query budget, charged before visiting each original node.
    ///     Callback exceptions propagate unchanged and leave the complete destination untouched.
    /// </param>
    /// <param name="cancellationToken">Cancels original admission, optional refinement and atomic publication.</param>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentException">The position, slot counts, destination size or palette is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The skin, a joint slot or a stored palette component is invalid.</exception>
    /// <exception cref="ArithmeticException">The original skin execution cannot be proved finite.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the complete destination unchanged.</exception>
    /// <remarks>
    ///     The original stored-palette proof always runs first. A nonsingleton native SSE inverse-bind
    ///     palette may then retain cancellation between the bind and point in an equivalent exact-real reference,
    ///     with every original palette and skin rounding operation still charged. Other dispatches and singleton
    ///     requests retain the original result. Source hierarchy definedness remains the pose producer's premise.
    ///     Optional ancestor contraction costs O(H) work for the total visited ancestor nodes across nonzero slots;
    ///     scratch storage remains bounded and no point results are retained. Original zero-weight slot arithmetic
    ///     still completes before optional work, but requires no ancestor query once its contribution is proved zero.
    /// </remarks>
    [SuppressMessage("Sonar", "S107", Justification =
        "Preserves the existing original-pose skin contract and optional cancellation while adding persistent ancestor-work accounting.")]
    public static void TransformPositionDefined(Vector3 position, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        SceneSourcePoseEnclosure pose, int skinIndex, Span<Bound> destination, Action<int>? chargeWork,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentOutOfRangeException.ThrowIfNegative(skinIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(skinIndex, pose.SkinMatrices.Count);
        if (destination.Length < 3)
        {
            throw new ArgumentException("The skin enclosure destination requires three lanes.", nameof(destination));
        }

        Span<Bound> output = stackalloc Bound[3];
        TransformPositionDefined(position, jointIndices, rawWeights, pose.SkinMatrices[skinIndex], output,
            cancellationToken);
        if (pose.StartSeconds < pose.StopSeconds)
        {
            SceneGranny2SkinImages.Refine(position, jointIndices, rawWeights, pose, skinIndex, output, chargeWork,
                cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        output.CopyTo(destination);
    }

    /// <summary>Encloses every raw forward direction and proves finite intermediates over the complete stored-palette box.</summary>
    /// <param name="direction">The finite source direction with its authored amplitude.</param>
    /// <param name="jointIndices">Exactly four original ordered palette indices, including zero-weight slots.</param>
    /// <param name="rawWeights">Exactly four original bytes; their sum need not be 255.</param>
    /// <param name="palette">Immutable finite affine envelopes; even unused translation components must fit the Float32 range.</param>
    /// <param name="destination">At least three result lanes; trailing lanes remain unchanged.</param>
    /// <param name="cancellationToken">Cancels validation, contribution traversal and atomic result publication.</param>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    /// <exception cref="ArgumentException">The source tuple, lane counts, destination size or referenced envelope is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     A slot leaves the palette or a referenced component exceeds the Float32
    ///     range.
    /// </exception>
    /// <exception cref="ArithmeticException">
    ///     A required intermediate store cannot be proved finite over its entire operand
    ///     box.
    /// </exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the entire destination unchanged.</exception>
    /// <remarks>
    ///     Translation is excluded from arithmetic, and neither a nonzero direction nor unit length is required.
    ///     The caller separately proves how every reached stored palette is produced and enclosed. This method does not
    ///     normalize the result, apply inverse transpose, establish source animation definedness or compare a destination.
    /// </remarks>
    public static void TransformDirectionDefined(Vector3 direction, ReadOnlySpan<int> jointIndices,
        ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination,
        CancellationToken cancellationToken = default)
    {
        Transform(direction, jointIndices, rawWeights, palette, destination, (false, true), cancellationToken);
    }

    /// <summary>Validates every slot before bounding its contribution and publishes only after the final cancellation check.</summary>
    /// <param name="value">Finite authored tuple.</param>
    /// <param name="jointIndices">The four original palette indices.</param>
    /// <param name="rawWeights">The four original byte weights.</param>
    /// <param name="palette">Referenced stored matrix envelopes.</param>
    /// <param name="destination">Atomic output lanes.</param>
    /// <param name="mode">Position arithmetic and optional stored-palette domain validation.</param>
    /// <param name="token">Cancels before validation, between slots and before publication.</param>
    /// <remarks>
    ///     The skin kernel uses PC53 endpoint arithmetic followed by a Float32 store at every primitive.
    ///     PC53 has no rejected subnormal interval: finite add extrema and all four product corners enclose every
    ///     rounded interior result. Float32 storage is monotone with gradual underflow, so finite stored extrema prove
    ///     each complete intermediate interval finite by induction. No division, square root or PC24-only domain hole
    ///     occurs here. Independent boxes may refuse a correlated safe palette but cannot omit an unsafe interior.
    /// </remarks>
    private static void Transform(Vector3 value, ReadOnlySpan<int> jointIndices, ReadOnlySpan<byte> rawWeights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Span<Bound> destination,
        (bool Position, bool RequireStoredPalette) mode, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(palette);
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

        if (destination.Length < 3)
        {
            throw new ArgumentException("The skin enclosure destination requires three lanes.", nameof(destination));
        }

        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            if ((uint)jointIndices[slot] >= (uint)palette.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(jointIndices),
                    "Every source slot must address the palette.");
            }

            var matrix = palette[jointIndices[slot]];
            if (matrix is null)
            {
                throw new ArgumentException("Every referenced skin matrix requires a finite affine envelope.",
                    nameof(palette));
            }

            if (mode.RequireStoredPalette)
            {
                for (var lane = 0; lane < matrix.Components.Count; lane++)
                {
                    var component = matrix.Components[lane];
                    if (component.Low < -float.MaxValue || component.High > float.MaxValue)
                    {
                        throw new ArgumentOutOfRangeException(nameof(palette),
                            "Every referenced palette component must enclose finite Float32 stores.");
                    }
                }
            }
        }

        Span<Bound> contributions = stackalloc Bound[12];
        var reciprocal = Bound.Exact(BitConverter.Int32BitsToSingle(0x3b808081));
        for (var slot = 0; slot < 4; slot++)
        {
            token.ThrowIfCancellationRequested();
            var matrix = palette[jointIndices[slot]].Components;
            var weight = Multiply(Bound.Exact(rawWeights[slot]), reciprocal);
            for (var axis = 0; axis < 3; axis++)
            {
                var result = Multiply(Bound.Exact(value.X), matrix[axis]);
                if (mode.Position)
                {
                    result = Add(matrix[12 + axis], result);
                }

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
    private static Bound Add(Bound first, Bound second)
    {
        return SceneGranny2BoundArithmetic.Store(Arithmetic.Add(first, second));
    }

    /// <summary>Stores both extrema after one unfused product before any following addition or weight reduction.</summary>
    private static Bound Multiply(Bound first, Bound second)
    {
        return SceneGranny2BoundArithmetic.Store(Arithmetic.Multiply(first, second));
    }
}
