using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Samples an immutable matrix channel with logarithmic key lookup and no accumulated deformation.</summary>
public sealed class SceneMatrixCurve
{
    private readonly SceneMatrixTrack _track;

    /// <summary>Validates the owned source curve once, before any frame sampling occurs.</summary>
    /// <param name="track">The authored keys and explicit interpolation policy.</param>
    /// <param name="cancellationToken">Cancellation observed during initial validation.</param>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="InvalidDataException">The times, matrices or interpolation are invalid.</exception>
    public SceneMatrixCurve(SceneMatrixTrack track, CancellationToken cancellationToken = default)
        : this(track, false, cancellationToken)
    {
    }

    /// <summary>Validates a source curve with the containing clip's explicit signed-time context.</summary>
    /// <param name="track">Owned source keys; this sampler receives source time and does not apply clocks itself.</param>
    /// <param name="hasClipClock">Whether the containing clip admits signed source times.</param>
    /// <param name="cancellationToken">Cancellation observed during validation.</param>
    internal SceneMatrixCurve(SceneMatrixTrack track, bool hasClipClock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(track);
        SceneAnimationValidation.ValidateMatrixTrack(track, hasClipClock || track.Clock is not null, cancellationToken);
        _track = track;
    }

    /// <summary>Samples the original keys or typed source without modifying them or reusing the preceding frame's matrix.</summary>
    /// <param name="seconds">A finite source time; the declared policy determines padding, clamping or extrapolation.</param>
    /// <returns>The authored or interpolated local matrix, including shear.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The sample time is not finite.</exception>
    /// <exception cref="ArithmeticException">Explicit end extrapolation overflows finite matrix components.</exception>
    public Matrix4x4 Sample(float seconds)
    {
        return Sample(seconds, CancellationToken.None);
    }

    /// <summary>Samples authored matrix keys or the retained native SRT source without accumulating deformation.</summary>
    /// <param name="seconds">Finite source time after any containing clip and track clocks.</param>
    /// <param name="cancellationToken">Cancels before sampling and throughout the typed source pipeline.</param>
    /// <returns>The complete finite local affine matrix.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Time is nonfinite.</exception>
    /// <exception cref="ArithmeticException">The source cannot produce a finite affine matrix.</exception>
    /// <exception cref="OperationCanceledException">Sampling is canceled.</exception>
    public Matrix4x4 Sample(float seconds, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!float.IsFinite(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        if (_track.GrannySrt is { } source)
        {
            return source.Sample(seconds, cancellationToken);
        }

        if (_track.Granny2Srt is { } granny2)
        {
            return granny2.Sample(seconds, cancellationToken);
        }

        var times = _track.Times;
        var matrices = _track.Matrices;
        if (times.Count == 1)
        {
            return matrices[0];
        }

        var next = UpperBound(seconds);
        if (_track.Interpolation == SceneMatrixInterpolation.QuadraticGranny2)
        {
            return SceneGrannyQuadraticMatrixSampler.Sample(_track, seconds, Math.Min(next, times.Count - 1));
        }

        if (_track.Interpolation == SceneMatrixInterpolation.NextKey)
        {
            return matrices[Math.Min(next, times.Count - 1)];
        }

        if (_track.Interpolation == SceneMatrixInterpolation.PreviousKey)
        {
            return matrices[Math.Max(0, next - 1)];
        }

        if (next == 0)
        {
            return matrices[0];
        }

        if (next == times.Count && _track.Interpolation == SceneMatrixInterpolation.LinearClamped)
        {
            return matrices[^1];
        }

        var upper = Math.Min(next, times.Count - 1);
        var lower = upper - 1;
        var interval = (double)times[upper] - times[lower];
        // The native next-knot search clamps to the final slot. An equal final pair therefore
        // selects the earlier matrix with zero interpolation amount, even after that final knot.
        if (interval == 0)
        {
            return matrices[lower];
        }

        var amount = (float)(((double)seconds - times[lower]) / interval);
        var result = Matrix4x4.Lerp(matrices[lower], matrices[upper], amount);
        if (!SceneValidation.IsFiniteAffine(result))
        {
            throw new ArithmeticException("Matrix curve extrapolation is not finite.");
        }

        return result;
    }

    /// <summary>Finds the first source key strictly after the requested time.</summary>
    /// <param name="seconds">The finite sample time.</param>
    /// <returns>A key index, or the key count when no later key exists.</returns>
    private int UpperBound(float seconds)
    {
        var lower = 0;
        var upper = _track.Times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (_track.Times[middle] <= seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
