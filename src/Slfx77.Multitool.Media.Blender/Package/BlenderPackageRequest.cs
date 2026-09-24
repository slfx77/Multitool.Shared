// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Binds the exact document, common options, feature report and per-image packing decisions one package carries.</summary>
/// <remarks>The request owns no decoded pixels, process or parser handles. The document is read directly; its
/// buffers are written verbatim in little-endian form and its image payloads are copied as stored.</remarks>
public sealed class BlenderPackageRequest
{
    /// <summary>Retains the analyzed objects and snapshots the packing decisions without consulting the images.</summary>
    /// <param name="document">The exact read-once source document.</param>
    /// <param name="options">The immutable common options supplying the output scale and layer selection.</param>
    /// <param name="fidelity">The feature report to embed; a resolved report when the caller has one.</param>
    /// <param name="imagePacking">One packing decision per document image, in image order.</param>
    /// <param name="bindProjections">Optional immutable static rest projections, parallel to skins and their fidelity decisions.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Packing or projection counts, values or fidelity decisions do not match the document and options.</exception>
    public BlenderPackageRequest(ModelDocument document, ModelConvertOptions options, ModelFidelityReport fidelity,
        IEnumerable<BlenderPackageImagePacking> imagePacking, IEnumerable<BlendBindProjection?>? bindProjections = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(fidelity);
        ArgumentNullException.ThrowIfNull(imagePacking);
        var packing = imagePacking.ToArray();
        if (packing.Length != document.Images.Count)
            throw new ArgumentException("One image packing decision is required per document image.", nameof(imagePacking));
        foreach (var decision in packing)
        {
            if (!Enum.IsDefined(decision))
                throw new ArgumentException("An image packing decision is undefined.", nameof(imagePacking));
        }
        Document = document;
        Options = options;
        Fidelity = fidelity;
        ImagePacking = Array.AsReadOnly(packing);
        var projections = bindProjections?.ToArray() ?? new BlendBindProjection?[document.Skins.Count];
        if (projections.Length != document.Skins.Count)
            throw new ArgumentException("One optional bind projection is required per skin.", nameof(bindProjections));
        var bindRows = fidelity.Rows.Where(static row => row.Target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
            .ToDictionary(static row => row.Target.Index.GetValueOrDefault(-1));
        for (var skinIndex = 0; skinIndex < projections.Length; skinIndex++)
        {
            var projection = projections[skinIndex];
            var row = bindRows.GetValueOrDefault(skinIndex);
            if ((projection is not null) != (row?.ReasonCode == BlendReasonCodes.BindProjected))
                throw new ArgumentException("A bind projection and its planned fidelity row must agree.", nameof(bindProjections));
            if (projection is null) continue;
            var skin = document.Skins[skinIndex];
            if (skin.BindMode != SceneSkinBindMode.InverseBind || projection.RestMatrices.Count != skin.JointNodeIndices.Count ||
                projection.JointWorldMatrices.Count != skin.JointNodeIndices.Count ||
                row is not { Outcome: ModelFidelityOutcome.Approximated, Bounds: { } bounds } ||
                bounds.ObservedError != projection.MaximumErrorMeters ||
                bounds.MaximumError != projection.MaximumAllowedErrorMeters ||
                projection.MaximumAllowedErrorMeters != BlendFidelityBounds.PositionMaximumMeters * options.Scale)
                throw new ArgumentException("The bind projection does not match its skin, options and fidelity bound.", nameof(bindProjections));
        }
        BindProjections = Array.AsReadOnly(projections);
    }

    /// <summary>The exact source document, never modified by packaging.</summary>
    public ModelDocument Document { get; }

    /// <summary>The immutable common options; <see cref="ModelConvertOptions.Scale"/> and <see cref="ModelConvertOptions.Layers"/> reach the manifest.</summary>
    public ModelConvertOptions Options { get; }

    /// <summary>The feature report embedded as the manifest's fidelity rows.</summary>
    public ModelFidelityReport Fidelity { get; }

    /// <summary>The owned per-image packing decisions, parallel to <see cref="ModelDocument.Images"/>.</summary>
    public IReadOnlyList<BlenderPackageImagePacking> ImagePacking { get; }

    /// <summary>The owned optional near-rigid projections in skin order; original inverse binds remain authoritative.</summary>
    public IReadOnlyList<BlendBindProjection?> BindProjections { get; }

    /// <summary>Builds a request from an admitted writer plan, optionally substituting the write-time resolved report.</summary>
    /// <param name="plan">The plan holding the document, options and pre-resolution report.</param>
    /// <param name="imagePacking">The admission's per-image packing decisions, in image order.</param>
    /// <param name="resolvedFidelity">The report after pending rows were resolved, or null to embed the plan's report.</param>
    /// <returns>A request referencing the plan's document and options without copying them.</returns>
    /// <exception cref="ArgumentNullException">The plan or packing sequence is null.</exception>
    public static BlenderPackageRequest FromPlan(ModelWritePlan plan, IEnumerable<BlenderPackageImagePacking> imagePacking,
        ModelFidelityReport? resolvedFidelity = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var projections = plan is BlendWritePlan blendPlan ? blendPlan.Recipe.BindProjections : null;
        return new BlenderPackageRequest(plan.Document, plan.Options, resolvedFidelity ?? plan.Fidelity, imagePacking, projections);
    }
}
