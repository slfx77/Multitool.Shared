// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains chord interpolation separately from optional qualified local-source and clock evidence.</summary>
internal sealed record ModelGltfAnimatedAffineInputSegment
{
    private readonly double? _boundaryShift;
    private readonly double? _bridgeError;
    private readonly double? _sourceError;

    /// <summary>Retains qualified source bounds or explicitly absent evidence for a sampled candidate chord.</summary>
    /// <param name="sourceSegmentIndex">Original local segment index, or minus one when no original interval is claimed.</param>
    /// <param name="interpolation">Required matrix interpolation before factorization.</param>
    /// <param name="maximumAbsoluteComponentError">Prior ordinary local/clock error, ignored without source evidence.</param>
    /// <param name="maximumAbsoluteBridgeError">Qualified selector-transition value error, ignored for candidates.</param>
    /// <param name="maximumBoundaryShiftSeconds">Qualified transition width, ignored for candidates.</param>
    /// <param name="referenceMagnitude">Source or candidate-chord magnitude for independent factor reconstruction.</param>
    /// <param name="linearBridge">Whether qualified source evidence deliberately smooths a selector transition.</param>
    /// <param name="hasSourceEvidence">False for sampled candidates awaiting complete source-world comparison.</param>
    internal ModelGltfAnimatedAffineInputSegment(int sourceSegmentIndex, SceneInterpolation interpolation,
        double maximumAbsoluteComponentError, double maximumAbsoluteBridgeError, double maximumBoundaryShiftSeconds,
        double referenceMagnitude, bool linearBridge, bool hasSourceEvidence = true)
    {
        SourceSegmentIndex = sourceSegmentIndex;
        Interpolation = interpolation;
        _sourceError = hasSourceEvidence ? maximumAbsoluteComponentError : null;
        _bridgeError = hasSourceEvidence ? maximumAbsoluteBridgeError : null;
        _boundaryShift = hasSourceEvidence ? maximumBoundaryShiftSeconds : null;
        ReferenceMagnitude = referenceMagnitude;
        LinearBridge = linearBridge;
    }

    /// <summary>Whether this chord retains independently qualified source error and clock evidence.</summary>
    internal bool HasSourceEvidence => _sourceError.HasValue;

    /// <summary>Original local segment index, or minus one when no original interval is claimed.</summary>
    internal int SourceSegmentIndex { get; }

    /// <summary>The required matrix interpolation before factorization.</summary>
    internal SceneInterpolation Interpolation { get; }

    /// <summary>Prior ordinary local and clock error; unavailable for sampled candidates.</summary>
    internal double MaximumAbsoluteComponentError => Require(_sourceError);

    /// <summary>Complete selector-transition error; unavailable for sampled candidates.</summary>
    internal double MaximumAbsoluteBridgeError => Require(_bridgeError);

    /// <summary>Qualified output transition width; unavailable for sampled candidates.</summary>
    internal double MaximumBoundaryShiftSeconds => Require(_boundaryShift);

    /// <summary>Magnitude of the qualified source or retained candidate chord, at least one.</summary>
    internal double ReferenceMagnitude { get; }

    /// <summary>Whether this interval deliberately smooths a qualified source selector transition.</summary>
    internal bool LinearBridge { get; }

    /// <summary>Whether the original held selector policy is still required.</summary>
    internal bool IsSelectorBridge => Interpolation == SceneInterpolation.Step;

    /// <summary>Rejects a missing source certificate instead of returning an apparent zero error.</summary>
    /// <param name="bound">An existing source bound, or absent candidate evidence.</param>
    /// <returns>The existing bound.</returns>
    /// <exception cref="InvalidOperationException">No source certificate is retained.</exception>
    private static double Require(double? bound)
    {
        return bound ??
               throw new InvalidOperationException("The sampled matrix chord has no source-local error certificate.");
    }
}
