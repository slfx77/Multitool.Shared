using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains one texture occurrence's scale, counterclockwise rotation and final offset in UV space.</summary>
/// <param name="Offset">Translation applied after scaling and rotation.</param>
/// <param name="Scale">Independent U/V scales; zero and negative values are valid.</param>
/// <param name="Rotation">Counterclockwise rotation in radians about the UV origin, before translation.</param>
/// <remarks>
///     Texture transforms are independent of sampler wrapping, geometry, skinning and authored tangents.
///     A null transform on a binding means identity; the original texture-coordinate arrays remain unchanged.
/// </remarks>
public readonly record struct SceneTextureTransform(Vector2 Offset, Vector2 Scale, float Rotation = 0)
{
    /// <summary>Gets an optional replacement for the binding's original coordinate-set index.</summary>
    public int? TextureCoordinateOverride { get; init; }

    /// <summary>Gets the explicit identity transform without a coordinate-set override.</summary>
    public static SceneTextureTransform Identity => new(Vector2.Zero, Vector2.One);

    /// <summary>Creates the affine matrix for row-vector UV evaluation without clamping or wrapping coordinates.</summary>
    /// <returns>A matrix applying scale, rotation and offset in that order.</returns>
    /// <exception cref="InvalidDataException">A parameter is nonfinite or a coordinate-set override is negative.</exception>
    /// <remarks>Prepare this matrix once per material binding rather than repeating trigonometry for each vertex.</remarks>
    public Matrix3x2 ToMatrix()
    {
        if (!float.IsFinite(Offset.X) || !float.IsFinite(Offset.Y) ||
            !float.IsFinite(Scale.X) || !float.IsFinite(Scale.Y) || !float.IsFinite(Rotation) ||
            TextureCoordinateOverride is < 0)
        {
            throw new InvalidDataException(
                "Texture transforms require finite parameters and a nonnegative coordinate-set override.");
        }

        var (sin, cos) = Math.SinCos(Rotation);
        return new Matrix3x2((float)(Scale.X * cos), (float)(Scale.X * sin),
            (float)(-Scale.Y * sin), (float)(Scale.Y * cos), Offset.X, Offset.Y);
    }
}
