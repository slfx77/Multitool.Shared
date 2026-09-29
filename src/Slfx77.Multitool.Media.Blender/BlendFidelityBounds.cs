// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The Blender writer's error budgets per domain, as factories for the shared bounds record.</summary>
/// <remarks>
///     Every Approximated row must carry an established observed error within its bound; the shared row
///     constructor rejects an approximation without one. Position bounds scale with the output scale.
/// </remarks>
internal static class BlendFidelityBounds
{
    /// <summary>The accepted display-referred color error per channel, one eight-bit step.</summary>
    public const double ColorMaximum = 1d / 255;

    /// <summary>The accepted position error in meters before the output scale is applied.</summary>
    public const double PositionMaximumMeters = 0.0005;

    /// <summary>The accepted rotation or normal-direction error in degrees.</summary>
    public const double AngleMaximumDegrees = 0.1;

    /// <summary>The accepted alpha-test edge error, half an eight-bit step.</summary>
    public const double AlphaMaximum = 0.5 / 255;

    /// <summary>The accepted deviation of a vertex's weight sum from one.</summary>
    public const double WeightMaximum = 1d / 255;

    /// <summary>The accepted morph rounding in float32 units in the last place.</summary>
    public const double MorphMaximumUlp = 0.5;

    /// <summary>
    ///     The accepted skinned vertex displacement of a skin lane lowering, as a fraction of the model's rest extent:
    ///     2^-11, about 0.94 px (exactly 0.9375 px) of a 1,920 px frame the model fills. Unlike
    ///     <see cref="PositionMaximumMeters" /> it is relative, so a larger model is allowed a proportionally larger
    ///     displacement and a smaller one a smaller displacement.
    /// </summary>
    public const double SkinDisplacementExtentRatio = 1d / 2048;

    /// <summary>
    ///     The largest angle between any two orientations, the bound of a card that does not reproduce its source
    ///     facing: no facing hypothesis is needed to state it.
    /// </summary>
    public const double BillboardOrientationMaximumDegrees = 180;

    /// <summary>Creates the color bound with an observed per-channel error in the normalized [0, 1] domain.</summary>
    /// <param name="observedError">The established maximum error, or null while unknown.</param>
    /// <returns>A bound of one eight-bit step.</returns>
    public static ModelFidelityBounds Color(double? observedError = null)
    {
        return new ModelFidelityBounds("color", "normalized", ColorMaximum, observedError);
    }

    /// <summary>Creates the position bound for one output scale with an observed error in output meters.</summary>
    /// <param name="outputScale">The finite positive conversion scale.</param>
    /// <param name="observedError">The established maximum error in output meters, or null while unknown.</param>
    /// <returns>A bound of half a millimeter at the output scale.</returns>
    public static ModelFidelityBounds Position(double outputScale, double? observedError = null)
    {
        return new ModelFidelityBounds("position", "m", PositionMaximumMeters * outputScale, observedError);
    }

    /// <summary>Creates the skinned vertex displacement bound of a skin lane lowering, relative to the model's rest extent.</summary>
    /// <param name="modelRestExtentMeters">The model's rest-pose bounding-box diagonal in output meters (0 when unknown).</param>
    /// <param name="observedError">The established largest displacement in output meters, or null while unknown.</param>
    /// <returns>A bound of <see cref="SkinDisplacementExtentRatio" /> times the extent.</returns>
    public static ModelFidelityBounds SkinDisplacement(double modelRestExtentMeters, double? observedError = null)
    {
        return new ModelFidelityBounds("skinned vertex displacement", "m",
            SkinDisplacementExtentRatio * modelRestExtentMeters,
            observedError);
    }

    /// <summary>Creates the rotation and normal-direction bound in degrees.</summary>
    /// <param name="observedError">The established maximum angular error, or null while unknown.</param>
    /// <returns>A bound of a tenth of a degree.</returns>
    public static ModelFidelityBounds Angle(double? observedError = null)
    {
        return new ModelFidelityBounds("angle", "deg", AngleMaximumDegrees, observedError);
    }

    /// <summary>Creates the alpha-test edge bound in the normalized [0, 1] domain.</summary>
    /// <param name="observedError">The established maximum alpha error, or null while unknown.</param>
    /// <returns>A bound of half an eight-bit step.</returns>
    public static ModelFidelityBounds Alpha(double? observedError = null)
    {
        return new ModelFidelityBounds("alpha", "normalized", AlphaMaximum, observedError);
    }

    /// <summary>Creates the skin weight-sum bound.</summary>
    /// <param name="observedError">The established maximum deviation of any vertex's weight sum from one, or null.</param>
    /// <returns>A bound of one eight-bit step of weight.</returns>
    public static ModelFidelityBounds Weight(double? observedError = null)
    {
        return new ModelFidelityBounds("weight", "1", WeightMaximum, observedError);
    }

    /// <summary>
    ///     Creates the bound of a Degraded billboard: a card that keeps its rest or approximated orientation instead of
    ///     the source facing can be up to 180 degrees from a camera-facing card.
    /// </summary>
    /// <returns>
    ///     A bound of 180 degrees whose established error is the same hypothesis-free worst case, never an estimate of
    ///     what one particular camera would show.
    /// </returns>
    public static ModelFidelityBounds BillboardOrientation()
    {
        return new ModelFidelityBounds("card orientation versus a camera-facing card", "degrees",
            BillboardOrientationMaximumDegrees,
            BillboardOrientationMaximumDegrees);
    }

    /// <summary>Creates the morph rounding bound in float32 units in the last place.</summary>
    /// <param name="observedError">The established maximum rounding in ulp, or null while unknown.</param>
    /// <returns>A bound of half an ulp.</returns>
    public static ModelFidelityBounds Morph(double? observedError = null)
    {
        return new ModelFidelityBounds("morph", "ulp", MorphMaximumUlp, observedError);
    }
}
