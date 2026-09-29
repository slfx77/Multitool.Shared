namespace Slfx77.Multitool.Core.Models;

/// <summary>Records a declared sample color space without converting source pixels.</summary>
public enum SceneColorSpace
{
    /// <summary>No color-space interpretation has been established.</summary>
    Unknown = 0,

    /// <summary>The source samples use the sRGB transfer function.</summary>
    Srgb = 1,

    /// <summary>The source samples are linear in their declared domain.</summary>
    Linear = 2
}
