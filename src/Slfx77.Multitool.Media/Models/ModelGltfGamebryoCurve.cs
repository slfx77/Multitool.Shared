// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Exposes original, possibly nonuniform Gamebryo key intervals to the shared quaternion certificate.</summary>
internal sealed class ModelGltfGamebryoCurve : IModelGltfQuaternionCurve
{
    private readonly SceneTransformTrack _track;

    /// <summary>Retains the immutable source without constructing sampled or sign-aligned replacement keys.</summary>
    /// <param name="track">
    ///     A clock-free multi-key Gamebryo rotation. Its times may be signed only when a clock applies,
    ///     which document validation enforces; the clock stage then retimes the emitted keys.
    /// </param>
    /// <exception cref="NotSupportedException">The track requires clock lowering or has no valid multi-key domain.</exception>
    internal ModelGltfGamebryoCurve(SceneTransformTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        if (track.Clock is not null || track.State != SceneAnimationChannelState.Keyed ||
            track.Property != SceneTransformProperty.Rotation ||
            track.Interpolation != SceneInterpolation.GamebryoCounterWarpedNlerp ||
            track.Times.Count < 2 || (long)track.Times.Count * 4 != track.Values.Count ||
            !float.IsFinite(track.Times[0]) ||
            !float.IsFinite(track.Times[^1]) || track.Times[^1] <= track.Times[0])
        {
            throw new NotSupportedException(
                "Gamebryo GLB conversion requires a valid clock-free keyed rotation domain.");
        }

        _track = track;
    }

    /// <summary>The number of original adjacent-key intervals.</summary>
    public int SpanCount => _track.Times.Count - 1;

    /// <summary>The exact first authored key time.</summary>
    public float StartSeconds => _track.Times[0];

    /// <summary>The exact last authored key time.</summary>
    public float StopSeconds => _track.Times[^1];

    /// <summary>The separately certified Float32 source-evaluation vector radius.</summary>
    public double SourceRoundingRadius => SceneGamebryoSegments.SourceRoundingRadius;

    /// <summary>The separately certified final source-normalization angular error.</summary>
    public double NormalizedRoundingErrorRadians => SceneGamebryoSegments.NormalizedRoundingErrorRadians;

    /// <summary>Encloses analytic controls without mixing source sample rounding into the continuous derivative.</summary>
    /// <param name="span">The zero-based original segment.</param>
    /// <param name="controls">Sixteen control-major quaternion intervals.</param>
    /// <param name="cancellationToken">Cancels extraction before publication.</param>
    public void ReadControls(int span, Span<Bound> controls, CancellationToken cancellationToken)
    {
        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        SceneGamebryoSegments.GetCubicBezierSpan(_track, span, centers, errors, cancellationToken);
        for (var index = 0; index < 16; index++)
        {
            controls[index] = Bound.Around(centers[index], errors[index]);
        }
    }

    /// <summary>Returns an exact authored Float32 boundary, retaining variable segment lengths.</summary>
    /// <param name="index">The source key ordinal, including both endpoints.</param>
    /// <returns>A singleton interval containing the original time.</returns>
    public Bound Boundary(int index)
    {
        return Bound.Exact(_track.Times[index]);
    }
}
