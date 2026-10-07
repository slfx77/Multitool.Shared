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
    Clearcoat,

    /// <summary>One of the supported material texture-info objects.</summary>
    TextureInfo,

    /// <summary>The root node array.</summary>
    Nodes,

    /// <summary>One node in the root node array.</summary>
    Node,

    /// <summary>The root animation array.</summary>
    Animations,

    /// <summary>One authored animation.</summary>
    Animation,

    /// <summary>One animation's channel array.</summary>
    Channels,

    /// <summary>One animation channel.</summary>
    Channel,

    /// <summary>The target of one animation channel.</summary>
    AnimationTarget
}
