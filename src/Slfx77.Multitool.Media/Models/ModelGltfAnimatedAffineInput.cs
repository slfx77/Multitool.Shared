// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Keeps original source-time evidence separate from independently owned output-time matrix chords.</summary>
internal sealed class ModelGltfAnimatedAffineInput
{
    /// <summary>Retains immutable source evidence and privately prepared numeric output without relabeling the source.</summary>
    internal ModelGltfAnimatedAffineInput(SceneGranny1SrtComponentConversionResult source,
        IReadOnlyList<float> times, IReadOnlyList<float> values,
        IReadOnlyList<ModelGltfAnimatedAffineInputSegment> segments,
        double clockError = 0, double clockTimeErrorUlp = 0, SceneClockTimeTier? timeTier = null)
    {
        GrannySource = source;
        Times = times;
        Values = values;
        Segments = segments;
        MaximumAbsoluteClockError = clockError;
        MaximumClockKeyErrorUlp = clockTimeErrorUlp;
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
        OrdinaryMatrix = source;
        float[] times = duration > 0 ? [0, duration] : [0];
        var values = new float[16 * times.Length];
        var magnitude = 1d;
        for (var lane = 0; lane < 16; lane++)
        {
            var value = source.Matrices[0][lane / 4, lane % 4];
            magnitude = Math.Max(magnitude, Math.Abs((double)value));
            for (var key = 0; key < times.Length; key++) values[key * 16 + lane] = value;
        }
        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        Segments = duration > 0
            ? Array.AsReadOnly(new[] { new ModelGltfAnimatedAffineInputSegment(0, SceneInterpolation.Step,
                0, 0, 0, magnitude, false) })
            : Array.Empty<ModelGltfAnimatedAffineInputSegment>();
        Magnitude = magnitude;
    }

    /// <summary>The exact original local converter result and complete raw source owner.</summary>
    internal SceneGranny1SrtComponentConversionResult Source => GrannySource ??
        throw new InvalidOperationException("An ordinary matrix input has no Granny SRT source.");
    /// <summary>The qualified Granny result, absent for an ordinary authored singleton matrix.</summary>
    internal SceneGranny1SrtComponentConversionResult? GrannySource { get; }
    /// <summary>The original singleton matrix source, absent for a qualified Granny SRT input.</summary>
    internal SceneMatrixTrack? OrdinaryMatrix { get; }
    /// <summary>Source times for the unchanged input, or independently owned output times after retiming.</summary>
    internal IReadOnlyList<float> Times { get; }
    /// <summary>Sixteen matrix components per key in the same time domain as <see cref="Times"/>.</summary>
    internal IReadOnlyList<float> Values { get; }
    /// <summary>Per-chord prior evidence; retimed intervals deliberately do not claim an original ordinal.</summary>
    internal IReadOnlyList<ModelGltfAnimatedAffineInputSegment> Segments { get; }
    /// <summary>Source reference magnitude, retained independently from output key values.</summary>
    internal double Magnitude { get; }
    /// <summary>The ordinary source bound plus the separately computed clock bound.</summary>
    internal double MaximumAbsoluteComponentError =>
        GrannySource is null ? 0 : (SceneClockInterval.Exact(GrannySource.MaximumAbsoluteComponentError) +
         SceneClockInterval.Exact(MaximumAbsoluteClockError)).High;
    /// <summary>Additional retiming error in absolute matrix component units.</summary>
    internal double MaximumAbsoluteClockError { get; }
    /// <summary>Independent output key-time displacement in Float32 ULP.</summary>
    internal double MaximumClockKeyErrorUlp { get; }
    /// <summary>Optional existing clock visual-time evidence, retained without reinterpreting its units.</summary>
    internal SceneClockTimeTier? ClockTimeTier { get; }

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
