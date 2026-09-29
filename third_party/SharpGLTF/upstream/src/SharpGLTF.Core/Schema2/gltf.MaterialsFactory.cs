using System.Collections.Generic;
using System.Numerics;

namespace SharpGLTF.Schema2;

public partial class Material
{
    #region factory

    /// <summary>Ensures that KHR_materials_specular exists without replacing its values or any material channels.</summary>
    /// <remarks>Default factors remain omitted inside the retained extension object. Call after material initialization.</remarks>
    public void EnsureSpecularExtension()
    {
        UseExtension<MaterialSpecular>();
    }

    /// <summary>Ensures that KHR_materials_emissive_strength exists without changing the emissive color or strength.</summary>
    /// <remarks>Call after setting static factors; the existing strength setter removes this extension at its default value.</remarks>
    public void EnsureEmissiveStrengthExtension()
    {
        UseExtension<MaterialEmissiveStrength>();
    }

    internal void ClearExtensions()
    {
        RemoveExtensions<MaterialIOR>();
        RemoveExtensions<MaterialUnlit>();
        RemoveExtensions<MaterialSheen>();
        RemoveExtensions<MaterialClearCoat>();
        RemoveExtensions<MaterialSpecular>();
        RemoveExtensions<MaterialTransmission>();
        RemoveExtensions<MaterialDiffuseTransmission>();
        RemoveExtensions<MaterialVolume>();
        RemoveExtensions<MaterialAnisotropy>();
        RemoveExtensions<MaterialIridescence>();

        RemoveExtensions<MaterialPBRSpecularGlossiness>();
    }

    /// <summary>
    ///     Initializes this <see cref="Material" /> instance with Unlit attributes.
    /// </summary>
    public void InitializeUnlit()
    {
        SetProperty(this, ref _pbrMetallicRoughness, new MaterialPBRMetallicRoughness());

        ClearExtensions();
        UseExtension<MaterialUnlit>();
    }

    /// <summary>
    ///     Initializes this <see cref="Material" /> instance with PBR Metallic Roughness attributes.
    /// </summary>
    /// <param name="extensionNames">
    ///     Extension names.
    ///     Current valid names are: "ClearCoat", "Transmission", "Sheen"
    /// </param>
    public void InitializePBRMetallicRoughness(params string[] extensionNames)
    {
        Guard.NotNull(extensionNames, nameof(extensionNames));

        ClearExtensions();

        SetProperty(this, ref _pbrMetallicRoughness, new MaterialPBRMetallicRoughness());

        foreach (var extn in extensionNames)
        {
            if (extn == "Sheen") UseExtension<MaterialSheen>();
            if (extn == "Volume") UseExtension<MaterialVolume>();
            if (extn == "Specular") UseExtension<MaterialSpecular>();
            if (extn == "ClearCoat") UseExtension<MaterialClearCoat>();
            if (extn == "Anisotropy") UseExtension<MaterialAnisotropy>();
            if (extn == "Iridescence") UseExtension<MaterialIridescence>();
            if (extn == "Transmission") UseExtension<MaterialTransmission>();
            if (extn == "DiffuseTransmission") UseExtension<MaterialDiffuseTransmission>();
        }
    }

    /// <summary>
    ///     Initializes this <see cref="Material" /> instance with PBR Specular Glossiness attributes.
    /// </summary>
    /// <param name="useFallback">true to add a PBRMetallicRoughness fallback material.</param>
    public void InitializePBRSpecularGlossiness(bool useFallback = false)
    {
        ClearExtensions();

        if (useFallback)
        {
            var value = _pbrMetallicRoughness ??= new MaterialPBRMetallicRoughness();
            SetProperty(this, ref _pbrMetallicRoughness, value);
        }
        else
        {
            SetProperty(this, ref _pbrMetallicRoughness, (MaterialPBRMetallicRoughness)null);
        }

        UseExtension<MaterialPBRSpecularGlossiness>();
    }

    #endregion

    #region channels API

    private IEnumerable<MaterialChannel> _GetChannels()
    {
        var channels = _pbrMetallicRoughness?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialPBRSpecularGlossiness>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialClearCoat>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialTransmission>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialDiffuseTransmission>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialSheen>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialSpecular>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialVolume>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialIridescence>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        channels = GetExtension<MaterialAnisotropy>()?.GetChannels(this);
        if (channels != null)
        {
            foreach (var c in channels) yield return c;
        }

        var normalParam = new _MaterialParameter<float>(
            _MaterialParameterKey.NormalScale,
            MaterialNormalTextureInfo.ScaleDefault,
            () => _GetNormalTexture(false)?.Scale ?? MaterialNormalTextureInfo.ScaleDefault,
            value => _GetNormalTexture(true).Scale = value);

        var occlusionParam = new _MaterialParameter<float>(
            _MaterialParameterKey.OcclusionStrength,
            MaterialOcclusionTextureInfo.StrengthDefault,
            () => _GetOcclusionTexture(false)?.Strength ?? MaterialOcclusionTextureInfo.StrengthDefault,
            value => _GetOcclusionTexture(true).Strength = value);

        var emissiveFactorParam = new _MaterialParameter<Vector3>(
            _MaterialParameterKey.RGB,
            _emissiveFactorDefault,
            () => _emissiveFactor.AsValue(_emissiveFactorDefault),
            value => _emissiveFactor = value.AsNullable(_emissiveFactorDefault, Vector3.Zero, Vector3.One));

        yield return new MaterialChannel(this, "Normal", new _MaterialTexture(_GetNormalTexture), normalParam);
        yield return new MaterialChannel(this, "Occlusion", new _MaterialTexture(_GetOcclusionTexture), occlusionParam);
        yield return new MaterialChannel(this, "Emissive", new _MaterialTexture(_GetEmissiveTexture),
            emissiveFactorParam, MaterialEmissiveStrength.GetParameter(this));
    }

    private MaterialNormalTextureInfo _GetNormalTexture(bool create)
    {
        if (create && _normalTexture == null) SetProperty(this, ref _normalTexture, new MaterialNormalTextureInfo());
        return _normalTexture;
    }

    private MaterialOcclusionTextureInfo _GetOcclusionTexture(bool create)
    {
        if (create && _occlusionTexture == null)
            SetProperty(this, ref _occlusionTexture, new MaterialOcclusionTextureInfo());
        return _occlusionTexture;
    }

    private TextureInfo _GetEmissiveTexture(bool create)
    {
        if (create && _emissiveTexture == null) SetProperty(this, ref _emissiveTexture, new TextureInfo());
        return _emissiveTexture;
    }

    #endregion
}
