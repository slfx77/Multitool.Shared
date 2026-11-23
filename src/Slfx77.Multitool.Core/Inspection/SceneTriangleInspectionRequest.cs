using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Immutable query arguments borrowing one complete pose and an explicit camera ray.</summary>
/// <remarks>
///     The caller serializes queries with sampling and retirement. A local pose version is not
///     a source lease, a paired sample revision or proof of an acknowledged native frame. Do not retain
///     this request beyond the borrowed pose lifetime. Geometric alpha/occlusion policy is fixed by the provider.
/// </remarks>
public sealed class SceneTriangleInspectionRequest
{
    /// <summary>Captures exact domain and pose expectations without reading position buffers.</summary>
    /// <param name="domain">Exact provider/source/placement domain expected by the query.</param>
    /// <param name="pose">Borrowed position workspace; publication is checked when querying.</param>
    /// <param name="expectedPoseVersion">Positive local version expected throughout the synchronous read.</param>
    /// <param name="ray">Immutable ray from an actual portable CameraFrame, including clipping distances.</param>
    /// <param name="faces">Explicit ordered world-winding face policy.</param>
    /// <param name="presentation">Optional borrowed camera presentation, with its exact publication captured for this query.</param>
    /// <param name="preferExternalHits">Whether placements enclosing the ray origin rank after all other exact triangle hits.</param>
    /// <exception cref="ArgumentNullException">The domain, pose or ray is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The version or face policy is invalid.</exception>
    public SceneTriangleInspectionRequest(InspectionDomain domain, ScenePoseWorkspace pose,
        long expectedPoseVersion, CameraRay ray, InspectionTriangleFaces faces,
        ScenePresentationWorkspace? presentation = null, bool preferExternalHits = false)
    {
        ArgumentNullException.ThrowIfNull(domain);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(ray);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(expectedPoseVersion);
        if (faces is < InspectionTriangleFaces.Both or > InspectionTriangleFaces.Back)
        {
            throw new ArgumentOutOfRangeException(nameof(faces));
        }

        Domain = domain;
        Pose = pose;
        ExpectedPoseVersion = expectedPoseVersion;
        Ray = ray;
        Faces = faces;
        Presentation = presentation;
        ExpectedPresentationVersion = presentation?.Version ?? 0;
        PreferExternalHits = preferExternalHits;
    }

    /// <summary>Gets the exact stable query domain.</summary>
    public InspectionDomain Domain { get; }

    /// <summary>Gets the caller-borrowed pose; this reference acquires no lifetime protection.</summary>
    public ScenePoseWorkspace Pose { get; }

    /// <summary>Gets the local pose version required before and after the read.</summary>
    public long ExpectedPoseVersion { get; }

    /// <summary>Gets the retained ray and closed clipping interval.</summary>
    public CameraRay Ray { get; }

    /// <summary>Gets the explicit geometric world-winding policy.</summary>
    public InspectionTriangleFaces Faces { get; }

    /// <summary>The optional borrowed camera presentation used for both displayed geometry and this query.</summary>
    public ScenePresentationWorkspace? Presentation { get; }

    /// <summary>The exact presentation revision, including camera-only changes, captured when the request was created.</summary>
    public long ExpectedPresentationVersion { get; }

    /// <summary>Whether oriented placed bounds enclosing the ray origin demote an otherwise exact triangle hit.</summary>
    public bool PreferExternalHits { get; }
}
