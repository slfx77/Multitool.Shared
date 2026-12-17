// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Separates source hierarchy arithmetic and destination conversion against a common source reference.</summary>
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
        double[] destinationErrors, SceneAffineMatrixEnvelope sourceDocumentWorld,
        double[] sourceDocumentArithmeticErrors,
        SceneAffineMatrixEnvelope sourceDocumentRuntimeWorld, SceneAffineMatrixEnvelope destinationRuntimeWorld)
        : this(referenceWorld, sourceArithmeticErrors, destinationErrors, sourceDocumentWorld,
            sourceDocumentArithmeticErrors,
            sourceDocumentRuntimeWorld, destinationRuntimeWorld, null)
    {
    }

    /// <summary>Retains optional direct runtime comparison evidence after the original source-plus-destination admission.</summary>
    /// <param name="referenceWorld">Unchanged exact-real hierarchy in comparison space.</param>
    /// <param name="sourceArithmeticErrors">Source comparison-space deviations from that reference.</param>
    /// <param name="destinationErrors">Destination comparison-space deviations from that reference.</param>
    /// <param name="sourceDocumentWorld">Exact-real original hierarchy before ideal output conversion.</param>
    /// <param name="sourceDocumentArithmeticErrors">Original source document-world arithmetic errors.</param>
    /// <param name="sourceDocumentRuntimeWorld">Complete actual source matrix image before ideal output conversion.</param>
    /// <param name="destinationRuntimeWorld">Complete actual destination matrix image in comparison space.</param>
    /// <param name="runtimeComparisonErrors">
    ///     Optional sixteen nonnegative finite actual source-to-destination bounds; invalid
    ///     evidence uses the original bound.
    /// </param>
    /// <exception cref="NotSupportedException">The original combined comparison-space error is not finite.</exception>
    /// <remarks>Optional direct bounds never replace reference-relative arrays or the original maximum's meaning.</remarks>
    internal SceneHierarchyNodeError(SceneAffineMatrixEnvelope referenceWorld, double[] sourceArithmeticErrors,
        double[] destinationErrors, SceneAffineMatrixEnvelope sourceDocumentWorld,
        double[] sourceDocumentArithmeticErrors,
        SceneAffineMatrixEnvelope sourceDocumentRuntimeWorld, SceneAffineMatrixEnvelope destinationRuntimeWorld,
        double[]? runtimeComparisonErrors)
        : this(referenceWorld, sourceArithmeticErrors, destinationErrors, sourceDocumentWorld,
            sourceDocumentArithmeticErrors,
            sourceDocumentRuntimeWorld, destinationRuntimeWorld, runtimeComparisonErrors, null)
    {
    }

    /// <summary>Retains optional point-contracted phase evidence without changing any original matrix evidence or admission.</summary>
    /// <param name="referenceWorld">Unchanged exact-real hierarchy in comparison space.</param>
    /// <param name="sourceArithmeticErrors">Original source comparison-space deviations.</param>
    /// <param name="destinationErrors">Original destination comparison-space deviations.</param>
    /// <param name="sourceDocumentWorld">Original exact-real hierarchy before output conversion.</param>
    /// <param name="sourceDocumentArithmeticErrors">Original source document-world deviations.</param>
    /// <param name="sourceDocumentRuntimeWorld">Actual stored source world image.</param>
    /// <param name="destinationRuntimeWorld">Actual stored destination world image.</param>
    /// <param name="runtimeComparisonErrors">Optional direct matrix bounds with the original finite fallback.</param>
    /// <param name="pointComparison">Immutable optional local recurrence for this exact hierarchy phase.</param>
    /// <exception cref="NotSupportedException">The original source-plus-destination admission is not finite.</exception>
    /// <remarks>
    ///     Only after the original admission and matrix minima complete does the optional point recurrence
    ///     receive a private snapshot of those final comparison bounds for intermediate hierarchy cuts.
    /// </remarks>
    internal SceneHierarchyNodeError(SceneAffineMatrixEnvelope referenceWorld, double[] sourceArithmeticErrors,
        double[] destinationErrors, SceneAffineMatrixEnvelope sourceDocumentWorld,
        double[] sourceDocumentArithmeticErrors,
        SceneAffineMatrixEnvelope sourceDocumentRuntimeWorld, SceneAffineMatrixEnvelope destinationRuntimeWorld,
        double[]? runtimeComparisonErrors, SceneHierarchyPointComparison? pointComparison)
    {
        ReferenceWorld = referenceWorld;
        SourceArithmeticErrors = Array.AsReadOnly(sourceArithmeticErrors);
        DestinationErrors = Array.AsReadOnly(destinationErrors);
        SourceDocumentWorld = sourceDocumentWorld;
        SourceDocumentRuntimeWorld = sourceDocumentRuntimeWorld;
        DestinationRuntimeWorld = destinationRuntimeWorld;
        SourceDocumentArithmeticErrors = ReferenceEquals(sourceDocumentArithmeticErrors, sourceArithmeticErrors)
            ? SourceArithmeticErrors
            : Array.AsReadOnly(sourceDocumentArithmeticErrors);
        var comparison = new double[16];
        for (var index = 0; index < comparison.Length; index++)
        {
            comparison[index] = SceneHierarchyArithmetic.Sum(sourceArithmeticErrors[index], destinationErrors[index]);
            MaximumAbsoluteComponentError = Math.Max(MaximumAbsoluteComponentError, comparison[index]);
        }

        if (!double.IsFinite(MaximumAbsoluteComponentError))
        {
            throw new NotSupportedException("The combined hierarchy error has no finite comparison-space bound.");
        }

        if (runtimeComparisonErrors is { Length: 16 } &&
            runtimeComparisonErrors.All(static value => double.IsFinite(value) && value >= 0))
        {
            for (var index = 0; index < comparison.Length; index++)
            {
                comparison[index] = Math.Min(comparison[index], runtimeComparisonErrors[index]);
            }
        }

        RuntimeComparisonErrors = Array.AsReadOnly(comparison);
        PointComparison = pointComparison?.WithCompletedMatrixComparison(comparison);
    }

    /// <summary>
    ///     The exact-real source hierarchy or authoritative stored-world snapshot, followed by ideal output conversion
    ///     when supplied.
    /// </summary>
    public SceneAffineMatrixEnvelope ReferenceWorld { get; }

    /// <summary>
    ///     Sixteen source-versus-reference errors in comparison space, including ideal output amplification when
    ///     supplied.
    /// </summary>
    public IReadOnlyList<double> SourceArithmeticErrors { get; }

    /// <summary>Sixteen absolute destination-versus-reference errors, including conversion and all executed factor products.</summary>
    public IReadOnlyList<double> DestinationErrors { get; }

    /// <summary>The exact-real original hierarchy or authoritative stored-world snapshot before output conversion.</summary>
    public SceneAffineMatrixEnvelope SourceDocumentWorld { get; }

    /// <summary>Sixteen native or standard source document-world arithmetic errors, unaffected by destination output roots.</summary>
    public IReadOnlyList<double> SourceDocumentArithmeticErrors { get; }

    /// <summary>Actual stored source world image retained independently of the common exact-real reference.</summary>
    internal SceneAffineMatrixEnvelope SourceDocumentRuntimeWorld { get; }

    /// <summary>
    ///     Actual stored destination world image, retaining asymmetric component intervals through descendants and skin
    ///     palettes.
    /// </summary>
    public SceneAffineMatrixEnvelope DestinationRuntimeWorld { get; }

    /// <summary>
    ///     Sixteen direct actual destination-minus-source comparison-space bounds, retaining the shared hierarchy dependency.
    ///     Source ideal output conversion is included; absent optional evidence uses the unchanged source-plus-destination
    ///     sum.
    /// </summary>
    internal IReadOnlyList<double> RuntimeComparisonErrors { get; }

    /// <summary>Optional immutable bounded parent recurrence, queried only after original skin arithmetic admission.</summary>
    internal SceneHierarchyPointComparison? PointComparison { get; }

    /// <summary>Separate destination-minus-reference recurrence; never substitutes generic source runtime comparison.</summary>
    internal SceneHierarchyPointComparison? DestinationPointComparison { get; init; }

    /// <summary>Maximum optional destination point-contraction node visits for this exact reference, or zero when unavailable.</summary>
    /// <remarks>
    ///     Callers with cumulative work accounting reserve this amount per active influence before requesting a skin
    ///     proof.
    /// </remarks>
    public int DestinationPointComparisonWork => DestinationPointComparison?.Depth ?? 0;

    /// <summary>
    ///     Maximum outward source-plus-destination component error; it bounds the two executions by the triangle
    ///     inequality.
    /// </summary>
    public double MaximumAbsoluteComponentError { get; }

    /// <summary>
    ///     Bounds the destination-minus-reference displacement of one exact node-local point through the contracted
    ///     ancestor chain.
    /// </summary>
    /// <param name="localPoint">
    ///     Four finite exact-real coordinate intervals in this node's local space; the fourth must be
    ///     exactly one.
    /// </param>
    /// <param name="output">The exact phase output owner used by this hierarchy; another owner cannot borrow the evidence.</param>
    /// <param name="errors">Exactly three caller-owned comparison-space lanes, written only when the whole query succeeds.</param>
    /// <param name="cancellationToken">Cancellation before traversal, at every bounded step and before publication.</param>
    /// <returns>Whether the recurrence published three finite nonnegative bounds; false leaves the lanes unchanged.</returns>
    /// <remarks>
    ///     This is the same destination-only recurrence skinned point witnesses use: the destination image equals the
    ///     reference world plus a difference whose magnitude, for this point, is at most the published lanes. It is
    ///     unavailable
    ///     when the ancestor chain was too deep, incomplete or nonfinite, and the caller must then keep its interval image.
    /// </remarks>
    public bool TryContractDestinationPoint(ReadOnlySpan<SceneClockInterval> localPoint,
        SceneHierarchyOutputTransform? output,
        Span<double> errors, CancellationToken cancellationToken = default)
    {
        return DestinationPointComparison is { } comparison &&
               comparison.MatchesDestinationReference(ReferenceWorld, output) &&
               comparison.TryEnclose(localPoint, output, errors, cancellationToken);
    }
}
