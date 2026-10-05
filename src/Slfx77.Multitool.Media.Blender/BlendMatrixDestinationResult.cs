// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Owns emitted matrix controls and their destination-only Blender arithmetic evidence.</summary>
/// <remarks>No source curve, conversion error or source clock correspondence is inferred from these buffers.</remarks>
internal sealed class BlendMatrixDestinationResult
{
    /// <summary>Retains one shared numeric certificate and its already validated affine envelope.</summary>
    /// <param name="numeric">Immutable emitted controls and all native F-curve bounds.</param>
    /// <param name="envelope">The same component hull with exact affine structural lanes.</param>
    internal BlendMatrixDestinationResult(BlendNumericDestinationResult numeric, SceneAffineMatrixEnvelope envelope)
    {
        Numeric = numeric;
        RuntimeLocalEnvelope = envelope;
    }

    /// <summary>The single source-independent numeric certificate behind this affine wrapper.</summary>
    internal BlendNumericDestinationResult Numeric { get; }

    /// <summary>Immutable emitted playback-second keys.</summary>
    internal IReadOnlyList<float> Times => Numeric.Times;
    /// <summary>Immutable emitted row-major matrix components, sixteen per key.</summary>
    internal IReadOnlyList<float> Values => Numeric.Values;
    /// <summary>Immutable outgoing LINEAR or STEP policies.</summary>
    internal IReadOnlyList<SceneInterpolation> SegmentInterpolations => Numeric.SegmentInterpolations;
    /// <summary>Complete native arithmetic hull over the full playback extent.</summary>
    internal SceneAffineMatrixEnvelope RuntimeLocalEnvelope { get; }
    /// <summary>Absolute loss from replacing supplied cubic spans by endpoint chords; no acceptance threshold is implied.</summary>
    internal double ChordAbsoluteError => Numeric.ChordAbsoluteError;
    /// <summary>Maximum Float32 evaluation and direct-load flushing error against exact emitted chords.</summary>
    internal double EvaluationAbsoluteError => Numeric.EvaluationAbsoluteError;
    /// <summary>Maximum value displacement from frame rounding and fuzzy key selection over the full playback extent.</summary>
    internal double SnapAbsoluteError => Numeric.SnapAbsoluteError;
    /// <summary>Conservative frame-input rounding and fuzzy-search reach in playback seconds.</summary>
    internal double MaximumPlaybackTimeErrorSeconds => Numeric.MaximumPlaybackTimeErrorSeconds;
    /// <summary>Largest emitted or supplied cubic-control magnitude, with a normalization floor of one.</summary>
    internal double Magnitude => Numeric.Magnitude;
    /// <summary>The admitted complete playback end, including any endpoint-held tail.</summary>
    internal float PlaybackDurationSeconds => Numeric.PlaybackDurationSeconds;
    /// <summary>Per-lane native evaluation error, excluding input chord loss and separately enclosed time displacement.</summary>
    internal IReadOnlyList<double> NativeErrors => Numeric.NativeErrors;

    /// <summary>Encloses the actual emitted destination curve over one inclusive common output-time window.</summary>
    /// <param name="first">Finite nonnegative window start.</param><param name="last">Finite end within the admitted playback extent.</param>
    /// <param name="token">Cancels search, key traversal and publication.</param>
    /// <param name="chargeWork">Optional persistent admission callback for actual search and local key work.</param>
    /// <returns>Native LINEAR/STEP values including frame rounding, fuzzy search and arithmetic loss.</returns>
    /// <remarks>The window is expanded by the full playback time bound before enclosing emitted chords and STEP
    /// jumps. Source correspondence and continuous-versus-stored source-time semantics remain caller obligations.
    /// Work is O(log keys + 16 times intersecting keys), with fixed-size owned scratch.</remarks>
    internal SceneAffineMatrixEnvelope Enclose(float first, float last, CancellationToken token, Action<int>? chargeWork = null) =>
        BlendMatrixDestinationWindow.Enclose(this, first, last, token, chargeWork);
}
