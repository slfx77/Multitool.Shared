// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Preserves the qualified Granny 2.4.0.10 composite and SSE-dispatch world matrix operations.</summary>
/// <remarks>
///     The dispatch policy is explicit and does not inspect the host CPU or change its floating-point mode.
///     SSE operations use separately rounded binary32 results with nearest-even rounding and gradual underflow;
///     x87 operations use the selected retained PC24 or PC53 significand. Native fallback dispatch and flush-to-zero
///     policies are not qualified. Quaternions are consumed unchanged. Every method uses constant time and space.
/// </remarks>
public static class SceneGranny2TransformMath
{
    /// <summary>Builds the public composite export's matrix with its x87 arithmetic and explicit scalar stores.</summary>
    /// <param name="local">A finite frame with complete row-vector scale/shear; no quaternion normalization is added.</param>
    /// <param name="flags">The retained three-bit flags; only the scale/shear bit affects this export.</param>
    /// <param name="precision">The x87 operation precision.</param>
    /// <param name="cancellationToken">Cancels before computation and publication.</param>
    /// <returns>The finite row-vector affine matrix with original translation and native quaternion amplitude.</returns>
    /// <exception cref="ArgumentException">The frame is invalid, including a default-constructed frame.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The flags contain unknown bits or the precision is undefined.</exception>
    /// <exception cref="ArithmeticException">A required operation or Float32 store is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">Matrix construction is canceled.</exception>
    /// <remarks>
    ///     This export always reads translation and rotation, even when their flags are absent.
    ///     It is a separate operation from world composition and must not replace the world builder's flag dispatch.
    /// </remarks>
    public static Matrix4x4 BuildLocalComposite(in SceneGrannySrt local, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(local, flags, precision);
        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        var result = BuildComposite(local, flags, arithmetic);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Composes a stored frame with its parent using the observed SSE-capable native flag dispatch.</summary>
    /// <param name="local">The finite stored frame, including complete row-vector scale/shear and raw quaternion.</param>
    /// <param name="parent">The finite affine row-vector parent or explicit model-root matrix.</param>
    /// <param name="flags">The retained transform flags; all combinations from zero through seven are admitted.</param>
    /// <param name="precision">The x87 precision for full-scale and translation-only paths; SSE steps remain binary32.</param>
    /// <param name="cancellationToken">Cancels before computation and publication.</param>
    /// <returns>The finite world matrix, including the source operations' signed-zero results.</returns>
    /// <exception cref="ArgumentException">The frame is invalid or the parent is not finite and affine.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The flags contain unknown bits or the precision is undefined.</exception>
    /// <exception cref="ArithmeticException">A required operation or Float32 store is nonfinite.</exception>
    /// <exception cref="OperationCanceledException">Matrix composition is canceled.</exception>
    /// <remarks>
    ///     Scale/shear selects the complete x87 path first. Translation alone copies the parent basis and
    ///     translates with x87 operations. Zero flags copy the parent. Other admitted flags use separately rounded
    ///     SSE quaternion and parent operations, even for an identity parent. No inverse-bind product is included.
    /// </remarks>
    public static Matrix4x4 ComposeWorld(in SceneGrannySrt local, Matrix4x4 parent,
        SceneGranny2TransformComponents flags, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(local, flags, precision);
        if (!SceneValidation.IsFiniteAffine(parent))
        {
            throw new ArgumentException("A finite affine parent matrix is required.", nameof(parent));
        }

        var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
        Matrix4x4 result;
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            result = ComposeFull(BuildComposite(local, flags, arithmetic), parent, arithmetic);
        }
        else if (flags == SceneGranny2TransformComponents.Translation)
        {
            result = ComposeTranslation(local.Translation, parent, arithmetic);
        }
        else if (flags == SceneGranny2TransformComponents.None)
        {
            result = parent;
        }
        else
        {
            result = ComposeRotation(local, parent);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Forms the original inverse-bind palette from the already stored world matrix.</summary>
    /// <param name="inverseBind">The original finite affine inverse bind, without reconstruction.</param>
    /// <param name="world">The completed finite affine joint world matrix.</param>
    /// <param name="flags">The current local frame's native component bits, which select composite arithmetic.</param>
    /// <param name="precision">The explicit x87 precision for a frame carrying scale/shear.</param>
    /// <param name="cancellationToken">Cancellation before arithmetic and publication.</param>
    /// <returns>The finite native skin matrix, preserving every stored lane.</returns>
    /// <exception cref="ArgumentException">An input matrix, component mask or precision is invalid.</exception>
    /// <exception cref="ArithmeticException">Required operations or final stores cannot remain finite.</exception>
    /// <exception cref="OperationCanceledException">Composition is canceled.</exception>
    /// <remarks>
    ///     Granny 2.4.0.10's SSE-capable dispatch uses the full x87 affine helper when the scale/shear bit (4) is set.
    ///     Otherwise each product and addition rounds to binary32, and translation adds world translation before
    ///     the third product. This is distinct from generic matrix multiplication and from world-builder dispatch.
    /// </remarks>
    public static Matrix4x4 ComposeSkinMatrix(Matrix4x4 inverseBind, Matrix4x4 world,
        SceneGranny2TransformComponents flags, SceneGranny2Precision precision,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Validate(SceneGrannySrt.Identity, flags, precision);
        if (!SceneValidation.IsFiniteAffine(inverseBind))
        {
            throw new ArgumentException("A finite affine original inverse bind is required.", nameof(inverseBind));
        }

        if (!SceneValidation.IsFiniteAffine(world))
        {
            throw new ArgumentException("A finite affine stored world matrix is required.", nameof(world));
        }

        Matrix4x4 result;
        if ((flags & SceneGranny2TransformComponents.ScaleShear) != 0)
        {
            var arithmetic = new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24);
            result = ComposeFull(inverseBind, world, arithmetic);
        }
        else
        {
            ReadOnlySpan<float> basis =
            [
                inverseBind.M11, inverseBind.M12, inverseBind.M13,
                inverseBind.M21, inverseBind.M22, inverseBind.M23, inverseBind.M31, inverseBind.M32, inverseBind.M33
            ];
            result = ComposeSseAffine(basis, inverseBind.Translation, world);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Validates all source components and policy values before any flag-dependent shortcut.</summary>
    /// <param name="local">The finite source frame, including components unused by a selected path.</param>
    /// <param name="flags">Only the three known transform bits are admitted.</param>
    /// <param name="precision">The required explicit x87 precision.</param>
    private static void Validate(in SceneGrannySrt local, SceneGranny2TransformComponents flags,
        SceneGranny2Precision precision)
    {
        SceneGrannySrt.Validate(local, nameof(local));
        const SceneGranny2TransformComponents known = SceneGranny2TransformComponents.Translation |
                                                      SceneGranny2TransformComponents.Rotation |
                                                      SceneGranny2TransformComponents.ScaleShear;
        if ((flags & ~known) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(flags));
        }

        if (!Enum.IsDefined(precision))
        {
            throw new ArgumentOutOfRangeException(nameof(precision));
        }
    }

    /// <summary>Builds the native column block, optionally applies scale, and transposes it into scene geometry.</summary>
    /// <param name="local">The validated source frame.</param>
    /// <param name="flags">Validated flags selecting the optional scale/shear product.</param>
    /// <param name="arithmetic">The explicit x87 operation policy.</param>
    /// <returns>The stored affine composite matrix before parent composition.</returns>
    private static Matrix4x4 BuildComposite(in SceneGrannySrt local, SceneGranny2TransformComponents flags,
        SceneGrannyCurveArithmetic arithmetic)
    {
        Span<float> rotation = stackalloc float[9];
        X87Rotation(local.Rotation, arithmetic, rotation);
        if ((flags & SceneGranny2TransformComponents.ScaleShear) == 0)
        {
            return FromColumnBlock(rotation, local.Translation);
        }

        Span<float> scale = stackalloc float[9];
        Span<float> scaled = stackalloc float[9];
        ReadColumnBlock(local.ScaleShear, scale);
        X87Product(rotation, scale, 3, arithmetic, scaled);
        return FromColumnBlock(scaled, local.Translation);
    }

    /// <summary>Retains the four partial Float32 spills in the native x87 quaternion matrix polynomial.</summary>
    /// <param name="rotation">The finite stored quaternion without normalization.</param>
    /// <param name="arithmetic">The selected retained operation precision.</param>
    /// <param name="result">Nine private lanes in native column-vector block layout.</param>
    private static void X87Rotation(Quaternion rotation, SceneGrannyCurveArithmetic arithmetic, Span<float> result)
    {
        var xx = arithmetic.Multiply(rotation.X, rotation.X);
        var yy = arithmetic.Multiply(rotation.Y, rotation.Y);
        var zz = arithmetic.Multiply(rotation.Z, rotation.Z);
        var xy = arithmetic.Multiply(rotation.Y, rotation.X);
        var xz = SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(rotation.Z, rotation.X));
        var yz = SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(rotation.Z, rotation.Y));
        var xw = SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(rotation.W, rotation.X));
        var yw = SceneGrannyCurveArithmetic.Store(arithmetic.Multiply(rotation.Y, rotation.W));
        var zw = arithmetic.Multiply(rotation.Z, rotation.W);
        result[0] = SceneGrannyCurveArithmetic.Store(arithmetic.Subtract(1, Twice(arithmetic.Add(zz, yy), arithmetic)));
        result[1] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Subtract(xy, zw), arithmetic));
        result[2] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Add(yw, xz), arithmetic));
        result[3] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Add(zw, xy), arithmetic));
        result[4] = SceneGrannyCurveArithmetic.Store(arithmetic.Subtract(1, Twice(arithmetic.Add(zz, xx), arithmetic)));
        result[5] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Subtract(yz, xw), arithmetic));
        result[6] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Subtract(xz, yw), arithmetic));
        result[7] = SceneGrannyCurveArithmetic.Store(Twice(arithmetic.Add(xw, yz), arithmetic));
        result[8] = SceneGrannyCurveArithmetic.Store(arithmetic.Subtract(1, Twice(arithmetic.Add(yy, xx), arithmetic)));
    }

    /// <summary>Preserves doubling as the native retained addition of a value to itself.</summary>
    /// <param name="value">The finite retained intermediate.</param>
    /// <param name="arithmetic">The selected x87 operation precision.</param>
    /// <returns>The separately rounded doubled value without a Float32 store.</returns>
    private static double Twice(double value, SceneGrannyCurveArithmetic arithmetic)
    {
        return arithmetic.Add(value, value);
    }

    /// <summary>Multiplies the native upper blocks with their nine distinct ordered three-term reductions.</summary>
    /// <param name="left">A private three-by-three or affine row-packed input.</param>
    /// <param name="right">A separate input with the same fixed stride.</param>
    /// <param name="stride">Three for native scale multiplication or four for affine composition.</param>
    /// <param name="arithmetic">The selected x87 operation precision.</param>
    /// <param name="result">A separate private output with the same stride; only its upper three-by-three is written.</param>
    private static void X87Product(ReadOnlySpan<float> left, ReadOnlySpan<float> right, int stride,
        SceneGrannyCurveArithmetic arithmetic, Span<float> result)
    {
        ReadOnlySpan<int> order = [0, 2, 1, 1, 0, 2, 2, 1, 0, 2, 1, 0, 1, 2, 0, 2, 0, 1, 2, 1, 0, 1, 2, 0, 2, 0, 1];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var orderOffset = (row * 3 + column) * 3;
                var first = order[orderOffset];
                var second = order[orderOffset + 1];
                var third = order[orderOffset + 2];
                var firstTerm = arithmetic.Multiply(left[row * stride + first], right[first * stride + column]);
                var secondTerm = arithmetic.Multiply(left[row * stride + second], right[second * stride + column]);
                var thirdTerm = arithmetic.Multiply(left[row * stride + third], right[third * stride + column]);
                result[row * stride + column] = SceneGrannyCurveArithmetic.Store(
                    arithmetic.Add(arithmetic.Add(firstTerm, secondTerm), thirdTerm));
            }
        }
    }

    /// <summary>Composes the fully stored local matrix with its parent using the full-scale x87 affine helper.</summary>
    /// <param name="local">The stored local composite matrix.</param>
    /// <param name="parent">The validated finite affine parent.</param>
    /// <param name="arithmetic">The selected x87 operation precision.</param>
    /// <returns>The world matrix after its final scalar stores.</returns>
    private static Matrix4x4 ComposeFull(Matrix4x4 local, Matrix4x4 parent, SceneGrannyCurveArithmetic arithmetic)
    {
        Span<float> left = stackalloc float[16];
        Span<float> right = stackalloc float[16];
        Span<float> result = stackalloc float[16];
        ReadRows(local, left);
        ReadRows(parent, right);
        X87Product(left, right, 4, arithmetic, result);
        result[3] = result[7] = result[11] = 0;
        result[12] = TranslationLane(local.M43, parent.M31, local.M41, parent.M11,
            local.M42, parent.M21, parent.M41, arithmetic);
        result[13] = TranslationLane(local.M43, parent.M32, local.M41, parent.M12,
            local.M42, parent.M22, parent.M42, arithmetic);
        result[14] = TranslationLane(local.M42, parent.M23, local.M43, parent.M33,
            local.M41, parent.M13, parent.M43, arithmetic);
        result[15] = 1;
        return FromRows(result);
    }

    /// <summary>Copies the parent basis and computes the translation-only path's distinct x87 reductions.</summary>
    /// <param name="translation">The stored local translation.</param>
    /// <param name="parent">The validated parent, copied before replacing its translated spatial lanes.</param>
    /// <param name="arithmetic">The selected x87 operation precision.</param>
    /// <returns>The translation-only world matrix, retaining the copied parent border bits.</returns>
    private static Matrix4x4 ComposeTranslation(Vector3 translation, Matrix4x4 parent,
        SceneGrannyCurveArithmetic arithmetic)
    {
        var result = parent;
        result.M41 = TranslationLane(translation.X, parent.M11, translation.Z, parent.M31,
            translation.Y, parent.M21, parent.M41, arithmetic);
        result.M42 = TranslationLane(translation.Z, parent.M32, translation.Y, parent.M22,
            translation.X, parent.M12, parent.M42, arithmetic);
        result.M43 = TranslationLane(translation.X, parent.M13, translation.Z, parent.M33,
            translation.Y, parent.M23, parent.M43, arithmetic);
        return result;
    }

    /// <summary>Applies an explicitly ordered x87 translation dot, adds parent translation, then stores once.</summary>
    /// <param name="first">First local factor.</param>
    /// <param name="firstParent">First parent factor.</param>
    /// <param name="second">Second local factor.</param>
    /// <param name="secondParent">Second parent factor.</param>
    /// <param name="third">Third local factor.</param>
    /// <param name="thirdParent">Third parent factor.</param>
    /// <param name="parentTranslation">The parent translation added after all three products.</param>
    /// <param name="arithmetic">The selected x87 operation precision.</param>
    /// <returns>The finite explicitly stored translated lane.</returns>
    private static float TranslationLane(float first, float firstParent, float second, float secondParent,
        float third, float thirdParent, float parentTranslation, SceneGrannyCurveArithmetic arithmetic)
    {
        var sum = arithmetic.Add(arithmetic.Multiply(first, firstParent), arithmetic.Multiply(second, secondParent));
        sum = arithmetic.Add(sum, arithmetic.Multiply(third, thirdParent));
        return SceneGrannyCurveArithmetic.Store(arithmetic.Add(sum, parentTranslation));
    }

    /// <summary>Preserves the SSE quaternion coefficients and parent products without substituting a local matrix copy.</summary>
    /// <param name="local">The validated stored quaternion and translation.</param>
    /// <param name="parent">The validated finite affine parent.</param>
    /// <returns>The world matrix with all four lanes of every row determined by binary32 operations.</returns>
    private static Matrix4x4 ComposeRotation(in SceneGrannySrt local, Matrix4x4 parent)
    {
        Span<float> rotation = stackalloc float[9];
        SseRotation(local.Rotation, rotation);
        return ComposeSseAffine(rotation, local.Translation, parent);
    }

    /// <summary>Multiplies a stored affine source with the native SSE reduction and translation order.</summary>
    /// <param name="basis">Nine row-vector source basis lanes.</param>
    /// <param name="translation">The stored source translation.</param>
    /// <param name="parent">The stored affine right operand.</param>
    /// <returns>All sixteen independently rounded matrix lanes, including the affine border.</returns>
    private static Matrix4x4 ComposeSseAffine(ReadOnlySpan<float> basis, Vector3 translation, Matrix4x4 parent)
    {
        Span<float> right = stackalloc float[16];
        Span<float> result = stackalloc float[16];
        ReadRows(parent, right);
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var first = SseMultiply(basis[row * 3], right[column]);
                var second = SseMultiply(basis[row * 3 + 1], right[4 + column]);
                var third = SseMultiply(basis[row * 3 + 2], right[8 + column]);
                result[row * 4 + column] = SseAdd(SseAdd(first, second), third);
            }
        }

        for (var column = 0; column < 4; column++)
        {
            var first = SseMultiply(translation.X, right[column]);
            var second = SseMultiply(translation.Y, right[4 + column]);
            var third = SseMultiply(translation.Z, right[8 + column]);
            result[12 + column] = SseAdd(SseAdd(SseAdd(first, second), right[12 + column]), third);
        }

        return FromRows(result);
    }

    /// <summary>Computes the SSE quaternion polynomial with separately doubled binary32 products.</summary>
    /// <param name="rotation">The stored quaternion without normalization.</param>
    /// <param name="result">Nine private row-vector coefficients, each already rounded to Float32.</param>
    private static void SseRotation(Quaternion rotation, Span<float> result)
    {
        var xx = SseDoubledProduct(rotation.X, rotation.X);
        var yy = SseDoubledProduct(rotation.Y, rotation.Y);
        var zz = SseDoubledProduct(rotation.Z, rotation.Z);
        var xy = SseDoubledProduct(rotation.Y, rotation.X);
        var xz = SseDoubledProduct(rotation.X, rotation.Z);
        var yz = SseDoubledProduct(rotation.Z, rotation.Y);
        var xw = SseDoubledProduct(rotation.X, rotation.W);
        var yw = SseDoubledProduct(rotation.W, rotation.Y);
        var zw = SseDoubledProduct(rotation.W, rotation.Z);
        result[0] = SseSubtract(1, SseAdd(zz, yy));
        result[1] = SseAdd(xy, zw);
        result[2] = SseSubtract(xz, yw);
        result[3] = SseSubtract(xy, zw);
        result[4] = SseSubtract(1, SseAdd(xx, zz));
        result[5] = SseAdd(yz, xw);
        result[6] = SseAdd(xz, yw);
        result[7] = SseSubtract(yz, xw);
        result[8] = SseSubtract(1, SseAdd(xx, yy));
    }

    /// <summary>Rounds a product before independently rounding its addition to itself, as SSE does.</summary>
    /// <param name="left">The first stored factor.</param>
    /// <param name="right">The second stored factor.</param>
    /// <returns>The finite binary32 doubled product.</returns>
    private static float SseDoubledProduct(float left, float right)
    {
        var product = SseMultiply(left, right);
        return SseAdd(product, product);
    }

    /// <summary>Models one separate binary32 addition without an extended-precision result escaping the operation.</summary>
    /// <param name="left">First stored operand.</param>
    /// <param name="right">Second stored operand.</param>
    /// <returns>The finite Float32 sum, including signed zero.</returns>
    private static float SseAdd(float left, float right)
    {
        return SceneGrannyCurveArithmetic.Store((double)left + right);
    }

    /// <summary>Models one separate binary32 subtraction without fusing adjacent operations.</summary>
    /// <param name="left">The stored minuend.</param>
    /// <param name="right">The stored subtrahend.</param>
    /// <returns>The finite Float32 difference.</returns>
    private static float SseSubtract(float left, float right)
    {
        return SceneGrannyCurveArithmetic.Store((double)left - right);
    }

    /// <summary>Models one separate binary32 multiplication before any subsequent addition.</summary>
    /// <param name="left">First stored factor.</param>
    /// <param name="right">Second stored factor.</param>
    /// <returns>The finite Float32 product, retaining gradual underflow and signed zero.</returns>
    private static float SseMultiply(float left, float right)
    {
        return SceneGrannyCurveArithmetic.Store((double)left * right);
    }

    /// <summary>Copies row-vector scale/shear into native column-vector block layout without arithmetic.</summary>
    /// <param name="matrix">The validated complete row-vector scale/shear.</param>
    /// <param name="result">Nine private output lanes receiving the transposed block.</param>
    private static void ReadColumnBlock(Matrix4x4 matrix, Span<float> result)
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

    /// <summary>Transpose-packs a stored native block with literal affine border and copied translation.</summary>
    /// <param name="matrix">Nine stored native column-vector block lanes.</param>
    /// <param name="translation">The original finite translation, copied without arithmetic.</param>
    /// <returns>The scene row-vector affine composite matrix.</returns>
    private static Matrix4x4 FromColumnBlock(ReadOnlySpan<float> matrix, Vector3 translation)
    {
        return new Matrix4x4(
            matrix[0], matrix[3], matrix[6], 0, matrix[1], matrix[4], matrix[7], 0,
            matrix[2], matrix[5], matrix[8], 0, translation.X, translation.Y, translation.Z, 1);
    }

    /// <summary>Copies all sixteen parent or local lanes into row-major scratch storage without canonicalizing zero.</summary>
    /// <param name="matrix">The finite affine input.</param>
    /// <param name="result">Sixteen private output lanes.</param>
    private static void ReadRows(Matrix4x4 matrix, Span<float> result)
    {
        result[0] = matrix.M11;
        result[1] = matrix.M12;
        result[2] = matrix.M13;
        result[3] = matrix.M14;
        result[4] = matrix.M21;
        result[5] = matrix.M22;
        result[6] = matrix.M23;
        result[7] = matrix.M24;
        result[8] = matrix.M31;
        result[9] = matrix.M32;
        result[10] = matrix.M33;
        result[11] = matrix.M34;
        result[12] = matrix.M41;
        result[13] = matrix.M42;
        result[14] = matrix.M43;
        result[15] = matrix.M44;
    }

    /// <summary>Publishes sixteen fully computed finite row-major lanes without replacing affine signed zeros.</summary>
    /// <param name="matrix">Sixteen private stored result lanes.</param>
    /// <returns>The exact stored matrix lanes.</returns>
    private static Matrix4x4 FromRows(ReadOnlySpan<float> matrix)
    {
        return new Matrix4x4(
            matrix[0], matrix[1], matrix[2], matrix[3], matrix[4], matrix[5], matrix[6], matrix[7],
            matrix[8], matrix[9], matrix[10], matrix[11], matrix[12], matrix[13], matrix[14], matrix[15]);
    }
}
