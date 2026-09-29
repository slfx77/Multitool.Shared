using System.Collections.Generic;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialIridescence
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialIridescence(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float IridescenceFactor
    {
        get => (float)_iridescenceFactor.AsValue(_iridescenceFactorDefault);
        set => _iridescenceFactor = ((double)value).AsNullable(_iridescenceFactorDefault, _iridescenceFactorMinimum,
            _iridescenceFactorMaximum);
    }

    public float IridescenceIndexOfRefraction
    {
        get => (float)_iridescenceIor.AsValue(_iridescenceIorDefault);
        set => _iridescenceIor =
            ((double)value).AsNullable(_iridescenceIorDefault, _iridescenceIorMinimum, double.MaxValue);
    }

    public float IridescenceThicknessMinimum
    {
        get => (float)_iridescenceThicknessMinimum.AsValue(_iridescenceThicknessMinimumDefault);
        set => _iridescenceThicknessMinimum = ((double)value).AsNullable(_iridescenceThicknessMinimumDefault,
            _iridescenceThicknessMinimumMinimum, double.MaxValue);
    }

    public float IridescenceThicknessMaximum
    {
        get => (float)_iridescenceThicknessMaximum.AsValue(_iridescenceThicknessMaximumDefault);
        set => _iridescenceThicknessMaximum = ((double)value).AsNullable(_iridescenceThicknessMaximumDefault,
            _iridescenceThicknessMaximumMinimum, double.MaxValue);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_iridescenceFactor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_iridescenceFactor.Value, _iridescenceFactorMinimum, _iridescenceFactorMaximum,
                nameof(_iridescenceFactor));
        }

        if (_iridescenceIor.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_iridescenceIor.Value, _iridescenceIorMinimum, double.MaxValue,
                nameof(_iridescenceIor));
        }

        var thickMin = _iridescenceThicknessMinimum ?? _iridescenceThicknessMinimumDefault;
        var thickMax = _iridescenceThicknessMaximum ?? _iridescenceThicknessMaximumDefault;

        Guard.MustBeBetweenOrEqualTo(thickMin, _iridescenceThicknessMinimumMinimum, thickMax,
            nameof(_iridescenceThicknessMinimum));
        Guard.MustBeBetweenOrEqualTo(thickMax, thickMin, double.MaxValue, nameof(_iridescenceThicknessMaximum));
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var iridesTexture = new _MaterialTexture(() => _iridescenceTexture,
            () => SetProperty(this, ref _iridescenceTexture, new TextureInfo()));
        var factor = new _MaterialParameter<float>(_MaterialParameterKey.IridescenceFactor,
            (float)_iridescenceFactorDefault, () => IridescenceFactor, v => IridescenceFactor = v);
        var idxRef = new _MaterialParameter<float>(_MaterialParameterKey.IndexOfRefraction,
            (float)_iridescenceIorDefault, () => IridescenceIndexOfRefraction, v => IridescenceIndexOfRefraction = v);
        yield return new MaterialChannel(material, "Iridescence", iridesTexture, factor, idxRef);

        var thicknessTexture = new _MaterialTexture(() => _iridescenceThicknessTexture,
            () => SetProperty(this, ref _iridescenceThicknessTexture, new TextureInfo()));
        var thkMin = new _MaterialParameter<float>(_MaterialParameterKey.Minimum,
            (float)_iridescenceThicknessMinimumDefault, () => IridescenceThicknessMinimum,
            v => IridescenceThicknessMinimum = v);
        var thkMax = new _MaterialParameter<float>(_MaterialParameterKey.Maximum,
            (float)_iridescenceThicknessMaximumDefault, () => IridescenceThicknessMaximum,
            v => IridescenceThicknessMaximum = v);
        yield return new MaterialChannel(material, "IridescenceThickness", thicknessTexture, thkMin, thkMax);
    }
}
