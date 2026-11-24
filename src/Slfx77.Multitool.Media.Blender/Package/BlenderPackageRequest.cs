// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Binds the exact document, common options, feature report and per-image packing decisions one package carries.</summary>
/// <remarks>
///     The request owns no decoded pixels, process or parser handles. The document is read directly; its
///     buffers are written verbatim in little-endian form and its image payloads are copied as stored.
/// </remarks>
public sealed class BlenderPackageRequest
{
    private readonly string? _unverifiedRefusal;

    /// <summary>Retains the analyzed objects and snapshots the packing decisions without consulting the images.</summary>
    /// <param name="document">The exact read-once source document.</param>
    /// <param name="options">The immutable common options supplying the output scale and layer selection.</param>
    /// <param name="fidelity">The feature report to embed; a resolved report when the caller has one.</param>
    /// <param name="imagePacking">One packing decision per document image, in image order.</param>
    /// <param name="bindProjections">
    ///     Optional immutable static rest projections, parallel to skins and their fidelity
    ///     decisions.
    /// </param>
    /// <remarks>
    ///     Each enabled affine render-state blend's display recipe is derived from the document, as the admission
    ///     derives it, and checked against the report's rows for its material wherever the report carries any (see the
    ///     internal
    ///     constructor). This derived path is the only one that accepts a hand-built report without a material's rows.
    /// </remarks>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Packing or projection counts, values or fidelity decisions do not match the
    ///     document and options.
    /// </exception>
    public BlenderPackageRequest(ModelDocument document, ModelConvertOptions options, ModelFidelityReport fidelity,
        IEnumerable<BlenderPackageImagePacking> imagePacking, IEnumerable<BlendBindProjection?>? bindProjections = null)
        : this(document, options, fidelity, imagePacking, bindProjections, null)
    {
    }

