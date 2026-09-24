namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Tracks structural ownership independently of source property names used in diagnostic paths.</summary>
internal enum GlbSourceLocation
{
    /// <summary>An owner outside the supported material texture-info ancestry.</summary>
    Other,
    /// <summary>The complete glTF JSON object.</summary>
    Root,
    /// <summary>The root's material array.</summary>
    Materials,
    /// <summary>One actual array element in the root's material array.</summary>
    Material,
    /// <summary>The extension object belonging directly to a material.</summary>
    MaterialExtensions,
    /// <summary>A material's standard metallic-roughness object.</summary>
    MetallicRoughness,
    /// <summary>A material's supported specular extension object.</summary>
    Specular,
    /// <summary>A material's supported transmission extension object.</summary>
    Transmission,
    /// <summary>One of the supported material texture-info objects.</summary>
    TextureInfo
}
