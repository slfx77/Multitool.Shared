// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one stored source normal's amplitude separately from comparison-space directional loss.</summary>
/// <remarks>
///     The source vector is a completed document-space store, not a cofactor execution or continuous-source envelope.
///     Its original length is retained even when ideal output conversion changes that length. Only direction is compared
///     with the qualified normalized destination; this evidence does not establish amplitude or tangent preservation.
/// </remarks>
public sealed class SceneStoredNormalError
{
    /// <summary>Publishes completed finite source evidence and destination-only arithmetic/conditioning bounds.</summary>
    /// <param name="source">Original stored document-space source normal.</param>
    /// <param name="sourceLength">Outward Euclidean-length enclosure before output conversion.</param>
    /// <param name="idealDegrees">Angular difference between the ideal comparison-space directions.</param>
    /// <param name="destinationDegrees">Destination direction arithmetic radius around its ideal direction.</param>
    /// <param name="condition">Proved destination reciprocal infinity-condition floor.</param>
    /// <param name="sign">Invariant destination determinant sign.</param>
    internal SceneStoredNormalError(Vector3 source, SceneClockInterval sourceLength, double idealDegrees,
        double destinationDegrees, double condition, int sign)
    {
        SourceDocumentNormal = source;
        SourceDocumentLength = sourceLength;
        IdealDirectionErrorDegrees = idealDegrees;
        DestinationArithmeticErrorDegrees = destinationDegrees;
        // Every pair of defined directions is at most 180 degrees apart; no admission tolerance is applied here.
        MaximumErrorDegrees = Math.Min(180, SceneDirectionBounds.Sum(idealDegrees, destinationDegrees));
        MinimumDestinationReciprocalCondition = condition;
        DestinationDeterminantSign = sign;
    }

    /// <summary>The exact stored source vector before ideal output conversion, including its original amplitude.</summary>
    public Vector3 SourceDocumentNormal { get; }

    /// <summary>Outward length bounds of SourceDocumentNormal; these are not comparison-space length bounds.</summary>
    public SceneClockInterval SourceDocumentLength { get; }

    /// <summary>Maximum difference of the ideal output-converted source direction and ideal destination direction, in degrees.</summary>
    public double IdealDirectionErrorDegrees { get; }

    /// <summary>Destination matrix-error and qualified normal-arithmetic radius, in comparison-space degrees.</summary>
    public double DestinationArithmeticErrorDegrees { get; }

    /// <summary>Outward combined angular difference, capped only by the geometric maximum of 180 degrees.</summary>
    public double MaximumErrorDegrees { get; }

    /// <summary>Proved lower reciprocal infinity-condition of the destination execution, including its supplied map errors.</summary>
    public double MinimumDestinationReciprocalCondition { get; }

    /// <summary>Proved invariant destination determinant sign, positive or negative one.</summary>
    public int DestinationDeterminantSign { get; }
}
