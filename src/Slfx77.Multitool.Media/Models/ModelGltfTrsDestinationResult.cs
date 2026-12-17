// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Retains actual local factor envelopes and separately charged destination error without authorizing
///     publication.
/// </summary>
internal sealed class ModelGltfTrsDestinationResult
{
    /// <summary>Publishes complete immutable local evidence after every factor interval has been admitted.</summary>
    internal ModelGltfTrsDestinationResult(ModelGltfAnimatedAffineResult source,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope childRuntime,
        SceneAffineMatrixEnvelope parentRuntime, double runtimeError, double ordinaryError, double bridgeError)
    {
        Factors = source;
        SourceRuntimeLocalEnvelope = sourceRuntime;
        ChildRuntimeEnvelope = childRuntime;
        ParentRuntimeEnvelope = parentRuntime;
        MaximumAbsoluteDestinationError = runtimeError;
        MaximumAbsoluteOrdinaryLocalError = ordinaryError;
        MaximumAbsoluteBridgeLocalError = bridgeError;
    }

    /// <summary>Exact factor buffers and all original source, clock, selector and ideal-factor evidence.</summary>
    internal ModelGltfAnimatedAffineResult Factors { get; }

    /// <summary>Actual source local matrices over the certified input window, including source/clock/selector errors.</summary>
    internal SceneAffineMatrixEnvelope SourceRuntimeLocalEnvelope { get; }

    /// <summary>Actual original-node local factor matrices under the explicitly named runtime profile.</summary>
    internal SceneAffineMatrixEnvelope ChildRuntimeEnvelope { get; }

    /// <summary>Actual appended-parent local factor matrices under the explicitly named runtime profile.</summary>
    internal SceneAffineMatrixEnvelope ParentRuntimeEnvelope { get; }

    /// <summary>Additional exact-product local error from destination factor evaluation; excludes hierarchy multiplication.</summary>
    internal double MaximumAbsoluteDestinationError { get; }

    /// <summary>Maximum ordinary-span source, factor and destination error, with earlier independent budgets unchanged.</summary>
    internal double MaximumAbsoluteOrdinaryLocalError { get; }

    /// <summary>Complete selector-transition value bound, separate from ordinary smooth-span admission.</summary>
    internal double MaximumAbsoluteBridgeLocalError { get; }

    /// <summary>Conservative local error suitable for hierarchy propagation over this complete source window.</summary>
    internal double CompleteAbsoluteLocalError =>
        Math.Max(MaximumAbsoluteOrdinaryLocalError, MaximumAbsoluteBridgeLocalError);
}
