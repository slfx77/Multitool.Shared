using System.Collections.Generic;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialClearCoat
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialClearCoat(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float ClearCoatFactor
    {
        get => (float)_clearcoatFactor.AsValue(_clearcoatFactorDefault);
        set => _clearcoatFactor = value.AsNullable((float)_clearcoatFactorDefault);
    }

    public float RoughnessFactor
    {
        get => (float)_clearcoatRoughnessFactor.AsValue(_clearcoatRoughnessFactorDefault);
        set => _clearcoatRoughnessFactor = value.AsNullable((float)_clearcoatRoughnessFactorDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_clearcoatFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_clearcoatFactor.Value, _clearcoatFactorMinimum, _clearcoatFactorMaximum,
                nameof(_clearcoatFactor));
        }

        if (_clearcoatRoughnessFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_clearcoatRoughnessFactor.Value, _clearcoatRoughnessFactorMinimum,
                _clearcoatRoughnessFactorMaximum, nameof(_clearcoatRoughnessFactor));
        }
    }

    private TextureInfo _GetClearCoatTexture(bool create)
    {
        if (create && _clearcoatTexture == null) SetProperty(this, ref _clearcoatTexture, new TextureInfo());
        return _clearcoatTexture;
    }

    private TextureInfo _GetClearCoatRoughnessTexture(bool create)
    {
        if (create && _clearcoatRoughnessTexture == null)
            SetProperty(this, ref _clearcoatRoughnessTexture, new TextureInfo());
        return _clearcoatRoughnessTexture;
    }

    private MaterialNormalTextureInfo _GetClearCoatNormalTexture(bool create)
    {
        if (create && _clearcoatNormalTexture == null)
            SetProperty(this, ref _clearcoatNormalTexture, new MaterialNormalTextureInfo());
        return _clearcoatNormalTexture;
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var clearCoatTexture = new _MaterialTexture(() => _clearcoatTexture,
            () => SetProperty(this, ref _clearcoatTexture, new TextureInfo()));
        var clearCoatParam = new _MaterialParameter<float>(_MaterialParameterKey.ClearCoatFactor,
            (float)_clearcoatFactorDefault, () => ClearCoatFactor, v => ClearCoatFactor = v);
        yield return new MaterialChannel(material, "ClearCoat", clearCoatTexture, clearCoatParam);

        var roughnessTexture = new _MaterialTexture(() => _clearcoatRoughnessTexture,
            () => SetProperty(this, ref _clearcoatRoughnessTexture, new TextureInfo()));
        var roughnessParam = new _MaterialParameter<float>(_MaterialParameterKey.RoughnessFactor,
            (float)_clearcoatRoughnessFactorDefault, () => RoughnessFactor, v => RoughnessFactor = v);
        yield return new MaterialChannel(material, "ClearCoatRoughness", roughnessTexture, roughnessParam);

        var normScaleParam = new _MaterialParameter<float>(_MaterialParameterKey.NormalScale,
            MaterialNormalTextureInfo.ScaleDefault,
            () => _GetClearCoatNormalTexture(false)?.Scale ?? MaterialNormalTextureInfo.ScaleDefault,
            v => _GetClearCoatNormalTexture(true).Scale = v);
        yield return new MaterialChannel(material, "ClearCoatNormal", new _MaterialTexture(_GetClearCoatNormalTexture),
            normScaleParam);
    }
}
