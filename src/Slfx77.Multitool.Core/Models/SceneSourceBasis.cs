using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Retains exact source coordinate directions and their provenance without applying a basis conversion.</summary>
/// <remarks>
///     This is document coordinate metadata, distinct from the per-node animation correction in
///     <see cref="SceneTransformBasis" />. Directions may be non-unit and nonorthogonal. An optional authored
///     right direction preserves a complete basis, including source formats such as Granny; it is never derived.
/// </remarks>
public sealed class SceneSourceBasis
{
    /// <summary>Creates immutable basis metadata while rejecting missing pairs and degenerate direction sets.</summary>
    /// <param name="up">The exact source up direction, or null together with forward when unknown.</param>
    /// <param name="forward">The exact source forward direction, independent of its magnitude.</param>
    /// <param name="handedness">Explicit source handedness; no orientation is inferred from vector signs.</param>
    /// <param name="normalizedByReader">Whether the reader reports that it already performed source-basis normalization.</param>
    /// <param name="provenance">The evidence category supporting the declared coordinate interpretation.</param>
    /// <param name="evidence">Optional exact evidence, retained without trimming or rewriting.</param>
    /// <param name="right">An optional exact authored third direction; requires an independent up/forward pair.</param>
    /// <exception cref="ArgumentException">
    ///     Only one primary direction is present, right lacks the pair, or directions are
    ///     degenerate.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A direction is zero or nonfinite, or an enum value is undefined.</exception>
    public SceneSourceBasis(Vector3? up, Vector3? forward, SceneHandedness handedness = SceneHandedness.Unknown,
        bool normalizedByReader = false, SceneValueProvenance provenance = SceneValueProvenance.Unknown,
        string? evidence = null, Vector3? right = null)
    {
        if (!Enum.IsDefined(handedness))
        {
            throw new ArgumentOutOfRangeException(nameof(handedness));
        }

        if (!Enum.IsDefined(provenance))
        {
            throw new ArgumentOutOfRangeException(nameof(provenance));
        }

        if (up.HasValue != forward.HasValue)
        {
            throw new ArgumentException("Up and forward directions must be supplied together.", nameof(forward));
        }

        if (right.HasValue && !up.HasValue)
        {
            throw new ArgumentException("An authored right direction requires up and forward directions.",
                nameof(right));
        }

        ValidateDirection(up, nameof(up));
        ValidateDirection(forward, nameof(forward));
        ValidateDirection(right, nameof(right));
        if (up is { } actualUp && forward is { } actualForward)
        {
            ValidateIndependence(actualUp, actualForward, right);
        }

        Up = up;
        Forward = forward;
        Handedness = handedness;
        NormalizedByReader = normalizedByReader;
        Provenance = provenance;
        Evidence = evidence;
        Right = right;
    }

    /// <summary>An explicit unknown basis with absent directions and no assumed handedness or normalization.</summary>
    public static SceneSourceBasis Unknown { get; } = new(null, null);

    /// <summary>The exact up vector; null means it has not been established.</summary>
    public Vector3? Up { get; }

    /// <summary>The exact forward vector; null accompanies an unknown up direction.</summary>
    public Vector3? Forward { get; }

    /// <summary>The optional exact authored right vector, never reconstructed from the other directions.</summary>
    public Vector3? Right { get; }

    /// <summary>The stated source orientation, independent of coordinate magnitudes and provenance.</summary>
    public SceneHandedness Handedness { get; }

    /// <summary>Records reader-reported normalization already performed; this type does not transform geometry.</summary>
    public bool NormalizedByReader { get; }

    /// <summary>The evidence category for the declared source coordinate interpretation.</summary>
    public SceneValueProvenance Provenance { get; }

    /// <summary>Optional immutable evidence supplied by the reader without text normalization.</summary>
    public string? Evidence { get; }

    /// <summary>Rejects undefined directions without length calculations that can overflow or underflow float values.</summary>
    private static void ValidateDirection(Vector3? direction, string parameterName)
    {
        if (direction is not { } value)
        {
            return;
        }

        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z) || value == Vector3.Zero)
        {
            throw new ArgumentOutOfRangeException(parameterName,
                "A declared basis direction must be finite and nonzero.");
        }
    }

    /// <summary>Rejects collinear axes and a coplanar third axis using double intermediates without modifying source values.</summary>
    private static void ValidateIndependence(Vector3 up, Vector3 forward, Vector3? right)
    {
        var crossX = (double)up.Y * forward.Z - (double)up.Z * forward.Y;
        var crossY = (double)up.Z * forward.X - (double)up.X * forward.Z;
        var crossZ = (double)up.X * forward.Y - (double)up.Y * forward.X;
        if (crossX == 0 && crossY == 0 && crossZ == 0)
        {
            throw new ArgumentException("Up and forward directions must be independent.", nameof(forward));
        }

        if (right is { } actualRight && crossX * actualRight.X + crossY * actualRight.Y + crossZ * actualRight.Z == 0)
        {
            throw new ArgumentException("The authored right direction must complete a nondegenerate basis.",
                nameof(right));
        }
    }
}
