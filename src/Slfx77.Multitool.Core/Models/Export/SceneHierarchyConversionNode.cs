// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Describes one original node and the explicit destination factor chain replacing its local matrix.</summary>
/// <remarks>
///     The source enclosure contains actual local runtime matrices throughout the same parameter window as every other
///     node.
///     Local component errors bound the exact-real destination factor product minus that source local, including local
///     interpolation, retiming, storage and TRS construction. The certificate does not infer or prove this input claim.
///     Factors are row-vector ordered from child to parent. A two-factor replacement therefore represents child times
///     helper.
/// </remarks>
public sealed class SceneHierarchyConversionNode
{
    /// <summary>Retains one uniform local-conversion allowance, preserving the scalar contract for existing callers.</summary>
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
        : this(parentIndex, sourceLocal, maximumLocalComponentError, null, destinationFactors, sourceWorldComposition)
    {
    }

    /// <summary>Copies independently proved row-major component allowances without spreading one lane's error to another.</summary>
    /// <param name="parentIndex">An original node index or null for a root; ordering is unrestricted.</param>
    /// <param name="sourceLocal">Actual finite affine source local matrices over the common parameter window.</param>
    /// <param name="maximumLocalComponentErrors">Exactly sixteen finite nonnegative bounds; affine-border lanes must be zero.</param>
    /// <param name="destinationFactors">Actual local factor envelopes, including their local evaluation error.</param>
    /// <param name="sourceWorldComposition">The source parent's multiplication policy.</param>
    /// <exception cref="ArgumentNullException">The component allowances are null.</exception>
    /// <exception cref="ArgumentException">The lane count, affine border, factor or arithmetic policy is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A lane error or factor count is outside the supported finite domain.</exception>
    public SceneHierarchyConversionNode(int? parentIndex, SceneAffineMatrixEnvelope sourceLocal,
        IReadOnlyList<double> maximumLocalComponentErrors, IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors,
        SceneWorldComposition sourceWorldComposition = SceneWorldComposition.Standard)
        : this(parentIndex, sourceLocal, 0,
            maximumLocalComponentErrors ?? throw new ArgumentNullException(nameof(maximumLocalComponentErrors)),
            destinationFactors, sourceWorldComposition)
    {
    }

    /// <summary>Validates and freezes the shared scalar or per-component contract with one bounded allocation per buffer.</summary>
    /// <param name="parentIndex">Original parent identity.</param>
    /// <param name="sourceLocal">Actual local source envelope.</param>
    /// <param name="maximumLocalComponentError">The scalar allowance when no component list is supplied.</param>
    /// <param name="maximumLocalComponentErrors">Optional sixteen independently proved component bounds.</param>
    /// <param name="destinationFactors">Borrowed factor list, copied before publication.</param>
    /// <param name="sourceWorldComposition">Declared source multiplication policy.</param>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Structural affine-border errors must be exactly zero; a tolerance would permit an unproved perspective component.")]
    private SceneHierarchyConversionNode(int? parentIndex, SceneAffineMatrixEnvelope sourceLocal,
        double maximumLocalComponentError, IReadOnlyList<double>? maximumLocalComponentErrors,
        IReadOnlyList<SceneAffineMatrixEnvelope> destinationFactors, SceneWorldComposition sourceWorldComposition)
    {
        ArgumentNullException.ThrowIfNull(sourceLocal);
        ArgumentNullException.ThrowIfNull(destinationFactors);
        if (!double.IsFinite(maximumLocalComponentError) || maximumLocalComponentError < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumLocalComponentError));
        }

        if (destinationFactors.Count is < 1 or > SceneHierarchyArithmeticCertificate.MaximumFactorsPerNode)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationFactors));
        }

        if (!Enum.IsDefined(sourceWorldComposition))
        {
            throw new ArgumentException("Unknown source world arithmetic.", nameof(sourceWorldComposition));
        }

        if (maximumLocalComponentErrors is not null && maximumLocalComponentErrors.Count != 16)
        {
            throw new ArgumentException("A local matrix error contract requires exactly sixteen components.",
                nameof(maximumLocalComponentErrors));
        }

        var errors = new double[16];
        var maximum = 0d;
        for (var lane = 0; lane < errors.Length; lane++)
        {
            var error = maximumLocalComponentError;
            if ((lane & 3) == 3)
            {
                error = 0;
            }

            if (maximumLocalComponentErrors is not null)
            {
                error = maximumLocalComponentErrors[lane];
            }

            if (!double.IsFinite(error) || error < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumLocalComponentErrors),
                    "Local component errors must be finite and nonnegative.");
            }

            if ((lane & 3) == 3 && !error.Equals(0d))
            {
                throw new ArgumentException("Affine-border component errors must be zero.",
                    nameof(maximumLocalComponentErrors));
            }

            errors[lane] = error;
            maximum = Math.Max(maximum, error);
        }

        var factors = new SceneAffineMatrixEnvelope[destinationFactors.Count];
        for (var index = 0; index < factors.Length; index++)
        {
            factors[index] = destinationFactors[index] ??
                             throw new ArgumentException("A factor is null.", nameof(destinationFactors));
        }

        ParentIndex = parentIndex;
        SourceLocal = sourceLocal;
        MaximumLocalComponentError = maximumLocalComponentErrors is null ? maximumLocalComponentError : maximum;
        MaximumLocalComponentErrors = Array.AsReadOnly(errors);
        DestinationFactors = Array.AsReadOnly(factors);
        SourceWorldComposition = sourceWorldComposition;
    }

    /// <summary>The original parent identity, before helper nodes are inserted.</summary>
    public int? ParentIndex { get; }

    /// <summary>The source runtime local envelope.</summary>
    public SceneAffineMatrixEnvelope SourceLocal { get; }

    /// <summary>The largest supplied local-conversion error in component units, before hierarchy amplification.</summary>
    public double MaximumLocalComponentError { get; }

    /// <summary>The immutable sixteen row-major local-conversion bounds, with exact zero on the affine border.</summary>
    public IReadOnlyList<double> MaximumLocalComponentErrors { get; }

    /// <summary>Immutable child-to-parent factor envelopes, including any extra identity factors actually executed.</summary>
    public IReadOnlyList<SceneAffineMatrixEnvelope> DestinationFactors { get; }

    /// <summary>The qualified source world multiplication policy.</summary>
    public SceneWorldComposition SourceWorldComposition { get; }
}
