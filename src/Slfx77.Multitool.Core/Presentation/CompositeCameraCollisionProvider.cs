// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Composes a ground-only collision source, such as a terrain, with a full collision provider, such as the shown
///     geometry: the floor is the higher support of the two within the walk body's step, while walls and ceilings are the
///     full provider's alone, so the ground source never blocks a move.
/// </summary>
/// <remarks>
///     <para>
///         <b>Ground.</b> The ground source's height counts at any height: it is a floor without an upper bound, so a
///         walker
///         below it (one that fell behind a steep rise) is lifted onto it, as Redguard's RG.EXE lifts Cyrus onto its
///         terrain. The full provider's support counts only within the body's step window, at most
///         <see cref="SceneWalkBody.MaximumStepHeight" /> above the feet (the eye minus
///         <see cref="SceneWalkBody.EyeHeight" />),
///         which is where a geometry provider's floor probe starts: a surface it reports above the window (its recovery
///         ray's hit overhead, such as a bridge deck the walker passes under) is set aside while the ground source has
///         ground. The window allows only a relative Float32 rounding margin, never a fixed unit length. Where the ground
///         source has no ground, the full provider's answer is returned unchanged.
///     </para>
///     <para>
///         <b>Walls and ceilings.</b> <see cref="SampleCeiling" /> and <see cref="ResolveHorizontal" /> are the full
///         provider's, as are <see cref="CanSampleCeiling" /> and <see cref="CanResolveHorizontal" />; the ground source
///         is never asked for either.
///     </para>
///     <para>
///         Both providers are borrowed, never disposed, and must answer in the same document coordinates. A query asks
///         each of them at most once, on the caller's thread, and keeps no state between queries. Provider failures and
///         cancellation propagate, and a non-finite ground height is refused.
///     </para>
/// </remarks>
public sealed class CompositeCameraCollisionProvider : ICameraCollisionProvider
{
    /// <summary>Composes a ground-only source with a full provider for one walk body.</summary>
    /// <param name="ground">The ground-only source, which must sample ground.</param>
    /// <param name="geometry">
    ///     The full provider: the walls, the ceilings and the support of everything the ground source does not cover.
    /// </param>
    /// <param name="body">The body the full provider walks with; its eye height and step bound that provider's support.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The ground source cannot sample ground, or the two providers are one.</exception>
    public CompositeCameraCollisionProvider(ICameraCollisionProvider ground, ICameraCollisionProvider geometry,
        SceneWalkBody body)
    {
        ArgumentNullException.ThrowIfNull(ground);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(body);
        if (!ground.CanSampleGround)
        {
            throw new ArgumentException("A ground source must sample ground.", nameof(ground));
        }

        if (ReferenceEquals(ground, geometry))
        {
            throw new ArgumentException("The ground source and the full provider must be different providers.",
                nameof(geometry));
        }

        Ground = ground;
        Geometry = geometry;
        Body = body;
    }

    /// <summary>Gets the borrowed ground-only source.</summary>
    public ICameraCollisionProvider Ground { get; }

    /// <summary>Gets the borrowed full provider.</summary>
    public ICameraCollisionProvider Geometry { get; }

    /// <summary>Gets the walk body whose eye height and step bound the full provider's support.</summary>
    public SceneWalkBody Body { get; }

    /// <summary>Gets whether either provider samples ground; a ground source does.</summary>
    public bool CanSampleGround => Ground.CanSampleGround || Geometry.CanSampleGround;

    /// <summary>Gets whether the full provider samples ceilings.</summary>
    public bool CanSampleCeiling => Geometry.CanSampleCeiling;

    /// <summary>Gets whether the full provider constrains horizontal moves.</summary>
    public bool CanResolveHorizontal => Geometry.CanResolveHorizontal;

    /// <summary>Samples the higher support of the two providers within the body's step window (see the type remarks).</summary>
    /// <param name="eye">Finite world-space eye position.</param>
    /// <param name="worldUp">Finite nonzero world-up direction, passed to both providers as given.</param>
    /// <param name="cancellationToken">Cancellation checked before each provider is asked.</param>
    /// <returns>
    ///     The ground source's height, or the full provider's support when it lies within the step window and is higher;
    ///     the full provider's answer unchanged where the ground source has none; null when neither has ground.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The eye or world up is non-finite, or world up is zero.</exception>
    /// <exception cref="InvalidDataException">A provider returned a non-finite height.</exception>
    /// <exception cref="OperationCanceledException">The query was canceled.</exception>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        CameraMath.RequireFinite(eye, nameof(eye));
        var up = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        cancellationToken.ThrowIfCancellationRequested();
        var floor = Ground.CanSampleGround
            ? Finite(Ground.SampleGround(eye, worldUp, cancellationToken), "ground source")
            : null;
        cancellationToken.ThrowIfCancellationRequested();
        var support = Geometry.CanSampleGround
            ? Finite(Geometry.SampleGround(eye, worldUp, cancellationToken), "full provider")
            : null;
        if (floor is not { } ground)
        {
            return support;
        }

        if (support is not { } surface)
        {
            return ground;
        }

        // The step window ends where a geometry floor probe starts: the step above the feet.
        var window = CameraMath.Dot(eye, up) - Body.EyeHeight + Body.MaximumStepHeight;
        var margin = (Math.Abs((double)eye.X) + Math.Abs((double)eye.Y) + Math.Abs((double)eye.Z) + Body.EyeHeight) *
                     1e-6;
        return surface > window + margin ? ground : Math.Max(ground, surface);
    }

    /// <summary>Samples the full provider's ceiling; the ground source has none.</summary>
    /// <param name="eye">Finite world-space eye position before vertical integration.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>The full provider's ceiling height, or null.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Geometry.SampleCeiling(eye, worldUp, cancellationToken);
    }

    /// <summary>Constrains a horizontal move by the full provider alone; the ground source never blocks.</summary>
    /// <param name="eye">Finite world-space eye before movement.</param>
    /// <param name="requestedDisplacement">Requested ground-plane displacement in world units.</param>
    /// <param name="worldUp">Normalized world-up direction.</param>
    /// <param name="cancellationToken">Cancellation for the current motion step.</param>
    /// <returns>The full provider's displacement.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Geometry.ResolveHorizontal(eye, requestedDisplacement, worldUp, cancellationToken);
    }

    /// <summary>Refuses a non-finite height instead of letting a comparison set it aside.</summary>
    /// <param name="height">The provider's answer.</param>
    /// <param name="provider">The provider's role, for the message.</param>
    /// <returns>The height.</returns>
    /// <exception cref="InvalidDataException">The height is non-finite.</exception>
    private static float? Finite(float? height, string provider)
    {
        return height is { } value && !float.IsFinite(value)
            ? throw new InvalidDataException("The " + provider + " returned a non-finite ground height.")
            : height;
    }
}
