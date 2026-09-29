using System;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <remarks>
///     Mapped to the Emissive channel as an additional parameter
/// </remarks>
internal sealed partial class MaterialEmissiveStrength
{
    public const float DefaultEmissiveStrength = (float)_emissiveStrengthDefault;
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialEmissiveStrength(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float EmissiveStrength
    {
        get => (float)(_emissiveStrength ?? _emissiveStrengthDefault);
        set => _emissiveStrength =
            ((double)value).AsNullable(_emissiveStrengthDefault, _emissiveStrengthMinimum, double.MaxValue);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_emissiveStrength < _emissiveStrengthMinimum)
            throw new ArgumentOutOfRangeException(nameof(EmissiveStrength));
    }

    public static _MaterialParameter<float> GetParameter(Material material)
    {
        float _getter()
        {
            return material.GetExtension<MaterialEmissiveStrength>()?.EmissiveStrength ?? 1;
        }

        void _setter(float value)
        {
            value = Math.Max((float)_emissiveStrengthMinimum, value);

            if (value == DefaultEmissiveStrength)
            {
                material.RemoveExtensions<MaterialEmissiveStrength>();
            }
            else
            {
                material.UseExtension<MaterialEmissiveStrength>().EmissiveStrength = value;
            }
        }

        return new _MaterialParameter<float>(_MaterialParameterKey.EmissiveStrength, DefaultEmissiveStrength, _getter,
            _setter);
    }
}
