using System;
using System.Diagnostics;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <remarks>
///     This is part of
///     <see href="https://github.com/KhronosGroup/glTF/tree/master/extensions/2.0/Khronos/KHR_lights_punctual" />
///     extension.
/// </remarks>
[DebuggerDisplay("{LightType} {Color} {Intensity} {Range}")]
public sealed partial class PunctualLight
{
    #region constants

    private const double _rangeDefault = double.PositiveInfinity;

    #endregion

    #region lifecycle

    internal PunctualLight()
    {
    }

    internal PunctualLight(PunctualLightType ltype)
    {
#pragma warning disable CA1308 // Normalize strings to uppercase
        _type = ltype.ToString().ToLowerInvariant();
#pragma warning restore CA1308 // Normalize strings to uppercase

        if (ltype == PunctualLightType.Spot) _spot = new PunctualLightSpot();
    }

    /// <summary>
    ///     Sets the cone angles for the <see cref="PunctualLightType.Spot" /> light.
    /// </summary>
    /// <param name="innerConeAngle">
    ///     Gets the Angle, in radians, from centre of spotlight where falloff begins.
    ///     Must be greater than or equal to 0 and less than outerConeAngle.
    /// </param>
    /// <param name="outerConeAngle">
    ///     Gets Angle, in radians, from centre of spotlight where falloff ends.
    ///     Must be greater than innerConeAngle and less than or equal to PI / 2.0.
    /// </param>
    public void SetSpotCone(float innerConeAngle, float outerConeAngle)
    {
        if (_spot == null)
            throw new InvalidOperationException($"Expected {PunctualLightType.Spot} but found {LightType}");

        if (innerConeAngle > outerConeAngle)
            throw new ArgumentException(
                $"{nameof(innerConeAngle)} must be equal or smaller than {nameof(outerConeAngle)}");

        _spot.InnerConeAngle = innerConeAngle;
        _spot.OuterConeAngle = outerConeAngle;
    }

    /// <summary>
    ///     Defines the light color, intensity and range for the current <see cref="PunctualLight" />.
    /// </summary>
    /// <param name="color">RGB value for light's color in linear space.</param>
    /// <param name="intensity">
    ///     Brightness of light in. The units that this is defined in depend on the type of light.
    ///     point and spot lights use luminous intensity in candela (lm/sr) while directional
    ///     lights use illuminance in lux (lm/m2)
    /// </param>
    /// <param name="range">
    ///     Hint defining a distance cutoff at which the light's intensity may be considered
    ///     to have reached zero. Supported only for point and spot lights. Must be > 0.
    ///     When undefined, range is assumed to be infinite.
    /// </param>
    public void SetColor(Vector3 color, float intensity = 1, float range = float.PositiveInfinity)
    {
        Color = color;
        Intensity = intensity;
        Range = range;
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets the Local light direction.
    /// </summary>
    /// <remarks>
    ///     For light types that have a direction (directional and spot lights),
    ///     the light's direction is defined as the 3-vector (0.0, 0.0, -1.0)
    /// </remarks>
    public static Vector3 LocalDirection => -Vector3.UnitZ;

    /// <summary>
    ///     Gets the type of light.
    /// </summary>
    public PunctualLightType LightType => string.IsNullOrEmpty(_type)
        ? PunctualLightType.Directional
        : (PunctualLightType)Enum.Parse(typeof(PunctualLightType), _type, true);

    /// <summary>
    ///     Gets the Angle, in radians, from centre of spotlight where falloff begins.
    ///     Must be greater than or equal to 0 and less than outerConeAngle.
    /// </summary>
    public float InnerConeAngle => _spot?.InnerConeAngle ?? 0;

    /// <summary>
    ///     Gets Angle, in radians, from centre of spotlight where falloff ends.
    ///     Must be greater than innerConeAngle and less than or equal to PI / 2.0.
    /// </summary>
    public float OuterConeAngle => _spot?.OuterConeAngle ?? 0;

    /// <summary>
    ///     Gets or sets the RGB value for light's color in linear space.
    /// </summary>
    public Vector3 Color
    {
        get => _color.AsValue(_colorDefault);
        set => _color = value.AsNullable(_colorDefault, Vector3.Zero, Vector3.One);
    }

    /// <summary>
    ///     Gets or sets the Brightness of light in. The units that this is defined in depend on the type of light.
    ///     point and spot lights use luminous intensity in candela (lm/sr) while directional
    ///     lights use illuminance in lux (lm/m2)
    /// </summary>
    public float Intensity
    {
        get => (float)_intensity.AsValue(_intensityDefault);
        set => _intensity = ((double)value).AsNullable(_intensityDefault, _intensityMinimum, float.MaxValue);
    }

    /// <summary>
    ///     Gets or sets a Hint defining a distance cutoff at which the light's intensity may be considered
    ///     to have reached zero. Supported only for point and spot lights.
    ///     When undefined, range is assumed to be infinite.
    /// </summary>
    public float Range
    {
        get => (float)_range.AsValue(_rangeDefault);
        set
        {
            if (LightType == PunctualLightType.Directional)
            {
                _range = null;
                return;
            }

            if (value <= _rangeExclusiveMinimum) throw new ArgumentOutOfRangeException(nameof(value));

            _range = ((double)value).AsNullable(_rangeDefault, _rangeExclusiveMinimum, float.MaxValue);
        }
    }

    #endregion

    #region Validation

    protected override void OnValidateReferences(ValidationContext validate)
    {
        validate.IsAnyOf("Type", _type, "directional", "point", "spot");

        if (LightType == PunctualLightType.Spot) validate.IsDefined("Spot", _spot);

        base.OnValidateReferences(validate);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        validate.IsDefaultOrWithin(nameof(Intensity), _intensity, _intensityMinimum, float.MaxValue);

        base.OnValidateContent(validate);
    }

    #endregion
}
