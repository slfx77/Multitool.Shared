using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialVolume
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialVolume(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float ThicknessFactor
    {
        get => (float)_thicknessFactor.AsValue(_thicknessFactorDefault);
        set => _thicknessFactor =
            ((double)value).AsNullable(_thicknessFactorDefault, _thicknessFactorMinimum, double.MaxValue);
    }

    public Vector3 AttenuationColor
    {
        get => _attenuationColor.AsValue(_attenuationColorDefault);
        set => _attenuationColor = value.AsNullable(_attenuationColorDefault);
    }

    public float AttenuationDistance
    {
        get => (float)_attenuationDistance.AsValue(float.MaxValue);
        set => _attenuationDistance =
            ((double)value).AsNullable(double.MaxValue, _attenuationDistanceExclusiveMinimum, double.MaxValue);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_attenuationColor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_attenuationColor.Value.X, 0, float.MaxValue, nameof(_attenuationColor));
            Guard.MustBeBetweenOrEqualTo(_attenuationColor.Value.Y, 0, float.MaxValue, nameof(_attenuationColor));
            Guard.MustBeBetweenOrEqualTo(_attenuationColor.Value.Z, 0, float.MaxValue, nameof(_attenuationColor));
        }

        if (_thicknessFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_thicknessFactor.Value, _thicknessFactorMinimum, float.MaxValue,
                nameof(_thicknessFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var thicknessTexture = new _MaterialTexture(() => _thicknessTexture,
            () => SetProperty(this, ref _thicknessTexture, new TextureInfo()));
        var thicknessParam = new _MaterialParameter<float>(_MaterialParameterKey.ThicknessFactor,
            (float)_thicknessFactorDefault, () => ThicknessFactor, v => ThicknessFactor = v);
        yield return new MaterialChannel(material, "VolumeThickness", thicknessTexture, thicknessParam);

        var attColorParam = new _MaterialParameter<Vector3>(_MaterialParameterKey.RGB, _attenuationColorDefault,
            () => AttenuationColor, v => AttenuationColor = v);
        var attDistParam = new _MaterialParameter<float>(_MaterialParameterKey.AttenuationDistance, 0,
            () => AttenuationDistance, v => AttenuationDistance = v);
        yield return new MaterialChannel(material, "VolumeAttenuation", default, attColorParam, attDistParam);
    }
}
