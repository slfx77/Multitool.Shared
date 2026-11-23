// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates two executions' direction errors against the same ideal transported direction.</summary>
public sealed class SceneDirectionAngularError
{
    /// <summary>Retains finite angular radii after all arithmetic and optional output conversion are bounded.</summary>
    /// <param name="source">Source error in comparison-space degrees.</param>
    /// <param name="destination">Destination error in comparison-space degrees.</param>
    internal SceneDirectionAngularError(double source, double destination)
    {
        SourceErrorDegrees = source;
        DestinationErrorDegrees = destination;
        // Every pair of defined directions is at most 180 degrees apart; this is not an admission-budget clamp.
        MaximumErrorDegrees = Math.Min(180, SceneHierarchyArithmetic.Sum(source, destination));
    }

    /// <summary>Source arithmetic and ideal output-direction conversion versus the common reference, in degrees.</summary>
    public double SourceErrorDegrees { get; }

    /// <summary>Destination matrix conversion and direction arithmetic versus the common reference, in degrees.</summary>
    public double DestinationErrorDegrees { get; }

    /// <summary>Combined maximum angular difference; no renderer's angular acceptance budget is applied here.</summary>
    public double MaximumErrorDegrees { get; }
}
