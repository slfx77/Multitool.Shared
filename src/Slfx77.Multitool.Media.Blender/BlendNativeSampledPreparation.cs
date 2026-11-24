// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Owns a matrix-controller write that is sampled after saving instead of proved before it: the plan's native
///     layout, the measured static armature receipts and the candidate revision the package is built from.
/// </summary>
/// <remarks>
///     <para>
///         The matrix-controller route keeps its construction: the planned native layout, the measured armature rests
///         and helper factors of Blender's static preparation (<see cref="BlendArmatureNativePreparation" />), and the
///         native keys of the plan's candidate owner as first prepared. It no longer runs its hierarchy or geometry
///         interval analysis, so no key is refined and nothing about the geometry is claimed before the file exists.
///         The writer samples the saved file (<see cref="BlendSavedPoseAcceptance" />) and replaces the rows pending
///         that sample (<see cref="BlendSavedPoseRows" />) with the measurement.
///     </para>
///     <para>
///         The package is built from the candidate revision recorded here, and the writer publishes only at that same
///         revision (<see cref="ExecuteAtRevision" />), so a candidate changed after packaging can never be
///         published under rows that describe another one.
///     </para>
/// </remarks>
internal sealed class BlendNativeSampledPreparation
{
    private readonly BlendWritePlan _plan;

    /// <summary>Retains the plan's layout and the static receipts measured for its skins.</summary>
    /// <param name="plan">A plan on the matrix-controller route.</param>
    /// <param name="layout">The plan's exact native layout.</param>
    /// <param name="bindings">The measured static receipts in original skin order, or null without skins.</param>
    /// <exception cref="ArgumentException">
    ///     The plan is not on the matrix-controller route, the layout is not the plan's, or the receipts do not cover
    ///     exactly the plan's skins.
    /// </exception>
    internal BlendNativeSampledPreparation(BlendWritePlan plan, BlendNativeHierarchyLayout layout,
        IReadOnlyList<BlendArmatureStaticBounds>? bindings)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(layout);
        if (plan.Route != BlendExportRoute.MatrixControllers || !ReferenceEquals(plan.NativeLayout, layout))
        {
            throw new ArgumentException("A sampled matrix-controller write requires its plan's exact native layout.",
                nameof(layout));
        }

        if ((bindings?.Count ?? 0) != plan.Document.Skins.Count)
        {
            throw new ArgumentException("A sampled matrix-controller write requires a static receipt per skin.",
                nameof(bindings));
        }

