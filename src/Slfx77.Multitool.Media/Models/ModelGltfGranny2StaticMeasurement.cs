// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Accumulates bounded geometry errors against one source rest publication or synchronized source range.</summary>
/// <remarks>The coordinator supplies complete matching hierarchy evidence and visits every retained placement.
/// Range maxima become complete only after all those visits succeed; they do not qualify other times or clips.
/// Work and storage retain the existing bounded vertex and influence visitor, with one fixed three-lane scratch range.
/// An instance is private to one attempt and must be discarded after a failed or canceled visit.</remarks>
internal sealed class ModelGltfGranny2StaticMeasurement
{
    private static readonly ReadOnlyCollection<double> CompletedMapErrors = Array.AsReadOnly(new double[16]);
    private readonly ModelGlbPlan _plan;
    private readonly ModelDocument _derived;
    private readonly ScenePoseWorkspace? _pose;
    private readonly SceneSourcePoseEnclosure? _sourceRange;
    private readonly IReadOnlyDictionary<int, SceneHierarchyNodeError> _hierarchy;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly ModelGltfHierarchyProgress? _progress;
    private readonly bool _stopAfterExceededAllowance;
    private double _position;
    private double _normal;
    private double _length;
    private bool _rawPositionExceeded;
    private bool _otherPositionExceeded;

    /// <summary>Optional same-time position comparison for the current original skin group.</summary>
    internal SceneGranny2SkinMotion? PositionMotion { get; set; }

    /// <summary>Retains the original static entry point and its per-vertex acceptance limits.</summary>
    /// <param name="plan">The original raw source, output options and retained draw identities.</param>
    /// <param name="derived">Final ordinary geometry with placement-specific mesh and compacted skin bindings.</param>
    /// <param name="pose">One completed source rest publication retained throughout measurement.</param>
    /// <param name="hierarchy">Complete destination evidence keyed by original node identity against that rest publication.</param>
    /// <param name="output">The identical ideal-source and actual-destination output context.</param>
    /// <param name="progress">Optional scalar cancellation context owned by the complete conversion.</param>
    internal ModelGltfGranny2StaticMeasurement(ModelGlbPlan plan, ModelDocument derived, ScenePoseWorkspace pose,
        IReadOnlyDictionary<int, SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output,
        ModelGltfHierarchyProgress? progress = null)
        : this(plan, derived, hierarchy, output, progress)
    {
        ArgumentNullException.ThrowIfNull(pose);
        _pose = pose;
    }

    /// <summary>Retains one exact source owner and synchronized window without applying final clip acceptance limits.</summary>
    /// <param name="plan">The unchanged source-bound draw and output plan.</param>
    /// <param name="derived">The actual prepared destination whose channels supplied the hierarchy evidence.</param>
    /// <param name="sourceRange">Complete source transform ranges for this same original document and output window.</param>
    /// <param name="hierarchy">Original-node-keyed destination comparison over exactly the source range's time window.</param>
    /// <param name="output">The same output context retained by the hierarchy and prepared palettes.</param>
    /// <param name="progress">Optional scalar cancellation context owned by the complete conversion.</param>
    /// <param name="stopAfterExceededAllowance">Stops rejected admission attempts after one complete finite vertex.</param>
    /// <exception cref="ArgumentException">The range belongs to another original document.</exception>
    /// <remarks>Time/clip correspondence of destination evidence remains the coordinator's obligation.
    /// Finite maxima may exceed acceptance limits so the coordinator can narrow the window or refine a candidate.
    /// Admission-only early decline can change which errors are reached in rejected work. Declined maxima
    /// are incomplete and must never be exposed as a completed geometry window.</remarks>
    internal ModelGltfGranny2StaticMeasurement(ModelGlbPlan plan, ModelDocument derived, SceneSourcePoseEnclosure sourceRange,
        IReadOnlyDictionary<int, SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output,
        ModelGltfHierarchyProgress? progress = null, bool stopAfterExceededAllowance = false)
        : this(plan, derived, hierarchy, output, progress)
    {
        ArgumentNullException.ThrowIfNull(sourceRange);
        if (!ReferenceEquals(plan.Document, sourceRange.Document))
            throw new ArgumentException("Geometry ranges must retain the exact original source document.", nameof(sourceRange));
        _sourceRange = sourceRange;
        _stopAfterExceededAllowance = stopAfterExceededAllowance;
    }

