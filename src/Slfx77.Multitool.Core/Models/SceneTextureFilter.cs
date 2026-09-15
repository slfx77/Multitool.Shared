namespace Slfx77.Multitool.Core.Models;

/// <summary>Texture interpolation within an image and, for minification, between mip levels.</summary>
public enum SceneTextureFilter
{
    /// <summary>Preserve the adapter's prior glTF consumer-default filtering policy.</summary>
    Automatic,

    /// <summary>Select the nearest texel.</summary>
    Nearest,

    /// <summary>Interpolate neighboring texels.</summary>
    Linear,

    /// <summary>Select the nearest texel in the nearest mip level.</summary>
    NearestMipmapNearest,

    /// <summary>Interpolate neighboring texels in the nearest mip level.</summary>
    LinearMipmapNearest,

    /// <summary>Interpolate the nearest texels from the two neighboring mip levels.</summary>
    NearestMipmapLinear,

    /// <summary>Interpolate neighboring texels within and between two neighboring mip levels.</summary>
    LinearMipmapLinear
}
