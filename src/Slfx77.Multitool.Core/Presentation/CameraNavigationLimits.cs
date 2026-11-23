namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Caller-selected inclusive orbit-distance and orthographic-height bounds in document units.</summary>
/// <remarks>There are no default game units, clipping changes, angular constraints or movement gains.</remarks>
public sealed class CameraNavigationLimits
{
    /// <summary>Validates both positive finite intervals before they can admit a navigation state.</summary>
    /// <param name="minimumDistance">Smallest permitted eye-to-pivot distance.</param>
    /// <param name="maximumDistance">Largest permitted eye-to-pivot distance, at least the minimum.</param>
    /// <param name="minimumOrthographicHeight">Smallest full orthographic viewport height.</param>
    /// <param name="maximumOrthographicHeight">Largest full orthographic viewport height.</param>
    /// <exception cref="ArgumentOutOfRangeException">An interval is non-finite, nonpositive or reversed.</exception>
    public CameraNavigationLimits(double minimumDistance, double maximumDistance,
        float minimumOrthographicHeight, float maximumOrthographicHeight)
    {
        if (!double.IsFinite(minimumDistance) || minimumDistance <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumDistance));
        }

        if (!double.IsFinite(maximumDistance) || maximumDistance < minimumDistance)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        }

        if (!float.IsFinite(minimumOrthographicHeight) || minimumOrthographicHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumOrthographicHeight));
        }

        if (!float.IsFinite(maximumOrthographicHeight) || maximumOrthographicHeight < minimumOrthographicHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumOrthographicHeight));
        }

        MinimumDistance = minimumDistance;
        MaximumDistance = maximumDistance;
        MinimumOrthographicHeight = minimumOrthographicHeight;
        MaximumOrthographicHeight = maximumOrthographicHeight;
    }

    /// <summary>Gets the inclusive minimum eye-to-pivot distance in document units.</summary>
    public double MinimumDistance { get; }

    /// <summary>Gets the inclusive maximum eye-to-pivot distance in document units.</summary>
    public double MaximumDistance { get; }

    /// <summary>Gets the inclusive minimum full orthographic height in document units.</summary>
    public float MinimumOrthographicHeight { get; }

    /// <summary>Gets the inclusive maximum full orthographic height in document units.</summary>
    public float MaximumOrthographicHeight { get; }
}
