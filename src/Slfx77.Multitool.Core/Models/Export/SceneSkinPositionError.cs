// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates stored-weight conversion from a complete skinned-position displacement certificate.</summary>
public sealed class SceneSkinPositionError
{
    /// <summary>
    ///     Retains completed immutable point evidence, privately owned weight-conversion bounds and the destination
    ///     attribution.
    /// </summary>
    internal SceneSkinPositionError(SceneHierarchyPositionError position, double[] weightErrors,
        SceneSkinLinearMapEvidence linearMap,
        SceneSkinDestinationAttribution destinationAttribution)
    {
        Position = position;
        WeightConversionAxisErrors = Array.AsReadOnly(weightErrors);
        LinearMap = linearMap;
        DestinationAttribution = destinationAttribution;
    }

    /// <summary>Complete source/destination hierarchy, palette, point, weight and arithmetic evidence.</summary>
    public SceneHierarchyPositionError Position { get; }

    /// <summary>
    ///     Exact-real effect of changed stored weights on actual destination palettes, by output axis.
    ///     Position already accounts for the weight conversion effect; adding this separate bound again would double-count it.
    /// </summary>
    public IReadOnlyList<double> WeightConversionAxisErrors { get; }

    /// <summary>Separate blended linear-map evidence for direction consumers; point displacement does not certify directions.</summary>
    public SceneSkinLinearMapEvidence LinearMap { get; }

    /// <summary>The complete outward Euclidean displacement in the supplied output-coordinate units.</summary>
    public double MaximumEuclideanDisplacement => Position.MaximumEuclideanDisplacement;

    /// <summary>
    ///     Diagnostic attribution of the destination errors to their evaluated terms; its RefinementRan flag is false
    ///     when the original bound stands.
    /// </summary>
    public SceneSkinDestinationAttribution DestinationAttribution { get; }
}
