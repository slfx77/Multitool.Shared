// SPDX-License-Identifier: 0BSD

using System.Numerics;
using A = Slfx77.Multitool.Media.Blender.BlendArmatureDestinationArithmetic;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Bounds the Float32 custom-normal values written by the package importer's _write_normals.</summary>
/// <remarks>
///     The importer materializes squares, their three-term sum, square root and component divisions in
///     Float32. This enclosure admits every three-term reduction order and optional subnormal input/output flushing.
///     It retains the importer's unchanged-input branch when the computed length is zero. Possible overflow or an
///     unresolved mixture of zero and positive lengths is refused. This is storage evidence, not renderer evidence.
/// </remarks>
internal static class BlendStoredNormalBounds
{
    /// <summary>Encloses each stored corner component without borrowing GLB direction quantization rules.</summary>
    /// <param name="normal">The finite original Float32 normal, before package import normalization.</param>
    /// <param name="destination">Exactly three component slots, populated only after the complete computation succeeds.</param>
    /// <param name="token">Cancels before arithmetic and publication.</param>
    /// <exception cref="ArgumentException">The destination does not contain three component slots.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A source component is nonfinite.</exception>
    /// <exception cref="NotSupportedException">The stated Float32 normalization cannot be finitely enclosed.</exception>
    internal static void Enclose(Vector3 normal, Span<B> destination, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (destination.Length != 3)
        {
            throw new ArgumentException("A normal requires three component slots.", nameof(destination));
        }

        if (!float.IsFinite(normal.X) || !float.IsFinite(normal.Y) || !float.IsFinite(normal.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(normal), "Stored normal components must be finite.");
        }

        Span<B> original = stackalloc B[3];
        original[0] = B.Exact(normal.X);
        original[1] = B.Exact(normal.Y);
        original[2] = B.Exact(normal.Z);
        Span<B> squares = stackalloc B[3];
        for (var axis = 0; axis < squares.Length; axis++)
        {
            squares[axis] = A.Store(A.Input(original[axis]).Square());
        }

        var sum = A.Union(Sum(squares[0], squares[1], squares[2]),
            A.Union(Sum(squares[0], squares[2], squares[1]), Sum(squares[1], squares[2], squares[0])));
        var length = A.Store(A.Input(sum).Sqrt());
        if (length.High > 0)
        {
            if (length.Low <= 0)
            {
                throw new NotSupportedException(
                    "Stored custom normal has unresolved zero and positive Float32 normalization branches.");
            }

            for (var axis = 0; axis < original.Length; axis++)
            {
                original[axis] = A.Store(A.Input(original[axis]) / A.Input(length));
            }
        }

        token.ThrowIfCancellationRequested();
        original.CopyTo(destination);
    }

    /// <summary>Encloses one association of three materialized nonnegative Float32 squares.</summary>
    private static B Sum(B first, B second, B third)
    {
        return A.Store(A.Input(A.Store(A.Input(first) + A.Input(second))) + A.Input(third));
    }
}