    /// <summary>Retains the analyzed objects with the plan's display recipes.</summary>
    /// <param name="document">The exact read-once source document.</param>
    /// <param name="options">The immutable common options supplying the output scale and layer selection.</param>
    /// <param name="fidelity">The feature report to embed; a resolved report when the caller has one.</param>
    /// <param name="imagePacking">One packing decision per document image, in image order.</param>
    /// <param name="bindProjections">
    ///     Optional immutable static rest projections, parallel to skins and their fidelity
    ///     decisions.
    /// </param>
    /// <param name="displayBlends">
    ///     One optional display recipe per material, parallel to the materials (the plan's), or
    ///     null to derive them from the document. Each must equal the recipe the admission derives for the material's enabled
    ///     affine render-state blend (null otherwise). The report must carry the rows each recipe implies, the way bind
    ///     projections require their rows: exactly one <c>renderState/blend</c> row, with the recipe's outcome and reason code
    ///     and its bound as the observed error; on a lit surface whose recipe has a lit curve with a nonzero bound, exactly
    ///     one
    ///     <c>renderState/blend/lighting</c> row with the lit reason code and the curve's bound; no lighting row
    ///     (<c>blend-lit-fallback</c> included) beside an exact lit curve; exactly the <c>blend-lit-fallback</c> row the terms
    ///     imply on a lit surface without a lit route (none where nothing is lost); and no lighting row at all on an unlit
    ///     surface. When recipes are supplied (<see cref="FromPlan" />) this holds for every such material, so a report that
    ///     omits all of a material's rows is rejected; only the derived path (null, the public constructor) checks a material
    ///     whose rows the report omits entirely (a hand-built report) by the recipe alone.
    /// </param>
    /// <param name="grannySrtPreparation">Optional bounded preparation owner retained from the writer plan.</param>
    /// <param name="nativeHierarchyLayout">
    ///     Optional exact-source per-node layout; complete hierarchy evidence is required at
    ///     packaging.
    /// </param>
    /// <param name="staticArmatureBounds">Optional complete static armature recipes checked by the version-fourteen importer.</param>
    /// <param name="nativeHierarchyResult">
    ///     Optional completed transform-only evidence retaining the exact layout and candidate
    ///     revision.
    /// </param>
    /// <param name="nativeGeometryResult">
    ///     Optional complete geometry evidence retaining that exact hierarchy and emitted lane
    ///     owner.
    /// </param>
    /// <param name="directRigs">Optional separately prepared direct-action candidate; never a legacy hierarchy certificate.</param>
    /// <param name="directPreparation">Optional direct construction from the normal writer; it carries no proof.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Packing, projection or display counts, values or fidelity decisions do not match
    ///     the document and options.
    /// </exception>
    internal BlenderPackageRequest(ModelDocument document, ModelConvertOptions options, ModelFidelityReport fidelity,
        IEnumerable<BlenderPackageImagePacking> imagePacking, IEnumerable<BlendBindProjection?>? bindProjections,
        IEnumerable<BlendDisplayRecipe?>? displayBlends, BlendGrannySrtPreparation? grannySrtPreparation = null,
        BlendNativeHierarchyLayout? nativeHierarchyLayout = null,
        IReadOnlyList<BlendArmatureStaticBounds>? staticArmatureBounds = null,
        BlendNativeHierarchyResult? nativeHierarchyResult = null,
        BlendNativeSceneGeometryResult? nativeGeometryResult = null,
        BlendDirectRigSet? directRigs = null, BlendDirectRigPreparation? directPreparation = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(fidelity);
        ArgumentNullException.ThrowIfNull(imagePacking);
        var packing = imagePacking.ToArray();
        if (packing.Length != document.Images.Count)
        {
            throw new ArgumentException("One image packing decision is required per document image.",
                nameof(imagePacking));
        }

        foreach (var decision in packing)
        {
            if (!Enum.IsDefined(decision))
            {
                throw new ArgumentException("An image packing decision is undefined.", nameof(imagePacking));
            }
        }

        Document = document;
        Options = options;
        Fidelity = fidelity;
        ImagePacking = Array.AsReadOnly(packing);
        var projections = bindProjections?.ToArray() ?? new BlendBindProjection?[document.Skins.Count];
        if (projections.Length != document.Skins.Count)
        {
            throw new ArgumentException("One optional bind projection is required per skin.", nameof(bindProjections));
        }

        var bindRows = fidelity.Rows
            .Where(static row => row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
            .ToDictionary(static row => row.Target.Index.GetValueOrDefault(-1));
        for (var skinIndex = 0; skinIndex < projections.Length; skinIndex++)
        {
            var projection = projections[skinIndex];
            var row = bindRows.GetValueOrDefault(skinIndex);
            if (projection is not null != (row?.ReasonCode == BlendReasonCodes.BindProjected))
            {
                throw new ArgumentException("A bind projection and its planned fidelity row must agree.",
                    nameof(bindProjections));
            }

            if (projection is null)
            {
                continue;
            }

            var skin = document.Skins[skinIndex];
            if (skin.BindMode != SceneSkinBindMode.InverseBind ||
                projection.RestMatrices.Count != skin.JointNodeIndices.Count ||
                projection.JointWorldMatrices.Count != skin.JointNodeIndices.Count ||
                row is not { Outcome: ModelFidelityOutcome.Approximated, Bounds: { } bounds } ||
                bounds.ObservedError != projection.MaximumErrorMeters ||
                bounds.MaximumError != projection.MaximumAllowedErrorMeters ||
                projection.MaximumAllowedErrorMeters != BlendFidelityBounds.PositionMaximumMeters * options.Scale)
            {
                throw new ArgumentException("The bind projection does not match its skin, options and fidelity bound.",
                    nameof(bindProjections));
            }
        }

        BindProjections = Array.AsReadOnly(projections);
        DisplayBlends = Array.AsReadOnly(BlenderPackageDisplayValidation.Validate(document, fidelity, displayBlends));
        GrannySrtPreparation = grannySrtPreparation ?? new BlendGrannySrtPreparation();
        nativeHierarchyLayout?.RequireSource(document);
        NativeHierarchyLayout = nativeHierarchyLayout;
        StaticArmatureBounds = ValidateStaticArmatureBounds(document, options, nativeHierarchyLayout,
            BindProjections, staticArmatureBounds);
        NativeHierarchyResult = nativeHierarchyResult;
        ValidateNativeHierarchyResult(nativeHierarchyResult);
        nativeGeometryResult?.RequireSource(document, nativeHierarchyResult, GrannySrtPreparation);
        NativeGeometryResult = nativeGeometryResult;
        directRigs?.RequireSource(document, options.Scale, CancellationToken.None);
        DirectRigs = directRigs;
        directPreparation?.RequireSource(document, options.Scale, directRigs, CancellationToken.None);
        DirectPreparation = directPreparation;
    }

    /// <summary>Complete direct native action preparation, independent of historical constraint-based evidence.</summary>
    internal BlendDirectRigSet? DirectRigs { get; }

    /// <summary>The paired worker consumes original document fields directly from the retained source snapshot.</summary>
    internal bool UseWorkerDocument { get; private init; }

    /// <summary>
    ///     The normal writer's direct construction, whose rows pending the saved-file sample the package must carry
    ///     unchanged.
    /// </summary>
    internal BlendDirectRigPreparation? DirectPreparation { get; }

    /// <summary>
    ///     The normal writer's matrix-controller preparation without a proof, whose rows pending the saved-file sample
    ///     the package must carry unchanged; null for every other request.
    /// </summary>
    /// <remarks>
    ///     Set only by <see cref="FromSampledNative" />. The manifest builder then admits the explicit layout's native
    ///     preparation without completed hierarchy or geometry evidence, as for the diagnostic marker, and requires the
    ///     report to equal this preparation's own (<see cref="BlendNativeSampledPreparation.Require" />).
    /// </remarks>
    internal BlendNativeSampledPreparation? SampledNative { get; private init; }

    /// <summary>
    ///     Optional completed transform evidence; geometry, raw-source admission and static armature checks remain
    ///     separate.
    /// </summary>
    internal BlendNativeHierarchyResult? NativeHierarchyResult { get; }

    /// <summary>Completed conditional geometry whose exact measured emitted lanes are retained through mapping.</summary>
    internal BlendNativeSceneGeometryResult? NativeGeometryResult { get; }

    /// <summary>Complete immutable static recipes in original skin order; null retains the historical package protocol.</summary>
    internal IReadOnlyList<BlendArmatureStaticBounds>? StaticArmatureBounds { get; }

    /// <summary>The exact-source explicit local layout, independently gated by complete hierarchy fidelity rows.</summary>
    internal BlendNativeHierarchyLayout? NativeHierarchyLayout { get; }

    /// <summary>Bounded completed source conversions; requests from a plan retain the same owner.</summary>
    internal BlendGrannySrtPreparation GrannySrtPreparation { get; }

    /// <summary>
    ///     Test seam marker, diagnostic only: the exact refusal text of a native proof whose package is published as
    ///     UNVERIFIED diagnostic output; null for every product request.
    /// </summary>
    /// <remarks>
    ///     Only the unverified diagnostic writer sets it. It is accepted only beside an explicit native layout and without
    ///     completed hierarchy or geometry evidence; the manifest builder then admits the layout's native preparation
    ///     without proof-backed rows, and the report rows themselves must say that no bound was established.
    /// </remarks>
    /// <exception cref="ArgumentException">
    ///     The text is blank, the request has no explicit native layout, or it carries completed hierarchy or geometry
    ///     evidence.
    /// </exception>
    internal string? UnverifiedRefusal
    {
        get => _unverifiedRefusal;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            if (NativeHierarchyLayout is null || NativeHierarchyResult is not null || NativeGeometryResult is not null)
            {
                throw new ArgumentException(
                    "An unverified diagnostic package requires an explicit native layout without completed hierarchy or geometry evidence.",
                    nameof(value));
            }

            _unverifiedRefusal = value;
        }
    }

