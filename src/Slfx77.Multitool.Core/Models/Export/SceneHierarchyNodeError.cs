// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates source hierarchy arithmetic and destination conversion against a common exact-real hierarchy.</summary>
/// <remarks>This is matrix-component evidence, not a skinning, vertex-displacement, normal or pixel-error certificate.</remarks>
public sealed class SceneHierarchyNodeError
{
    /// <summary>Publishes completed private evidence arrays after all finite-range checks.</summary>
    /// <param name="referenceWorld">Exact-real hierarchy in the requested comparison space.</param>
    /// <param name="sourceArithmeticErrors">Source comparison-space world versus reference errors by component.</param>
    /// <param name="destinationErrors">Destination world versus reference errors by component.</param>
    /// <param name="sourceDocumentWorld">Exact-real original hierarchy before any output transform.</param>
    /// <param name="sourceDocumentArithmeticErrors">Source document-world arithmetic errors before ideal output conversion.</param>
    /// <param name="sourceDocumentRuntimeWorld">Complete actual source matrix image before ideal output conversion.</param>
    /// <param name="destinationRuntimeWorld">Complete actual destination matrix image, including its executed output root.</param>
    /// <exception cref="NotSupportedException">The combined comparison-space error cannot be bounded finitely.</exception>
    internal SceneHierarchyNodeError(SceneAffineMatrixEnvelope referenceWorld, double[] sourceArithmeticErrors,
        double[] destinationErrors, SceneAffineMatrixEnvelope sourceDocumentWorld, double[] sourceDocumentArithmeticErrors,
        SceneAffineMatrixEnvelope sourceDocumentRuntimeWorld, SceneAffineMatrixEnvelope destinationRuntimeWorld)
    {
        ReferenceWorld = referenceWorld;
        SourceArithmeticErrors = Array.AsReadOnly(sourceArithmeticErrors);
        DestinationErrors = Array.AsReadOnly(destinationErrors);
        SourceDocumentWorld = sourceDocumentWorld;
        SourceDocumentRuntimeWorld = sourceDocumentRuntimeWorld;
        DestinationRuntimeWorld = destinationRuntimeWorld;
        SourceDocumentArithmeticErrors = ReferenceEquals(sourceDocumentArithmeticErrors, sourceArithmeticErrors)
            ? SourceArithmeticErrors : Array.AsReadOnly(sourceDocumentArithmeticErrors);
        for (var index = 0; index < 16; index++)
            MaximumAbsoluteComponentError = Math.Max(MaximumAbsoluteComponentError,
                SceneHierarchyArithmetic.Sum(sourceArithmeticErrors[index], destinationErrors[index]));
        if (!double.IsFinite(MaximumAbsoluteComponentError))
            throw new NotSupportedException("The combined hierarchy error has no finite comparison-space bound.");
    }

    /// <summary>Exact-real source-local hierarchy, postmultiplied by the ideal output transform when supplied.</summary>
    public SceneAffineMatrixEnvelope ReferenceWorld { get; }
    /// <summary>Sixteen source-versus-reference errors in comparison space, including ideal output amplification when supplied.</summary>
    public IReadOnlyList<double> SourceArithmeticErrors { get; }
    /// <summary>Sixteen absolute destination-versus-reference errors, including conversion and all executed factor products.</summary>
    public IReadOnlyList<double> DestinationErrors { get; }
    /// <summary>Exact-real original hierarchy before output conversion; qualified source parent arithmetic uses this space.</summary>
    public SceneAffineMatrixEnvelope SourceDocumentWorld { get; }
    /// <summary>Sixteen native or standard source document-world arithmetic errors, unaffected by destination output roots.</summary>
    public IReadOnlyList<double> SourceDocumentArithmeticErrors { get; }
    /// <summary>Actual stored source world image retained independently of the common exact-real reference.</summary>
    internal SceneAffineMatrixEnvelope SourceDocumentRuntimeWorld { get; }
    /// <summary>Actual stored destination world image, retaining asymmetric component intervals through descendants and skin palettes.</summary>
    internal SceneAffineMatrixEnvelope DestinationRuntimeWorld { get; }
    /// <summary>Maximum outward source-plus-destination component error; it bounds the two executions by the triangle inequality.</summary>
    public double MaximumAbsoluteComponentError { get; }
}
