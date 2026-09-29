using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Borrowed collision queries in the caller's current document and coordinate system.</summary>
/// <remarks>
///     Implementations must reject obsolete source or pose work and observe cancellation during
///     expensive queries. Heights are signed dot products with the supplied normalized world-up axis.
///     A missing ceiling or wall implementation is explicitly independent from ground support.
/// </remarks>
public interface ICameraCollisionProvider
{
    /// <summary>Whether actual ground geometry can be sampled; required to offer walk and jump.</summary>
    bool CanSampleGround { get; }

    /// <summary>Whether overhead surfaces can constrain jumping and rising steps.</summary>
    bool CanSampleCeiling { get; }

    /// <summary>Whether horizontal displacement can be constrained by walls or obstacles.</summary>
    bool CanResolveHorizontal { get; }

    /// <summary>Samples the supported floor under the current eye column.</summary>
    /// <param name="eye">Finite world-space eye position.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>The finite signed floor height, or null for unknown or absent ground.</returns>
    float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken);

    /// <summary>Samples the nearest supported ceiling above the current eye column.</summary>
    /// <param name="eye">Finite world-space eye position before vertical integration.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>The finite signed ceiling height, or null for no known overhead surface.</returns>
    float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken);

    /// <summary>Constrains a horizontal move, including a supported wall slide.</summary>
    /// <param name="eye">Finite world-space eye before movement.</param>
    /// <param name="requestedDisplacement">Requested ground-plane displacement in world units.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>A finite ground-plane displacement no longer than the requested move.</returns>
    Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken);
}