    /// <summary>The exact source document, never modified by packaging.</summary>
    public ModelDocument Document { get; }

    /// <summary>
    ///     The immutable common options; <see cref="ModelConvertOptions.Scale" /> and
    ///     <see cref="ModelConvertOptions.Layers" /> reach the manifest.
    /// </summary>
    public ModelConvertOptions Options { get; }

    /// <summary>The feature report embedded as the manifest's fidelity rows.</summary>
    public ModelFidelityReport Fidelity { get; }

    /// <summary>The owned per-image packing decisions, parallel to <see cref="ModelDocument.Images" />.</summary>
    public IReadOnlyList<BlenderPackageImagePacking> ImagePacking { get; }

    /// <summary>The owned optional near-rigid projections in skin order; original inverse binds remain authoritative.</summary>
    public IReadOnlyList<BlendBindProjection?> BindProjections { get; }

    /// <summary>
    ///     The owned display recipes in material order: present exactly for an enabled affine render-state blend, and
    ///     written as that blend's <c>display</c> record.
    /// </summary>
    internal IReadOnlyList<BlendDisplayRecipe?> DisplayBlends { get; }

    /// <summary>Rejects candidate mutation before mapping and before using the completed package.</summary>
    /// <param name="token">Cancels before checking the retained hierarchy owner.</param>
    /// <exception cref="InvalidOperationException">The hierarchy's native candidate keys have changed or are being refined.</exception>
    internal void RequireCurrentHierarchy(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        DirectRigs?.RequireSource(Document, Options.Scale, token);
        DirectPreparation?.RequireSource(Document, Options.Scale, DirectRigs, token);
        NativeHierarchyResult?.RequireCurrentPreparation(GrannySrtPreparation);
        NativeGeometryResult?.RequireSource(Document, NativeHierarchyResult, GrannySrtPreparation);
        if (SampledNative is { } sampled)
        {
            sampled.RequireSource(Document, Options.Scale);
            sampled.RequireCurrentRevision();
        }
    }

