// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains two completed stored normal boxes and their original amplitudes separately from angular agreement.</summary>
/// <remarks>
///     The caller supplies complete same-domain stores. Optional ideal inverse-transpose conversions affect only
///     comparison coordinates; this result does not certify how either store or a shader normal was computed. Independent
///     boxes imply no hidden time or component correlation. BothZero records agreement of stored zeros whose directions
///     remain undefined; otherwise both original boxes and their ideal conversions have proved positive length floors.
/// </remarks>
public sealed class SceneStoredNormalPairError
{
    /// <summary>Publishes privately copied read-only boxes and completed comparison evidence.</summary>
    /// <param name="sourceDocumentNormal">Three immutable original source document-space component bounds.</param>
    /// <param name="destinationObjectNormal">Three immutable original destination object-space component bounds.</param>
    /// <param name="sourceDocumentLength">Original source length before ideal coordinate conversion.</param>
    /// <param name="destinationObjectLength">Original destination length before ideal coordinate conversion.</param>
    /// <param name="bothZero">Whether both original boxes are identically zero.</param>
    /// <param name="maximumErrorDegrees">Comparison-space angular bound, or zero for explicit stored-zero agreement.</param>
    internal SceneStoredNormalPairError(IReadOnlyList<SceneClockInterval> sourceDocumentNormal,
        IReadOnlyList<SceneClockInterval> destinationObjectNormal, SceneClockInterval sourceDocumentLength,
        SceneClockInterval destinationObjectLength, bool bothZero, double maximumErrorDegrees)
    {
        SourceDocumentNormal = sourceDocumentNormal;
        DestinationObjectNormal = destinationObjectNormal;
        SourceDocumentLength = sourceDocumentLength;
        DestinationObjectLength = destinationObjectLength;
        BothZero = bothZero;
        MaximumErrorDegrees = maximumErrorDegrees;
    }

    /// <summary>Immutable original stored source X, Y and Z bounds, without amplitude normalization.</summary>
    public IReadOnlyList<SceneClockInterval> SourceDocumentNormal { get; }

    /// <summary>Immutable original stored destination X, Y and Z bounds, without amplitude normalization.</summary>
    public IReadOnlyList<SceneClockInterval> DestinationObjectNormal { get; }

    /// <summary>Outward source document-space length bounds before ideal coordinate conversion.</summary>
    public SceneClockInterval SourceDocumentLength { get; }

    /// <summary>Outward destination object-space length bounds before ideal coordinate conversion.</summary>
    public SceneClockInterval DestinationObjectLength { get; }

    /// <summary>Whether both boxes contain only zero; their directions are undefined despite exact stored-zero agreement.</summary>
    public bool BothZero { get; }

    /// <summary>Maximum comparison-space angular difference in [0,180], or zero for the explicitly undefined BothZero case.</summary>
    public double MaximumErrorDegrees { get; }
}
