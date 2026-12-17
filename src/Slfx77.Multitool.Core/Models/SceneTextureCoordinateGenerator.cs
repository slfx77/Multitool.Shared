// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Generates a texture layer's coordinates per vertex and per view instead of reading a UV set.</summary>
/// <remarks>
///     <para>
///         ViewSphereScreen, per vertex, with the rendering camera's unit right r, unit down u and unit forward d, its
///         eye E, the vertex's world position P and N the vector attribute carried into the world by
///         <see cref="TransportVector" /> (as a normal, then rescaled to its stored length): x = (P - E) . r,
///         y = (P - E) . u, z = (P - E) . d, then
///         U = (Origin.X + VectorScale (N . r) + ScreenScale.X ProjectionScale.X x / z) / TexelSize.X and
///         V = (Origin.Y + VectorScale (N . u) + ScreenScale.Y ProjectionScale.Y y / z) / TexelSize.Y. The screen term is
///         a ratio, so document units cancel, and N turns with an orthogonal linear part and ignores a uniform scale,
///         so a similarity of the whole frame (a rotation, reflection, uniform scale or translation of the geometry and
///         the camera together) leaves (U, V) unchanged. The binding's sampler supplies wrapping; its coordinate set
///         must be 0 and its transform absent.
///     </para>
///     <para>
///         Brotherhood of Steel's world reflection pass (V-ENV, verified 2026-10-13: 44,620 of 44,620 emulated slots
///         within 1/16 texel) is, on the PS2, Origin (192, 192), VectorScale 0.375, ScreenScale (0.07, 0.07),
///         ProjectionScale (1024, 477.8667), TexelSize (128, 128), ScreenLinear, a Repeat sampler; the view-space form
///         matched 2,881 of 2,881 slots where a 16:9 NDC substitute matched 14.
///     </para>
/// </remarks>
public sealed record SceneTextureCoordinateGenerator
{
    /// <summary>The squared-length and dot-product tolerance for the camera basis given to the reference evaluation.</summary>
    private const double BasisTolerance = 0.0001;

    private readonly Vector3? _staticAverageSample;
    private readonly SceneGeneratorVectorSpace _vectorSpace;

