using System.Collections.Generic;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

internal sealed partial class MaterialAnisotropy
{
#pragma warning disable CA1801 // Review unused parameters
    internal MaterialAnisotropy(Material material)
    {
    }
#pragma warning restore CA1801 // Review unused parameters

    public float AnisotropyStrength
    {
        get => (float)_anisotropyStrength.AsValue(_anisotropyStrengthDefault);
        set => _anisotropyStrength = ((double)value).AsNullable((float)_anisotropyStrengthDefault,
            _anisotropyStrengthMinimum, _anisotropyStrengthMaximum);
    }

    public float AnisotropyRotation
    {
        get => (float)_anisotropyRotation.AsValue(_anisotropyRotationDefault);
        set => _anisotropyRotation = value.AsNullable((float)_anisotropyRotationDefault);
    }

    protected override void OnValidateContent(ValidationContext validate)
    {
        base.OnValidateContent(validate);

        if (_anisotropyStrength.HasValue)
        {
            Guard.MustBeBetweenOrEqualTo(_anisotropyStrength.Value, _anisotropyStrengthMinimum,
                _anisotropyStrengthMaximum, nameof(_anisotropyStrength));
        }
    }

    public IEnumerable<MaterialChannel> GetChannels(Material material)
    {
        var anisoTexture = new _MaterialTexture(() => _anisotropyTexture,
            () => SetProperty(this, ref _anisotropyTexture, new TextureInfo()));
        var strength = new _MaterialParameter<float>(_MaterialParameterKey.AnisotropyStrength,
            (float)_anisotropyStrengthDefault, () => AnisotropyStrength, v => AnisotropyStrength = v);
        var rotation = new _MaterialParameter<float>(_MaterialParameterKey.AnisotropyRotation,
            (float)_anisotropyRotationDefault, () => AnisotropyRotation, v => AnisotropyRotation = v);
        yield return new MaterialChannel(material, "Anisotropy", anisoTexture, strength, rotation);
    }
}
