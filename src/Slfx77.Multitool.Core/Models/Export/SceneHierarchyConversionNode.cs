// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Describes one original node and the explicit destination factor chain replacing its local matrix.</summary>
/// <remarks>
/// The source enclosure contains actual local runtime matrices throughout the same parameter window as every other node.
/// MaximumLocalComponentError must bound the exact-real destination factor product minus that source local, including
/// local interpolation, retiming, storage and TRS construction. The certificate does not infer or prove this input claim.
/// Factors are row-vector ordered from child to parent. A two-factor replacement therefore represents child times helper.
/// </remarks>
public sealed class SceneHierarchyConversionNode
{
    /// <summary>Retains one immutable local conversion contract, copying the bounded factor list.</summary>
    /// <param name="parentIndex">An original node index or null for a root; ordering is unrestricted.</param>
    /// <param name="sourceLocal">Actual finite affine source local matrices over the common parameter window.</param>
    /// <param name="maximumLocalComponentError">Nonnegative absolute error for each of the twelve nonconstant components.</param>
    /// <param name="destinationFactors">Actual local factor envelopes, including their local evaluation error.</param>
    /// <param name="sourceWorldComposition">The source parent's multiplication policy.</param>
    /// <exception cref="ArgumentException">A factor or arithmetic policy is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An error or factor count is outside the supported finite domain.</exception>
    public SceneHierarchyConversionNode(int? parentIndex, SceneAffineMatrixEnvelope sourceLocal,
        double maximumLocalComponentError, IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors,
        SceneWorldComposition sourceWorldComposition = SceneWorldComposition.Standard)
    {
        ArgumentNullException.ThrowIfNull(sourceLocal);
        ArgumentNullException.ThrowIfNull(destinationFactors);
        if (!double.IsFinite(maximumLocalComponentError) || maximumLocalComponentError < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumLocalComponentError));
        if (destinationFactors.Count is < 1 or > SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
            throw new ArgumentOutOfRangeException(nameof(destinationFactors));
        if (!Enum.IsDefined(sourceWorldComposition)) throw new ArgumentException("Unknown source world arithmetic.", nameof(sourceWorldComposition));
        var factors = new SceneAffineMatrixEnvelope[destinationFactors.Count];
        for (var index = 0; index < factors.Length; index++)
            factors[index] = destinationFactors[index] ?? throw new ArgumentException("A factor is null.", nameof(destinationFactors));
        ParentIndex = parentIndex;
        SourceLocal = sourceLocal;
        MaximumLocalComponentError = maximumLocalComponentError;
        DestinationFactors = Array.AsReadOnly(factors);
        SourceWorldComposition = sourceWorldComposition;
    }

    /// <summary>The original parent identity, before helper nodes are inserted.</summary>
    public int? ParentIndex { get; }
    /// <summary>The source runtime local envelope.</summary>
    public SceneAffineMatrixEnvelope SourceLocal { get; }
    /// <summary>The supplied complete local-conversion error in component units, before hierarchy amplification.</summary>
    public double MaximumLocalComponentError { get; }
    /// <summary>Immutable child-to-parent factor envelopes, including any extra identity factors actually executed.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> DestinationFactors { get; }
    /// <summary>The qualified source world multiplication policy.</summary>
    public SceneWorldComposition SourceWorldComposition { get; }
}
