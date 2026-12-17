// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Partitions actual clip-then-track clock samples at native Granny 2 selector and cycle changes.</summary>
/// <remarks>
///     Reuses the pose evaluator's stored Float32 clock mapping and the native sampler's inclusive knot ownership.
///     No smooth clock approximation, synthetic terminal knot, curve resampling or implicit playback loop is added.
///     Returned source hulls can feed <see cref="SceneGranny2SrtBounds.Enclose" />; complete arithmetic definedness,
///     source/destination time correspondence and conversion error still need independent admission.
/// </remarks>
public static class SceneGranny2SourceWindows
{
    /// <summary>Partitions every representable instant in an inclusive output window into stable native source cells.</summary>
    /// <param name="source">The immutable native local-pose source, including its sampling precision.</param>
    /// <param name="clipClock">Optional clip clock applied first, retaining its Float32 output store.</param>
    /// <param name="trackClock">Optional track clock applied to the stored clip-clock result.</param>
    /// <param name="startSeconds">Finite nonnegative output start; negative zero is outside the ordered search domain.</param>
    /// <param name="stopSeconds">Finite output stop, at least the start; negative zero is not admitted.</param>
    /// <param name="maximumWindows">Positive traversal/output limit, at most the existing matrix-conversion key budget.</param>
    /// <param name="cancellationToken">Cancels cycle searches, selector searches and atomic result publication.</param>
    /// <returns>Read-only windows in output order, with the exact terminal instant retained.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Output bounds, budget or actual reached native source times are invalid.</exception>
    /// <exception cref="NotSupportedException">Clock or selector partitioning exceeds the supplied budget.</exception>
    /// <exception cref="OperationCanceledException">No partial result is returned.</exception>
    /// <remarks>
    ///     Each clock cell is monotone, as is every original selector over that cell. Binary searches therefore
    ///     preserve narrow transitions even with reversed playback or many rounded intermediate clock values.
    ///     With W returned windows and N the largest source control count, work is O(W log(N)) with a fixed
    ///     at-most-31-step Float32 search per boundary, plus the existing bounded clock-cell arithmetic. Auxiliary
    ///     storage is O(W). Absent channels and singleton curves impose no finite source-time restriction.
    /// </remarks>
    public static IReadOnlyList<SceneGranny2SourceWindow> Partition(SceneGranny2SrtCurve source,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock, float startSeconds, float stopSeconds,
        int maximumWindows, CancellationToken cancellationToken = default)
    {
        return Partition(source, clipClock, trackClock, startSeconds, stopSeconds, maximumWindows, null,
            cancellationToken);
    }