    /// <summary>Retains shared geometry and comparison owners without cloning source or written payloads.</summary>
    /// <param name="plan">The source-bound writer plan.</param><param name="derived">Final written geometry.</param>
    /// <param name="hierarchy">Matching source-world/destination evidence.</param><param name="output">Shared output context.</param>
    /// <param name="progress">Optional original-index progress, without retaining any additional source buffers.</param>
    private ModelGltfGranny2StaticMeasurement(ModelGlbPlan plan, ModelDocument derived,
        IReadOnlyDictionary<int, SceneHierarchyNodeError> hierarchy, SceneHierarchyOutputTransform output,
        ModelGltfHierarchyProgress? progress)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(derived);
        ArgumentNullException.ThrowIfNull(hierarchy);
        ArgumentNullException.ThrowIfNull(output);
        _plan = plan;
        _derived = derived;
        _hierarchy = hierarchy;
        _output = output;
        _progress = progress;
    }

    /// <summary>Maximum output-coordinate displacement from successful visits; complete only after every planned visit succeeds.</summary>
    internal double MaximumPositionError => _position;

    /// <summary>Maximum normal-angle error from successful visits, in degrees, without a whole-clip coverage claim.</summary>
    internal double MaximumNormalErrorDegrees => _normal;

    /// <summary>Maximum original raw document-space normal length-to-unit change, separately from directional error.</summary>
    internal double MaximumRawNormalLengthChange => _length;

    /// <summary>Whether an over-limit vertex or deferred normal refusal ended the attempt without complete evidence.</summary>
    internal bool Declined { get; private set; }

    /// <summary>Raw four-slot position evidence needs refinement and no reached rigid or ordinary position already rejects it.</summary>
    internal bool NeedsPositionMotion => _rawPositionExceeded && !_otherPositionExceeded;

    /// <summary>Allows only the coordinator's first broad pass to defer a reached normal-certificate refusal.</summary>
    /// <remarks>The second pass must leave this false even when optional motion preparation is unavailable.</remarks>
    internal bool AllowDeferredNormalRetry { get; set; }

    /// <summary>The original normal refusal retained for rethrow if no separately charged retry replaces this attempt.</summary>
    /// <remarks>Every bound on this incomplete measurement remains unpublished while a refusal is retained.</remarks>
    internal ExceptionDispatchInfo? DeferredNormalFailure { get; private set; }

    /// <summary>The exact generated-morph owner, never inferred from names or arbitrary written targets.</summary>
    internal ModelGltfGranny2NormalCorrection? NormalCorrection { get; set; }

    /// <summary>The prepared clip corresponding to this measurement's original source range; null denotes rest.</summary>
    internal int? PreparedAnimation { get; set; }

    /// <summary>Visits every kept primitive in one original placement with its single shared palette phase.</summary>
    /// <param name="node">Original placement and matching written node.</param><param name="palette">Prepared rest-palette comparison.</param>
    /// <param name="stored">Exact completed source skin matrices, or empty when unskinned.</param>
    /// <param name="cache">The supplied palette's influence cache.</param>
    /// <param name="restPosition">The same skin's optional destination-only rest refinement owner.</param>
    /// <param name="token">Cancellation per primitive and vertex.</param>
    internal void VisitNode(int node, SceneSkinPositionPalette? palette, Matrix4x4[] stored,
        ModelGltfSkinInfluenceCache? cache, ModelGltfGranny2RestPosition? restPosition, CancellationToken token)
    {
        _progress?.LocateNode(node);
        token.ThrowIfCancellationRequested();
        if (_pose is null) throw new InvalidOperationException("A range measurement requires its source palette range entry point.");
        if (restPosition is not null && !restPosition.Matches(palette, null, null))
            throw new ArgumentException("Rest position evidence must own this exact stored skin palette.", nameof(restPosition));
        VisitNodeCore(node, palette, stored, cache, restPosition, token);
    }

    /// <summary>Visits the same original geometry against complete palette ranges for this one synchronized window.</summary>
    /// <param name="node">The original node identity and corresponding actual written placement.</param>
    /// <param name="palette">Prepared source/destination comparison for this node's original skin, or null when unskinned.</param>
    /// <param name="sourcePalettes">The exact source range's palette list for the original skin; empty when unskinned.</param>
    /// <param name="cache">The influence cache belonging to the supplied palette, or null when unskinned.</param>
    /// <param name="positionRefinement">Optional destination-only witness retaining this exact singleton source phase.</param>
    /// <param name="token">Cancels before validation, every primitive/vertex and completed traversal.</param>
    /// <exception cref="ArgumentException">The palette range is not the retained original skin's exact range owner.</exception>
    /// <exception cref="InvalidOperationException">This instance holds a rest snapshot instead of a source range.</exception>
    internal void VisitNodeRange(int node, SceneSkinPositionPalette? palette,
        IReadOnlyList<SceneAffineMatrixEnvelope> sourcePalettes, ModelGltfSkinInfluenceCache? cache,
        ModelGltfGranny2RestPosition? positionRefinement, CancellationToken token)
    {
        _progress?.LocateNode(node);
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourcePalettes);
        if (_sourceRange is null) throw new InvalidOperationException("A static measurement requires its stored-palette entry point.");
        if ((uint)node >= (uint)_plan.Document.Nodes.Count) throw new ArgumentOutOfRangeException(nameof(node));
        if (_plan.Document.Nodes[node].SkinIndex is { } skin)
        {
            if (!ReferenceEquals(sourcePalettes, _sourceRange.SkinMatrices[skin]))
                throw new ArgumentException("The source palette must be this window's exact original skin range.", nameof(sourcePalettes));
        }
        else if (sourcePalettes.Count != 0)
            throw new ArgumentException("An unskinned placement has no source palette range.", nameof(sourcePalettes));
        if (positionRefinement is not null && !positionRefinement.Matches(palette, _sourceRange, _plan.Document.Nodes[node].SkinIndex))
            throw new ArgumentException("Singleton position evidence must retain this exact source phase and palette.", nameof(positionRefinement));
        VisitNodeCore(node, palette, null, cache, positionRefinement, token);
    }

    /// <summary>Shares original mesh/primitive correspondence and traversal for both source evidence kinds.</summary>
    /// <param name="node">Original placement.</param><param name="palette">Prepared skin comparison when present.</param>
    /// <param name="stored">Rest palette snapshots, or null for a retained source range.</param>
    /// <param name="cache">Prepared influence cache.</param><param name="restPosition">Matching rest or singleton position owner.</param>
    /// <param name="token">Cancellation per primitive and publication.</param>
    private void VisitNodeCore(int node, SceneSkinPositionPalette? palette, Matrix4x4[]? stored,
        ModelGltfSkinInfluenceCache? cache, ModelGltfGranny2RestPosition? restPosition, CancellationToken token)
    {
        var mesh = _plan.Document.Nodes[node].MeshIndex!.Value;
        var prepared = _derived.Meshes[_derived.Nodes[node].MeshIndex!.Value];
        for (var ordinal = 0; ordinal < prepared.Primitives.Count; ordinal++)
        {
            _progress?.LocatePrimitive(_plan.Draw.KeptPrimitiveIndices[mesh][ordinal]);
            token.ThrowIfCancellationRequested();
            var source = _plan.Document.Meshes[mesh].Primitives[_plan.Draw.KeptPrimitiveIndices[mesh][ordinal]];
            VisitPrimitive(node, source, prepared.Primitives[ordinal], palette, stored, cache, restPosition, token);
            if (Declined) return;
        }
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Checks actual prepared positions, normals and ordered slots before certifying each complete vertex.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S107", Justification =
        "The visitor keeps source and written geometry, authoritative palettes and the independently owned optional rest proof explicit.")]
    private void VisitPrimitive(int node, ScenePrimitive source, ScenePrimitive written, SceneSkinPositionPalette? palette,
        Matrix4x4[]? stored, ModelGltfSkinInfluenceCache? cache, ModelGltfGranny2RestPosition? restPosition,
        CancellationToken token)
    {
        var corrected = NormalCorrection?.Owns(_derived, node, written) == true;
        if (source.Vertices.Count != written.Vertices.Count || written.MorphTargets.Count != 0 && !corrected || written.Tangents is not null ||
            written.NormalMode != SceneNormalMode.Vertex)
            throw new NotSupportedException("Static Granny 2 final geometry changed its vertex or direction domain.");
        var skin = source.SkinInfluences;
        var target = written.SkinInfluences;
        var stride = skin?.InfluencesPerVertex ?? 0;
        if ((skin is null) != (target is null) || target is not null &&
            (target.InfluencesPerVertex != stride || target.Weights.Count != skin!.Weights.Count ||
             target.JointIndices.Count != skin.JointIndices.Count || target.Granny2FourWeightBytes is not null))
            throw new NotSupportedException("Static Granny 2 final geometry changed its influence slots.");
        var indices = new int[stride];
        var originalWeights = new float[stride];
        var writtenWeights = new float[stride];
        var raw = skin?.Granny2FourWeightBytes;
        var bytes = new byte[4];
        var sourcePalettes = _sourceRange is not null && _plan.Document.Nodes[node].SkinIndex is { } sourceSkin
            ? _sourceRange.SkinMatrices[sourceSkin] : null;
        var storedVector = sourcePalettes is null ? null : new Bound[3];
        var positive = new HashSet<int>();
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            _progress?.VisitVertex(vertex);
            token.ThrowIfCancellationRequested();
            var original = source.Vertices[vertex];
            var prepared = written.Vertices[vertex];
            if (!SameVector(original.Position, prepared.Position) || original.Normal == Vector3.Zero || prepared.Normal == Vector3.Zero)
                throw new NotSupportedException("Static Granny 2 evidence requires unchanged positions and existing nonzero authored/written normals.");
            if (skin is null)
            {
                var proof = SceneHierarchyPositionCertificate.Enclose(_hierarchy[node], original.Position, _output, token);
                var error = _pose is null ? proof.MaximumEuclideanDisplacement :
                    StoredPointDifference(Vector3.Transform(original.Position, _pose.WorldMatrices.Span[node]), proof, _output);
                _position = Math.Max(_position, error);
                _otherPositionExceeded |= error > .0005 * _plan.Options.Scale;
                RequireWrittenNormal(original.Normal, prepared.Normal);
                _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(_hierarchy[node], source, vertex, _output, token));
            }
            else
            {
                positive.Clear();
                for (var slot = 0; slot < stride; slot++)
                {
                    if ((slot & 1023) == 0) token.ThrowIfCancellationRequested();
                    var offset = vertex * stride + slot;
                    indices[slot] = skin.JointIndices[offset];
                    originalWeights[slot] = skin.Weights[offset];
                    writtenWeights[slot] = target!.Weights[offset];
                    if (indices[slot] != target.JointIndices[offset] ||
                        originalWeights[slot] > 0 && (!(writtenWeights[slot] > 0) || !positive.Add(indices[slot])))
                        throw new NotSupportedException("Static Granny 2 output changed a joint slot or lost/merged a positive contribution.");
                }
                if (raw is not null)
                {
                    if (stride != 4) throw new NotSupportedException("Raw Granny 2 source evidence requires exactly four ordered slots.");
                    for (var slot = 0; slot < 4; slot++) bytes[slot] = raw[vertex * 4 + slot];
                    double positionError;
                    if (restPosition is not null)
                        positionError = restPosition.Enclose(indices, bytes, writtenWeights, original.Position,
                            .0005 * _plan.Options.Scale, _progress, token);
                    else
                    {
                        var proof = sourcePalettes is null
                            ? SceneSkinPositionCertificate.EncloseGranny2Stored(palette!, indices, bytes, writtenWeights, original.Position, token)
                            // The prepared palette retains these exact original source images; admit their
                            // complete native execution once, then consume that same range for comparison.
                            : SceneSkinPositionCertificate.EncloseGranny2DefinedRanges(palette!, indices, bytes, writtenWeights, original.Position, token);
                        positionError = proof.MaximumEuclideanDisplacement;
                    }
                    _rawPositionExceeded |= positionError > .0005 * _plan.Options.Scale;
                    if (PositionMotion is { } motion)
                        positionError = motion.Refine(indices, bytes, writtenWeights, original.Position, positionError, token);
                    _position = Math.Max(_position, positionError);
                    // The completed destination hull uses actual written weights and palette images. Its
                    // legacy source-relative map remains available if the optional normal proof cannot admit.
                    var influences = cache!.GetOrPrepare(indices, writtenWeights, writtenWeights, token);
                    IReadOnlyList<Bound> sourceNormal;
                    if (sourcePalettes is null)
                    {
                        var actual = SceneGranny2SkinMath.TransformDirection(original.Normal, indices, bytes, stored!, token);
                        sourceNormal = new[] { Bound.Exact(actual.X), Bound.Exact(actual.Y), Bound.Exact(actual.Z) };
                    }
                    else
                    {
                        SceneGranny2SkinBounds.TransformDirectionDefined(original.Normal, indices, bytes, sourcePalettes, storedVector!, token);
                        PositionMotion?.RefineSourceDirection(indices, bytes, original.Normal, storedVector!, token);
                        sourceNormal = storedVector!;
                    }
                    IReadOnlyList<Bound> local = corrected
                        ? NormalCorrection!.Enclose(_derived, node, prepared.Normal, PreparedAnimation,
                            _sourceRange?.StartSeconds ?? 0, _sourceRange?.StopSeconds ?? 0, token)
                        : new[] { Bound.Exact(prepared.Normal.X), Bound.Exact(prepared.Normal.Y), Bound.Exact(prepared.Normal.Z) };
                    SceneStoredNormalRangeError normal;
                    try
                    {
                        normal = EncloseStoredNormal(sourceNormal, influences, local, cache, token);
                    }
                    catch (NotSupportedException failure) when (AllowDeferredNormalRetry &&
                        _sourceRange is { } range && range.StartSeconds < range.StopSeconds &&
                        NeedsPositionMotion && double.IsFinite(_position) && double.IsFinite(_length) &&
                        _normal <= ModelGltfHierarchyDirections.MaximumDegrees && !SceneBoundResourceFailure.IsResourceFailure(failure))
                    {
                        // Only normal comparison is deferred. Original position, all four native direction
                        // slots, written influence arithmetic and any local correction already completed.
                        // No normal result is invented and this incomplete attempt cannot be published.
                        token.ThrowIfCancellationRequested();
                        DeferredNormalFailure = ExceptionDispatchInfo.Capture(failure);
                        Declined = true;
                        return;
                    }
                    _progress?.NativeNormalCompleted(normal.IdealDirectionErrorDegrees,
                        normal.DestinationArithmeticErrorDegrees, normal.MaximumErrorDegrees);
                    _normal = Math.Max(_normal, normal.MaximumErrorDegrees);
                    _length = Math.Max(_length, (normal.SourceDocumentLength - Bound.Exact(1)).Magnitude());
                }
                else
                {
                    var influences = cache!.GetOrPrepare(indices, originalWeights, writtenWeights, token);
                    var proof = SceneSkinPositionCertificate.Enclose(influences, original.Position, token);
                    _position = Math.Max(_position, proof.MaximumEuclideanDisplacement);
                    _otherPositionExceeded |= proof.MaximumEuclideanDisplacement > .0005 * _plan.Options.Scale;
                    RequireWrittenNormal(original.Normal, prepared.Normal);
                    _normal = Math.Max(_normal, ModelGltfHierarchyDirections.Enclose(proof.LinearMap, source, vertex, _output, token));
                }
            }
            Require(_position, _pose is null ? double.PositiveInfinity : .0005 * _plan.Options.Scale, "output-position displacement");
            Require(_normal, _pose is null ? double.PositiveInfinity : ModelGltfHierarchyDirections.MaximumDegrees, "normal direction (degrees)");
            if (!double.IsFinite(_length)) throw new NotSupportedException("Static Granny 2 source normal length has no finite bound.");
            if (_stopAfterExceededAllowance &&
                (_position > .0005 * _plan.Options.Scale || _normal > ModelGltfHierarchyDirections.MaximumDegrees))
            {
                token.ThrowIfCancellationRequested();
                Declined = true;
                _progress?.Declined(_position, _normal, _length);
                return;
            }
        }
    }

    /// <summary>Uses completed destination matrix inputs without charging source-relative map width as target arithmetic.</summary>
    /// <param name="source">Complete unchanged native source normal stores for the current phase.</param>
    /// <param name="influences">The same palette and actual written influence owner used by this vertex.</param>
    /// <param name="local">Completed destination local normal stores, including any generated morph arithmetic.</param>
    /// <param name="cache">The existing bounded influence cache for this exact palette and phase.</param>
    /// <param name="token">Cancellation for both bounded certificate calls and return.</param>
    /// <returns>One complete certificate with matching ideal/runtime attribution, never mixed fields from two proofs.</returns>
    /// <remarks>The completed hull already includes hierarchy, output, inverse binds and blend arithmetic;
    /// zero additional map errors do not remove any of those costs. Subsequent normal execution is still charged.
    /// Optional domain refusal or an over-limit result retries the original source-relative proof. Only this
    /// constant-work normal certificate is inside the refusal catch; source traversal, budgets and factor work
    /// remain outside. An admitted runtime proof avoids duplicate evaluation, and cancellation always propagates.</remarks>
    private SceneStoredNormalRangeError EncloseStoredNormal(IReadOnlyList<Bound> source,
        SceneSkinPositionInfluences influences, IReadOnlyList<Bound> local, ModelGltfSkinInfluenceCache cache,
        CancellationToken token)
    {
        SceneStoredNormalRangeError? runtimeProof = null;
        if (influences.DestinationRuntimeLinearMap is not null)
        {
            try
            {
                runtimeProof = EncloseNormalPath(source, influences, local, cache, true, token);
            }
            catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
            {
                token.ThrowIfCancellationRequested();
            }
        }
        if (runtimeProof is { MaximumErrorDegrees: <= ModelGltfHierarchyDirections.MaximumDegrees }) return runtimeProof;
        try
        {
            var originalProof = EncloseNormalPath(source, influences, local, cache, false, token);
            return runtimeProof is not null && runtimeProof.MaximumErrorDegrees < originalProof.MaximumErrorDegrees
                ? runtimeProof : originalProof;
        }
        catch (NotSupportedException failure) when (runtimeProof is not null && !SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            token.ThrowIfCancellationRequested();
            return runtimeProof;
        }
    }

    /// <summary>Uses bounded map-only reuse while retaining the complete uncached path on capacity or preparation refusal.</summary>
    /// <param name="source">The complete unchanged native source stores for this vertex.</param>
    /// <param name="influences">The palette-specific influence owner.</param>
    /// <param name="local">The complete written normal stores, including any generated corrections.</param>
    /// <param name="cache">The bounded cache containing that owner, if retained.</param>
    /// <param name="runtime">Whether to use the completed runtime hull rather than the original reference/errors.</param>
    /// <param name="token">Cancels lookup and every original per-vertex certificate stage.</param>
    /// <returns>A complete certificate with unchanged ideal and arithmetic attribution.</returns>
    private SceneStoredNormalRangeError EncloseNormalPath(IReadOnlyList<Bound> source,
        SceneSkinPositionInfluences influences, IReadOnlyList<Bound> local, ModelGltfSkinInfluenceCache cache,
        bool runtime, CancellationToken token)
    {
        SceneStoredNormalPreparation? preparation = null;
        try
        {
            preparation = cache.GetOrPrepareNormal(influences, runtime, _output, token);
        }
        catch (NotSupportedException failure) when (!SceneBoundResourceFailure.IsResourceFailure(failure))
        {
            // Preserve the uncached validation and exception order when map-only preparation is unavailable.
            token.ThrowIfCancellationRequested();
        }
        if (preparation is not null)
            return SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, preparation, local, token);
        var reference = runtime ? influences.DestinationRuntimeLinearMap! : influences.LinearMap.Reference;
        var errors = runtime ? CompletedMapErrors : influences.LinearMap.DestinationErrors;
        return SceneDirectionTransportCertificate.EncloseStoredNormalRange(source, reference, errors, local,
            _output, cancellationToken: token);
    }

    /// <summary>Publishes three independent completed rows without claiming that bounded angles preserve raw lighting amplitude.</summary>
    /// <exception cref="InvalidOperationException">A synchronized range requires aggregation by its coordinator, not static fidelity rows.</exception>
    internal ReadOnlyCollection<ModelFidelityRow> Rows()
    {
        if (_pose is null) throw new InvalidOperationException("A single source window cannot publish complete static or animated fidelity rows.");
        var target = new SceneElementRef(SceneElementKind.Document);
        return Array.AsReadOnly(new[]
        {
            new ModelFidelityRow(target, "transform/granny2-static-position", ModelFidelityOutcome.Approximated,
                "granny2.static-position", "Every retained static placement uses the actual published source rest worlds/palettes and final written positions/weights. Raw four-byte skinning retains its qualified paired Float32 source arithmetic; ordinary skinning retains its ordered binary64 source arithmetic. Destination hierarchy, inverse binds and point arithmetic use the declared binary32 profile, including fused subsets and FTZ/DAZ. No animation, morph or arbitrary engine claim is made.",
                new ModelFidelityBounds("complete static output-position displacement", "output-coordinate units", .0005 * _plan.Options.Scale, _position)),
            new ModelFidelityRow(target, "transform/granny2-static-normal", ModelFidelityOutcome.Approximated,
                "granny2.static-normal", $"Every retained authored normal is compared with its actual prepared local normal. Raw skin source normals are completed forward Float32 stores before ideal output conversion. Destination normals use {SceneDirectionTransportCertificate.DestinationRuntimeProfile}; singular, ill-conditioned and undefined destination directions are refused. No tangent, arbitrary inverse/rsqrt, lighting or pixel equivalence is claimed.",
                new ModelFidelityBounds("complete static normal direction", "degrees", ModelGltfHierarchyDirections.MaximumDegrees, _normal)),
            new ModelFidelityRow(target, "transform/granny2-static-normal-length",
                _length > 0 ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Converted,
                "granny2.static-normal-length", "Ordinary destination normal evaluation normalizes direction. The bound separately records the largest original raw forward document-space normal length-to-unit change, including outward enclosure slack; ideal output conversion does not rewrite that source amplitude. Raw amplitude has no equivalent standard runtime carrier, and this row establishes no lighting or pixel equivalence.",
                new ModelFidelityBounds("raw source document-space normal length versus unit length", "length", 0, _length))
        });
    }

    /// <summary>Compares an actual completed rigid source point with destination-only reference/error evidence.</summary>
    private static double StoredPointDifference(Vector3 source, SceneHierarchyPositionError destination, SceneHierarchyOutputTransform output)
    {
        if (!float.IsFinite(source.X) || !float.IsFinite(source.Y) || !float.IsFinite(source.Z))
            throw new NotSupportedException("Static Granny 2 rigid source point is not finite.");
        Span<double> errors = stackalloc double[3];
        double maximum = 0;
        for (var axis = 0; axis < 3; axis++)
        {
            var actual = output.IdealSourceTransform.Components[12 + axis];
            for (var component = 0; component < 3; component++)
                actual += Bound.Exact(source[component]) * output.IdealSourceTransform.Components[component * 4 + axis];
            var difference = (actual - destination.ReferencePosition[axis]).Magnitude();
            errors[axis] = (Bound.Exact(difference) + Bound.Exact(destination.DestinationErrors[axis])).High;
            maximum = Math.Max(maximum, errors[axis]);
        }
        if (!double.IsFinite(maximum)) throw new NotSupportedException("Static Granny 2 rigid displacement is not finite.");
        if (!(maximum > 0)) return 0;
        var sum = Bound.Exact(0);
        foreach (var error in errors) sum += (Bound.Exact(error) / Bound.Exact(maximum)).Square();
        return (sum.Sqrt() * Bound.Exact(maximum)).High;
    }

    /// <summary>Requires the exact normal storage profile used by the existing ordinary direction certificate.</summary>
    private static void RequireWrittenNormal(Vector3 original, Vector3 written)
    {
        if (!SameVector(ModelGltfDirectionStorage.Normal(original), written))
            throw new NotSupportedException("An ordinary final normal differs from its certified written normalization.");
    }

    /// <summary>Checks unchanged Float32 vector storage without introducing an equality tolerance or losing signed zero.</summary>
    private static bool SameVector(Vector3 first, Vector3 last) =>
        BitConverter.SingleToInt32Bits(first.X) == BitConverter.SingleToInt32Bits(last.X) &&
        BitConverter.SingleToInt32Bits(first.Y) == BitConverter.SingleToInt32Bits(last.Y) &&
        BitConverter.SingleToInt32Bits(first.Z) == BitConverter.SingleToInt32Bits(last.Z);

    /// <summary>Rejects nonfinite or excessive complete maxima without weakening the writer's fixed allowances.</summary>
    private static void Require(double error, double limit, string domain)
    {
        if (!double.IsFinite(error) || error > limit)
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Static Granny 2 {domain} exceeds its complete allowance: {error:R} > {limit:R}."));
    }
}
