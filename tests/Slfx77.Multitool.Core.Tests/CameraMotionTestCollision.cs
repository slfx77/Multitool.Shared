using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Explicit synthetic collision capabilities and surfaces for portable camera behavior tests.</summary>
internal sealed class CameraMotionTestCollision : ICameraCollisionProvider
{
    /// <summary>The signed floor height; null explicitly represents unknown ground.</summary>
    internal float? Ground { get; set; }

    /// <summary>The signed ceiling height, or null for no overhead geometry.</summary>
    internal float? Ceiling { get; set; }

    /// <summary>The allowed fraction of a requested horizontal move.</summary>
    internal float HorizontalFraction { get; set; } = 1;

    /// <summary>The number of actual external collision queries.</summary>
    internal int Queries { get; private set; }

    /// <summary>Whether this test supplies ground geometry.</summary>
    public bool CanSampleGround { get; set; } = true;

    /// <summary>Whether this test supplies an overhead surface.</summary>
    public bool CanSampleCeiling { get; set; }

    /// <summary>Whether this test constrains horizontal movement.</summary>
    public bool CanResolveHorizontal { get; set; }

    /// <summary>Returns the explicit ground value after observing cancellation.</summary>
    /// <param name="eye">Borrowed eye coordinates, unused by this planar fixture.</param>
    /// <param name="worldUp">Borrowed height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The fixture's ground height.</returns>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Queries++;
        return Ground;
    }

    /// <summary>Returns the explicit ceiling value after observing cancellation.</summary>
    /// <param name="eye">Borrowed eye coordinates.</param>
    /// <param name="worldUp">Borrowed height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The fixture's ceiling height.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Queries++;
        return Ceiling;
    }

    /// <summary>Scales displacement so tests can exercise blocked, partial and invalid enlarged responses.</summary>
    /// <param name="eye">Borrowed eye coordinates.</param>
    /// <param name="requestedDisplacement">Original horizontal move.</param>
    /// <param name="worldUp">Borrowed height axis.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The deliberately configured response.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Queries++;
        return requestedDisplacement * HorizontalFraction;
    }
}
