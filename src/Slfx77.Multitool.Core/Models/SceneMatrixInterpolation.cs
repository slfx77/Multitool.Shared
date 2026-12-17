namespace Slfx77.Multitool.Core.Models;

/// <summary>Explicit matrix sampling semantics that ordinary glTF transform channels cannot represent.</summary>
public enum SceneMatrixInterpolation
{
    /// <summary>Holds the preceding key, clamping before the first and after the final key.</summary>
    PreviousKey,

    /// <summary>
    ///     Uses the first key strictly after the sample time, or the final key when none follows;
    ///     finite nondecreasing knots may include negative times and repeated keys.
    /// </summary>
    NextKey,

    /// <summary>Interpolates matrix elements between keys and clamps outside the key interval.</summary>
    LinearClamped,

    /// <summary>
    ///     Clamps before the first key, interpolates between keys, and extrapolates the final pair afterward.
    ///     Native finite nondecreasing knots may lie outside playback; an equal final pair holds its earlier matrix.
    /// </summary>
    LinearExtrapolatedEnd,

    /// <summary>
    ///     Uses Granny 2's degree-two controls and strict next-knot search without cycling control indices.
    ///     Nondecreasing source knots and the track's curve duration determine final-segment extrapolation.
    /// </summary>
    QuadraticGranny2,

    /// <summary>Evaluates retained Granny 1.2b default-animation SRT channels and their native affine composition.</summary>
    Granny1Srt,

    /// <summary>Evaluates retained Granny 2 channels, single-control accumulation and flag-dependent world arithmetic.</summary>
    Granny2Srt
}