    /// <summary>Requires exact source, layout, scale, complete phase coverage and reported observed transform maxima.</summary>
    /// <param name="nativeHierarchyResult">Optional immutable completed result supplied by the internal caller.</param>
    /// <remarks>
    ///     The immutable report is checked once here. Freshness remains a separate repeated check because the
    ///     preparation owner can refine later. Neither check establishes complete geometry or permits raw source admission.
    /// </remarks>
    private void ValidateNativeHierarchyResult(BlendNativeHierarchyResult? nativeHierarchyResult)
    {
        if (nativeHierarchyResult is not { } result)
        {
            return;
        }

        if (!ReferenceEquals(result.Source, Document) || !ReferenceEquals(result.Layout, NativeHierarchyLayout) ||
            BitConverter.DoubleToInt64Bits(result.OptionScale) != BitConverter.DoubleToInt64Bits(Options.Scale) ||
            result.MaximumAbsoluteComponentErrors.Count != Document.Nodes.Count ||
            result.PhaseCount != (long)Document.Animations.Count + 1 || result.AcceptedWindowCount < result.PhaseCount)
        {
            throw new ArgumentException(
                "Completed hierarchy evidence must match the package's exact source, layout, scale and complete phase domain.",
                nameof(nativeHierarchyResult));
        }

        result.RequireCurrentPreparation(GrannySrtPreparation);
        result.RequireRoot(StaticArmatureBounds);
        result.Layout.RequireFidelity(Fidelity, CancellationToken.None);
        foreach (var row in Fidelity.Rows)
        {
            if (row.FeatureId != "transform/world-composition")
            {
                continue;
            }

            if (row.Target.Kind != SceneElementKind.Node || row.Target.Index is not { } node ||
                (uint)node >= (uint)result.MaximumAbsoluteComponentErrors.Count)
            {
                throw new ArgumentException("A package hierarchy row must identify an original source node.",
                    nameof(nativeHierarchyResult));
            }

            var completed = result.MaximumAbsoluteComponentErrors[node];
            if (row.Bounds?.ObservedError is not { } observed ||
                BitConverter.DoubleToInt64Bits(observed) != BitConverter.DoubleToInt64Bits(completed))
            {
                throw new ArgumentException(
                    "A package hierarchy row must retain its completed original-node observed maximum.",
                    nameof(nativeHierarchyResult));
            }
        }
    }

    /// <summary>Builds a request from an admitted writer plan, optionally substituting the write-time resolved report.</summary>
    /// <param name="plan">The plan holding the document, options and pre-resolution report.</param>
    /// <param name="imagePacking">The admission's per-image packing decisions, in image order.</param>
    /// <param name="resolvedFidelity">The report after pending rows were resolved, or null to embed the plan's report.</param>
    /// <returns>A request referencing the plan's document and options without copying them.</returns>
    /// <exception cref="ArgumentNullException">The plan or packing sequence is null.</exception>
    public static BlenderPackageRequest FromPlan(ModelWritePlan plan,
        IEnumerable<BlenderPackageImagePacking> imagePacking,
        ModelFidelityReport? resolvedFidelity = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var blendPlan = plan as BlendWritePlan;
        blendPlan?.Recipe.RequireNativeSource(plan.Document, plan.Options.Scale, CancellationToken.None);
        return new BlenderPackageRequest(plan.Document, plan.Options, resolvedFidelity ?? plan.Fidelity, imagePacking,
            blendPlan?.Recipe.BindProjections, blendPlan?.Recipe.Materials.Select(static recipe => recipe?.Display),
            blendPlan?.Recipe.GrannySrtPreparation, blendPlan?.Recipe.NativeHierarchyLayout,
            blendPlan?.Recipe.StaticArmatureBounds, blendPlan?.Recipe.NativeHierarchyResult,
            blendPlan?.Recipe.NativeGeometryResult, blendPlan?.Recipe.DirectRigs);
    }

