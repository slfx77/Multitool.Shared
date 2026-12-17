namespace Slfx77.Multitool.Core.Browsing;

/// <summary>The source worker that serves an admitted thumbnail request.</summary>
public enum ThumbnailWorkClass
{
    /// <summary>Image decoding and fitting.</summary>
    Picture,

    /// <summary>Mesh or other scene rendering.</summary>
    Scene,

    /// <summary>Audio and video inspection and artwork.</summary>
    Media
}
