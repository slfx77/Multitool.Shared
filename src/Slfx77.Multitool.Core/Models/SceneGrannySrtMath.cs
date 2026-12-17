// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates the qualified Granny 1 type-one SRT stages with binary64 arithmetic and explicit Float32 stores.</summary>
/// <remarks>
///     The measured Win32 Granny 1.2b path uses x87 53-bit, round-to-nearest intermediates.
///     These routines retain its expression and store order for finite admitted results. They do not claim universal
///     x87 exponent/subnormal equivalence, source-curve equivalence or other revision support. Mapping preparation,
///     source interpolation and layer blending remain separate operations. Each operation uses O(1) time and space.
/// </remarks>
public static class SceneGrannySrtMath
{
    /// <summary>Applies the source-curve or local-to-world fast quaternion step without exact unit projection.</summary>
    /// <param name="rotation">A finite raw or composed quaternion, including zero and nonunit values.</param>
    /// <returns>Four explicitly stored Float32 components; magnitude and sign follow the native polynomial.</returns>
    /// <exception cref="ArgumentException">A source component is nonfinite.</exception>
    /// <exception cref="ArithmeticException">A native Float32 store cannot retain a finite result.</exception>
    public static Quaternion NormalizeCurveRotation(Quaternion rotation)
    {
        if (!SceneGrannySrt.IsFinite(rotation))
        {
            throw new ArgumentException("Quaternion components must be finite.", nameof(rotation));
        }

        double x = rotation.X, y = rotation.Y, z = rotation.Z, w = rotation.W;
        var factor = (3 - (x * x + y * y + z * z + w * w)) * .5;
        return new Quaternion(Store(x * factor), Store(y * factor), Store(z * factor), Store(w * factor));
    }

