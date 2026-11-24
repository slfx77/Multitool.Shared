// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Keeps original source-time evidence separate from independently owned output-time matrix chords.</summary>
internal sealed class ModelGltfAnimatedAffineInput
{
    private readonly double _clockError;
    private readonly double _clockTimeErrorUlp;

    /// <summary>Retains immutable source evidence and privately prepared numeric output without relabeling the source.</summary>
    /// <param name="source">Qualified original Granny 1 local conversion.</param>
    /// <param name="times">Immutable prepared output-time keys.</param>
    /// <param name="values">Immutable row-major matrix components matching those keys.</param>
    /// <param name="segments">Qualified prior source and clock bounds for each adjacent key pair.</param>
    /// <param name="clockError">Additional certified matrix-component retiming error.</param>
    /// <param name="clockTimeErrorUlp">Certified output-key time displacement in Float32 ULP.</param>
    /// <param name="timeTier">Optional independently admitted visual-time evidence.</param>
    /// <exception cref="ArgumentException">The conversion is sampled and has no source evidence.</exception>
    internal ModelGltfAnimatedAffineInput(SceneGranny1SrtComponentConversionResult source,
        IReadOnlyList<float> times, IReadOnlyList<float> values,
        IReadOnlyList<ModelGltfAnimatedAffineInputSegment> segments,
        double clockError = 0, double clockTimeErrorUlp = 0, SceneClockTimeTier? timeTier = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.IsCertified)
        {
            throw new ArgumentException("A qualified input needs a certified Granny 1 conversion.", nameof(source));
        }

