using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Proves that admitted billboard animation retains the rest pose's linear basis.</summary>
/// <remarks>
///     Translation remains in the ordinary pose evaluator. Facing uses its current pivot;
///     keys are neither rewritten nor baked. Structural validation precedes these checks. The preview workspace and the
///     Blender writer's camera-facing animation qualification share this one test, so both admit exactly the same
///     basis-preserving keys.
/// </remarks>
public static class SceneBillboardAnimationAdmission
{
    /// <summary>Checks every matrix key against the rest basis for supported constant or clamped-linear sampling.</summary>
    /// <param name="track">A structurally validated exact-node matrix channel.</param>
    /// <param name="rest">The node's authored local transform, including its retained scale and orientation.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and for each key.</param>
    /// <returns>True only when the sampler and every nontranslation lane preserve the rest basis exactly.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    /// <remarks>
    ///     Time is linear in key count and auxiliary space is constant. Exact comparison deliberately
    ///     excludes near-equal changing bases. Extrapolated and quadratic policies retain their existing fallback.
    /// </remarks>
    public static bool PreservesBasis(SceneMatrixTrack track, Matrix4x4 rest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        cancellationToken.ThrowIfCancellationRequested();
        if (track.Interpolation is not (SceneMatrixInterpolation.PreviousKey or SceneMatrixInterpolation.NextKey or
            SceneMatrixInterpolation.LinearClamped))
        {
            return false;
        }

        foreach (var matrix in track.Matrices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!SameBasis(matrix, rest))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Checks whether a validated affine post-transform changes only the local position.</summary>
    /// <param name="matrix">The source clip's unchanged post-transform.</param>
    /// <returns>True when its nontranslation lanes are exactly the identity.</returns>
    public static bool IsTranslation(Matrix4x4 matrix)
    {
        return SameBasis(matrix, Matrix4x4.Identity);
    }

    /// <summary>Compares linear and homogeneous lanes without normalizing or discarding a source difference.</summary>
    /// <param name="left">The candidate key or post-transform.</param>
    /// <param name="right">The required rest or identity basis.</param>
    /// <returns>Whether all lanes except the three position components are identical.</returns>
    private static bool SameBasis(Matrix4x4 left, Matrix4x4 right)
    {
        return left.M11 == right.M11 && left.M12 == right.M12 && left.M13 == right.M13 && left.M14 == right.M14 &&
               left.M21 == right.M21 && left.M22 == right.M22 && left.M23 == right.M23 && left.M24 == right.M24 &&
               left.M31 == right.M31 && left.M32 == right.M32 && left.M33 == right.M33 && left.M34 == right.M34 &&
               left.M44 == right.M44;
    }
}
