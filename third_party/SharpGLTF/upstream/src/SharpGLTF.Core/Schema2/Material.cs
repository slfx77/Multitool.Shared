using System;
using System.Collections.Generic;
using System.Diagnostics;
using SharpGLTF.Validation;

namespace SharpGLTF.Schema2;

[DebuggerDisplay("Material[{LogicalIndex}] {Name}")]
public sealed partial class Material
{
    #region lifecycle

    internal Material()
    {
    }

    #endregion

    #region API

    /// <summary>
    ///     Finds an instance of <see cref="MaterialChannel" />
    /// </summary>
    /// <param name="channelKey">
    ///     The channel key. Currently, these values are used:
    ///     - "Normal"
    ///     - "Occlusion"
    ///     - "Emissive"
    ///     - When material is <see cref="MaterialPBRMetallicRoughness" />:
    ///     - "BaseColor"
    ///     - "MetallicRoughness"
    ///     - When material is <see cref="MaterialPBRSpecularGlossiness" />:
    ///     - "Diffuse"
    ///     - "SpecularGlossiness"
    /// </param>
    /// <returns>A <see cref="MaterialChannel" /> structure. or null if it does not exist</returns>
    [DebuggerStepThrough]
    public MaterialChannel? FindChannel(string channelKey)
    {
        foreach (var ch in Channels)
        {
            if (ch.Key.Equals(channelKey, StringComparison.OrdinalIgnoreCase)) return ch;
        }

        return null;
    }

    #endregion

    #region validation

    protected override void OnValidateContent(ValidationContext result)
    {
        base.OnValidateContent(result);

        if (GetExtension<MaterialPBRSpecularGlossiness>() != null || GetExtension<MaterialUnlit>() != null)
        {
            result.MustBeNull("ClearCoat", GetExtension<MaterialClearCoat>());
            result.MustBeNull("Transmission", GetExtension<MaterialTransmission>());
            result.MustBeNull("Sheen", GetExtension<MaterialSheen>());
        }
    }

    #endregion

    #region properties

    /// <summary>
    ///     Gets or sets the <see cref="AlphaMode" />.
    /// </summary>
    public AlphaMode Alpha
    {
        get => _alphaMode.AsValue(_alphaModeDefault);
        set => _alphaMode = value.AsNullable(_alphaModeDefault);
    }

    /// <summary>
    ///     Gets or sets the <see cref="AlphaCutoff" /> value.<br />
    ///     It needs to be used in combination with <see cref="Alpha" /> = <see cref="AlphaMode.MASK" />.
    /// </summary>
    public float AlphaCutoff
    {
        get => (float)_alphaCutoff.AsValue(_alphaCutoffDefault);
        set => _alphaCutoff = ((double)value).AsNullable(_alphaCutoffDefault, _alphaCutoffMinimum, double.MaxValue);
    }

    /// <summary>
    ///     Gets or sets a value indicating whether this <see cref="Material" /> will render as Double Sided.<br />
    ///     Default value: False
    /// </summary>
    public bool DoubleSided
    {
        get => _doubleSided.AsValue(_doubleSidedDefault);
        set => _doubleSided = value.AsNullable(_doubleSidedDefault);
    }

    /// <summary>
    ///     Gets a value indicating whether this <see cref="Material" /> instance has Unlit extension.
    /// </summary>
    public bool Unlit => GetExtension<MaterialUnlit>() != null;

    /// <summary>
    ///     Gets a collection of <see cref="MaterialChannel" /> elements available in this <see cref="Material" /> instance.
    /// </summary>
    public IEnumerable<MaterialChannel> Channels => _GetChannels();

    /// <summary>
    ///     Gets or sets the index of refraction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The index of refraction (IOR) is a measured physical number usually in the range between 1 and 2
    ///         that determines how much the path of light is bent, or refracted, when entering a material.
    ///         It also influences the ratio between reflected and transmitted light, calculated from the Fresnel equations.
    ///     </para>
    ///     <para>
    ///         This property backs KHR_Materials_IOR extension.
    ///     </para>
    /// </remarks>
    public float IndexOfRefraction
    {
        get => GetExtension<MaterialIOR>()?.IndexOfRefraction ?? MaterialIOR.DefaultIndexOfRefraction;
        set
        {
            if (GetExtension<MaterialUnlit>() != null) return;
            if (GetExtension<MaterialPBRSpecularGlossiness>() != null) return;

            // setting the IOR to its default value
            // essentially makes the extension unneccesary.
            if (value == MaterialIOR.DefaultIndexOfRefraction)
            {
                RemoveExtensions<MaterialIOR>();
                return;
            }

            UseExtension<MaterialIOR>().IndexOfRefraction = value;
        }
    }

    /// <summary>
    ///     Gets or sets the Dispersion.
    /// </summary>
    /// <remarks>
    ///     This property backs KHR_Materials_Dispersion extension.
    /// </remarks>
    public float Dispersion
    {
        get => GetExtension<MaterialDispersion>()?.Dispersion ?? MaterialDispersion.DefaultDispersion;
        set
        {
            if (GetExtension<MaterialUnlit>() != null) return;
            if (GetExtension<MaterialPBRSpecularGlossiness>() != null) return;

            // setting the Dispersion to its default value
            // essentially makes the extension unneccesary.
            if (value == MaterialDispersion.DefaultDispersion)
            {
                RemoveExtensions<MaterialDispersion>();
                return;
            }

            UseExtension<MaterialDispersion>().Dispersion = value;
        }
    }

    #endregion
}
