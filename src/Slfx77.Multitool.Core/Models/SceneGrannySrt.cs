// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains a Granny position, unnormalized quaternion and complete scale/shear without decomposition.</summary>
/// <remarks>The scale/shear matrix uses the scene's row-vector convention. Arithmetic policy belongs to its consumer.</remarks>
public readonly record struct SceneGrannySrt
{
    /// <summary>Retains finite authored or sampled components, including quaternion amplitude and signed shear.</summary>
    /// <param name="translation">The original position.</param>
    /// <param name="rotation">The original quaternion, including zero and nonunit values.</param>
    /// <param name="scaleShear">A finite row-vector three-by-three matrix with an identity affine border.</param>
    /// <exception cref="ArgumentException">A component is nonfinite or the scale/shear border is not identity.</exception>
    public SceneGrannySrt(Vector3 translation, Quaternion rotation, Matrix4x4 scaleShear)
    {
        if (!SceneValidation.IsFinite(translation))
        {
            throw new ArgumentException("Position components must be finite.", nameof(translation));
        }

        if (!IsFinite(rotation))
        {
            throw new ArgumentException("Quaternion components must be finite.", nameof(rotation));
        }

        Translation = translation;
        Rotation = rotation;
        ScaleShear = scaleShear;
        Validate(this, nameof(scaleShear));
    }

    /// <summary>The original finite position.</summary>
    public Vector3 Translation { get; }

    /// <summary>The original finite quaternion; neither length nor sign is changed.</summary>
    public Quaternion Rotation { get; }

    /// <summary>The complete finite row-vector scale/shear, including singular or reflected frames.</summary>
    public Matrix4x4 ScaleShear { get; }

    /// <summary>An explicitly valid identity frame; the default struct is not a valid affine frame.</summary>
    public static SceneGrannySrt Identity => new(Vector3.Zero, Quaternion.Identity, Matrix4x4.Identity);

    /// <summary>Checks even default-constructed values before source arithmetic begins.</summary>
    /// <param name="value">The source or mapping frame.</param>
    /// <param name="argumentName">The caller's frame parameter for a domain failure.</param>
    /// <exception cref="ArgumentException">The frame is nonfinite or does not contain a pure scale/shear matrix.</exception>
    internal static void Validate(in SceneGrannySrt value, string argumentName)
    {
        var matrix = value.ScaleShear;
#pragma warning disable S1244 // Zero and one are exact structural affine-border values, not approximate measurements.
        if (!SceneValidation.IsFinite(value.Translation) || !IsFinite(value.Rotation) ||
            !SceneValidation.IsFiniteAffine(matrix) || matrix.M41 != 0 || matrix.M42 != 0 || matrix.M43 != 0 ||
            matrix.M14 != 0 || matrix.M24 != 0 || matrix.M34 != 0 || matrix.M44 != 1)
        {
            throw new ArgumentException("A Granny SRT requires finite components and a pure affine scale/shear matrix.",
                argumentName);
        }
#pragma warning restore S1244
    }

    /// <summary>Checks all four raw quaternion lanes without normalizing or rejecting a zero norm.</summary>
    /// <param name="value">The raw source quaternion.</param>
    /// <returns>Whether every lane is finite.</returns>
    internal static bool IsFinite(Quaternion value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) &&
               float.IsFinite(value.Z) && float.IsFinite(value.W);
    }
}
