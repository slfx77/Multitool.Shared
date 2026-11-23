// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies one helper interval separately from source lowering and destination arithmetic.</summary>
internal sealed class ModelGltfAnimatedAffineSegment
{
    private readonly double? _boundaryShift;
    private readonly double? _bridgeError;
    private readonly double? _bridgedComponentError;
    private readonly double? _componentError;
    private readonly double? _sourceError;

    /// <summary>
    ///     Retains independent factor evidence and any qualified prior source bounds without fabricating missing
    ///     evidence.
    /// </summary>
    /// <param name="start">Inclusive stored output start.</param>
    /// <param name="stop">Inclusive stored output stop.</param>
    /// <param name="sourceSegment">Original segment identity, or minus one when no source interval is claimed.</param>
    /// <param name="interpolation">Required helper interpolation.</param>
    /// <param name="sourceError">Prior ordinary source error, ignored when source evidence is absent.</param>
    /// <param name="bridgeError">Prior selector-transition error, ignored when source evidence is absent.</param>
    /// <param name="boundaryShift">Prior time displacement, ignored when source evidence is absent.</param>
    /// <param name="factorError">Independent stored-factor and interpolation bound against the retained chord.</param>
    /// <param name="magnitude">Source or candidate-chord magnitude used for factor admission.</param>
    /// <param name="child">Owned ideal child matrix intervals.</param>
    /// <param name="parent">Owned ideal parent matrix intervals.</param>
    /// <param name="hasSourceEvidence">Whether source-inclusive bounds have actually been qualified.</param>
    internal ModelGltfAnimatedAffineSegment(float start, float stop, int sourceSegment,
        SceneInterpolation interpolation, double sourceError, double bridgeError, double boundaryShift,
        double factorError, double magnitude, SceneClockInterval[] child, SceneClockInterval[] parent,
        bool hasSourceEvidence = true)
    {
        StartSeconds = start;
        StopSeconds = stop;
        SourceSegmentIndex = sourceSegment;
        Interpolation = interpolation;
        _sourceError = hasSourceEvidence ? sourceError : null;
        _bridgeError = hasSourceEvidence ? bridgeError : null;
        _boundaryShift = hasSourceEvidence ? boundaryShift : null;
        MaximumAbsoluteFactorError = factorError;
        ReferenceMagnitude = magnitude;
        _componentError = hasSourceEvidence
            ? (SceneClockInterval.Exact(sourceError) +
               SceneClockInterval.Exact(factorError)).High
            : null;
        _bridgedComponentError = hasSourceEvidence
            ? (SceneClockInterval.Exact(bridgeError) +
               SceneClockInterval.Exact(factorError)).High
            : null;
        ChildMatrixEnclosure = Array.AsReadOnly(child);
        ParentMatrixEnclosure = Array.AsReadOnly(parent);
    }

    /// <summary>Whether combined errors include an independently qualified source-to-chord bound.</summary>
    internal bool HasSourceEvidence => _sourceError.HasValue;

    /// <summary>The closed leaf's exact stored start.</summary>
    internal float StartSeconds { get; }

    /// <summary>The closed leaf's exact stored end.</summary>
    internal float StopSeconds { get; }

    /// <summary>The original converter segment, or minus one for the separately retained first point.</summary>
    internal int SourceSegmentIndex { get; }

    /// <summary>Required helper interpolation; mixed LINEAR/STEP policies are not flattened.</summary>
    internal SceneInterpolation Interpolation { get; }

    /// <summary>Original runtime, stored-key and smooth-chord error; excludes selector bridge value error.</summary>
    internal double MaximumAbsoluteSourceError => Require(_sourceError);

    /// <summary>The original complete selector-bridge value error, separate from ordinary smooth admission.</summary>
    internal double MaximumAbsoluteBridgeError => Require(_bridgeError);

    /// <summary>The original selector-bridge time displacement, without introducing any additional time shift.</summary>
    internal double MaximumBoundaryShiftSeconds => Require(_boundaryShift);

    /// <summary>Endpoint factor storage/reconstruction plus continuously certified helper-interpolation error.</summary>
    internal double MaximumAbsoluteFactorError { get; }

    /// <summary>Qualified source magnitude, or candidate chord magnitude used only for factor-error admission.</summary>
    internal double ReferenceMagnitude { get; }

    /// <summary>The outward source-plus-factor bound on smooth spans; destination arithmetic and hierarchy remain separate.</summary>
    internal double MaximumAbsoluteComponentError => Require(_componentError);

    /// <summary>The complete bridge-plus-factor bound on selector spans; no ordinary value-budget claim is made.</summary>
    internal double MaximumAbsoluteBridgedComponentError => Require(_bridgedComponentError);

    /// <summary>Sixteen row-major ideal child matrix envelopes over this complete leaf.</summary>
    internal IReadOnlyList<SceneClockInterval> ChildMatrixEnclosure { get; }

    /// <summary>Sixteen row-major ideal parent matrix envelopes over this complete leaf.</summary>
    internal IReadOnlyList<SceneClockInterval> ParentMatrixEnclosure { get; }

    /// <summary>Prevents independent factor accuracy from being mistaken for a missing source-to-output certificate.</summary>
    /// <param name="bound">Qualified source-inclusive bound, or absent candidate evidence.</param>
    /// <returns>The qualified bound.</returns>
    /// <exception cref="InvalidOperationException">This result only certifies its candidate matrix chord.</exception>
    private static double Require(double? bound)
    {
        return bound ??
               throw new InvalidOperationException(
                   "Candidate helper factors require independent source-world comparison.");
    }
}