    /// <summary>Retains an exact generator declaration; its vector space and static average are optional init members.</summary>
    /// <param name="kind">The formula.</param>
    /// <param name="vectorAttribute">The Vertex-domain attribute holding N, at least three components, used as stored.</param>
    /// <param name="origin">The constant terms, in texels.</param>
    /// <param name="vectorScale">The multiplier of N . r and N . u.</param>
    /// <param name="screenScale">The multipliers of the screen term.</param>
    /// <param name="projectionScale">The view-space projection scales of x / z and y / z.</param>
    /// <param name="texelSize">The nonzero divisors from texels to texture coordinates.</param>
    /// <param name="interpolation">How the per-vertex coordinates are interpolated.</param>
    /// <param name="rule">The engine identity of the generator and its provenance.</param>
    /// <exception cref="ArgumentNullException">The attribute name or rule is null.</exception>
    /// <exception cref="ArgumentException">The attribute name is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     An enum is undefined, a value is nonfinite, a texel size is zero or the
    ///     attribute name exceeds its limit.
    /// </exception>
    public SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind kind, string vectorAttribute,
        Vector2 origin, float vectorScale, Vector2 screenScale, Vector2 projectionScale, Vector2 texelSize,
        SceneTextureCoordinateInterpolation interpolation, SceneMaterialRule rule)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(vectorAttribute);
        if (vectorAttribute.Length > SceneVertexAttributeSelection.MaximumAttributeNameCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(vectorAttribute),
                "A vector attribute name exceeds its character limit.");
        }

        SceneMaterialLayerStackValidation.RequireFinite(origin, nameof(origin));
        SceneMaterialLayerStackValidation.RequireFinite(vectorScale, nameof(vectorScale));
        SceneMaterialLayerStackValidation.RequireFinite(screenScale, nameof(screenScale));
        SceneMaterialLayerStackValidation.RequireFinite(projectionScale, nameof(projectionScale));
        SceneMaterialLayerStackValidation.RequireFinite(texelSize, nameof(texelSize));
        if (texelSize.X.Equals(0f) || texelSize.Y.Equals(0f))
        {
            throw new ArgumentOutOfRangeException(nameof(texelSize), "Texel sizes must be nonzero.");
        }

        if (!Enum.IsDefined(interpolation))
        {
            throw new ArgumentOutOfRangeException(nameof(interpolation));
        }

        ArgumentNullException.ThrowIfNull(rule);
        Kind = kind;
        VectorAttribute = vectorAttribute;
        Origin = origin;
        VectorScale = vectorScale;
        ScreenScale = screenScale;
        ProjectionScale = projectionScale;
        TexelSize = texelSize;
        Interpolation = interpolation;
        Rule = rule;
    }

    /// <summary>The formula.</summary>
    public SceneTextureCoordinateGeneratorKind Kind { get; }

    /// <summary>The Vertex-domain attribute holding N; components 0 to 2 are read as stored.</summary>
    public string VectorAttribute { get; }

    /// <summary>The space in which the vector attribute is stored.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The space is undefined.</exception>
    public SceneGeneratorVectorSpace VectorSpace
    {
        get => _vectorSpace;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _vectorSpace = value;
        }
    }

    /// <summary>The constant terms, in texels.</summary>
    public Vector2 Origin { get; }

    /// <summary>The multiplier of N . r and N . u.</summary>
    public float VectorScale { get; }

    /// <summary>The multipliers of the screen term.</summary>
    public Vector2 ScreenScale { get; }

    /// <summary>The view-space projection scales of x / z and y / z.</summary>
    public Vector2 ProjectionScale { get; }

    /// <summary>The divisors from texels to texture coordinates.</summary>
    public Vector2 TexelSize { get; }

    /// <summary>How the per-vertex coordinates are interpolated.</summary>
    public SceneTextureCoordinateInterpolation Interpolation { get; }

    /// <summary>An optional declared view average of the generated sample, in linear RGB, for static writers.</summary>
    /// <remarks>Scene validation requires <see cref="StaticAverageRule" /> beside it.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">A component is nonfinite.</exception>
    public Vector3? StaticAverageSample
    {
        get => _staticAverageSample;
        init
        {
            if (value is { } average)
            {
                SceneMaterialLayerStackValidation.RequireFinite(average, nameof(value));
            }

            _staticAverageSample = value;
        }
    }

    /// <summary>How the static average was established (it depends on an assumed camera distribution).</summary>
    public SceneMaterialRule? StaticAverageRule { get; init; }

    /// <summary>The engine identity of the generator and its provenance.</summary>
    public SceneMaterialRule Rule { get; }

    /// <summary>Evaluates the generated coordinates of one vertex for one camera, in double precision.</summary>
    /// <param name="position">The vertex's world position P.</param>
    /// <param name="vector">
    ///     N: the stored vector attribute carried through the node's world transform by <see cref="TransportVector" />.
    /// </param>
    /// <param name="eye">The camera eye E in the same frame.</param>
    /// <param name="right">The camera's unit right axis.</param>
    /// <param name="down">The camera's unit down axis.</param>
    /// <param name="forward">The camera's unit forward axis.</param>
    /// <returns>The texture coordinates (U, V), rounded once to single precision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">An input is nonfinite.</exception>
    /// <exception cref="ArgumentException">The camera axes are not unit length and mutually perpendicular.</exception>
    /// <exception cref="InvalidDataException">The vertex lies in the camera plane or a result is not a finite single.</exception>
    public Vector2 Evaluate(Vector3 position, Vector3 vector, Vector3 eye, Vector3 right, Vector3 down,
        Vector3 forward)
    {
        SceneMaterialLayerStackValidation.RequireFinite(position, nameof(position));
        SceneMaterialLayerStackValidation.RequireFinite(vector, nameof(vector));
        SceneMaterialLayerStackValidation.RequireFinite(eye, nameof(eye));
        SceneMaterialLayerStackValidation.RequireFinite(right, nameof(right));
        SceneMaterialLayerStackValidation.RequireFinite(down, nameof(down));
        SceneMaterialLayerStackValidation.RequireFinite(forward, nameof(forward));
        if (!IsUnit(right) || !IsUnit(down) || !IsUnit(forward) || !IsPerpendicular(right, down) ||
            !IsPerpendicular(right, forward) || !IsPerpendicular(down, forward))
        {
            throw new ArgumentException("The camera axes must be unit length and mutually perpendicular.",
                nameof(forward));
        }

        var qx = (double)position.X - eye.X;
        var qy = (double)position.Y - eye.Y;
        var qz = (double)position.Z - eye.Z;
        var x = Dot(qx, qy, qz, right);
        var y = Dot(qx, qy, qz, down);
        var z = Dot(qx, qy, qz, forward);
        if (Math.Abs(z) <= 0)
        {
            throw new InvalidDataException("The vertex lies in the camera plane, where the screen term is undefined.");
        }

        var u = (Origin.X + VectorScale * Dot(vector.X, vector.Y, vector.Z, right) +
                 (double)ScreenScale.X * ProjectionScale.X * x / z) / TexelSize.X;
        var v = (Origin.Y + VectorScale * Dot(vector.X, vector.Y, vector.Z, down) +
                 (double)ScreenScale.Y * ProjectionScale.Y * y / z) / TexelSize.Y;
        return new Vector2(SceneBlendTerm.ToSingle(u), SceneBlendTerm.ToSingle(v));
    }

    /// <summary>Carries a stored vector attribute into its node's world frame, as the generator defines N.</summary>
    /// <param name="stored">The attribute's components 0 to 2, as stored.</param>
    /// <param name="nodeWorld">The node's world transform; only its linear part L is read.</param>
    /// <returns>
    ///     N = |stored| normalize(L^-T stored), rounded once to single precision: the stored vector carried as a normal
    ///     and rescaled to its stored length. It equals L applied to the stored vector for every orthogonal L,
    ///     rotations and reflections alike, and no uniform scale of L changes it. Zero for a zero vector or a singular
    ///     L.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The vector or the linear part has a nonfinite value.</exception>
    /// <exception cref="InvalidDataException">The result is not a finite single.</exception>
    /// <remarks>
    ///     With System.Numerics row vectors (v M for the upper-left 3 x 3 M), the inverse transpose carries the row
    ///     vector to stored C / det M, with C the cofactor matrix of M. The direction is evaluated in double precision
    ///     as sign(det M) stored C: the determinant's sign keeps a reflection from reversing N, which bare cofactors
    ///     would do on a mirrored node, and the normalization removes its magnitude.
    /// </remarks>
    public static Vector3 TransportVector(Vector3 stored, Matrix4x4 nodeWorld)
    {
        SceneMaterialLayerStackValidation.RequireFinite(stored, nameof(stored));
        ReadOnlySpan<float> linear =
        [
            nodeWorld.M11, nodeWorld.M12, nodeWorld.M13, nodeWorld.M21, nodeWorld.M22, nodeWorld.M23,
            nodeWorld.M31, nodeWorld.M32, nodeWorld.M33
        ];
        foreach (var component in linear)
        {
            if (!float.IsFinite(component))
            {
                throw new ArgumentOutOfRangeException(nameof(nodeWorld), "The node's linear part must be finite.");
            }
        }

        var a = (double)linear[0];
        var b = (double)linear[1];
        var c = (double)linear[2];
        var d = (double)linear[3];
        var e = (double)linear[4];
        var f = (double)linear[5];
        var g = (double)linear[6];
        var h = (double)linear[7];
        var i = (double)linear[8];
        var c11 = e * i - f * h;
        var c12 = f * g - d * i;
        var c13 = d * h - e * g;
        var c21 = c * h - b * i;
        var c22 = a * i - c * g;
        var c23 = b * g - a * h;
        var c31 = b * f - c * e;
        var c32 = c * d - a * f;
        var c33 = a * e - b * d;
        var determinant = a * c11 + b * c12 + c * c13;
        var length = Math.Sqrt((double)stored.X * stored.X + (double)stored.Y * stored.Y +
                               (double)stored.Z * stored.Z);
        if (length <= 0 || Math.Abs(determinant) <= 0)
        {
            return Vector3.Zero;
        }

        var sign = determinant < 0 ? -1d : 1d;
        var x = sign * (stored.X * c11 + stored.Y * c21 + stored.Z * c31);
        var y = sign * (stored.X * c12 + stored.Y * c22 + stored.Z * c32);
        var z = sign * (stored.X * c13 + stored.Y * c23 + stored.Z * c33);
        var transported = Math.Sqrt(x * x + y * y + z * z);
        if (transported <= 0)
        {
            return Vector3.Zero;
        }

        var scale = length / transported;
        return new Vector3(SceneBlendTerm.ToSingle(x * scale), SceneBlendTerm.ToSingle(y * scale),
            SceneBlendTerm.ToSingle(z * scale));
    }

    /// <summary>A double-precision dot product with a single-precision axis.</summary>
    /// <param name="x">The first vector's X.</param>
    /// <param name="y">The first vector's Y.</param>
    /// <param name="z">The first vector's Z.</param>
    /// <param name="axis">The axis.</param>
    /// <returns>The dot product.</returns>
    private static double Dot(double x, double y, double z, Vector3 axis)
    {
        return x * axis.X + y * axis.Y + z * axis.Z;
    }

    /// <summary>Whether an axis has unit length within the basis tolerance.</summary>
    /// <param name="axis">The axis.</param>
    /// <returns>True for a unit axis.</returns>
    private static bool IsUnit(Vector3 axis)
    {
        return Math.Abs(Dot(axis.X, axis.Y, axis.Z, axis) - 1) <= BasisTolerance;
    }

    /// <summary>Whether two axes are perpendicular within the basis tolerance.</summary>
    /// <param name="first">The first axis.</param>
    /// <param name="second">The second axis.</param>
    /// <returns>True for perpendicular axes.</returns>
    private static bool IsPerpendicular(Vector3 first, Vector3 second)
    {
        return Math.Abs(Dot(first.X, first.Y, first.Z, second)) <= BasisTolerance;
    }
}
