namespace Slfx77.Multitool.Core.Models;

/// <summary>Portable morph and transform interpolation policies.</summary>
public enum SceneInterpolation
{
    /// <summary>Interpolate neighboring weights linearly.</summary>
    Linear,

    /// <summary>Retain the previous key's weights until the next key.</summary>
    Step,

    /// <summary>Uses authored incoming and outgoing Hermite tangents at every key.</summary>
    CubicSpline,

    /// <summary>Uses an explicit open-uniform clamped B-spline payload, retaining floating-point or quantized controls.</summary>
    BSpline,

    /// <summary>Uses incoming/value/outgoing triples with tangents measured over the normalized adjacent segment, not per second.</summary>
    Hermite,

    /// <summary>Uses named per-key tension, continuity and bias with explicit boundary tangents for component interpolation.</summary>
    Tbc
}
