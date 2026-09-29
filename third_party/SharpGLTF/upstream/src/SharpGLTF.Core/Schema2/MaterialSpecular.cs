using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialSpecular
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialSpecular(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public Vector3 SpecularColor
    {
        get => _specularColorFactor.AsValue(_specularColorFactorDefault);
        set => _specularColorFactor = value.AsNullable(_specularColorFactorDefault);
    }

    public float SpecularFactor
    {
        get => (float)_specularFactor.AsValue(_specularFactorDefault);
        set => _specularFactor =
            ((double)value).AsNullable(_specularFactorDefault, _specularFactorMinimum, _specularFactorMaximum);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_specularColorFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_specularColorFactor.Value.X, 0, float.MaxValue, nameof(_specularColorFactor));
            Guard.MustBeBetweenOrEqualTo(_specularColorFactor.Value.Y, 0, float.MaxValue, nameof(_specularColorFactor));
            Guard.MustBeBetweenOrEqualTo(_specularColorFactor.Value.Z, 0, float.MaxValue, nameof(_specularColorFactor));
        }

        if (_specularFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_specularFactor.Value, _specularFactorMinimum, _specularFactorMaximum,
                nameof(_specularFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var colorTexture = new _MaterialTexture(() => _specularColorTexture,
            () => SetProperty(this, ref _specularColorTexture, new TextureInfo()));
        var colorParam = new _MaterialParameter<Vector3>(_MaterialParameterKey.RGB, _specularColorFactorDefault,
            () => SpecularColor, v => SpecularColor = v);
        yield return new MaterialChannel(material, "SpecularColor", colorTexture, colorParam);

        var factorTexture = new _MaterialTexture(() => _specularTexture,
            () => SetProperty(this, ref _specularTexture, new TextureInfo()));
        var factorParam = new _MaterialParameter<float>(_MaterialParameterKey.SpecularFactor,
            (float)_specularFactorDefault, () => SpecularFactor, v => SpecularFactor = v);
        yield return new MaterialChannel(material, "SpecularFactor", factorTexture, factorParam);
    }
}
