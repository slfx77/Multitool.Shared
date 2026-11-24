// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Purely classifies every feature instance of a document for the Blender writer, one row per instance.</summary>
/// <remarks>
///     Admission never decodes pixels, reads files or starts Blender. Rows are keyed by exact element index
///     and an ordinal feature id; display names never participate in identity. Every Approximated row carries an
///     observed error established at plan time within its bound, as the shared row constructor requires.
/// </remarks>
internal static class BlendAdmission
{
    /// <summary>Plans the document and returns the plan holding the same document, environment and options references.</summary>
    /// <param name="document">The structurally validated read-once document.</param>
    /// <param name="environment">The Blender preflight result; a null executable path does not block planning.</param>
    /// <param name="options">The immutable common options.</param>
    /// <param name="cancellationToken">Cancels traversal.</param>
    /// <returns>The plan with its fidelity report and typed recipe.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidDataException">The document needs more rows or text than the shared report accepts.</exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires reader preparation or a new typed
    ///     animation collection has no implemented Blender conversion.
    /// </exception>
    public static BlendWritePlan Plan(ModelDocument document, BlendWriterEnvironment environment,
        ModelConvertOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        SceneValidation.RequirePreparedMaterials(document, cancellationToken);
        var nativeLayout = BlendNativeAdmission.TryCreateLayout(document, cancellationToken);
        var preparation = new BlendGrannySrtPreparation();
        var nativeAnimation = nativeLayout is null
            ? RequireSupportedAnimation(document, cancellationToken, preparation)
            : BlendAnimationAdmission.ValidateForNativePreparation(document, nativeLayout, preparation,
                cancellationToken);

        var rows = new List<ModelFidelityRow>();
        var metersPerUnit = document.Units?.MetersPerUnit ?? 1;
        var rootScale = metersPerUnit * options.Scale;
        BlendDocumentFidelity.ComputeRoot(document, rootScale, out var rootMatrix, out var rootAxis, out var rootRadians);
        BlendDocumentFidelity.AddDocumentRows(document, options, rootScale, rootAxis, rootRadians, rows, cancellationToken);
        var packing = BlendImageFidelity.AddImageRows(document, rows, cancellationToken);
        BlendImageFidelity.AddSamplerRows(document, rows, cancellationToken);
        var materials = BlendMaterialFidelity.AddMaterialRows(document, options, packing, rows, cancellationToken);
        var lanes = BlendSkinLaneLowering.Create(document, cancellationToken);
        var laneEvidence = nativeLayout is null
            ? BlendSkinLaneDisplacement.Measure(document, lanes, nativeAnimation, options.Layers, cancellationToken)
            : new Dictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence>();
        BlendMeshFidelity.AddMeshRows(document, options.Scale, rootScale, lanes, laneEvidence, rows, cancellationToken);
        var bindProjections = nativeLayout is null
            ? BlendSkinFidelity.AddSkinRows(document, options, rootScale, nativeAnimation, lanes, rows, cancellationToken)
            : BlendNativeFidelity.AddSkins(document, rows, cancellationToken);
        if (nativeLayout is null)
        {
            BlendSkinFidelity.AddAnimatedWeightRows(document, nativeAnimation, rows, cancellationToken);
        }

        var linearTargets = SceneLinearRestFidelity.Targets(document, cancellationToken);
        BlendNodeFidelity.AddNodeRows(document, nativeAnimation, options.Scale, rows, nativeLayout, linearTargets, cancellationToken);
        BlendCameraProjection.AddRows(document, rootScale, rows, cancellationToken);
        BlendReflectedFaceAdmission.AddRows(document, rows, rootMatrix, cancellationToken);
        rows.AddRange(SceneBillboardSourceScaleFidelity.CreateRows(document, cancellationToken));
        // The same shared rows the GLB writer reports: each target's object TRS is its written components.
        rows.AddRange(SceneLinearRestFidelity.CreateRows(SceneLinearRestFidelity.Measure(document, cancellationToken),
            document.Units is null ? null : rootScale, cancellationToken));
        BlendAnimationFidelity.AddAnimationRows(document, rows, preparation, nativeLayout, cancellationToken);
        if (nativeLayout is not null)
        {
            BlendNativeFidelity.AddPhases(document, rows, cancellationToken);
            // The planned route is stated once, so a plan and its write report the same construction.
            rows.Add(BlendExportRouteSelection.Row(
                BlendExportRouteSelection.Select(document, nativeLayout, cancellationToken)));
        }

        BlendDocumentFidelity.AddPaletteRows(document, rows, cancellationToken);

        if (rows.Count > ModelFidelityReport.MaximumRows)
        {
            throw new InvalidDataException(FormattableString.Invariant(
                $"The Blender plan needs {rows.Count} fidelity rows, above the shared limit of {ModelFidelityReport.MaximumRows}."));
        }

        ModelFidelityReport report;
        try
        {
            report = new ModelFidelityReport(rows, cancellationToken);
        }
        catch (ArgumentException error)
        {
            throw new InvalidDataException(
                "The Blender plan's fidelity rows exceed the shared report budget: " + error.Message, error);
        }

        var recipe = new BlendRecipe(rootMatrix, rootScale, rootAxis, rootRadians, packing, materials, bindProjections,
            preparation);
        return new BlendWritePlan(document, environment, options, report, recipe, nativeLayout, cancellationToken);
    }

