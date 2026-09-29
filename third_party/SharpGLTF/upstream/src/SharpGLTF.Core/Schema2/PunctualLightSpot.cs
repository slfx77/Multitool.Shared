using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal partial class PunctualLightSpot
{
    public float InnerConeAngle
    {
        get => (float)_innerConeAngle.AsValue(_innerConeAngleDefault);
        set
        {
            Guard.MustBeLessThan(value, _innerConeAngleExclusiveMaximum, nameof(value));
            _innerConeAngle = value.AsNullable((float)_innerConeAngleDefault, (float)_innerConeAngleMinimum,
                (float)_innerConeAngleExclusiveMaximum);
        }
    }

    public float OuterConeAngle
    {
        get => (float)_outerConeAngle.AsValue(_outerConeAngleDefault);
        set
        {
            Guard.MustBeGreaterThan(value, _outerConeAngleExclusiveMinimum, nameof(value));
            _outerConeAngle = value.AsNullable((float)_outerConeAngleDefault, (float)_outerConeAngleExclusiveMinimum,
                (float)_outerConeAngleMaximum);
        }
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        validate
            .IsDefaultOrWithin(nameof(InnerConeAngle), InnerConeAngle, (float)_innerConeAngleMinimum,
                (float)_innerConeAngleExclusiveMaximum)
            .IsDefaultOrWithin(nameof(OuterConeAngle), OuterConeAngle, (float)_outerConeAngleExclusiveMinimum,
                (float)_outerConeAngleMaximum)
            .IsLess(nameof(InnerConeAngle), InnerConeAngle, OuterConeAngle);

        base.OnValidateContent(validate);
    }
}
