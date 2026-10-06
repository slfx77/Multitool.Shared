// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneDirectionTransportArithmetic;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies normal and forward tangent directions from correlated affine-map evidence.</summary>
/// <remarks>
/// Source normals use the managed evaluator's scaled binary64 cofactors, determinant sign, scaled normalization and
/// final Float32 store. Source tangents and signed cross products use binary64 forward transport and one Float32 store,
/// without premature normalization or Gram-Schmidt. The destination profile uses the corresponding scaled-cofactor
/// normal algorithm in binary32, correctly rounded sqrt/division, and binary32 raw-cross/forward transport. Round-to-nearest,
/// gradual underflow and three-product/two-add reduction (or fused operations removing rounding) are premises; approximate
/// reciprocal/rsqrt, arbitrary shader inverses, FTZ/DAZ, pixels and mixing are not qualified. Supplied matrix errors must
/// already include hierarchy, inverse binds, all skin weights and map accumulation as applicable. Authored and written
/// direction inputs remain distinct. Broad animated intervals are supported when determinant and direction floors are
/// proved; unresolved intervals require subdivision or an explicit unsupported report. Work and auxiliary space are O(1).
/// EncloseStoredNormal instead accepts one completed source normal store; it makes no source-map or continuous-source claim.
/// EncloseStoredNormalRange accepts complete stored-source component ranges; their derivation and common source/destination
/// time domain remain caller premises. Neither entry substitutes inverse-transpose arithmetic for source deformation.
/// EncloseStoredNormalPair compares two completed stores with optional ideal coordinate conversions; it makes no claim
/// about the arithmetic that produced either store or about a destination shader's normal transport.
/// EncloseWithStoredNormal retains original source-map execution and admits a complete destination local stored-normal
/// box. Its derivation is a caller premise; subsequent destination transport remains conditional on DestinationRuntimeProfile.
/// </remarks>
[SuppressMessage("Sonar", "S107", Justification = "The numeric overloads keep original/written vectors, source/destination evidence, output ownership and cancellation explicit; forwarding overloads preserve those distinct contracts.")]
public static class SceneDirectionTransportCertificate
{
    /// <summary>Names the explicitly qualified destination direction-arithmetic premises.</summary>
    public const string DestinationRuntimeProfile = "binary32-scaled-cofactor-normal-raw-forward-basis-gradual-v1";
    /// <summary>The source evaluator's exclusive reciprocal infinity-condition threshold, 2^-40.</summary>
    public const double DefaultMinimumReciprocalCondition = 1d / 1099511627776;

