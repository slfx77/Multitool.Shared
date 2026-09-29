using System.Collections.Generic;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialTransmission
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialTransmission(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float TransmissionFactor
    {
        get => (float)_transmissionFactor.AsValue(_transmissionFactorDefault);
        set => _transmissionFactor = value.AsNullable((float)_transmissionFactorDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_transmissionFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_transmissionFactor.Value, _transmissionFactorMinimum,
                _transmissionFactorMaximum, nameof(_transmissionFactor));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var transmissionTexture = new _MaterialTexture(() => _transmissionTexture,
            () => SetProperty(this, ref _transmissionTexture, new TextureInfo()));
        var transmissionParam = new _MaterialParameter<float>(_MaterialParameterKey.TransmissionFactor,
            (float)_transmissionFactorDefault, () => TransmissionFactor, v => TransmissionFactor = v);

        yield return new MaterialChannel(material, "Transmission", transmissionTexture, transmissionParam);
    }
}