        _plan = plan;
        Layout = layout;
        Bindings = bindings?.ToArray();
        Revision = plan.Recipe.GrannySrtPreparation.NativeRevision;
    }

    /// <summary>The plan's exact native layout.</summary>
    internal BlendNativeHierarchyLayout Layout { get; }

    /// <summary>The measured static receipts in original skin order, or null without skins.</summary>
    internal IReadOnlyList<BlendArmatureStaticBounds>? Bindings { get; }

    /// <summary>The candidate revision the package and the sampling schedule are built from.</summary>
    internal long Revision { get; }

    /// <summary>Resolves every pending row of the plan in its pre-sampling form.</summary>
    /// <param name="token">Cancels row traversal.</param>
    /// <returns>The plan's identities in plan order with no pending row.</returns>
    /// <exception cref="InvalidOperationException">A pending row is not a native preparation row.</exception>
    internal ModelFidelityReport ResolveFidelity(CancellationToken token)
    {
        var placing = BlendSavedPoseRows.PlacingNodes(_plan.Document, token);
        var clips = _plan.Document.Animations.Count != 0;
        var rows = new ModelFidelityRow[_plan.Fidelity.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = _plan.Fidelity.Rows[index];
            rows[index] = row.IsPending ? Complete(row, placing, clips) : row;
        }

        var report = new ModelFidelityReport(rows, token);
        BlendBindProjectionReceipt.RequireResolvedIdentities(_plan.Fidelity, report, token);
        return report;
    }

    /// <summary>Requires a package report to equal this preparation's own pre-sampling report.</summary>
    /// <param name="report">The report a package carries.</param>
    /// <param name="token">Cancels the comparison.</param>
    /// <exception cref="ArgumentException">The report differs from the preparation's.</exception>
    internal void Require(ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        var expected = ResolveFidelity(token);
        if (report.Rows.Count != expected.Rows.Count || !report.Rows.SequenceEqual(expected.Rows))
        {
            throw new ArgumentException(
                "A sampled matrix-controller package must carry the preparation's own rows pending the sample.",
                nameof(report));
        }
    }

    /// <summary>Requires the exact source and option scale of this preparation's plan.</summary>
    /// <param name="document">The source a package claims.</param>
    /// <param name="optionScale">The option scale it claims.</param>
    /// <exception cref="ArgumentException">Either differs from the plan's.</exception>
    internal void RequireSource(ModelDocument document, double optionScale)
    {
        if (!ReferenceEquals(document, _plan.Document) ||
            BitConverter.DoubleToInt64Bits(optionScale) != BitConverter.DoubleToInt64Bits(_plan.Options.Scale))
        {
            throw new ArgumentException("A sampled matrix-controller package belongs to another source or scale.",
                nameof(document));
        }

        Layout.RequireSource(document);
    }

    /// <summary>Builds the package request for this write with the given pre-sampling report.</summary>
    /// <param name="report">This preparation's own report (<see cref="ResolveFidelity" />).</param>
    /// <param name="useWorkerDocument">Whether the worker reads the source snapshot directly.</param>
    /// <param name="token">Cancels validation.</param>
    /// <returns>A request with the layout and receipts and no proof evidence.</returns>
    internal BlenderPackageRequest PackageRequest(ModelFidelityReport report, bool useWorkerDocument,
        CancellationToken token)
    {
        return BlenderPackageRequest.FromSampledNative(_plan, this, report, useWorkerDocument, token);
    }

    /// <summary>Requires the candidates to be still at the packaged revision before the file is sampled.</summary>
    /// <exception cref="InvalidOperationException">The candidates changed after packaging.</exception>
    internal void RequireCurrentRevision()
    {
        if (_plan.Recipe.GrannySrtPreparation.NativeRevision != Revision)
        {
            throw new InvalidOperationException(
                "Native candidates changed after the package was built, so the saved file is not the one packaged.");
        }
    }

    /// <summary>Publishes only while the plan's candidates are still at the packaged revision.</summary>
    /// <param name="publication">The synchronous commit.</param>
    /// <exception cref="InvalidOperationException">The candidates changed after packaging or are changing.</exception>
    internal void ExecuteAtRevision(Action publication)
    {
        _plan.Recipe.GrannySrtPreparation.ExecuteAtNativeRevision(Revision, publication);
    }

    /// <summary>Maps the closed set of pending native features to their final or pre-sampling rows.</summary>
    private ModelFidelityRow Complete(ModelFidelityRow row, bool[] placing, bool clips)
    {
        if (row.ReasonCode != BlendNativeFidelity.PendingReason)
        {
            throw new InvalidOperationException("A sampled native write cannot resolve an unrelated pending row.");
        }

        var target = row.Target;
        if (target.Kind == SceneElementKind.Node && target.Index is { } node)
        {
            if (row.FeatureId == BlendSavedPoseRows.WorldFeature)
            {
                return BlendSavedPoseRows.World(row, BlendExportRoute.MatrixControllers,
                    clips && (uint)node < (uint)placing.Length && placing[node]);
            }

            if (row.FeatureId == "transform")
            {
                return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.NodeMatrix,
                    _plan.Document.Nodes[node].RigidSkinBinding is not null
                        ? "The rigid palette association uses its selected inverse bind or joint-local identity " +
                          "under the original joint, without vertex skinning. Original declarations remain retained."
                        : Layout.IsDirectMatrix(node)
                            ? "The complete stored local matrix uses identity components and the native " +
                              "parent-inverse matrix; original declarations remain retained."
                            : "Authored local components retain their source representation within the mixed native " +
                              "hierarchy.");
            }
        }

        if (target.Kind == SceneElementKind.Skin && row.FeatureId == "bind")
        {
            return Row(row, ModelFidelityOutcome.Converted, "bind-native-measured",
                "Every native bone rest and helper factor was measured in Blender and must match again during final " +
                "import. Original binds are retained without static projection; the saved file's sampled clip " +
                "positions measure the resulting deformation.");
        }

        if (target.Kind == SceneElementKind.Primitive && row.FeatureId is "skin/weightSum" or "skin/vertexGroups")
        {
            return Row(row, ModelFidelityOutcome.Converted, "native-geometry-raw-weights",
                "Original four-byte skin inputs and decoded lanes remain retained and are written as Blender vertex " +
                "groups with group accumulation and modifier normalization. No near-one weight-sum assumption is " +
                "used; the saved file's sampled clip positions include the effect of the emitted groups.");
        }

        if (target.Kind == SceneElementKind.Animation && row.FeatureId == "clip")
        {
            return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationNativeCurves,
                "This original clip retains its native channels, clocks, controls and source identity. The saved " +
                "file is sampled over its whole playback; its position row states the measured worst distance. " +
                "Independent playback does not certify action blending.");
        }

        if (target.Kind == SceneElementKind.Animation &&
            row.FeatureId.StartsWith("animation/matrix-tracks/", StringComparison.Ordinal) &&
            row.FeatureId.EndsWith("/components", StringComparison.Ordinal))
        {
            return Row(row, ModelFidelityOutcome.Converted, BlendReasonCodes.AnimationMatrixComponents,
                "Raw Granny 2 samples use the prepared Float32 matrix keys and original source clocks without TRS " +
                "decomposition; no key is added to meet a bound. The saved file is sampled at every key time and " +
                "between key times; the clip's position row states the measured worst distance.");
        }

        if (target.Kind is SceneElementKind.Document or SceneElementKind.Animation &&
            row.FeatureId.StartsWith("geometry/native-", StringComparison.Ordinal))
        {
            return BlendSavedPoseRows.Phase(row, BlendExportRoute.MatrixControllers, _plan.Options.Scale);
        }

        throw new InvalidOperationException("A sampled native write encountered an unrecognized pending feature.");
    }

    private static ModelFidelityRow Row(ModelFidelityRow source, ModelFidelityOutcome outcome, string reason,
        string description)
    {
        return new ModelFidelityRow(source.Target, source.FeatureId, outcome, reason, description);
    }
}