    /// <summary>Compares one completed source normal store with qualified destination inverse-transpose normalization.</summary>
    /// <param name="sourceDocumentNormal">The actual finite nonzero stored source normal, before ideal output conversion.</param>
    /// <param name="destinationReference">Exact-real destination map envelope already in comparison space, including its output root.</param>
    /// <param name="destinationErrors">Sixteen complete destination-versus-reference errors, including root and map accumulation.</param>
    /// <param name="destinationNormal">The actual finite nonzero local normal written to the destination.</param>
    /// <param name="output">Optional ideal normal-space conversion applied after the source store; no Float32 store is moved across it.</param>
    /// <param name="minimumReciprocalCondition">Exclusive destination reciprocal infinity-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels bounded stages and final publication.</param>
    /// <returns>Original source amplitude, ideal directional difference and separate destination arithmetic evidence.</returns>
    /// <exception cref="ArgumentException">An error-array shape or affine-border error is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A vector, error or condition threshold is invalid.</exception>
    /// <exception cref="NotSupportedException">The destination or ideal output conversion has no finite nonzero-direction proof.</exception>
    /// <remarks>
    /// This entry makes no assumption about how the source vector was produced: its source map may be singular.
    /// It retains source document-space amplitude without claiming destination amplitude preservation. The caller owns
    /// the destination's comparison-space envelope and complete error evidence; no source-map equality is implied.
    /// Destination arithmetic uses DestinationRuntimeProfile. No tangent, animation-window source, arbitrary inverse,
    /// approximate reciprocal-square-root or flush-to-zero execution is qualified by this single stored-vector proof.
    /// </remarks>
    public static SceneStoredNormalError EncloseStoredNormal(Vector3 sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, IReadOnlyList<double> destinationErrors, Vector3 destinationNormal,
        SceneHierarchyOutputTransform? output = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destinationReference);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateErrors(destinationErrors);
        ValidateVector(sourceDocumentNormal);
        ValidateVector(destinationNormal);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        var destination = Arithmetic.Evaluate(destinationReference, destinationErrors, destinationNormal, null, true,
            minimumReciprocalCondition);
        cancellationToken.ThrowIfCancellationRequested();
        ReadOnlySpan<SceneClockInterval> source =
            [SceneClockInterval.Exact(sourceDocumentNormal.X), SceneClockInterval.Exact(sourceDocumentNormal.Y),
                SceneClockInterval.Exact(sourceDocumentNormal.Z)];
        var comparison = Arithmetic.CompareStoredNormalRange(source, destinationReference, destinationNormal,
            output?.IdealSourceTransform);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneStoredNormalError(sourceDocumentNormal, comparison.SourceLength, comparison.Degrees,
            destination.Normal, destination.Condition, destination.Sign);
    }

    /// <summary>Prepares reusable map-only work for complete stored-normal range comparisons.</summary>
    /// <param name="destinationReference">The immutable destination map covering the caller's complete common window.</param>
    /// <param name="destinationErrors">Sixteen complete map errors, consumed without retaining the caller's collection.</param>
    /// <param name="output">The exact optional ideal source output context after source storage.</param>
    /// <param name="minimumReciprocalCondition">Exclusive finite runtime condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels before preparation, between bounded stages and before publication.</param>
    /// <returns>One immutable completed preparation; no normal vector or angular bound is cached or admitted.</returns>
    /// <exception cref="ArgumentNullException">The map or error collection is null.</exception>
    /// <exception cref="ArgumentException">Error cardinality or affine-border errors are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An error or condition threshold is invalid.</exception>
    /// <exception cref="NotSupportedException">Map finiteness, determinant sign or runtime condition cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of any preparation.</exception>
    /// <remarks>Only the existing scaled-map, cofactor, determinant, condition and ideal-map work is retained.
    /// Operation order and runtime profile remain unchanged. The caller must not mutate errors during this call;
    /// later mutation cannot affect the owned preparation. Map/output owners are immutable and borrowed.
    /// Work and storage are O(1); cache owners must reserve SceneStoredNormalPreparation.MaximumRetainedBytes
    /// for each retained preparation. Original APIs remain independent unprepared evaluation paths.</remarks>
    public static SceneStoredNormalPreparation PrepareStoredNormalRange(SceneAffineMatrixEnvelope destinationReference,
        IReadOnlyList<double> destinationErrors, SceneHierarchyOutputTransform? output = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destinationReference);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateErrors(destinationErrors);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        var runtime = Arithmetic.PrepareStoredNormalMap(destinationReference, destinationErrors, minimumReciprocalCondition);
        cancellationToken.ThrowIfCancellationRequested();
        var sourceIdeal = output is null ? null : Arithmetic.PrepareIdealNormal(output.IdealSourceTransform);
        cancellationToken.ThrowIfCancellationRequested();
        var destinationIdeal = Arithmetic.PrepareIdealNormal(destinationReference);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneStoredNormalPreparation(destinationReference, output, minimumReciprocalCondition,
            runtime, destinationIdeal, sourceIdeal);
    }

    /// <summary>Compares complete stored source normal ranges with the qualified destination normal execution.</summary>
    /// <param name="sourceDocumentNormal">Three finite Float32-bounded component envelopes after original source deformation and storage.</param>
    /// <param name="destinationReference">Destination map envelope in comparison space over the same source/output time domain.</param>
    /// <param name="destinationErrors">Sixteen complete destination map errors against that reference, including hierarchy and output.</param>
    /// <param name="destinationNormal">The finite nonzero local normal actually written to the destination.</param>
    /// <param name="output">Optional ideal normal-space conversion applied after source storage, without moving a store across it.</param>
    /// <param name="minimumReciprocalCondition">Exclusive destination reciprocal infinity-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels bounded stages and final publication.</param>
    /// <returns>Immutable original source ranges and amplitude, ideal angular difference, and separate destination arithmetic bounds.</returns>
    /// <exception cref="ArgumentNullException">A required reference or collection is null.</exception>
    /// <exception cref="ArgumentException">A collection shape or destination affine-border error is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A source range, written vector, error or condition threshold is invalid.</exception>
    /// <exception cref="NotSupportedException">A complete nonzero source direction or qualified destination execution cannot be proved.</exception>
    /// <remarks>The caller must enclose every reached source store, including its clocks and deformation schedule, over the
    /// same domain as the destination. No source-map inversion, unit-length projection or source/destination correlation
    /// is assumed. Independent ranges can be conservative; narrow the common window when needed. This does not certify
    /// source-domain definedness, tangent transport, arbitrary shader arithmetic, lighting or pixels. Work and space are O(1).</remarks>
    public static SceneStoredNormalRangeError EncloseStoredNormalRange(IReadOnlyList<SceneClockInterval> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, IReadOnlyList<double> destinationErrors, Vector3 destinationNormal,
        SceneHierarchyOutputTransform? output = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceDocumentNormal);
        ArgumentNullException.ThrowIfNull(destinationReference);
        cancellationToken.ThrowIfCancellationRequested();
        var source = CopyStoredNormalRange(sourceDocumentNormal, nameof(sourceDocumentNormal));
        ValidateErrors(destinationErrors);
        ValidateVector(destinationNormal);
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        ReadOnlySpan<SceneClockInterval> written =
            [SceneClockInterval.Exact(destinationNormal.X), SceneClockInterval.Exact(destinationNormal.Y),
                SceneClockInterval.Exact(destinationNormal.Z)];
        return EncloseStoredNormalRangeCore(source, destinationReference, destinationErrors, written, output,
            minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Compares completed source normal ranges with qualified transport of destination local normal ranges.</summary>
    /// <param name="sourceDocumentNormal">Three finite Float32-bounded component envelopes after original source deformation and storage.</param>
    /// <param name="destinationReference">Destination map envelope in comparison space over the same source/output time domain.</param>
    /// <param name="destinationErrors">Sixteen complete destination map errors against that reference, including hierarchy and output.</param>
    /// <param name="destinationNormal">Three finite Float32-bounded local normal envelopes after all destination morph accumulation and stores.</param>
    /// <param name="output">Optional ideal normal-space conversion applied after source storage, without moving a store across it.</param>
    /// <param name="minimumReciprocalCondition">Exclusive destination reciprocal infinity-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels bounded stages and final publication.</param>
    /// <returns>Immutable original source ranges and amplitude, ideal angular difference, and separate destination arithmetic bounds.</returns>
    /// <exception cref="ArgumentNullException">A required reference or collection is null.</exception>
    /// <exception cref="ArgumentException">A collection shape or destination affine-border error is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component range, error or condition threshold is invalid.</exception>
    /// <exception cref="NotSupportedException">A complete nonzero direction or qualified destination execution cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    /// The caller must enclose all reached stores on both sides over the same time domain, including destination morph
    /// interpolation, accumulation and rounding. This method neither derives those local normal stores nor charges an
    /// additional input store. Subsequent destination transport uses DestinationRuntimeProfile. Source ranges remain
    /// authoritative: no source inverse transpose, unit projection or source/destination correlation is substituted.
    /// Independent boxes can require narrower windows. No lighting or pixel equivalence is claimed. Work and space are O(1).
    /// </remarks>
    public static SceneStoredNormalRangeError EncloseStoredNormalRange(IReadOnlyList<SceneClockInterval> sourceDocumentNormal,
        SceneAffineMatrixEnvelope destinationReference, IReadOnlyList<double> destinationErrors,
        IReadOnlyList<SceneClockInterval> destinationNormal, SceneHierarchyOutputTransform? output = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceDocumentNormal);
        ArgumentNullException.ThrowIfNull(destinationReference);
        ArgumentNullException.ThrowIfNull(destinationNormal);
        cancellationToken.ThrowIfCancellationRequested();
        var source = CopyStoredNormalRange(sourceDocumentNormal, nameof(sourceDocumentNormal));
        ValidateErrors(destinationErrors);
        var written = CopyStoredNormalRange(destinationNormal, nameof(destinationNormal));
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        return EncloseStoredNormalRangeCore(source, destinationReference, destinationErrors, written, output,
            minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Compares complete stored normal ranges using already admitted immutable map preparation.</summary>
    /// <param name="sourceDocumentNormal">Three original finite Float32-bounded source stores before ideal output conversion.</param>
    /// <param name="preparation">The completed destination map, errors, output and arithmetic-profile owner for this phase.</param>
    /// <param name="destinationNormal">Three completed finite Float32-bounded destination local normal stores.</param>
    /// <param name="cancellationToken">Cancels before validation, between bounded stages and before publication.</param>
    /// <returns>The same source amplitude, ideal angle, arithmetic radius, condition and sign as unprepared evaluation.</returns>
    /// <exception cref="ArgumentNullException">The preparation or either component collection is null.</exception>
    /// <exception cref="ArgumentException">A component collection has invalid cardinality.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component range is invalid or outside the finite Float32 domain.</exception>
    /// <exception cref="NotSupportedException">A complete nonzero direction or finite vector execution cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents publication of a result, including on reuse.</exception>
    /// <remarks>All input overflow, transport, source-length, normalization and angular checks still execute per call.
    /// Preparation establishes no vector definedness or source-domain correspondence; the caller must provide stores
    /// from the same window and output phase covered by its map. Work and per-result owned storage remain O(1).
    /// Failed or canceled evaluation leaves the immutable preparation unchanged and publishes no partial result.</remarks>
    public static SceneStoredNormalRangeError EncloseStoredNormalRange(IReadOnlyList<SceneClockInterval> sourceDocumentNormal,
        SceneStoredNormalPreparation preparation, IReadOnlyList<SceneClockInterval> destinationNormal,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceDocumentNormal);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(destinationNormal);
        cancellationToken.ThrowIfCancellationRequested();
        var source = CopyStoredNormalRange(sourceDocumentNormal, nameof(sourceDocumentNormal));
        var written = CopyStoredNormalRange(destinationNormal, nameof(destinationNormal));
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Arithmetic.EvaluateStoredNormal(preparation.Runtime, written);
        cancellationToken.ThrowIfCancellationRequested();
        var comparison = Arithmetic.CompareStoredNormalRange(source, preparation, written);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneStoredNormalRangeError(Array.AsReadOnly(source), comparison.SourceLength, comparison.Degrees,
            destination.Normal, destination.Condition, destination.Sign);
    }

    /// <summary>Shares source-store comparison and the unchanged destination profile for point and interval local normals.</summary>
    /// <param name="source">Owned validated source-store component array.</param>
    /// <param name="destinationReference">Validated comparison-space destination map envelope.</param>
    /// <param name="destinationErrors">Validated complete destination map errors.</param>
    /// <param name="written">Validated destination local normal stores, without another input rounding step.</param>
    /// <param name="output">Optional ideal source conversion after storage.</param>
    /// <param name="minimumReciprocalCondition">Validated exclusive destination condition threshold.</param>
    /// <param name="cancellationToken">Cancels before arithmetic, between stages and before publication.</param>
    /// <returns>Stored source evidence and the independently charged destination normal transport bound.</returns>
    private static SceneStoredNormalRangeError EncloseStoredNormalRangeCore(SceneClockInterval[] source,
        SceneAffineMatrixEnvelope destinationReference, IReadOnlyList<double> destinationErrors,
        ReadOnlySpan<SceneClockInterval> written, SceneHierarchyOutputTransform? output,
        double minimumReciprocalCondition, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Arithmetic.EvaluateStoredNormal(destinationReference, destinationErrors, written,
            minimumReciprocalCondition);
        cancellationToken.ThrowIfCancellationRequested();
        var comparison = Arithmetic.CompareStoredNormalRange(source, destinationReference, written,
            output?.IdealSourceTransform);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneStoredNormalRangeError(Array.AsReadOnly(source), comparison.SourceLength, comparison.Degrees,
            destination.Normal, destination.Condition, destination.Sign);
    }

    /// <summary>Compares two complete stored normal boxes after optional ideal coordinate conversions.</summary>
    /// <param name="sourceDocumentNormal">Three finite Float32-bounded components after the completed source document-space store.</param>
    /// <param name="destinationObjectNormal">Three finite Float32-bounded components after the completed destination object-space store.</param>
    /// <param name="sourceToComparison">Optional ideal inverse-transpose conversion from source document space to comparison space.</param>
    /// <param name="destinationToComparison">Optional ideal inverse-transpose conversion from destination object space to comparison space.</param>
    /// <param name="cancellationToken">Cancels before bounded stages and final publication.</param>
    /// <returns>Immutable original boxes and lengths, plus a conservative comparison-space angular bound or an explicit both-zero result.</returns>
    /// <exception cref="ArgumentNullException">Either required component collection is null.</exception>
    /// <exception cref="ArgumentException">Either component collection does not contain exactly three entries.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component interval is unordered, nonfinite or outside the finite Float32 range.</exception>
    /// <exception cref="NotSupportedException">A nonzero direction or a supplied ideal map's invariant nonzero determinant cannot be proved.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before publication.</exception>
    /// <remarks>
    /// The caller must enclose every completed source and destination store over the same domain, including all execution
    /// error. The boxes and optional maps are treated independently, without an assumed time or component correlation.
    /// Maps change only the ideal comparison coordinates; they do not qualify shader, normalization or deformation arithmetic.
    /// Both original amplitudes remain unchanged. Exactly zero boxes produce BothZero with zero lengths and zero maximum
    /// error as a stored-zero agreement, not as defined directions. Any other zero-inclusive box requires caller subdivision
    /// or an unsupported report. Supplied maps must remain provably invertible even for the both-zero case. Work and space are O(1).
    /// </remarks>
    public static SceneStoredNormalPairError EncloseStoredNormalPair(IReadOnlyList<SceneClockInterval> sourceDocumentNormal,
        IReadOnlyList<SceneClockInterval> destinationObjectNormal, SceneAffineMatrixEnvelope? sourceToComparison = null,
        SceneAffineMatrixEnvelope? destinationToComparison = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceDocumentNormal);
        ArgumentNullException.ThrowIfNull(destinationObjectNormal);
        cancellationToken.ThrowIfCancellationRequested();
        var source = CopyStoredNormalRange(sourceDocumentNormal, nameof(sourceDocumentNormal));
        var destination = CopyStoredNormalRange(destinationObjectNormal, nameof(destinationObjectNormal));
        cancellationToken.ThrowIfCancellationRequested();
        var comparison = Arithmetic.CompareStoredNormalPair(source, destination, sourceToComparison, destinationToComparison);
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneStoredNormalPairError(Array.AsReadOnly(source), Array.AsReadOnly(destination),
            comparison.SourceLength, comparison.DestinationLength, comparison.BothZero, comparison.Degrees);
    }

    /// <summary>Bounds two actual maps against the same correlated affine reference in one coordinate space.</summary>
    /// <param name="reference">Common exact-real affine-map envelope.</param><param name="sourceErrors">Sixteen source-versus-reference errors.</param>
    /// <param name="destinationErrors">Sixteen destination-versus-reference errors.</param><param name="normal">Original finite nonzero normal.</param>
    /// <param name="tangent">Optional original tangent XYZ and exact handedness +/-1.</param>
    /// <param name="destinationNormal">Actually written normal, or the original when null.</param>
    /// <param name="destinationTangent">Actually written tangent, or the original when null.</param>
    /// <param name="minimumReciprocalCondition">Exclusive finite condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels before bounded stages and before publication.</param>
    /// <returns>Separate source/destination angular radii and complete normal/tangent-basis differences.</returns>
    /// <exception cref="ArgumentException">A shape, affine-border error or tangent declaration is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A numeric input is invalid or nonfinite.</exception>
    /// <exception cref="NotSupportedException">The determinant, runtime condition or nonzero direction cannot be certified.</exception>
    public static SceneDirectionTransportError Enclose(SceneAffineMatrixEnvelope reference,
        IReadOnlyList<double> sourceErrors, IReadOnlyList<double> destinationErrors, Vector3 normal,
        Vector4? tangent = null, Vector3? destinationNormal = null, Vector4? destinationTangent = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default) => Enclose(reference, sourceErrors, reference, destinationErrors,
        normal, tangent, null, destinationNormal, destinationTangent, minimumReciprocalCondition, cancellationToken);

    /// <summary>Retains source direction evaluation before ideal output conversion and target evaluation in comparison space.</summary>
    /// <param name="hierarchy">Completed rigid hierarchy evidence in both coordinate spaces.</param>
    /// <param name="normal">Original finite nonzero normal.</param><param name="tangent">Optional original raw tangent and sign.</param>
    /// <param name="output">The identical ideal output context used by the hierarchy, or null.</param>
    /// <param name="destinationNormal">Actually written normal, or the original when null.</param>
    /// <param name="destinationTangent">Actually written tangent, or the original when null.</param>
    /// <param name="minimumReciprocalCondition">Exclusive reciprocal-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels before bounded stages and publication.</param>
    /// <returns>Comparison-space angular errors without moving source Float32 storage across the output transform.</returns>
    public static SceneDirectionTransportError Enclose(SceneHierarchyNodeError hierarchy, Vector3 normal,
        Vector4? tangent = null, SceneHierarchyOutputTransform? output = null, Vector3? destinationNormal = null,
        Vector4? destinationTangent = null, double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        return Enclose(hierarchy.SourceDocumentWorld, hierarchy.SourceDocumentArithmeticErrors,
            hierarchy.ReferenceWorld, hierarchy.DestinationErrors, normal, tangent, output, destinationNormal,
            destinationTangent, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Reuses complete blended-map evidence without moving source direction rounding after output conversion.</summary>
    /// <param name="map">The all-influence source and target map evidence from skin preparation.</param>
    /// <param name="normal">Original finite nonzero normal.</param><param name="tangent">Optional original tangent and sign.</param>
    /// <param name="output">The exact ideal output context used by the skin certificate.</param>
    /// <param name="destinationNormal">Actually written normal, or the original when null.</param>
    /// <param name="destinationTangent">Actually written tangent, or the original when null.</param>
    /// <param name="minimumReciprocalCondition">Exclusive reciprocal infinity-condition threshold.</param>
    /// <param name="cancellationToken">Cancels bounded stages and publication.</param>
    /// <returns>Complete normal and optional forward-basis angular evidence.</returns>
    public static SceneDirectionTransportError Enclose(SceneSkinLinearMapEvidence map, Vector3 normal,
        Vector4? tangent = null, SceneHierarchyOutputTransform? output = null, Vector3? destinationNormal = null,
        Vector4? destinationTangent = null, double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(map);
        return Enclose(map.SourceDocumentReference, map.SourceDocumentErrors, map.Reference, map.DestinationErrors,
            normal, tangent, output, destinationNormal, destinationTangent, minimumReciprocalCondition, cancellationToken);
    }

    /// <summary>Accepts generalized complete maps, including all-slot skin blends, while preserving source output order.</summary>
    /// <param name="sourceDocumentReference">Exact-real original complete map, before ideal output conversion.</param>
    /// <param name="sourceDocumentErrors">Sixteen source map errors before output conversion; accumulation is caller-owned evidence.</param>
    /// <param name="comparisonReference">The source reference exactly postmultiplied by the ideal output context.</param>
    /// <param name="destinationErrors">Sixteen target map errors against the comparison reference.</param>
    /// <param name="normal">Original finite nonzero normal.</param><param name="tangent">Original optional raw tangent and sign.</param>
    /// <param name="output">The exact output context; its ideal linear map must have a finite condition proof.</param>
    /// <param name="destinationNormal">Actually written normal, or the original when null.</param>
    /// <param name="destinationTangent">Actually written tangent, or the original when null.</param>
    /// <param name="minimumReciprocalCondition">Exclusive reciprocal infinity-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels bounded stages and final publication.</param>
    /// <returns>Immutable angular/conditioning evidence, never an angular-budget admission decision.</returns>
    /// <exception cref="ArgumentException">The comparison reference does not match the supplied output context.</exception>
    /// <exception cref="NotSupportedException">A complete nonzero-direction proof is unavailable for this window/profile.</exception>
    public static SceneDirectionTransportError Enclose(SceneAffineMatrixEnvelope sourceDocumentReference,
        IReadOnlyList<double> sourceDocumentErrors, SceneAffineMatrixEnvelope comparisonReference,
        IReadOnlyList<double> destinationErrors, Vector3 normal, Vector4? tangent = null,
        SceneHierarchyOutputTransform? output = null, Vector3? destinationNormal = null,
        Vector4? destinationTangent = null, double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceDocumentReference);
        ArgumentNullException.ThrowIfNull(comparisonReference);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateErrors(sourceDocumentErrors);
        ValidateErrors(destinationErrors);
        ValidateVector(normal);
        var writtenNormal = destinationNormal ?? normal;
        ValidateVector(writtenNormal);
        ValidateTangent(tangent);
        ValidateTangent(destinationTangent);
        if (tangent is null && destinationTangent is not null)
            throw new ArgumentException("A written tangent needs its original direction for comparison.", nameof(destinationTangent));
        var writtenTangent = destinationTangent ?? tangent;
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        RequireMatchingOutput(sourceDocumentReference, comparisonReference, output);
        var amplification = output is null ? 1 : Arithmetic.Condition(output.IdealSourceTransform);
        var source = Arithmetic.Evaluate(sourceDocumentReference, sourceDocumentErrors, normal, tangent, false, minimumReciprocalCondition);
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Arithmetic.Evaluate(comparisonReference, destinationErrors, writtenNormal, writtenTangent, true, minimumReciprocalCondition);
        var changed = Arithmetic.InputChanges(comparisonReference, normal, writtenNormal, tangent, writtenTangent);
        var normalResult = new SceneDirectionAngularError(OutputAngle(source.Normal, amplification, output is not null),
            Arithmetic.Sum(destination.Normal, changed.Normal));
        SceneDirectionAngularError? tangentResult = null, bitangentResult = null;
        if (tangent is not null)
        {
            tangentResult = new SceneDirectionAngularError(OutputAngle(source.Tangent!.Value, amplification, output is not null),
                Arithmetic.Sum(destination.Tangent!.Value, changed.Tangent));
            bitangentResult = new SceneDirectionAngularError(OutputAngle(source.Bitangent!.Value, amplification, output is not null),
                Arithmetic.Sum(destination.Bitangent!.Value, changed.Bitangent));
        }
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneDirectionTransportError(normalResult, tangentResult, bitangentResult,
            source.Condition, destination.Condition, source.Sign, destination.Sign);
    }

    /// <summary>Retains source hierarchy execution and bounds destination transport of a complete stored-normal box.</summary>
    /// <param name="hierarchy">Completed rigid hierarchy evidence over the same domain as the destination normal ranges.</param>
    /// <param name="sourceNormal">Original finite nonzero authored normal before source-map execution.</param>
    /// <param name="destinationNormal">Three finite Float32-bounded component ranges after the actual destination local store.</param>
    /// <param name="output">The identical ideal output context used by the hierarchy, or null.</param>
    /// <param name="minimumReciprocalCondition">Exclusive reciprocal infinity-condition threshold in [0,1).</param>
    /// <param name="cancellationToken">Cancels before bounded stages and final publication.</param>
    /// <returns>Source and destination normal angular evidence, runtime condition floors and determinant signs; no tangent evidence.</returns>
    /// <exception cref="ArgumentNullException">The hierarchy is null.</exception>
    /// <exception cref="ArgumentException">The destination range shape or recorded output context is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An authored normal, destination component or condition threshold is invalid.</exception>
    /// <exception cref="NotSupportedException">A finite nonzero direction, invariant determinant or runtime condition cannot be proved.</exception>
    /// <remarks>
    /// The caller must enclose every reached local store, including import normalization, over the hierarchy's complete
    /// domain. Independent component ranges preserve no assumed normalization or time correlation. Source direction
    /// arithmetic and its final Float32 store precede ideal output conversion. Every destination input is propagated
    /// through the existing binary32 scaled-cofactor and scaled-normalization profile; this does not qualify a particular
    /// importer, Blender normal kernel, approximate reciprocal-square-root or flush-to-zero execution. Boxes containing
    /// the zero vector are refused. No endpoint sampling is used. Work and auxiliary space are O(1).
    /// </remarks>
    public static SceneDirectionTransportError EncloseWithStoredNormal(SceneHierarchyNodeError hierarchy,
        Vector3 sourceNormal, ReadOnlySpan<SceneClockInterval> destinationNormal,
        SceneHierarchyOutputTransform? output = null,
        double minimumReciprocalCondition = DefaultMinimumReciprocalCondition,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(hierarchy);
        cancellationToken.ThrowIfCancellationRequested();
        ValidateErrors(hierarchy.SourceDocumentArithmeticErrors);
        ValidateErrors(hierarchy.DestinationErrors);
        ValidateVector(sourceNormal);
        ValidateStoredNormalRange(destinationNormal, nameof(destinationNormal));
        if (!double.IsFinite(minimumReciprocalCondition) || minimumReciprocalCondition < 0 || minimumReciprocalCondition >= 1)
            throw new ArgumentOutOfRangeException(nameof(minimumReciprocalCondition));
        RequireMatchingOutput(hierarchy.SourceDocumentWorld, hierarchy.ReferenceWorld, output);
        var amplification = output is null ? 1 : Arithmetic.Condition(output.IdealSourceTransform);
        var source = Arithmetic.Evaluate(hierarchy.SourceDocumentWorld, hierarchy.SourceDocumentArithmeticErrors,
            sourceNormal, null, false, minimumReciprocalCondition);
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Arithmetic.EvaluateStoredNormal(hierarchy.ReferenceWorld, hierarchy.DestinationErrors,
            destinationNormal, minimumReciprocalCondition);
        var changed = Arithmetic.StoredNormalInputChange(hierarchy.ReferenceWorld, sourceNormal, destinationNormal);
        var normal = new SceneDirectionAngularError(OutputAngle(source.Normal, amplification, output is not null),
            Arithmetic.Sum(destination.Normal, changed));
        cancellationToken.ThrowIfCancellationRequested();
        return new SceneDirectionTransportError(normal, null, null,
            source.Condition, destination.Condition, source.Sign, destination.Sign);
    }

    /// <summary>Preserves original source arithmetic when no actual output transform is present.</summary>
    /// <param name="angle">Original source angular radius.</param><param name="condition">Output condition bound.</param>
    /// <param name="hasOutput">Whether source directions are subsequently mapped into another comparison space.</param>
    /// <returns>The original or condition-amplified radius.</returns>
    private static double OutputAngle(double angle, double condition, bool hasOutput) => hasOutput ? Arithmetic.Amplify(angle, condition) : angle;

    /// <summary>Rejects malformed error domains without modifying or retaining mutable caller arrays.</summary>
    /// <param name="errors">Sixteen finite nonnegative affine component bounds.</param>
    private static void ValidateErrors(IReadOnlyList<double> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count != 16) throw new ArgumentException("Direction maps require sixteen affine component errors.", nameof(errors));
        for (var lane = 0; lane < 16; lane++)
        {
            if (!double.IsFinite(errors[lane]) || errors[lane] < 0) throw new ArgumentOutOfRangeException(nameof(errors));
            if ((lane & 3) == 3 && errors[lane] > 0) throw new ArgumentException("Structural affine-border errors must be zero.", nameof(errors));
        }
    }

    /// <summary>Owns three validated stored-component bounds without normalizing or changing their endpoints.</summary>
    /// <param name="normal">The nonnull original component collection.</param>
    /// <param name="parameterName">The public source or destination parameter to identify in validation failures.</param>
    /// <returns>A private copy of exactly three finite Float32-bounded intervals.</returns>
    private static SceneClockInterval[] CopyStoredNormalRange(IReadOnlyList<SceneClockInterval> normal, string parameterName)
    {
        if (normal.Count != 3)
            throw new ArgumentException("A stored normal range requires exactly three component envelopes.", parameterName);
        var result = new SceneClockInterval[3];
        for (var lane = 0; lane < result.Length; lane++) result[lane] = normal[lane];
        ValidateStoredNormalRange(result, parameterName);
        return result;
    }

    /// <summary>Validates borrowed stored-component bounds without retaining or changing the caller's range.</summary>
    /// <param name="normal">Exactly three finite Float32-bounded component intervals.</param>
    /// <param name="parameterName">The public parameter to identify in validation failures.</param>
    private static void ValidateStoredNormalRange(ReadOnlySpan<SceneClockInterval> normal, string parameterName)
    {
        if (normal.Length != 3)
            throw new ArgumentException("A stored normal range requires exactly three component envelopes.", parameterName);
        foreach (var value in normal)
        {
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
                value.Low < -float.MaxValue || value.High > float.MaxValue)
                throw new ArgumentOutOfRangeException(parameterName, "Each range must enclose finite Float32 stores.");
        }
    }

    /// <summary>Requires an actual nonzero authored/written direction instead of inventing a reconstruction.</summary>
    /// <param name="vector">Float32 direction before transport or normalization.</param>
    private static void ValidateVector(Vector3 vector)
    {
        if (!float.IsFinite(vector.X) || !float.IsFinite(vector.Y) || !float.IsFinite(vector.Z) || vector == Vector3.Zero)
            throw new ArgumentOutOfRangeException(nameof(vector), "Direction transport requires a finite nonzero authored vector.");
    }

    /// <summary>Validates actual tangent amplitudes and exact authored handedness.</summary>
    /// <param name="tangent">Optional XYZ direction and +/-1 handedness.</param>
    private static void ValidateTangent(Vector4? tangent)
    {
        if (tangent is not { } value) return;
        ValidateVector(new Vector3(value.X, value.Y, value.Z));
        if (value.W is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(tangent), "Tangent handedness must be positive or negative one.");
    }

    /// <summary>Rejects omitted or unrelated output transforms instead of comparing different ideal directions.</summary>
    /// <param name="source">The original document-space map.</param><param name="comparison">Recorded comparison-space map.</param>
    /// <param name="output">The identical ideal transform used to derive the comparison map.</param>
    [SuppressMessage("Sonar", "S1244", Justification = "Exact recorded interval identity is required; an epsilon could admit a different output space.")]
    private static void RequireMatchingOutput(SceneAffineMatrixEnvelope source, SceneAffineMatrixEnvelope comparison,
        SceneHierarchyOutputTransform? output)
    {
        var expected = output is null ? source : SceneHierarchyArithmetic.Envelope(SceneHierarchyArithmetic.ExactProduct(
            SceneHierarchyArithmetic.Nodes(source), SceneHierarchyArithmetic.Nodes(output.IdealSourceTransform)));
        for (var index = 0; index < 9; index++)
        {
            var lane = index / 3 * 4 + index % 3;
            var a = expected.Components[lane];
            var b = comparison.Components[lane];
            if (a.Low != b.Low || a.High != b.High)
                throw new ArgumentException("Direction output context must match the recorded comparison-space reference.", nameof(output));
        }
    }
}
