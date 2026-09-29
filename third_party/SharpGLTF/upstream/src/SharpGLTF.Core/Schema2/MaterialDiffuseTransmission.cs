using System.Collections.Generic;
using System.Numerics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialDiffuseTransmission
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialDiffuseTransmission(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float DiffuseTransmissionFactor
    {
        get => (float)_diffuseTransmissionFactor.AsValue(_diffuseTransmissionFactorDefault);
        set => _diffuseTransmissionFactor = ((double)value).AsNullable(_diffuseTransmissionFactorDefault,
            _diffuseTransmissionFactorMinimum, _diffuseTransmissionFactorMaximum);
    }

    public Vector3 DiffuseTransmissionColorFactor
    {
        get => _diffuseTransmissionColorFactor.AsValue(_diffuseTransmissionColorFactorDefault);
        set => _diffuseTransmissionColorFactor = value.AsNullable(_diffuseTransmissionColorFactorDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_diffuseTransmissionFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_diffuseTransmissionFactor.Value, _diffuseTransmissionFactorMinimum,
                _diffuseTransmissionFactorMaximum, nameof(_diffuseTransmissionFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var factorTexture = new _MaterialTexture(() => _diffuseTransmissionTexture,
            () => SetProperty(this, ref _diffuseTransmissionTexture, new TextureInfo()));
        var factorParameter = new _MaterialParameter<float>(_MaterialParameterKey.DiffuseTransmissionFactor,
            (float)_diffuseTransmissionFactorDefault, () => DiffuseTransmissionFactor,
            v => DiffuseTransmissionFactor = v);
        yield return new MaterialChannel(material, "DiffuseTransmissionFactor", factorTexture, factorParameter);

        var colorTexture = new _MaterialTexture(() => _diffuseTransmissionColorTexture,
            () => SetProperty(this, ref _diffuseTransmissionColorTexture, new TextureInfo()));
        var colorParameter = new _MaterialParameter<Vector3>(_MaterialParameterKey.RGB,
            _diffuseTransmissionColorFactorDefault, () => DiffuseTransmissionColorFactor,
            v => DiffuseTransmissionColorFactor = v);
        yield return new MaterialChannel(material, "DiffuseTransmissionColor", colorTexture, colorParameter);
    }
}
