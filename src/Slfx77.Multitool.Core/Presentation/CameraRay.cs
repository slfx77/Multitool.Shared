using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>A camera ray with explicit near/far clipping distances measured along its unit direction.</summary>
/// <remarks>
///     This contains camera geometry, not an inspection result, source identity or visibility policy.
///     Perspective origins are at the eye; orthographic origins lie on the plane through the eye.
///     Consumers must restrict hits to the closed interval [MinimumDistance, MaximumDistance].
///     The minimum may be zero for an authored orthographic lens; the maximum may be positive infinity
///     for an authored perspective lens with no far clipping plane.
/// </remarks>
public sealed class CameraRay
{
    /// <summary>Retains the validated ray produced by one camera frame.</summary>
    /// <param name="origin">Finite world-space ray origin.</param>
    /// <param name="direction">Normalized finite direction.</param>
    /// <param name="minimumDistance">Nonnegative near-plane intersection distance.</param>
    /// <param name="maximumDistance">Far-plane intersection distance, or positive infinity for an unclipped far ray.</param>
    internal CameraRay(Vector3 origin, Vector3 direction, double minimumDistance, double maximumDistance)
    {
        Origin = origin;
        Direction = direction;
        MinimumDistance = minimumDistance;
        MaximumDistance = maximumDistance;
    }

    /// <summary>Gets the origin in the camera pose's document coordinates.</summary>
    public Vector3 Origin { get; }

    /// <summary>Gets the normalized world-space ray direction.</summary>
    public Vector3 Direction { get; }

    /// <summary>Gets the nonnegative nearest admitted distance along the ray in document units.</summary>
    public double MinimumDistance { get; }

    /// <summary>Gets the farthest admitted distance in document units, or positive infinity when no far plane exists.</summary>
    [JsonNumberHandling(JsonNumberHandling.AllowNamedFloatingPointLiterals)]
    public double MaximumDistance { get; }
}
