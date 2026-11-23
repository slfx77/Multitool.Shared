// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns emitted scalar or vector controls and their destination-only Blender arithmetic evidence.</summary>
/// <remarks>No source curve, conversion error or source clock correspondence is inferred from these buffers.</remarks>
internal sealed class BlendNumericDestinationResult
{
    /// <summary>Takes exclusive ownership of complete private arrays after preparation and cancellation checks.</summary>
    /// <param name="times">Stored output seconds.</param>
    /// <param name="values">Independent scalar components per key.</param>
    /// <param name="components">Number of scalar lanes per key.</param>
    /// <param name="segments">Outgoing LINEAR or STEP policies.</param>
    /// <param name="nativeErrors">Per-lane runtime errors.</param>
    /// <param name="envelope">Complete destination runtime hull.</param>
    /// <param name="chordError">Input cubic chord loss.</param>
    /// <param name="evaluationError">Maximum native arithmetic error.</param>
    /// <param name="snapError">Maximum key/time displacement.</param>
    /// <param name="timeError">Frame-rounding and fuzzy-lookup reach in seconds.</param>
    /// <param name="magnitude">Destination magnitude.</param>
    /// <param name="duration">Full admitted playback end, including any held tail.</param>
    [SuppressMessage("Sonar", "S107",
        Justification = "Transfers one completed destination certificate without a mutable intermediate owner.")]
    internal BlendNumericDestinationResult(float[] times, float[] values, int components, SceneInterpolation[] segments,
        double[] nativeErrors, SceneClockInterval[] envelope, double chordError, double evaluationError,
        double snapError, double timeError, double magnitude, float duration)
    {
        Components = components;
        Times = Array.AsReadOnly(times);
        Values = Array.AsReadOnly(values);
        SegmentInterpolations = Array.AsReadOnly(segments);
        NativeErrors = Array.AsReadOnly(nativeErrors);
        RuntimeEnvelope = Array.AsReadOnly(envelope);
        ChordAbsoluteError = chordError;
        EvaluationAbsoluteError = evaluationError;
        SnapAbsoluteError = snapError;
        MaximumPlaybackTimeErrorSeconds = timeError;
        Magnitude = magnitude;
        PlaybackDurationSeconds = duration;
    }

    /// <summary>The immutable number of scalar lanes per key.</summary>
    internal int Components { get; }

    /// <summary>Immutable emitted playback-second keys.</summary>
    internal IReadOnlyList<float> Times { get; }

    /// <summary>Immutable emitted key-major components, with Components values per key.</summary>
    internal IReadOnlyList<float> Values { get; }

    /// <summary>Immutable outgoing LINEAR or STEP policies.</summary>
    internal IReadOnlyList<SceneInterpolation> SegmentInterpolations { get; }

    /// <summary>Complete native arithmetic hull over the full playback extent.</summary>
    internal IReadOnlyList<SceneClockInterval> RuntimeEnvelope { get; }

    /// <summary>Absolute loss from replacing supplied cubic spans by endpoint chords; no acceptance threshold is implied.</summary>
    internal double ChordAbsoluteError { get; }

    /// <summary>Maximum Float32 evaluation and direct-load flushing error against exact emitted chords.</summary>
    internal double EvaluationAbsoluteError { get; }

    /// <summary>Maximum value displacement from frame rounding and fuzzy key selection over the full playback extent.</summary>
    internal double SnapAbsoluteError { get; }

    /// <summary>Conservative frame-input rounding and fuzzy-search reach in playback seconds.</summary>
    internal double MaximumPlaybackTimeErrorSeconds { get; }

    /// <summary>Largest emitted or supplied cubic-control magnitude, with a normalization floor of one.</summary>
    internal double Magnitude { get; }

    /// <summary>The admitted complete playback end, including any endpoint-held tail.</summary>
    internal float PlaybackDurationSeconds { get; }

    /// <summary>Per-lane native evaluation error, excluding input chord loss and separately enclosed time displacement.</summary>
    internal IReadOnlyList<double> NativeErrors { get; }

    /// <summary>Encloses the actual emitted destination curve over one inclusive common output-time window.</summary>
    /// <param name="first">Finite nonnegative window start.</param>
    /// <param name="last">Finite end within the admitted playback extent.</param>
    /// <param name="token">Cancels search, key traversal and publication.</param>
    /// <param name="chargeWork">Optional persistent work admission, charged before actual search, key and lane visits.</param>
    /// <returns>Native LINEAR/STEP values including frame rounding, fuzzy search and arithmetic loss.</returns>
    /// <remarks>
    ///     The window is expanded by the full playback time bound before enclosing emitted chords and STEP
    ///     jumps. Source correspondence and continuous-versus-stored source-time semantics remain caller obligations.
    ///     Exact full-playback queries reuse the owned runtime hull in O(components); partial windows take
    ///     O(log keys + components times intersecting keys). Both use fixed-size owned scratch.
    /// </remarks>
    internal IReadOnlyList<SceneClockInterval> Enclose(float first, float last, CancellationToken token,
        Action<int>? chargeWork = null)
    {
        return BlendNumericDestinationWindow.Enclose(this, first, last, token, chargeWork);
    }
}
