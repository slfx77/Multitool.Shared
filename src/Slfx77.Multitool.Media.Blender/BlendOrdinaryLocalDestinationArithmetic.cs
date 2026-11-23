// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses the pinned Blender ordinary object arithmetic independently of the source TRS implementation.</summary>
/// <remarks>
///     Blender 5.1.1 object.cc BKE_object_rot_to_mat3 normalizes both quaternions before constructing their matrices;
///     BKE_object_to_mat3 multiplies the rotation and diagonal scale, with identity default delta rotation and scale.
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/object.cc .
///     math_rotation_c.cc normalize_qt uses Float32 dot, square root, reciprocal and component products;
///     quat_to_mat3 uses a binary64 sqrt(2)-scaled polynomial followed by Float32 matrix stores.
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenlib/intern/math_rotation_c.cc .
///     The resulting row-major scene lanes are the transpose of Blender's column-vector mathematical matrix.
///     Nearest-even rounding, optional Float32 subnormal flushing and fused operations removing intermediate stores
///     are enclosed. Arbitrary reassociation, nondefault delta transforms, constraints and action blending are not.
///     Every retained intermediate must be finite; a positive normal quaternion divisor is required for the whole box.
///     Fixed four/three-lane arithmetic uses constant storage and work. No sampled fit or source approximation is used.
/// </remarks>
internal static class BlendOrdinaryLocalDestinationArithmetic
{
    private const double MinimumNormal = BlendGrannySrtDestinationArithmetic.MinimumNormal;

    /// <summary>Combines native component ranges into complete stored affine basis lanes.</summary>
    /// <param name="translation">Three actual native location ranges.</param>
    /// <param name="rotation">Four actual raw quaternion ranges in retained XYZW order.</param>
    /// <param name="scale">Three actual native scale ranges.</param>
    /// <param name="token">Cancels fixed-size normalization and matrix construction before publication.</param>
    /// <returns>The complete finite component-basis matrix domain.</returns>
    /// <exception cref="NotSupportedException">The complete domain cannot establish finite native operations.</exception>
    internal static SceneAffineMatrixEnvelope Enclose(IReadOnlyList<B> translation, IReadOnlyList<B> rotation,
        IReadOnlyList<B> scale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (translation.Count != 3 || rotation.Count != 4 || scale.Count != 3)
        {
            throw new NotSupportedException(
                "Ordinary Blender basis bounds require three, four and three native components.");
        }

        return EncloseNormalized(translation, Normalize(rotation, token), scale, token);
    }

    /// <summary>Composes an already qualified normalized quaternion image without normalizing it a second time.</summary>
    internal static SceneAffineMatrixEnvelope EncloseNormalized(IReadOnlyList<B> translation, B[] rotation,
        IReadOnlyList<B> scale, CancellationToken token)
    {
        var matrix = QuaternionMatrix(rotation);
        for (var row = 0; row < 3; row++)
        {
            token.ThrowIfCancellationRequested();
            // Default delta scale is exactly one. Default delta rotation yields an exact identity matrix.
            // Their matrix products contain one nonzero term per lane, so multiplication/addition by exact
            // one/zero introduces only the permitted flushing of a stored subnormal, retained by Store.
            var factor = Store(scale[row]);
            for (var column = 0; column < 3; column++)
            {
                var lane = row * 4 + column;
                matrix[lane] = Store(Store(matrix[lane]) * factor);
            }

            // The final object location adds exact zero delta-location to the actual native component.
            matrix[12 + row] = Store(translation[row]);
        }

        matrix[15] = B.Exact(1);
        token.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(matrix);
    }

    /// <summary>Encloses Blender's stored Float32 WXYZ norm, reciprocal, and products while retaining XYZW output.</summary>
    private static B[] Normalize(IReadOnlyList<B> raw, CancellationToken token)
    {
        var reciprocal = NormalizationReciprocal(raw, out var value, token);
        return ApplyReciprocal(value, reciprocal);
    }

