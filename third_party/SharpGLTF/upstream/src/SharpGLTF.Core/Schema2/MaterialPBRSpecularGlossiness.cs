using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

/// <summary>
///     <see cref="MaterialPBRSpecularGlossiness" /> has been deprecated by khronos in favour of
///     <see cref="MaterialPBRMetallicRoughness" /> + <see cref="MaterialSpecular" />
/// </summary>
internal sealed partial class MaterialPBRSpecularGlossiness
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialPBRSpecularGlossiness(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public Vector4 DiffuseFactor
    {
        get => _diffuseFactor.AsValue(_diffuseFactorDefault);
        set => _diffuseFactor = _diffuseFactor = value.AsNullable(_diffuseFactorDefault);
    }

    public Vector3 SpecularFactor
    {
        get => _specularFactor.AsValue(_specularFactorDefault);
        set => _specularFactor = value.AsNullable(_specularFactorDefault);
    }

    public float GlossinessFactor
    {
        get => (float)_glossinessFactor.AsValue(_glossinessFactorDefault);
        set => _glossinessFactor = ((double)value).AsNullable(_glossinessFactorDefault, _glossinessFactorMinimum,
            _glossinessFactorMaximum);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_specularFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_specularFactor.Value.X, 0, 1, nameof(_specularFactor));
            Guard.MustBeBetweenOrEqualTo(_specularFactor.Value.Y, 0, 1, nameof(_specularFactor));
            Guard.MustBeBetweenOrEqualTo(_specularFactor.Value.Z, 0, 1, nameof(_specularFactor));
        }

        if (_glossinessFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_glossinessFactor.Value, _glossinessFactorMinimum, _glossinessFactorMaximum,
                nameof(_glossinessFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var diffuseTexture = new _MaterialTexture(() => _diffuseTexture,
            () => SetProperty(this, ref _diffuseTexture, new TextureInfo()));
        var diffuseParam = new _MaterialParameter<Vector4>(_MaterialParameterKey.RGBA, _diffuseFactorDefault,
            () => DiffuseFactor, v => DiffuseFactor = v);
        yield return new MaterialChannel(material, "Diffuse", diffuseTexture, diffuseParam);

        var glossinessTexture = new _MaterialTexture(() => _specularGlossinessTexture,
            () => SetProperty(this, ref _specularGlossinessTexture, new TextureInfo()));
        var specularParam = new _MaterialParameter<Vector3>(_MaterialParameterKey.SpecularFactor,
            _specularFactorDefault, () => SpecularFactor, v => SpecularFactor = v);
        var glossinessParam = new _MaterialParameter<float>(_MaterialParameterKey.GlossinessFactor,
            (float)_glossinessFactorDefault, () => GlossinessFactor, v => GlossinessFactor = v);
        yield return new MaterialChannel(material, "SpecularGlossiness", glossinessTexture, specularParam,
            glossinessParam);
    }
}
