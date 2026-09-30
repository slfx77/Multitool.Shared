// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates source hierarchy arithmetic and destination conversion against a common exact-real hierarchy.</summary>
/// <remarks>This is matrix-component evidence, not a skinning, vertex-displacement, normal or pixel-error certificate.</remarks>
public sealed class SceneHierarchyNodeError
{
    /// <summary>Publishes completed private evidence arrays after all finite-range checks.</summary>
    /// <param name="referenceWorld">Exact-real source-local hierarchy enclosure.</param>
    /// <param name="sourceArithmeticErrors">Source world versus reference errors by component.</param>
    /// <param name="destinationErrors">Destination world versus reference errors by component.</param>
    internal SceneHierarchyNodeError(SceneAffineMatrixEnvelope referenceWorld, double[] sourceArithmeticErrors,
        double[] destinationErrors)
    {
        ReferenceWorld = referenceWorld;
        SourceArithmeticErrors = Array.AsReadOnly(sourceArithmeticErrors);
        DestinationErrors = Array.AsReadOnly(destinationErrors);
        for (var index = 0; index < 16; index++)
            MaximumAbsoluteComponentError = Math.Max(MaximumAbsoluteComponentError,
                SceneHierarchyArithmetic.Sum(sourceArithmeticErrors[index], destinationErrors[index]));
    }

    /// <summary>Exact-real composition of actual source locals; native parent rounding is recorded separately.</summary>
    public SceneAffineMatrixEnvelope ReferenceWorld { get; }
    /// <summary>Sixteen absolute source-versus-reference component errors, with exact affine-border zeros.</summary>
    public IReadOnlyList<double> SourceArithmeticErrors { get; }
    /// <summary>Sixteen absolute destination-versus-reference errors, including conversion and all executed factor products.</summary>
    public IReadOnlyList<double> DestinationErrors { get; }
    /// <summary>Maximum outward source-plus-destination component error; it bounds the two executions by the triangle inequality.</summary>
    public double MaximumAbsoluteComponentError { get; }
}