    /// <summary>Prepares the native rest-frame mapping with its original conjugation, inverse fallback and storage order.</summary>
    /// <param name="first">The raw first rest frame; its quaternion is not normalized or divided by squared length.</param>
    /// <param name="second">The raw second rest frame. Default animation mapping supplies the same frame twice.</param>
    /// <returns>The retained mapping, including residual values even when both source frames are equal.</returns>
    /// <remarks>An exactly zero scale determinant copies the original scale matrix, matching this qualified source policy.</remarks>
    /// <exception cref="ArgumentException">Either source frame is invalid.</exception>
    /// <exception cref="ArithmeticException">An intermediate Float32 store is nonfinite.</exception>
    public static SceneGrannySrt CreateMapping(in SceneGrannySrt first, in SceneGrannySrt second)
    {
        SceneGrannySrt.Validate(first, nameof(first));
        SceneGrannySrt.Validate(second, nameof(second));
        var inverseRotation = new Quaternion(-first.Rotation.X, -first.Rotation.Y, -first.Rotation.Z, first.Rotation.W);
        Span<float> rotation = stackalloc float[9];
        Span<float> transpose = stackalloc float[9];
        Span<float> firstScale = stackalloc float[9];
        Span<float> secondScale = stackalloc float[9];
        Span<float> inverseScale = stackalloc float[9];
        Span<float> inverse = stackalloc float[9];
        Span<float> temporary = stackalloc float[9];
        Span<float> middle = stackalloc float[9];
        Span<float> scale = stackalloc float[9];
        RotationMatrix(inverseRotation, rotation);
        Transpose(rotation, transpose);
        ReadColumnMatrix(first.ScaleShear, firstScale);
        ReadColumnMatrix(second.ScaleShear, secondScale);
        InverseScale(firstScale, inverseScale);
        Multiply(transpose, inverseScale, temporary, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        Multiply(temporary, rotation, inverse, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        var inversePosition = ApplyMapping(rotation, ApplyMapping(inverse, -first.Translation));
        Multiply(transpose, secondScale, temporary, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        Multiply(temporary, rotation, middle, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        Multiply(middle, inverse, scale, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        RotationMatrix(second.Rotation, rotation);
        var position = AddStored(second.Translation,
            ApplyMapping(rotation, ApplyMapping(secondScale, inversePosition)));
        return new SceneGrannySrt(position, MappingRotation(second.Rotation, inverseRotation),
            RowMatrix(scale, Vector3.Zero));
    }

    /// <summary>Composes a sampled source frame with its explicitly prepared mapping, retaining the native shear correction.</summary>
    /// <param name="sample">The sampled SRT after its source-curve quaternion step.</param>
    /// <param name="mapping">
    ///     The prepared mapping frame; a nominal identity mapping must not be substituted for its actual
    ///     values.
    /// </param>
    /// <returns>The composed local SRT before the separate local-to-world quaternion step.</returns>
    /// <exception cref="ArgumentException">Either frame is invalid, including a default-constructed frame.</exception>
    /// <exception cref="ArithmeticException">An intermediate Float32 store is nonfinite.</exception>
    public static SceneGrannySrt Compose(in SceneGrannySrt sample, in SceneGrannySrt mapping)
    {
        SceneGrannySrt.Validate(sample, nameof(sample));
        SceneGrannySrt.Validate(mapping, nameof(mapping));
        var rotation = ComposeRotation(sample.Rotation, mapping.Rotation);
        Span<float> sourceScale = stackalloc float[9];
        Span<float> mappingScale = stackalloc float[9];
        Span<float> composedRotation = stackalloc float[9];
        Span<float> mappingRotation = stackalloc float[9];
        Span<float> temporary = stackalloc float[9];
        Span<float> middle = stackalloc float[9];
        Span<float> transpose = stackalloc float[9];
        Span<float> scale = stackalloc float[9];
        ReadColumnMatrix(sample.ScaleShear, sourceScale);
        ReadColumnMatrix(mapping.ScaleShear, mappingScale);
        RotationMatrix(rotation, composedRotation);
        RotationMatrix(mapping.Rotation, mappingRotation);
        Multiply(composedRotation, sourceScale, temporary, [1, 2, 0, 1, 2, 0, 1, 0, 2]);
        Multiply(mappingScale, temporary, middle, [0, 1, 2, 0, 2, 1, 2, 1, 0]);
        Transpose(composedRotation, transpose);
        Multiply(transpose, middle, scale, [0, 1, 2, 0, 2, 1, 2, 1, 0]);
        var position = Apply(mappingRotation, Apply(mappingScale, sample.Translation));
        position = AddStored(mapping.Translation, position);
        return new SceneGrannySrt(position, rotation, RowMatrix(scale, Vector3.Zero));
    }

    /// <summary>Builds the actual local geometry matrix from composed SRT using the additional native quaternion step.</summary>
    /// <param name="local">The composed local frame, without quaternion projection or matrix decomposition.</param>
    /// <returns>A finite row-vector affine matrix suitable for hierarchy composition.</returns>
    /// <exception cref="ArgumentException">The local frame is invalid.</exception>
    /// <exception cref="ArithmeticException">A native Float32 store is nonfinite.</exception>
    public static Matrix4x4 ToLocalMatrix(in SceneGrannySrt local)
    {
        SceneGrannySrt.Validate(local, nameof(local));
        Span<float> rotation = stackalloc float[9];
        Span<float> scale = stackalloc float[9];
        Span<float> result = stackalloc float[9];
        RotationMatrix(NormalizeCurveRotation(local.Rotation), rotation);
        ReadColumnMatrix(local.ScaleShear, scale);
        Multiply(rotation, scale, result, [0, 1, 2, 0, 1, 2, 0, 1, 2]);
        return RowMatrix(result, local.Translation);
    }

    /// <summary>
    ///     Composes local and parent affine geometry with the native matrix reduction order, independently of reported
    ///     quaternion state.
    /// </summary>
    /// <param name="local">The complete finite row-vector local matrix.</param>
    /// <param name="parent">The complete finite row-vector parent-world matrix.</param>
    /// <returns>The native-ordered equivalent of local times parent, including translation.</returns>
    /// <exception cref="ArgumentException">Either input is not finite and affine.</exception>
    /// <exception cref="ArithmeticException">A Float32 matrix or position store is nonfinite.</exception>
    public static Matrix4x4 ComposeWorld(Matrix4x4 local, Matrix4x4 parent)
    {
        if (!SceneValidation.IsFiniteAffine(local))
        {
            throw new ArgumentException("A finite affine local matrix is required.", nameof(local));
        }

        if (!SceneValidation.IsFiniteAffine(parent))
        {
            throw new ArgumentException("A finite affine parent matrix is required.", nameof(parent));
        }

        Span<float> localMatrix = stackalloc float[9];
        Span<float> parentMatrix = stackalloc float[9];
        Span<float> result = stackalloc float[9];
        ReadColumnMatrix(local, localMatrix);
        ReadColumnMatrix(parent, parentMatrix);
        Multiply(parentMatrix, localMatrix, result, [1, 2, 0, 2, 1, 0, 1, 0, 2]);
        return RowMatrix(result, AddStored(parent.Translation, Apply(parentMatrix, local.Translation)));
    }

    /// <summary>Multiplies mapping times source quaternion, spilling xyz before the reversed-order fast normalization.</summary>
    /// <param name="source">The finite sampled quaternion after its curve step.</param>
    /// <param name="mapping">The finite mapping quaternion, with original amplitude.</param>
    /// <returns>The native composed quaternion; it is not projected to unit length.</returns>
    private static Quaternion ComposeRotation(Quaternion source, Quaternion mapping)
    {
        double ax = source.X, ay = source.Y, az = source.Z, aw = source.W;
        double bx = mapping.X, by = mapping.Y, bz = mapping.Z, bw = mapping.W;
        double x = Store(az * by - ay * bz + ax * bw + aw * bx);
        double y = Store(ax * bz - az * bx + ay * bw + aw * by);
        double z = Store(ay * bx - ax * by + az * bw + aw * bz);
        var w = aw * bw - (ax * bx + az * bz + ay * by);
        var factor = (3 - (w * w + z * z + y * y + x * x)) * .5;
        return new Quaternion(Store(x * factor), Store(y * factor), Store(z * factor), Store(w * factor));
    }

    /// <summary>Multiplies mapping-setup quaternions with staged Float32 vector operations and no fast normalization.</summary>
    /// <param name="first">The finite left operand.</param>
    /// <param name="second">The finite right operand.</param>
    /// <returns>The stored raw product, retaining nonunit amplitude.</returns>
    private static Quaternion MappingRotation(Quaternion first, Quaternion second)
    {
        double ax = first.X, ay = first.Y, az = first.Z, aw = first.W;
        double bx = second.X, by = second.Y, bz = second.Z, bw = second.W;
        return new Quaternion(MappingLane(ay * bz - az * by, aw, bx, bw, ax),
            MappingLane(az * bx - ax * bz, aw, by, bw, ay),
            MappingLane(ax * by - ay * bx, aw, bz, bw, az),
            Store(aw * bw - (ax * bx + ay * by + az * bz)));
    }

    /// <summary>Preserves the cross-product, scaled-lane and intermediate-sum stores of one mapping quaternion lane.</summary>
    /// <param name="cross">The unrounded cross-product component.</param>
    /// <param name="firstW">The first quaternion's scalar lane.</param>
    /// <param name="second">The second quaternion's vector lane.</param>
    /// <param name="secondW">The second quaternion's scalar lane.</param>
    /// <param name="first">The first quaternion's vector lane.</param>
    /// <returns>The fully stored product lane.</returns>
    private static float MappingLane(double cross, double firstW, double second, double secondW, double first)
    {
        return Store((double)Store((double)Store(cross) + Store(firstW * second)) + Store(secondW * first));
    }

    /// <summary>Inverts the source scale matrix with the two observed cofactor spills and exact singular fallback.</summary>
    /// <param name="matrix">Nine finite native source lanes.</param>
    /// <param name="result">Nine separate private output lanes.</param>
    private static void InverseScale(ReadOnlySpan<float> matrix, Span<float> result)
    {
        double a = matrix[0], b = matrix[1], c = matrix[2], d = matrix[3], e = matrix[4];
        double g = matrix[5], h = matrix[6], i = matrix[7], j = matrix[8];
        var first = e * j - i * g;
        double second = Store(d * j - h * g), third = Store(i * d - h * e);
        var determinant = first * a - second * b + third * c;
#pragma warning disable S1244 // The source branches on exact zero; an epsilon changes its singular-frame policy.
        if (determinant == 0)
#pragma warning restore S1244
        {
            matrix.CopyTo(result);
            return;
        }

        var reciprocal = 1 / determinant;
        result[0] = Store(first * reciprocal);
        result[1] = Store(-(b * j - i * c) * reciprocal);
        result[2] = Store((b * g - c * e) * reciprocal);
        result[3] = Store(-second * reciprocal);
        result[4] = Store((a * j - h * c) * reciprocal);
        result[5] = Store(-(a * g - d * c) * reciprocal);
        result[6] = Store(third * reciprocal);
        result[7] = Store(-(i * a - h * b) * reciprocal);
        result[8] = Store((e * a - d * b) * reciprocal);
    }

    /// <summary>Writes the column-vector quaternion polynomial with the observed four partial product spills.</summary>
    /// <param name="value">The finite quaternion, without normalization inside this operation.</param>
    /// <param name="result">Nine private output lanes, in native row-packed column-vector convention.</param>
    private static void RotationMatrix(Quaternion value, Span<float> result)
    {
        double x = value.X, y = value.Y, z = value.Z, w = value.W;
        var xx = x * x;
        var yy = y * y;
        var zz = z * z;
        var xy = x * y;
        var zw = z * w;
        double xz = Store(x * z), yz = Store(y * z), xw = Store(x * w), yw = Store(y * w);
        result[0] = Store(1 - 2 * (yy + zz));
        result[1] = Store(2 * (xy - zw));
        result[2] = Store(2 * (yw + xz));
        result[3] = Store(2 * (zw + xy));
        result[4] = Store(1 - 2 * (zz + xx));
        result[5] = Store(2 * (yz - xw));
        result[6] = Store(2 * (xz - yw));
        result[7] = Store(2 * (xw + yz));
        result[8] = Store(1 - 2 * (yy + xx));
    }

    /// <summary>Multiplies native three-by-three values with an explicit three-index reduction order per output column.</summary>
    /// <param name="left">Nine finite left operand lanes.</param>
    /// <param name="right">Nine finite right operand lanes.</param>
    /// <param name="result">Nine private output lanes, separate from either input.</param>
    /// <param name="order">Three index permutations, one for each output column.</param>
    private static void Multiply(ReadOnlySpan<float> left, ReadOnlySpan<float> right, Span<float> result,
        ReadOnlySpan<int> order)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var first = order[column * 3];
                var second = order[column * 3 + 1];
                var third = order[column * 3 + 2];
                var firstTerm = (double)left[row * 3 + first] * right[first * 3 + column];
                var secondTerm = (double)left[row * 3 + second] * right[second * 3 + column];
                var thirdTerm = (double)left[row * 3 + third] * right[third * 3 + column];
                result[row * 3 + column] = Store(firstTerm + secondTerm + thirdTerm);
            }
        }
    }

    /// <summary>Applies a native column-vector matrix with the source (z+y)+x reduction order and final stores.</summary>
    /// <param name="matrix">Nine finite column-vector matrix lanes.</param>
    /// <param name="position">The finite source position.</param>
    /// <returns>The completely stored transformed position.</returns>
    private static Vector3 Apply(ReadOnlySpan<float> matrix, Vector3 position)
    {
        return new Vector3(
            Store((double)position.Z * matrix[2] + (double)position.Y * matrix[1] + (double)position.X * matrix[0]),
            Store((double)position.Z * matrix[5] + (double)position.Y * matrix[4] + (double)position.X * matrix[3]),
            Store((double)position.Z * matrix[8] + (double)position.Y * matrix[7] + (double)position.X * matrix[6]));
    }

    /// <summary>Applies the mapping-setup (x+y)+z position reduction, independently of the runtime composer's order.</summary>
    /// <param name="matrix">Nine finite column-vector matrix lanes.</param>
    /// <param name="position">The finite source position.</param>
    /// <returns>The stored transformed position.</returns>
    private static Vector3 ApplyMapping(ReadOnlySpan<float> matrix, Vector3 position)
    {
        return new Vector3(
            Store((double)matrix[0] * position.X + (double)matrix[1] * position.Y + (double)matrix[2] * position.Z),
            Store((double)matrix[3] * position.X + (double)matrix[4] * position.Y + (double)matrix[5] * position.Z),
            Store((double)matrix[6] * position.X + (double)matrix[7] * position.Y + (double)matrix[8] * position.Z));
    }

    /// <summary>Stores each component of an ordered position sum independently.</summary>
    /// <param name="first">The finite first position.</param>
    /// <param name="second">The finite second position.</param>
    /// <returns>The finite Float32 position sum.</returns>
    private static Vector3 AddStored(Vector3 first, Vector3 second)
    {
        return new Vector3(
            Store((double)first.X + second.X), Store((double)first.Y + second.Y), Store((double)first.Z + second.Z));
    }

    /// <summary>Copies a row-vector matrix into the native column-vector scratch layout without arithmetic.</summary>
    /// <param name="matrix">The source affine matrix; its translation is handled separately.</param>
    /// <param name="result">Nine private output lanes receiving the transposed upper block.</param>
    private static void ReadColumnMatrix(Matrix4x4 matrix, Span<float> result)
    {
        result[0] = matrix.M11;
        result[1] = matrix.M21;
        result[2] = matrix.M31;
        result[3] = matrix.M12;
        result[4] = matrix.M22;
        result[5] = matrix.M32;
        result[6] = matrix.M13;
        result[7] = matrix.M23;
        result[8] = matrix.M33;
    }

    /// <summary>Creates a scene row-vector affine matrix without decomposing the complete native three-by-three block.</summary>
    /// <param name="matrix">Nine finite native column-vector lanes.</param>
    /// <param name="position">The finite position for the scene's final row.</param>
    /// <returns>The transposed geometry block with an exact affine border and original position.</returns>
    private static Matrix4x4 RowMatrix(ReadOnlySpan<float> matrix, Vector3 position)
    {
        return new Matrix4x4(
            matrix[0], matrix[3], matrix[6], 0, matrix[1], matrix[4], matrix[7], 0,
            matrix[2], matrix[5], matrix[8], 0, position.X, position.Y, position.Z, 1);
    }

    /// <summary>Transposes separate native matrix scratch buffers without modifying the source.</summary>
    /// <param name="source">Nine input lanes.</param>
    /// <param name="result">Nine separate private output lanes.</param>
    private static void Transpose(ReadOnlySpan<float> source, Span<float> result)
    {
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                result[row * 3 + column] = source[column * 3 + row];
            }
        }
    }

    /// <summary>Models an explicit native Float32 store, rejecting overflow instead of repairing the source transform.</summary>
    /// <param name="value">The binary64 intermediate at an observed source storage boundary.</param>
    /// <returns>The finite Float32 value, including any retained signed zero.</returns>
    /// <exception cref="ArithmeticException">The stored value is nonfinite.</exception>
    private static float Store(double value)
    {
        var result = (float)value;
        if (!float.IsFinite(result))
        {
            throw new ArithmeticException("A Granny SRT Float32 store is not finite.");
        }

        return result;
    }
}
