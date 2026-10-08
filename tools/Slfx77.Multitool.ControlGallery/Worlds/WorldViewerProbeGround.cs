// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.ControlGallery.Worlds;

/// <summary>A flat ground at height zero for the probe's scenes, which admits walking.</summary>
internal sealed class WorldViewerProbeGround : ICameraCollisionProvider
{
    /// <summary>Gets that ground can be sampled.</summary>
    public bool CanSampleGround => true;

    /// <summary>Gets that ceilings are not modeled.</summary>
    public bool CanSampleCeiling => false;

    /// <summary>Gets that walls are not modeled.</summary>
    public bool CanResolveHorizontal => false;

    /// <summary>Returns the flat ground height.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="worldUp">The world up.</param>
    /// <param name="cancellationToken">Unused.</param>
    /// <returns>Zero.</returns>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        return 0;
    }

    /// <summary>Reports no ceiling.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="worldUp">The world up.</param>
    /// <param name="cancellationToken">Unused.</param>
    /// <returns>Null.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        return null;
    }

    /// <summary>Allows every horizontal move.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="requestedDisplacement">The requested move.</param>
    /// <param name="worldUp">The world up.</param>
    /// <param name="cancellationToken">Unused.</param>
    /// <returns>The requested move.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        return requestedDisplacement;
    }
}
