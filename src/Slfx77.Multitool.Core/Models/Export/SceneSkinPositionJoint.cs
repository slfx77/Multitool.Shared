// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains privately prepared palette references and arithmetic errors for one exact joint identity.</summary>
internal sealed class SceneSkinPositionJoint
{
    /// <summary>Takes ownership of the completed arrays and optional bind-correlation evidence.</summary>
    /// <param name="source">Completed source palette references and errors.</param>
    /// <param name="destination">Completed destination palette references and errors.</param>
    /// <param name="bindError">Optional position-specific decomposition; null retains the existing proof.</param>
    internal SceneSkinPositionJoint(SceneScalarTaylorNode[] source, SceneScalarTaylorNode[] destination,
        SceneSkinBindError? bindError)
    {
        Source = source;
        Destination = destination;
        BindError = bindError;
    }

    /// <summary>Source inverse-bind times document-world palette, including binary32 palette evaluation.</summary>
    internal SceneScalarTaylorNode[] Source { get; }
    /// <summary>Destination inverse-bind times output-world palette, relative to the same ideal source hierarchy.</summary>
    internal SceneScalarTaylorNode[] Destination { get; }
    /// <summary>Optional inherited-world and palette-rounding decomposition for position error only.</summary>
    internal SceneSkinBindError? BindError { get; }
}