    /// <summary>Returns an ordinary resolved report and refuses native work that requires write-time evidence.</summary>
    /// <param name="plan">The admitted plan.</param>
    /// <param name="environment">The exact environment the plan was made with.</param>
    /// <param name="cancellationToken">Cancels source material preparation checks before resolution.</param>
    /// <returns>The report whose rows keep their planned identities.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">The environment is not the plan's environment.</exception>
    /// <exception cref="InvalidOperationException">The plan requires native evidence unavailable to pure resolution.</exception>
    /// <exception cref="NotSupportedException">
    ///     A source material still requires reader preparation or a new typed
    ///     animation collection has no implemented Blender conversion.
    /// </exception>
    public static ModelFidelityReport Resolve(BlendWritePlan plan, BlendWriterEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(environment);
        if (!ReferenceEquals(plan.Environment, environment))
        {
            throw new ArgumentException("The plan was admitted against a different preflight environment.",
                nameof(environment));
        }

        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        if (plan.NativeLayout is not null)
        {
            throw new InvalidOperationException(
                "Native Blender fidelity requires write-time measured static factors and complete geometry preparation. The pure resolver cannot launch Blender or create preparation files.");
        }

        RequireSupportedAnimation(plan.Document, cancellationToken, plan.Recipe.GrannySrtPreparation);
        if (plan.Fidelity.PendingCount != 0)
        {
            throw new InvalidOperationException(
                "The Blender plan carries pending rows, which this cut has no resolver for.");
        }

        return plan.Fidelity;
    }

    /// <summary>Resolves a native write from its complete owned recipe without modifying the pending plan.</summary>
    /// <param name="plan">The exact source, environment and fixed feature identities selected during planning.</param>
    /// <param name="completedRecipe">Measured static owners and complete geometry under the unchanged plan cache.</param>
    /// <param name="cancellationToken">Cancels validation before returning the complete report.</param>
    /// <returns>The same report identities with only native pending rows replaced.</returns>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlendRecipe completedRecipe,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(completedRecipe);
        if (plan.NativeLayout is null)
        {
            return Resolve(plan, plan.BlendEnvironment, cancellationToken);
        }

        SceneValidation.RequirePreparedMaterials(plan.Document, cancellationToken);
        completedRecipe.RequireNativeSource(plan.Document, plan.Options.Scale, cancellationToken);
        BlendAnimationAdmission.Validate(plan.Document, cancellationToken, completedRecipe.GrannySrtPreparation,
            completedRecipe.NativeGeometryResult ??
            throw new InvalidOperationException("Native resolution requires complete geometry evidence."));
        return BlendNativeFidelity.Resolve(plan, completedRecipe, cancellationToken);
    }

    /// <summary>Admits complete native numeric clips and refuses unsupported typed collections before publication.</summary>
    /// <param name="document">The immutable source; unsupported legacy clips retain explicit dropped rows.</param>
    /// <param name="cancellationToken">Cancels numeric and metadata admission.</param>
    /// <param name="preparation">Optional bounded owner for successful source conversions.</param>
    /// <returns>Whether a complete native clip selects animated bind preparation.</returns>
    /// <exception cref="NotSupportedException">An animation cannot be represented within the native payload limits.</exception>
    internal static bool RequireSupportedAnimation(ModelDocument document, CancellationToken cancellationToken,
        BlendGrannySrtPreparation? preparation = null)
    {
        return BlendAnimationAdmission.Validate(document, cancellationToken, preparation);
    }

    /// <summary>Whether a container label is a loader candidate; this does not qualify its encoded format or pixels.</summary>
    /// <param name="container">The reader's exact container label.</param>
    /// <returns>True for dds, png and tga, compared without case and with an optional leading dot.</returns>
    internal static bool IsBlenderReadableContainer(string container)
    {
        return BlendImageFidelity.IsBlenderReadableContainer(container);
    }

    /// <summary>Document-space world matrices (row-vector convention, no output root), parents before children.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <returns>One rest world per node, also used by the camera-facing animation qualification.</returns>
    internal static Matrix4x4[] WorldMatrices(ModelDocument document)
    {
        return BlendNodeFidelity.WorldMatrices(document);
    }

    /// <summary>Whether a lit surface under a compiled render-state blend is drawn through the lit closure.</summary>
    /// <remarks>
    ///     Mirrors <c>_display_blend_closure</c> in <c>Python/import_model.py</c>: an equation with a lit curve
    ///     (tabulated: over, SRC_ALPHA/ONE, ONE/ONE, replace; or the generic linear curve of any other lit-scaled equation)
    ///     reaches the lit closure, scaled by m(As), which a lit curve never makes identically zero; every other one draws the
    ///     unlit color, so no lit response (specular included) reaches the output. The importer's specular-color animation
    ///     gate (<c>_specular_reaches_output</c>) refuses exactly where this is false: it asks the display record for a lit
    ///     curve (<c>_display_blend_route</c>), never the uniform-source-scale rule of the portable route.
    /// </remarks>
    /// <param name="recipe">A compiled recipe.</param>
    /// <returns>True when the lit closure is drawn.</returns>
    internal static bool DrawsLitClosure(BlendMaterialRecipe recipe)
    {
        return BlendMaterialFidelity.DrawsLitClosure(recipe);
    }
}