    /// <summary>Retains the common stored reciprocal before its correlation across four components is discarded.</summary>
    internal static B NormalizationReciprocal(IReadOnlyList<B> raw, out B[] value, CancellationToken token)
    {
        value = new B[4];
        for (var lane = 0; lane < value.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            value[lane] = Store(raw[lane]);
        }

        // Quaternion storage is WXYZ in Blender. Preserve the actual ordered nonnegative reduction;
        // intermediate hulls allow either stored products/sums or removed stores from contraction.
        var sum = Optional(value[3].Square());
        for (var lane = 0; lane < 3; lane++)
        {
            sum = Optional(sum + Optional(value[lane].Square()));
        }

        var squared = Store(B.FromBounds(Math.Max(0, sum.Low), sum.High));
        if (!(squared.Low >= MinimumNormal))
        {
            throw new NotSupportedException(
                "An ordinary Blender quaternion has no complete normal squared-length floor.");
        }

        var length = Store(squared.Sqrt());
        if (!(length.Low >= MinimumNormal))
        {
            throw new NotSupportedException(
                "An ordinary Blender quaternion has no complete normal normalization divisor.");
        }

        return Store(B.Exact(1) / length);
    }

    /// <summary>Multiplies every stored raw component by the same qualified reciprocal image.</summary>
    internal static B[] ApplyReciprocal(B[] value, B reciprocal)
    {
        var normalized = new B[4];
        for (var lane = 0; lane < value.Length; lane++)
        {
            normalized[lane] = Store(value[lane] * reciprocal);
        }
        return normalized;
    }

    /// <summary>Encloses the pinned binary64 quaternion polynomial and its mandatory Float32 matrix stores.</summary>
    private static B[] QuaternionMatrix(B[] rotation)
    {
        var scaled = new B[4];
        var rootTwo = B.Exact(Math.Sqrt(2));
        for (var lane = 0; lane < scaled.Length; lane++)
        {
            scaled[lane] = rotation[lane] * rootTwo;
        }

        var result = new B[16];
        for (var row = 0; row < 3; row++)
        {
            var next = (row + 1) % 3;
            var other = (row + 2) % 3;
            var firstSquare = row == 0 ? 1 : 0;
            var secondSquare = row == 2 ? 1 : 2;
            result[row * 4 + row] = Store(B.Exact(1) - scaled[firstSquare].Square() - scaled[secondSquare].Square());
            // Cyclic XY, YZ, ZX entries have positive scalar-vector terms in scene row-vector order.
            var cross = scaled[row] * scaled[next];
            var scalar = scaled[3] * scaled[other];
            result[row * 4 + next] = Store(cross + scalar);
            result[next * 4 + row] = Store(cross - scalar);
        }

        result[15] = B.Exact(1);
        return result;
    }

    /// <summary>Allows a Float32 intermediate store to occur or disappear through a fused operation.</summary>
    private static B Optional(B value)
    {
        var stored = Store(value);
        return B.FromBounds(Math.Min(value.Low, stored.Low), Math.Max(value.High, stored.High));
    }

    /// <summary>Encloses a finite mandatory Float32 result and either permitted subnormal flushing outcome.</summary>
    private static B Store(B value)
    {
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
            value.Low < -float.MaxValue || value.High > float.MaxValue)
        {
            throw new NotSupportedException("An ordinary Blender component-basis intermediate may overflow Float32.");
        }

        var low = (float)value.Low;
        var high = (float)value.High;
        if (!float.IsFinite(low) || !float.IsFinite(high))
        {
            throw new NotSupportedException("An ordinary Blender component-basis store is nonfinite.");
        }

        // Flush-to-zero may act on the unrounded value: x86 flushes a real result just below the smallest normal
        // even when its nearest-even store is that normal, so the flushed alternative follows the unrounded domain.
        if (value.Low < MinimumNormal && value.High > -MinimumNormal)
        {
            low = Math.Min(low, 0);
            high = Math.Max(high, 0);
        }

        return B.FromBounds(low, high);
    }
}