    /// <summary>Packages a completed write-local recipe without changing the plan or its pending report.</summary>
    /// <param name="plan">The exact original plan and immutable presentation decisions.</param>
    /// <param name="recipe">The completed recipe retaining that plan's source and candidate cache.</param>
    /// <param name="fidelity">The complete report with the same planned feature identities.</param>
    /// <param name="token">Cancels ownership and freshness validation.</param>
    /// <returns>A request retaining the measured bindings, geometry and lane buffers through publication.</returns>
    /// <exception cref="ArgumentException">The recipe changes a planned decision or preparation owner.</exception>
    /// <exception cref="InvalidDataException">The report changes a planned identity or leaves a pending feature.</exception>
    internal static BlenderPackageRequest FromPreparedPlan(BlendWritePlan plan, BlendRecipe recipe,
        ModelFidelityReport fidelity, CancellationToken token)
        => FromPreparedPlan(plan, recipe, fidelity, false, token);

    internal static BlenderPackageRequest FromPreparedPlan(BlendWritePlan plan, BlendRecipe recipe,
        ModelFidelityReport fidelity, bool useWorkerDocument, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(fidelity);
        token.ThrowIfCancellationRequested();
        BlendBindProjectionReceipt.RequireResolvedIdentities(plan.Fidelity, fidelity, token);
        var original = plan.Recipe;
        if (!ReferenceEquals(recipe.GrannySrtPreparation, original.GrannySrtPreparation) ||
            recipe.RootMatrix != original.RootMatrix ||
            BitConverter.DoubleToInt64Bits(recipe.RootScale) != BitConverter.DoubleToInt64Bits(original.RootScale) ||
            recipe.RootRotationAxis != original.RootRotationAxis ||
            BitConverter.DoubleToInt64Bits(recipe.RootRotationRadians) !=
            BitConverter.DoubleToInt64Bits(original.RootRotationRadians) ||
            !recipe.ImagePacking.SequenceEqual(original.ImagePacking) ||
            !recipe.Materials.SequenceEqual(original.Materials) ||
            !recipe.BindProjections.SequenceEqual(original.BindProjections) ||
            (recipe.DirectPreparation is null && plan.NativeLayout is { } layout && !ReferenceEquals(recipe.NativeHierarchyLayout, layout)))
        {
            throw new ArgumentException(
                "A completed recipe must retain the plan's exact preparation and presentation decisions.",
                nameof(recipe));
        }

        recipe.RequireNativeSource(plan.Document, plan.Options.Scale, token);
        // The direct preparation carries no proof; its rows are pending the saved-file sample, and the package
        // mapper requires the report to equal them (BlenderPackageDirectRigMapper.Require).
        recipe.DirectPreparation?.Require(plan, token);
        if (recipe.DirectRigs is not null && recipe.DirectPreparation is null)
        {
            throw new ArgumentException("A normal writer requires the direct preparation of its own plan.",
                nameof(recipe));
        }

        return new BlenderPackageRequest(plan.Document, plan.Options, fidelity, recipe.ImagePacking,
            recipe.BindProjections, recipe.Materials.Select(static material => material?.Display),
            recipe.GrannySrtPreparation, recipe.NativeHierarchyLayout, recipe.StaticArmatureBounds,
            recipe.NativeHierarchyResult, recipe.NativeGeometryResult, recipe.DirectRigs, recipe.DirectPreparation)
        {
            UseWorkerDocument = useWorkerDocument
        };
    }

