// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains privately prepared palette references and arithmetic errors for one exact joint identity.</summary>
internal sealed class SceneSkinPositionJoint
{
    /// <summary>Takes ownership of the two completed arrays, which remain internal and are never modified.</summary>
    internal SceneSkinPositionJoint(SceneScalarTaylorNode[] source, SceneScalarTaylorNode[] destination)
    {
        Source = source;
        Destination = destination;
    }

    /// <summary>Source inverse-bind times document-world palette, including binary32 palette evaluation.</summary>
    internal SceneScalarTaylorNode[] Source { get; }
    /// <summary>Destination inverse-bind times output-world palette, relative to the same ideal source hierarchy.</summary>
    internal SceneScalarTaylorNode[] Destination { get; }
}
