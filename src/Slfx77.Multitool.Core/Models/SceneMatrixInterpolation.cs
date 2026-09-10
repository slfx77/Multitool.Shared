namespace Slfx77.Multitool.Core.Models;

/// <summary>Explicit matrix sampling semantics that ordinary glTF transform channels cannot represent.</summary>
public enum SceneMatrixInterpolation
{
    /// <summary>Holds the preceding key, clamping before the first and after the final key.</summary>
    PreviousKey,
    /// <summary>Uses the first key strictly after the sample time, or the final key when none follows.</summary>
    NextKey,
    /// <summary>Interpolates matrix elements between keys and clamps outside the key interval.</summary>
    LinearClamped,
    /// <summary>Clamps before the first key, interpolates between keys, and extrapolates the final pair afterward.</summary>
    LinearExtrapolatedEnd
}
