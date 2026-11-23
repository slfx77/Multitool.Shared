// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     An analytic terrain for the ground composition walk tests (Y up): flat at height 0 up to x = 2, a 3:1 ramp (about
///     72 degrees) up to height 6 at x = 4, and flat at 6 beyond, the same surface as the fixture's terrain node.
/// </summary>
/// <remarks>
///     It is meant as a ground-only source: asked for a ceiling it reports one just above the eye, and asked to resolve a
///     move it blocks it whole, so a composition that consults it for either is seen, and it counts both.
/// </remarks>
internal sealed class SceneWalkTestTerrain : ICameraCollisionProvider
{
    /// <summary>Gets the number of ceiling queries, which a ground composition must never make.</summary>
    internal int CeilingQueries { get; private set; }

    /// <summary>Gets the number of horizontal queries, which a ground composition must never make.</summary>
    internal int HorizontalQueries { get; private set; }

    /// <summary>Gets that the terrain samples ground.</summary>
    public bool CanSampleGround => true;

    /// <summary>Gets that the terrain would answer a ceiling query (wrongly, for a ground source).</summary>
    public bool CanSampleCeiling => true;

    /// <summary>Gets that the terrain would answer a horizontal query (by blocking it).</summary>
    public bool CanResolveHorizontal => true;

    /// <summary>Returns the terrain height under the eye, at any eye height.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="worldUp">Unused: the fixture is Y up.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The height.</returns>
    public float? SampleGround(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Height(eye.X);
    }

    /// <summary>Reports a ceiling a hundredth above the eye, which a ground composition must never use.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="worldUp">Unused: the fixture is Y up.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>The eye height plus 0.01.</returns>
    public float? SampleCeiling(Vector3 eye, Vector3 worldUp, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CeilingQueries++;
        return eye.Y + .01f;
    }

    /// <summary>Blocks every move, which a ground composition must never ask for.</summary>
    /// <param name="eye">The eye.</param>
    /// <param name="requestedDisplacement">The requested move.</param>
    /// <param name="worldUp">Unused: the fixture is Y up.</param>
    /// <param name="cancellationToken">Cancellation for the query.</param>
    /// <returns>Zero.</returns>
    public Vector3 ResolveHorizontal(Vector3 eye, Vector3 requestedDisplacement, Vector3 worldUp,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HorizontalQueries++;
        return Vector3.Zero;
    }

    /// <summary>The terrain height under a position.</summary>
    /// <param name="x">The position's X.</param>
    /// <returns>0 up to x = 2, 3 (x - 2) to x = 4, then 6.</returns>
    internal static float Height(float x)
    {
        if (x <= 2)
        {
            return 0;
        }

        return x >= 4 ? 6 : 3 * (x - 2);
    }
}