    /// <summary>Partitions source cells while retaining caller charges for cells reached before any later failure.</summary>
    /// <param name="source">Original native source.</param>
    /// <param name="clipClock">Outer clock.</param>
    /// <param name="trackClock">Inner clock.</param>
    /// <param name="startSeconds">Inclusive output start.</param>
    /// <param name="stopSeconds">Inclusive output end.</param>
    /// <param name="maximumWindows">Per-attempt allocation and traversal limit.</param>
    /// <param name="chargeWork">Optional persistent callback charged once immediately before each cell is appended.</param>
    /// <param name="cancellationToken">Cancels partitioning and publication.</param>
    /// <returns>Complete read-only windows; callback exceptions propagate and no partial list is returned.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Output bounds, budget or actual reached native source times are invalid.</exception>
    /// <exception cref="NotSupportedException">Clock or selector partitioning exceeds the supplied budget.</exception>
    /// <exception cref="OperationCanceledException">No partial result is returned after cancellation.</exception>
    /// <remarks>
    ///     Charges already delivered to the callback survive later failure or cancellation. The callback may
    ///     refuse further work by throwing; no partial windows are returned and its exception propagates unchanged.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification = "Preserves original clock/window inputs while adding independent persistent cell accounting.")]
    public static IReadOnlyList<SceneGranny2SourceWindow> Partition(SceneGranny2SrtCurve source,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock, float startSeconds, float stopSeconds,
        int maximumWindows, Action<int>? chargeWork, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(source);
        ValidateOutput(startSeconds, nameof(startSeconds));
        ValidateOutput(stopSeconds, nameof(stopSeconds));
        ArgumentOutOfRangeException.ThrowIfLessThan(stopSeconds, startSeconds);
        if (maximumWindows is < 1 or > SceneMatrixComponentConversion.MaximumKeys)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumWindows));
        }

        var result = new List<SceneGranny2SourceWindow>();
        // Reuse one callback across the bounded searches; clock storage remains ahead of source selection.
        var selectors = (float seconds) => SelectAt(source,
            SceneClockSampling.Map(clipClock, trackClock, seconds), cancellationToken);
        foreach (var range in SceneClockSampling.MonotoneRanges(clipClock, trackClock,
                     startSeconds, stopSeconds, maximumWindows, cancellationToken))
        {
            var first = range.First;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (result.Count >= maximumWindows)
                {
                    throw SceneBoundResourceFailure.Create(
                        "The Granny 2 source clock partition exceeds the window budget.");
                }

                var next = SceneClockSampling.NextChange(first, range.Last, selectors, cancellationToken);
                var last = next is { } changed ? MathF.BitDecrement(changed) : range.Last;
                chargeWork?.Invoke(1);
                result.Add(new SceneGranny2SourceWindow(first, last,
                    SceneClockSampling.Map(clipClock, trackClock, first),
                    SceneClockSampling.Map(clipClock, trackClock, last)));
                if (next is not { } following)
                {
                    break;
                }

                first = following;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result.AsReadOnly();
    }

    /// <summary>Selects all independently knotted channels after the evaluator's exact nested clock stores.</summary>
    /// <param name="source">The immutable native source with its channel domains and sampling precision.</param>
    /// <param name="seconds">An actual mapped source instant inside one monotone clock cell.</param>
    /// <param name="cancellationToken">Cancels each bounded selector search callback.</param>
    /// <returns>Original upper-control indices; minus one denotes an absent channel family.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A present source domain excludes the mapped time.</exception>
    /// <exception cref="OperationCanceledException">Source selection is canceled.</exception>
    private static (int Translation, int Rotation, int Scale) SelectAt(SceneGranny2SrtCurve source, float seconds,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return (Select(source.Translation, seconds, source.SamplingPrecision),
            Select(source.Rotation, seconds, source.SamplingPrecision),
            Select(source.ScaleRows.Count == 0 ? null : source.ScaleRows[0], seconds, source.SamplingPrecision));
    }

    /// <summary>Rejects nonfinite and sign-bit-set output values before ordered Float32 binary search.</summary>
    /// <param name="seconds">An inclusive output endpoint.</param>
    /// <param name="parameterName">The public endpoint parameter for the admission failure.</param>
    /// <exception cref="ArgumentOutOfRangeException">The endpoint is not on the admitted nonnegative Float32 lattice.</exception>
    private static void ValidateOutput(float seconds, string parameterName)
    {
        if (!float.IsFinite(seconds) || BitConverter.SingleToInt32Bits(seconds) < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    /// <summary>Returns the original inclusive selector or an absent-channel marker without sampling controls.</summary>
    /// <param name="curve">An optional immutable source channel.</param>
    /// <param name="seconds">Actual mapped Float32 source time, including negative values.</param>
    /// <param name="precision">The source's qualified sampling policy.</param>
    /// <returns>The native selector or minus one for absence.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A present source cannot be sampled at this time.</exception>
    private static int Select(SceneGrannyCurve? curve, float seconds, SceneGranny2Precision precision)
    {
        return curve is null ? -1 : SceneGranny2CurveWindow.Select(curve, seconds, precision);
    }
}