        Origin = ModelGltfAnimatedAffineOrigin.Granny1Certified;
        GrannySource = source;
        Times = times;
        Values = values;
        Segments = segments;
        _clockError = clockError;
        _clockTimeErrorUlp = clockTimeErrorUlp;
        ClockTimeTier = timeTier;
        Magnitude = source.Magnitude;
    }

    /// <summary>Retains an actual singleton matrix and exact constant output keys without inventing a Granny source.</summary>
    /// <param name="source">The original validated one-key matrix channel.</param>
    /// <param name="duration">Finite nonnegative output window; the sole source value holds throughout it.</param>
    /// <param name="token">Cancels before bounded key publication.</param>
    internal ModelGltfAnimatedAffineInput(SceneMatrixTrack source, float duration, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Origin = ModelGltfAnimatedAffineOrigin.SingletonMatrix;
        OrdinaryMatrix = source;
        float[] times = duration > 0 ? [0, duration] : [0];
        var values = new float[16 * times.Length];
        var magnitude = 1d;
        for (var lane = 0; lane < 16; lane++)
        {
            var value = source.Matrices[0][lane / 4, lane % 4];
            magnitude = Math.Max(magnitude, Math.Abs((double)value));
            for (var key = 0; key < times.Length; key++)
            {
                values[key * 16 + lane] = value;
            }
        }

        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        Segments = duration > 0
            ? Array.AsReadOnly(new[]
            {
                new ModelGltfAnimatedAffineInputSegment(0, SceneInterpolation.Step,
                    0, 0, 0, magnitude, false)
            })
            : Array.Empty<ModelGltfAnimatedAffineInputSegment>();
        Magnitude = magnitude;
    }

    /// <summary>Owns sampled native matrix chords without claiming any source interpolation or local conversion bound.</summary>
    /// <param name="source">The immutable original raw Granny 2 track; its controls, flags and clocks are retained.</param>
    /// <param name="times">Strictly increasing finite nonnegative output seconds; copied before publication.</param>
    /// <param name="values">Sixteen finite row-major candidate components per output key; copied without normalization.</param>
    /// <param name="token">Cancels validation, copying and each segment allocation.</param>
    /// <exception cref="ArgumentException">The source is not raw Granny 2 or a numeric shape/value is invalid.</exception>
    /// <exception cref="NotSupportedException">Input allocation would exceed existing key or working-memory limits.</exception>
    internal ModelGltfAnimatedAffineInput(SceneMatrixTrack source, IReadOnlyList<float> times,
        IReadOnlyList<float> values, CancellationToken token)
        : this(ModelGltfAnimatedAffineOrigin.Granny2Candidate, source, times, values, null, null, token)
    {
    }

    /// <summary>Shares Core's completed, immutable native sample buffers for this original clip and track.</summary>
    internal ModelGltfAnimatedAffineInput(SceneGranny2AnimationSamples samples, CancellationToken token)
        : this(ModelGltfAnimatedAffineOrigin.Granny2Candidate, samples.Track, samples.Times, samples.Values, samples,
            null, token)
    {
    }

    /// <summary>
    ///     Owns Granny 1 local matrices that a sampled lowering placed, at their source times or retimed to output
    ///     times, without claiming a source bound; the conversion's measured deviation stays with it.
    /// </summary>
    /// <param name="source">The original Granny 1 matrix track whose expression the conversion lowered.</param>
    /// <param name="sampled">The uncertified conversion of that expression.</param>
    /// <param name="times">Strictly increasing finite nonnegative output seconds.</param>
    /// <param name="values">Sixteen finite row-major components per output key.</param>
    /// <param name="token">Cancels validation and copying.</param>
    /// <exception cref="ArgumentException">The track, conversion or numeric shape does not match.</exception>
    /// <exception cref="NotSupportedException">Input allocation would exceed existing key or working-memory limits.</exception>
    internal ModelGltfAnimatedAffineInput(SceneMatrixTrack source, SceneGranny1SrtComponentConversionResult sampled,
        IReadOnlyList<float> times, IReadOnlyList<float> values, CancellationToken token)
        : this(ModelGltfAnimatedAffineOrigin.Granny1Sampled, source, times, values, null, sampled, token)
    {
    }

    private ModelGltfAnimatedAffineInput(ModelGltfAnimatedAffineOrigin origin, SceneMatrixTrack source,
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneGranny2AnimationSamples? samples,
        SceneGranny1SrtComponentConversionResult? granny1, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        if (origin == ModelGltfAnimatedAffineOrigin.Granny2Candidate && source.Granny2Srt is null)
        {
            throw new ArgumentException("A candidate requires its original raw Granny 2 track.", nameof(source));
        }

        if (origin == ModelGltfAnimatedAffineOrigin.Granny1Sampled &&
            (granny1 is null || granny1.IsCertified || source.GrannySrt is null ||
             !ReferenceEquals(granny1.Source, source.GrannySrt)))
        {
            throw new ArgumentException("A sampled input requires the uncertified conversion of its own Granny 1 track.",
                nameof(source));
        }

        if (times.Count is < 1 or > ModelGltfAnimatedAffineConversion.MaximumKeys ||
            checked(4096L + times.Count * (sizeof(float) * 34L + 256)) >
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
        {
            throw new NotSupportedException(
                "Native affine candidate keys exceed the existing bounded allocation domain.");
        }

        if (values.Count != checked(16 * times.Count))
        {
            throw new ArgumentException("A candidate requires sixteen components per output key.", nameof(values));
        }

        var ownedTimes = samples is null ? new float[times.Count] : null;
        var ownedValues = samples is null ? new float[values.Count] : null;
        var magnitude = 1d;
        var previousTime = -1f;
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var seconds = times[key];
            if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0 ||
                seconds <= previousTime)
            {
                throw new ArgumentException("Candidate times must be finite, nonnegative and strictly increasing.",
                    nameof(times));
            }

            previousTime = seconds;
            if (ownedTimes is not null) ownedTimes[key] = seconds;
            for (var lane = 0; lane < 16; lane++)
            {
                var value = values[key * 16 + lane];
                if (!float.IsFinite(value))
                {
                    throw new ArgumentException("Candidate components must be finite.", nameof(values));
                }

                if (ownedValues is not null) ownedValues[key * 16 + lane] = value;
                magnitude = Math.Max(magnitude, Math.Abs((double)value));
            }
        }

        var segments = new ModelGltfAnimatedAffineInputSegment[times.Count - 1];
        for (var index = 0; index < segments.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            segments[index] = new ModelGltfAnimatedAffineInputSegment(-1, SceneInterpolation.Linear,
                0, 0, 0, magnitude, false, false);
        }

        token.ThrowIfCancellationRequested();
        Origin = origin;
        CandidateSource = source;
        NativeSamples = samples;
        Granny1Samples = granny1;
        Times = samples?.Times ?? Array.AsReadOnly(ownedTimes!);
        Values = samples?.Values ?? Array.AsReadOnly(ownedValues!);
        Segments = Array.AsReadOnly(segments);
        Magnitude = magnitude;
    }

    /// <summary>The explicit source/evidence kind; absence of a Granny 1 source never implies an exact singleton.</summary>
    internal ModelGltfAnimatedAffineOrigin Origin { get; }

    /// <summary>Whether source-local conversion and clock bounds exist before helper factorization.</summary>
    internal bool HasSourceEvidence =>
        Origin is ModelGltfAnimatedAffineOrigin.Granny1Certified or ModelGltfAnimatedAffineOrigin.SingletonMatrix;

    /// <summary>Whether the input is a candidate, raw Granny 2 or sampled Granny 1, with no source bound.</summary>
    internal bool IsCandidate =>
        Origin is ModelGltfAnimatedAffineOrigin.Granny2Candidate or ModelGltfAnimatedAffineOrigin.Granny1Sampled;

    /// <summary>The exact original local converter result and complete raw source owner.</summary>
    internal SceneGranny1SrtComponentConversionResult Source => GrannySource ??
                                                                throw new InvalidOperationException(
                                                                    "This affine input has no qualified Granny 1 local source conversion.");

    /// <summary>The qualified Granny 1 result, absent for an ordinary singleton or raw sampled candidate.</summary>
    internal SceneGranny1SrtComponentConversionResult? GrannySource { get; }

    /// <summary>The uncertified Granny 1 conversion that placed a sampled input's keys, or null.</summary>
    internal SceneGranny1SrtComponentConversionResult? Granny1Samples { get; }

    /// <summary>The original ordinary matrix, present only for an authored singleton input.</summary>
    internal SceneMatrixTrack? OrdinaryMatrix { get; }

    /// <summary>The unchanged original track, raw Granny 2 or sampled Granny 1, present only for candidates.</summary>
    internal SceneMatrixTrack? CandidateSource { get; }

    /// <summary>The sampler-owned original clip, track and key values available for incremental refinement.</summary>
    internal SceneGranny2AnimationSamples? NativeSamples { get; }

    /// <summary>Source times for the unchanged input, or independently owned output times after retiming.</summary>
    internal IReadOnlyList<float> Times { get; }

    /// <summary>Sixteen matrix components per key in the same time domain as <see cref="Times" />.</summary>
    internal IReadOnlyList<float> Values { get; }

    /// <summary>Per-chord interpolation and optional prior evidence; sampled candidates have no source error certificate.</summary>
    internal IReadOnlyList<ModelGltfAnimatedAffineInputSegment> Segments { get; }

    /// <summary>Qualified source magnitude, or candidate chord magnitude used only to bound factor reconstruction.</summary>
    internal double Magnitude { get; }

    /// <summary>The ordinary source bound plus its clock bound; unavailable for an unqualified candidate.</summary>
    internal double MaximumAbsoluteComponentError =>
        RequireSourceEvidence(GrannySource is null
            ? 0
            : (SceneClockInterval.Exact(GrannySource.MaximumAbsoluteComponentError) +
               SceneClockInterval.Exact(_clockError)).High);

    /// <summary>Additional certified retiming error; unavailable for a candidate sampled through the native clock.</summary>
    internal double MaximumAbsoluteClockError => RequireSourceEvidence(_clockError);

    /// <summary>Certified output key-time displacement in Float32 ULP; unavailable for a raw candidate.</summary>
    internal double MaximumClockKeyErrorUlp => RequireSourceEvidence(_clockTimeErrorUlp);

    /// <summary>Optional existing clock visual-time evidence, retained without reinterpreting its units.</summary>
    internal SceneClockTimeTier? ClockTimeTier { get; }

    /// <summary>Returns an existing source bound while preventing a missing certificate from appearing as zero error.</summary>
    /// <param name="value">The stored bound for qualified input kinds.</param>
    /// <returns>The qualified bound unchanged.</returns>
    /// <exception cref="InvalidOperationException">This input is an unqualified sampled candidate.</exception>
    private double RequireSourceEvidence(double value)
    {
        return HasSourceEvidence
            ? value
            : throw new InvalidOperationException(
                "Sampled native matrix chords require independent source-world evidence.");
    }

    /// <summary>Borrows the complete immutable source-time payload without allocating or replacing numeric controls.</summary>
    internal static ModelGltfAnimatedAffineInput Unchanged(SceneGranny1SrtComponentConversionResult source)
    {
        var segments = new ModelGltfAnimatedAffineInputSegment[source.Segments.Count];
        for (var index = 0; index < segments.Length; index++)
        {
            var segment = source.Segments[index];
            segments[index] = new ModelGltfAnimatedAffineInputSegment(index, segment.Interpolation,
                segment.MaximumAbsoluteComponentError, segment.MaximumAbsoluteBridgeError,
                segment.MaximumBoundaryShiftSeconds, segment.ReferenceMagnitude, false);
        }

        return new ModelGltfAnimatedAffineInput(source, source.Times, source.Values, Array.AsReadOnly(segments));
    }
}
