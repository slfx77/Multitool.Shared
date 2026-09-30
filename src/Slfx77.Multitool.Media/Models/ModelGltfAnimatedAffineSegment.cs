// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Certifies one helper interval separately from source lowering and destination arithmetic.</summary>
internal sealed class ModelGltfAnimatedAffineSegment
{
    /// <summary>Freezes a completed local certificate and both explicit destination-factor envelopes.</summary>
    internal ModelGltfAnimatedAffineSegment(float start, float stop, int sourceSegment,
        SceneInterpolation interpolation, double sourceError, double bridgeError, double boundaryShift,
        double factorError, double magnitude, SceneClockInterval[] child, SceneClockInterval[] parent)
    {
        StartSeconds = start;
        StopSeconds = stop;
        SourceSegmentIndex = sourceSegment;
        Interpolation = interpolation;
        MaximumAbsoluteSourceError = sourceError;
        MaximumAbsoluteBridgeError = bridgeError;
        MaximumBoundaryShiftSeconds = boundaryShift;
        MaximumAbsoluteFactorError = factorError;
        ReferenceMagnitude = magnitude;
        MaximumAbsoluteComponentError = (SceneClockInterval.Exact(sourceError) +
            SceneClockInterval.Exact(factorError)).High;
        MaximumAbsoluteBridgedComponentError = (SceneClockInterval.Exact(bridgeError) +
            SceneClockInterval.Exact(factorError)).High;
        ChildMatrixEnclosure = Array.AsReadOnly(child);
        ParentMatrixEnclosure = Array.AsReadOnly(parent);
    }

    /// <summary>The closed leaf's exact stored start.</summary>
    internal float StartSeconds { get; }
    /// <summary>The closed leaf's exact stored end.</summary>
    internal float StopSeconds { get; }
    /// <summary>The original converter segment, or minus one for the separately retained first point.</summary>
    internal int SourceSegmentIndex { get; }
    /// <summary>Required helper interpolation; mixed LINEAR/STEP policies are not flattened.</summary>
    internal SceneInterpolation Interpolation { get; }
    /// <summary>Original runtime, stored-key and smooth-chord error; excludes selector bridge value error.</summary>
    internal double MaximumAbsoluteSourceError { get; }
    /// <summary>The original complete selector-bridge value error, separate from ordinary smooth admission.</summary>
    internal double MaximumAbsoluteBridgeError { get; }
    /// <summary>The original selector-bridge time displacement, without introducing any additional time shift.</summary>
    internal double MaximumBoundaryShiftSeconds { get; }
    /// <summary>Endpoint factor storage/reconstruction plus continuously certified helper-interpolation error.</summary>
    internal double MaximumAbsoluteFactorError { get; }
    /// <summary>Original max(1, analytic component envelope), never replaced with a key-only denominator.</summary>
    internal double ReferenceMagnitude { get; }
    /// <summary>The outward source-plus-factor bound on smooth spans; destination arithmetic and hierarchy remain separate.</summary>
    internal double MaximumAbsoluteComponentError { get; }
    /// <summary>The complete bridge-plus-factor bound on selector spans; no ordinary value-budget claim is made.</summary>
    internal double MaximumAbsoluteBridgedComponentError { get; }
    /// <summary>Sixteen row-major ideal child matrix envelopes over this complete leaf.</summary>
    internal IReadOnlyList<SceneClockInterval> ChildMatrixEnclosure { get; }
    /// <summary>Sixteen row-major ideal parent matrix envelopes over this complete leaf.</summary>
    internal IReadOnlyList<SceneClockInterval> ParentMatrixEnclosure { get; }
}
