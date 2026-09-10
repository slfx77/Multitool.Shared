namespace Slfx77.Multitool.Core.Models;

/// <summary>Texture interpolation without an authored mip chain.</summary>
public enum SceneTextureFilter
{
    /// <summary>Preserve the adapter's prior glTF consumer-default filtering policy.</summary>
    Automatic,

    /// <summary>Select the nearest texel.</summary>
    Nearest,

    /// <summary>Interpolate neighboring texels.</summary>
    Linear
}
