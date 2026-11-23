// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains complete stored source normal ranges and amplitude separately from destination directional loss.</summary>
/// <remarks>
///     The source box encloses completed stores over the caller's entire domain, before ideal output conversion.
///     It does not reconstruct source-map arithmetic or imply that independent source and destination components are
///     correlated.
///     Only direction is compared with the qualified normalized destination; raw amplitude remains separately disclosed.
/// </remarks>
public sealed class SceneStoredNormalRangeError
{
    /// <summary>Publishes the privately copied read-only source box and completed finite comparison evidence.</summary>
    /// <param name="source">Three immutable stored-source component envelopes owned by the certificate.</param>
    /// <param name="sourceLength">Outward original document-space Euclidean length enclosure.</param>
    /// <param name="idealDegrees">Difference between ideal comparison-space directions.</param>
    /// <param name="destinationDegrees">Qualified destination direction arithmetic radius.</param>
    /// <param name="condition">Proved destination reciprocal infinity-condition floor.</param>
    /// <param name="sign">Invariant destination determinant sign.</param>
    internal SceneStoredNormalRangeError(IReadOnlyList<SceneClockInterval> source, SceneClockInterval sourceLength,
        double idealDegrees, double destinationDegrees, double condition, int sign)
    {
        SourceDocumentNormal = source;
        SourceDocumentLength = sourceLength;
        IdealDirectionErrorDegrees = idealDegrees;
        DestinationArithmeticErrorDegrees = destinationDegrees;
        MaximumErrorDegrees = Math.Min(180, SceneDirectionBounds.Sum(idealDegrees, destinationDegrees));
        MinimumDestinationReciprocalCondition = condition;
        DestinationDeterminantSign = sign;
    }

    /// <summary>Immutable bounds on the original stored X, Y and Z components, retaining their original amplitude.</summary>
    public IReadOnlyList<SceneClockInterval> SourceDocumentNormal { get; }

    /// <summary>Outward original document-space length bounds, before ideal output conversion.</summary>
    public SceneClockInterval SourceDocumentLength { get; }

    /// <summary>Maximum difference of ideal output-converted source and ideal destination directions, in degrees.</summary>
    public double IdealDirectionErrorDegrees { get; }

    /// <summary>Destination map-error and qualified normal-arithmetic radius, in comparison-space degrees.</summary>
    public double DestinationArithmeticErrorDegrees { get; }

    /// <summary>Outward combined angular difference, capped only by the geometric maximum of 180 degrees.</summary>
    public double MaximumErrorDegrees { get; }

    /// <summary>Proved destination reciprocal infinity-condition floor, including supplied map errors.</summary>
    public double MinimumDestinationReciprocalCondition { get; }

    /// <summary>Proved invariant destination determinant sign, positive or negative one.</summary>
    public int DestinationDeterminantSign { get; }
}