    /// <summary>Packages a matrix-controller write that is sampled after saving instead of proved before it.</summary>
    /// <param name="plan">The exact plan the preparation was built for.</param>
    /// <param name="preparation">The layout, static receipts and candidate revision of the write.</param>
    /// <param name="fidelity">The preparation's own pre-sampling report.</param>
    /// <param name="useWorkerDocument">Whether the worker reads the source snapshot directly.</param>
    /// <param name="token">Cancels validation.</param>
    /// <returns>
    ///     A request with the plan's layout, receipts and candidate owner and no completed hierarchy or geometry
    ///     evidence.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     The preparation belongs to another plan, or the report is not the preparation's own.
    /// </exception>
    /// <exception cref="InvalidDataException">The report changes a planned identity or leaves a row pending.</exception>
    internal static BlenderPackageRequest FromSampledNative(BlendWritePlan plan,
        BlendNativeSampledPreparation preparation, ModelFidelityReport fidelity, bool useWorkerDocument,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(fidelity);
        token.ThrowIfCancellationRequested();
        BlendBindProjectionReceipt.RequireResolvedIdentities(plan.Fidelity, fidelity, token);
        preparation.RequireSource(plan.Document, plan.Options.Scale);
        if (!ReferenceEquals(preparation.Layout, plan.NativeLayout))
        {
            throw new ArgumentException("A sampled matrix-controller preparation belongs to another plan.",
                nameof(preparation));
        }

        preparation.Require(fidelity, token);
        var recipe = plan.Recipe;
        return new BlenderPackageRequest(plan.Document, plan.Options, fidelity, recipe.ImagePacking,
            recipe.BindProjections, recipe.Materials.Select(static material => material?.Display),
            recipe.GrannySrtPreparation, preparation.Layout, preparation.Bindings)
        {
            UseWorkerDocument = useWorkerDocument,
            SampledNative = preparation
        };
    }

    /// <summary>Snapshots complete source-associated recipes before packaging can select the guarded importer protocol.</summary>
    /// <param name="document">The unchanged original document and skin domain.</param>
    /// <param name="options">The exact requested output scale.</param>
    /// <param name="layout">The admitted layout whose joint attachment parent inverses are identity.</param>
    /// <param name="projections">Historical bind projections, which cannot be mixed with native static recipes.</param>
    /// <param name="bounds">One immutable recipe per original skin, or null for a historical request.</param>
    /// <returns>An owned read-only reference array, or null when no new protocol was requested.</returns>
    /// <exception cref="ArgumentException">The layout, complete palettes, source identity, scale or binding mode disagree.</exception>
    /// <exception cref="NotSupportedException">Retained recipes exceed the bounded package preparation allowance.</exception>
    private static ReadOnlyCollection<BlendArmatureStaticBounds>? ValidateStaticArmatureBounds(ModelDocument document,
        ModelConvertOptions options, BlendNativeHierarchyLayout? layout,
        IReadOnlyList<BlendBindProjection?> projections, IReadOnlyList<BlendArmatureStaticBounds>? bounds)
    {
        if (bounds is null)
        {
            return null;
        }

        if (layout is null || document.Skins.Count == 0 || bounds.Count != document.Skins.Count ||
            projections.Any(static projection => projection is not null))
        {
            throw new ArgumentException(
                "Static armature bounds require an explicit native layout and every original skin without bind projections.",
                nameof(bounds));
        }

        const long maximumBytes = 256L * 1024 * 1024;
        if (bounds.Count > 65_536)
        {
            throw SceneBoundResourceFailure.Create("Static armature package recipes exceed the bounded skin domain.");
        }

        var retained = 4096 + (long)bounds.Count * IntPtr.Size;
        var copy = new BlendArmatureStaticBounds[bounds.Count];
        for (var index = 0; index < copy.Length; index++)
        {
            var recipe = bounds[index] ??
                         throw new ArgumentException("A static armature recipe is missing.", nameof(bounds));
            recipe.RequireSource(document, index, options.Scale);
            recipe.RestChannelOwner?.RequireLayout(layout);
            if (index > 0)
            {
                BlendRootPrecision.RequireSame(copy[0].EvaluatedRootEnvelope, recipe.EvaluatedRootEnvelope);
            }

            if (index > 0 && copy[0].RestChannelOwner is null != recipe.RestChannelOwner is null)
            {
                throw new ArgumentException("Measured rest channels must cover every original skin.", nameof(bounds));
            }

            retained += recipe.RetainedBytes;
            if (retained > maximumBytes)
            {
                throw SceneBoundResourceFailure.Create(
                    "Static armature package recipes exceed the 256 MiB retained allowance.");
            }

            copy[index] = recipe;
        }

        return Array.AsReadOnly(copy);
    }
}
