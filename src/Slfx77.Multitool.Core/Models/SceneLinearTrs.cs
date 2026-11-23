// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Stored local components whose rotation slot is the source's stored linear matrix, kept exactly as stored.</summary>
/// <remarks>
///     Models a source that stores translation, a 3x3 rotation slot and scale separately and animates by replacing whole
///     slots, such as a Gamebryo NiAVObject (NiPoint3, NiMatrix3 and a uniform float scale). The slot may be any finite
///     3x3, including a non-orthonormal, reflected, sheared or singular one; it is never decomposed, normalized or
///     orthonormalized. Rest composes scale, then the slot, then translation for row vectors, element by element. A
///     quaternion or Euler rotation channel replaces the whole slot with its rotation matrix; translation and scale
///     channels replace their own components; every undriven component keeps its stored value. Properties are get-only,
///     so no with-expression can produce an unchecked value; the default value is invalid and is rejected by
///     <see cref="SceneNode" />.
/// </remarks>
public readonly record struct SceneLinearTrs
{
    /// <summary>The single refusal shared by construction, consuming nodes and writer measurement.</summary>
    private const string InvalidComponents =
        "Linear-slot components require a finite translation and scale and a finite rotation slot whose translation " +
        "row is zero and whose fourth column is (0, 0, 0, 1).";

    /// <summary>Retains finite stored components without decomposition, normalization or rounding.</summary>
    /// <param name="translation">The stored local translation, the translation channel's base.</param>
    /// <param name="rotationSlot">
    ///     The stored rotation slot in row-vector form (v' = v * slot): any finite upper 3x3, a zero translation row and
    ///     the fourth column (0, 0, 0, 1). For a column-vector source matrix R this is R transposed.
    /// </param>
    /// <param name="scale">
    ///     The stored scale, the scale channel's base, including zero and negative components; a uniform source scale
    ///     repeats on every axis.
    /// </param>
    /// <exception cref="ArgumentException">
    ///     A component is not finite, or the slot is not a pure linear matrix. Translation, the slot and scale are checked
    ///     in that order, and the exception names the first failing parameter. The composite is not checked here.
    /// </exception>
    public SceneLinearTrs(Vector3 translation, Matrix4x4 rotationSlot, Vector3 scale)
    {
        if (!SceneValidation.IsFinite(translation))
        {
            throw new ArgumentException(InvalidComponents, nameof(translation));
        }

        if (!IsPureLinear(rotationSlot))
        {
            throw new ArgumentException(InvalidComponents, nameof(rotationSlot));
        }

        if (!SceneValidation.IsFinite(scale))
        {
            throw new ArgumentException(InvalidComponents, nameof(scale));
        }

        Translation = translation;
        RotationSlot = rotationSlot;
        Scale = scale;
    }

    /// <summary>The stored local translation.</summary>
    public Vector3 Translation { get; }

    /// <summary>The stored rotation slot exactly as authored; it need not be a rotation.</summary>
    public Matrix4x4 RotationSlot { get; }

    /// <summary>The stored local scale.</summary>
    public Vector3 Scale { get; }

    /// <summary>Composes the stored components into the exact rest matrix.</summary>
    /// <returns>
    ///     Upper element (r, c) is the Float32 product Scale[r] * RotationSlot[r, c]; the translation row is copied,
    ///     signed zero included; the fourth column is (0, 0, 0, 1). A product that overflows Float32 yields an infinite
    ///     element, which scene validation rejects ("Node transforms must be finite affine matrices.").
    /// </returns>
    /// <remarks>This never validates or throws; <see cref="SceneNode" /> validates the components first.</remarks>
    public Matrix4x4 ToMatrix()
    {
        return Compose(Translation, RotationSlot, Scale);
    }

    /// <summary>Composes sampled translation and scale with the unchanged stored slot, for clips that leave rotation undriven.</summary>
    /// <param name="translation">The sampled translation, or <see cref="Translation" /> when undriven.</param>
    /// <param name="scale">The sampled scale, or <see cref="Scale" /> when undriven.</param>
    /// <returns>The row-vector local matrix under the element rule of <see cref="ToMatrix" />.</returns>
    /// <remarks>This never validates or throws.</remarks>
    public Matrix4x4 ComposeWith(Vector3 translation, Vector3 scale)
    {
        return Compose(translation, RotationSlot, scale);
    }

    /// <summary>The element rule shared by rest, slot-retaining clips and partially weighted slots.</summary>
    /// <param name="translation">The translation row, copied bit for bit.</param>
    /// <param name="slot">The linear slot; only its upper 3x3 is read.</param>
    /// <param name="scale">The scale applied to each slot row.</param>
    /// <returns>
    ///     A row-vector local matrix whose upper element (r, c) is the single Float32 product scale[r] * slot[r, c], whose
    ///     translation row is the copied translation and whose fourth column is (0, 0, 0, 1).
    /// </returns>
    /// <remarks>
    ///     Each upper element is one multiplication, the exact product rounded once; no Matrix4x4 product is formed, so
    ///     signed zeros survive. The slot's own fourth column and translation row are never read. An overflowing product
    ///     gives an infinite element.
    /// </remarks>
    internal static Matrix4x4 Compose(Vector3 translation, Matrix4x4 slot, Vector3 scale)
    {
        return new Matrix4x4(
            scale.X * slot.M11, scale.X * slot.M12, scale.X * slot.M13, 0,
            scale.Y * slot.M21, scale.Y * slot.M22, scale.Y * slot.M23, 0,
            scale.Z * slot.M31, scale.Z * slot.M32, scale.Z * slot.M33, 0,
            translation.X, translation.Y, translation.Z, 1);
    }

    /// <summary>Validates even a default value before a consuming node retains it.</summary>
    /// <param name="value">The stored components, including a default value.</param>
    /// <param name="argumentName">The consuming caller's parameter name for invalid components.</param>
    /// <exception cref="ArgumentException">
    ///     "Linear-slot components require a finite translation and scale and a finite rotation slot whose translation row
    ///     is zero and whose fourth column is (0, 0, 0, 1)."
    /// </exception>
    internal static void Validate(in SceneLinearTrs value, string argumentName)
    {
        if (!SceneValidation.IsFinite(value.Translation) || !IsPureLinear(value.RotationSlot) ||
            !SceneValidation.IsFinite(value.Scale))
        {
            throw new ArgumentException(InvalidComponents, argumentName);
        }
    }

    /// <summary>Accepts any finite upper 3x3 whose translation row is zero and whose fourth column is (0, 0, 0, 1).</summary>
    /// <param name="slot">The candidate rotation slot.</param>
    /// <returns>Whether the slot is a pure linear matrix; a negative zero counts as zero.</returns>
    private static bool IsPureLinear(Matrix4x4 slot)
    {
#pragma warning disable S1244 // Zero is the exact structural translation-row value, not an approximate measurement.
        return SceneValidation.IsFiniteAffine(slot) && slot.M41 == 0 && slot.M42 == 0 && slot.M43 == 0;
#pragma warning restore S1244
    }
}
