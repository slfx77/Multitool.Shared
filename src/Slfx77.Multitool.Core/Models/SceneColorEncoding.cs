namespace Slfx77.Multitool.Core.Models;

/// <summary>Storage of normalized RGBA colors; no color-space conversion is performed.</summary>
public enum SceneColorEncoding
{
    /// <summary>Eight-bit normalized unsigned components.</summary>
    UnsignedByteNormalized,

    /// <summary>Sixteen-bit normalized unsigned components.</summary>
    UnsignedShortNormalized,

    /// <summary>Full floating-point components.</summary>
    FloatingPoint
}
