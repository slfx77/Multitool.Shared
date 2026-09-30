// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains privately prepared palette references and arithmetic errors for one exact joint identity.</summary>
internal sealed class SceneSkinPositionJoint
{
    /// <summary>Takes ownership of the completed arrays and optional bind-correlation evidence.</summary>
    /// <param name="source">Completed source palette references and errors.</param>
    /// <param name="destination">Completed destination palette references and errors.</param>
    /// <param name="sourceRuntime">Complete actual stored source palette image for the same phase.</param>
    /// <param name="destinationRuntime">Complete actual stored destination palette image for the same phase.</param>
    /// <param name="bindError">Optional position-specific decomposition; null retains the existing proof.</param>
    internal SceneSkinPositionJoint(SceneScalarTaylorNode[] source, SceneScalarTaylorNode[] destination,
        SceneAffineMatrixEnvelope sourceRuntime, SceneAffineMatrixEnvelope destinationRuntime, SceneSkinBindError? bindError)
    {
        Source = source;
        Destination = destination;
        SourceRuntime = sourceRuntime;
        DestinationRuntime = destinationRuntime;
        BindError = bindError;
    }

    /// <summary>Source inverse-bind times document-world palette, including binary32 palette evaluation.</summary>
    internal SceneScalarTaylorNode[] Source { get; }
    /// <summary>Destination inverse-bind times output-world palette, relative to the same ideal source hierarchy.</summary>
    internal SceneScalarTaylorNode[] Destination { get; }
    /// <summary>Actual stored source palette image, retaining asymmetry independently from the ideal reference.</summary>
    internal SceneAffineMatrixEnvelope SourceRuntime { get; }
    /// <summary>Actual stored destination palette image, including its executed output root.</summary>
    internal SceneAffineMatrixEnvelope DestinationRuntime { get; }
    /// <summary>Optional inherited-world and palette-rounding decomposition for position error only.</summary>
    internal SceneSkinBindError? BindError { get; }
}
