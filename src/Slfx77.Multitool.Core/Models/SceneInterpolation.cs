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
    Tbc,

    /// <summary>Uses Gamebryo's counter-warped normalized linear interpolation for keyed unit quaternion rotations only.</summary>
    /// <remarks>
    /// Authored signs are preserved; any source sign-chain alignment belongs to the reader, not this sampler.
    /// The counter-warp and component interpolation use Float32 arithmetic, followed by Shared's double-length
    /// normalization and Float32 output. This normalized orientation policy does not reproduce FNV's standalone
    /// FastNormalize matrix amplitude or its additional sequence-normalization rounding, and makes no universal
    /// bit-exact claim for the engine's x87 precision modes. Segment time uses Shared's double intermediate ratio.
    /// </remarks>
    GamebryoCounterWarpedNlerp
}
