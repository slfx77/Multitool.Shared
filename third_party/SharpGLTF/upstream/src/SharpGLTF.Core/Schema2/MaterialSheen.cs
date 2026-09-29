using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialSheen
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialSheen(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public Vector3 ColorFactor
    {
        get => _sheenColorFactor.AsValue(_sheenColorFactorDefault);
        set => _sheenColorFactor = value.AsNullable(_sheenColorFactorDefault);
    }

    public float RoughnessFactor
    {
        get => _sheenRoughnessFactor.AsValue(_sheenRoughnessFactorDefault);
        set => _sheenRoughnessFactor = value.AsNullable(_sheenRoughnessFactorDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_sheenColorFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_sheenColorFactor.Value.X, 0, 1, nameof(_sheenColorFactor));
            Guard.MustBeBetweenOrEqualTo(_sheenColorFactor.Value.Y, 0, 1, nameof(_sheenColorFactor));
            Guard.MustBeBetweenOrEqualTo(_sheenColorFactor.Value.Z, 0, 1, nameof(_sheenColorFactor));
        }

        if (_sheenRoughnessFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_sheenRoughnessFactor.Value, _sheenRoughnessFactorMinimum,
                _sheenRoughnessFactorMaximum, nameof(_sheenRoughnessFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var colorTexture = new _MaterialTexture(() => _sheenColorTexture,
            () => SetProperty(this, ref _sheenColorTexture, new TextureInfo()));
        var colorParam = new _MaterialParameter<Vector3>(_MaterialParameterKey.RGB, _sheenColorFactorDefault,
            () => ColorFactor, v => ColorFactor = v);
        yield return new MaterialChannel(material, "SheenColor", colorTexture, colorParam);

        var roughnessTexture = new _MaterialTexture(() => _sheenRoughnessTexture,
            () => SetProperty(this, ref _sheenRoughnessTexture, new TextureInfo()));
        var roughnessParam = new _MaterialParameter<float>(_MaterialParameterKey.RoughnessFactor,
            _sheenRoughnessFactorDefault, () => RoughnessFactor, v => RoughnessFactor = v);
        yield return new MaterialChannel(material, "SheenRoughness", roughnessTexture, roughnessParam);
    }
}
