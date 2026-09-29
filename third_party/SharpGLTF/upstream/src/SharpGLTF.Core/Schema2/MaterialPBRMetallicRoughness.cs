using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Collections;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialPBRMetallicRoughness : IChildOf<Material>
{
    #region hierarchy

    Material IChildOf<Material>.LogicalParent => _Parent;

    void IChildOf<Material>.SetLogicalParent(Material parent)
    {
        _Parent = parent;
    }

    private Material _Parent;

    #endregion

    #region properties

    public Vector4 Color
    {
        get => _baseColorFactor.AsValue(_baseColorFactorDefault);
        set => _baseColorFactor = value.AsNullable(_baseColorFactorDefault);
    }

    public float MetallicFactor
    {
        get => (float)_metallicFactor.AsValue(_metallicFactorDefault);
        set => _metallicFactor =
            ((double)value).AsNullable(_metallicFactorDefault, _metallicFactorMinimum, _metallicFactorMaximum);
    }

    public float RoughnessFactor
    {
        get => (float)_roughnessFactor.AsValue(_roughnessFactorDefault);
        set => _roughnessFactor =
            ((double)value).AsNullable(_roughnessFactorDefault, _roughnessFactorMinimum, _roughnessFactorMaximum);
    }

    #endregion

    #region API

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_baseColorFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_baseColorFactor.Value.X, 0, 1, nameof(_baseColorFactor));
            Guard.MustBeBetweenOrEqualTo(_baseColorFactor.Value.Y, 0, 1, nameof(_baseColorFactor));
            Guard.MustBeBetweenOrEqualTo(_baseColorFactor.Value.Z, 0, 1, nameof(_baseColorFactor));
            Guard.MustBeBetweenOrEqualTo(_baseColorFactor.Value.W, 0, 1, nameof(_baseColorFactor));
        }

        if (_metallicFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_metallicFactor.Value, _metallicFactorMinimum, _metallicFactorMaximum,
                nameof(_metallicFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var baseTexture = new _MaterialTexture(() => _baseColorTexture,
            () => SetProperty(this, ref _baseColorTexture, new TextureInfo()));
        var colorParam = new _MaterialParameter<Vector4>(_MaterialParameterKey.RGBA, _baseColorFactorDefault,
            () => Color, v => Color = v);
        yield return new MaterialChannel(material, "BaseColor", baseTexture, colorParam);

        var metallicRoighnessTexture = new _MaterialTexture(() => _metallicRoughnessTexture,
            () => SetProperty(this, ref _metallicRoughnessTexture, new TextureInfo()));
        var metallicParam = new _MaterialParameter<float>(_MaterialParameterKey.MetallicFactor,
            (float)_metallicFactorDefault, () => MetallicFactor, v => MetallicFactor = v);
        var roughnessParam = new _MaterialParameter<float>(_MaterialParameterKey.RoughnessFactor,
            (float)_roughnessFactorDefault, () => RoughnessFactor, v => RoughnessFactor = v);
        yield return new MaterialChannel(material, "MetallicRoughness", metallicRoighnessTexture, metallicParam,
            roughnessParam);
    }

    #endregion
}
