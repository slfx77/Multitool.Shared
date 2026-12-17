using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Composes geometry and explicit primary-color lowering without losing the source stream's identity.</summary>
internal static class ModelGltfPrimitives
{
    /// <summary>The primitive feature reporting COLOR_0 alpha written as one for a material whose vertex alpha is not opacity.</summary>
    internal const string VertexAlphaFeatureId = "vertex-colors/alpha";

    /// <summary>The primitive feature reporting unit output for explicitly ignored vertex color channels.</summary>
    internal const string IgnoredColorFeatureId = "vertex-colors/ignored";

    /// <summary>
    ///     Combines geometry measurements and color-storage admission without allocating derived geometry or color
    ///     arrays.
    /// </summary>
    /// <param name="source">The structurally validated immutable source primitive.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="cancellationToken">Cancels source scans and fidelity-row validation.</param>
    /// <returns>Bounded rows with unique indexed feature keys; unsupported colors and unresolved shading remain explicit.</returns>
    /// <exception cref="ArgumentException">An input is null, the target is not a primitive, or the scale is invalid.</exception>
    /// <exception cref="InvalidDataException">The source geometry cannot be analyzed safely.</exception>
    /// <exception cref="OperationCanceledException">Planning is canceled.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Plan(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return PlanDetailed(source, primitiveTarget, outputMetersPerUnit, cancellationToken).Fidelity;
    }

    /// <summary>Combines typed geometry and selected-color admission before image preparation can begin.</summary>
    /// <param name="source">The immutable, structurally validated source primitive.</param>
    /// <param name="primitiveTarget">The exact original mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite output multiplier used for geometry bounds.</param>
    /// <param name="cancellationToken">Cancels the single geometry and color admission scans.</param>
    /// <returns>Combined exact rows plus explicit executable support without reason-code inference.</returns>
    /// <exception cref="ArgumentException">The source, target, or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">The source geometry cannot be analyzed safely.</exception>
    internal static ModelGltfPrimitivePlan PlanDetailed(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return PlanDetailed(source, primitiveTarget, outputMetersPerUnit, false, cancellationToken);
    }

    /// <summary>Composes color and geometry conversion with the exact material's output-winding policy.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="cancellationToken">Cancellation during every source scan and any output construction.</param>
    /// <returns>Combined geometry and color evidence using the same source identities.</returns>
    internal static ModelGltfPrimitivePlan PlanDetailed(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, CancellationToken cancellationToken)
    {
        return PlanDetailed(source, primitiveTarget, outputMetersPerUnit, reverseWinding, null, cancellationToken);
    }

    /// <summary>Composes color and geometry conversion with the primitive's measured signed-lane displacement.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">
    ///     The document-level measurement of this primitive's signed-lane lowering
    ///     (<see cref="ModelGltfSignedLanes.Measure" />), or null when none was made.
    /// </param>
    /// <param name="cancellationToken">Cancellation during every source scan.</param>
    /// <returns>Combined geometry and color evidence using the same source identities.</returns>
    internal static ModelGltfPrimitivePlan PlanDetailed(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, SceneSkinLaneEvidence? signedLanes,
        CancellationToken cancellationToken)
    {
        return PlanCore(source, primitiveTarget, outputMetersPerUnit, reverseWinding, signedLanes, true, false, false,
            cancellationToken);
    }

    /// <summary>
    ///     Composes color and geometry conversion with the consuming material's use of TANGENT and vertex alpha, for the
    ///     writer that also plans materials through the vertex-alpha promise of
    ///     <see cref="ModelGltfMaterials.PlanForWriter(ModelDocument, int, bool, CancellationToken)" />.
    /// </summary>
    /// <param name="document">The original document whose material the primitive's material index names.</param>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The document-level measurement of this primitive's signed-lane lowering, or null.</param>
    /// <param name="cancellationToken">Cancellation during every source scan.</param>
    /// <returns>
    ///     Combined geometry and color evidence. When the material samples no normal texture, a tangent basis that glTF
    ///     cannot store is omitted with Dropped rows instead of refusing; when the material's vertex alpha is not opacity,
    ///     a <see cref="VertexAlphaFeatureId" /> row reports COLOR_0 alpha written as one.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The primitive's material index is outside the document.</exception>
    internal static ModelGltfPrimitivePlan PlanDetailed(ModelDocument document, ScenePrimitive source,
        SceneElementRef primitiveTarget, double outputMetersPerUnit, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(source);
        var plan = PlanCore(source, primitiveTarget, outputMetersPerUnit, reverseWinding, signedLanes,
            ModelGltfMaterials.ReadsTangents(document, source.MaterialIndex),
            ModelGltfMaterials.WritesUnitVertexAlpha(document, source.MaterialIndex),
            ModelGltfMaterials.WritesUnitVertexRgb(document, source.MaterialIndex), cancellationToken);
        var limitation = ModelGltfMaterials.ClearcoatBasisLimitation(document, source);
        if (limitation is null)
        {
            return plan;
        }

        var row = new ModelFidelityRow(primitiveTarget, "material/clearcoat-normal-basis",
            ModelFidelityOutcome.Degraded,
            "material.clearcoat-normal-basis-unsupported", limitation);
        return new ModelGltfPrimitivePlan([.. plan.Fidelity, row],
            plan.Limitation is null ? limitation : plan.Limitation + " " + limitation);
    }

    /// <summary>Consumes selected colors from the original source and composes them into separately lowered geometry.</summary>
    /// <param name="source">The structurally validated immutable source primitive, retained throughout both lowerers.</param>
    /// <param name="primitiveTarget">The exact source mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite multiplier used for geometry error measurements.</param>
    /// <param name="cancellationToken">Cancels source interpretation, geometry lowering and derived vertex copying.</param>
    /// <returns>A derived primitive with unchanged non-color geometry channels and combined fidelity evidence.</returns>
    /// <exception cref="ArgumentException">An input is null, the target is not a primitive, or the scale is invalid.</exception>
    /// <exception cref="NotSupportedException">An explicitly selected primary color stream cannot be interpreted.</exception>
    /// <exception cref="InvalidDataException">Safe geometry cannot be produced or lowerers disagree about the vertex domain.</exception>
    /// <exception cref="OperationCanceledException">Conversion is canceled; no partially composed primitive is returned.</exception>
    /// <remarks>
    ///     Color interpretation runs before source declarations are cleared in the derived geometry. Unknown
    ///     primary colors never fall back to legacy vertex placeholders. Material-dependent shading remains pending,
    ///     and the existing scene builder still performs full strict document and material validation.
    /// </remarks>
    internal static ModelGltfPrimitiveResult Apply(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return Apply(source, primitiveTarget, outputMetersPerUnit, false, cancellationToken);
    }

    /// <summary>Composes color and geometry conversion with the exact material's output-winding policy.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="cancellationToken">Cancellation during every source scan and any output construction.</param>
    /// <returns>Combined geometry and color evidence using the same source identities.</returns>
    internal static ModelGltfPrimitiveResult Apply(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, CancellationToken cancellationToken)
    {
        return Apply(source, primitiveTarget, outputMetersPerUnit, reverseWinding, null, cancellationToken);
    }

    /// <summary>Composes color and geometry conversion with the primitive's measured signed-lane displacement.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The document-level measurement of this primitive's signed-lane lowering, or null.</param>
    /// <param name="cancellationToken">Cancellation during every source scan and any output construction.</param>
    /// <returns>Combined geometry and color evidence using the same source identities.</returns>
    internal static ModelGltfPrimitiveResult Apply(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, SceneSkinLaneEvidence? signedLanes,
        CancellationToken cancellationToken)
    {
        return ApplyCore(source, primitiveTarget, outputMetersPerUnit, reverseWinding, signedLanes, true, false, false,
            cancellationToken);
    }

    /// <summary>
    ///     Composes color and geometry conversion with the consuming material's use of TANGENT and vertex alpha, matching
    ///     the rows of the document overload of
    ///     <see
    ///         cref="PlanDetailed(ModelDocument, ScenePrimitive, SceneElementRef, double, bool, SceneSkinLaneEvidence, CancellationToken)" />
    ///     .
    /// </summary>
    /// <param name="document">The original document whose material the primitive's material index names.</param>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The document-level measurement of this primitive's signed-lane lowering, or null.</param>
    /// <param name="cancellationToken">Cancellation during every source scan and any output construction.</param>
    /// <returns>
    ///     The derived primitive, without TANGENT when an unread basis cannot be stored and with COLOR_0 alpha one when the
    ///     material's vertex alpha is not opacity, and its combined evidence.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The primitive's material index is outside the document.</exception>
    internal static ModelGltfPrimitiveResult Apply(ModelDocument document, ScenePrimitive source,
        SceneElementRef primitiveTarget, double outputMetersPerUnit, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (ModelGltfMaterials.ClearcoatBasisLimitation(document, source) is { } limitation)
        {
            throw new InvalidDataException(limitation);
        }

        return ApplyCore(source, primitiveTarget, outputMetersPerUnit, reverseWinding, signedLanes,
            ModelGltfMaterials.ReadsTangents(document, source.MaterialIndex),
            ModelGltfMaterials.WritesUnitVertexAlpha(document, source.MaterialIndex),
            ModelGltfMaterials.WritesUnitVertexRgb(document, source.MaterialIndex), cancellationToken);
    }

    /// <summary>Plans geometry and color storage with explicit material-dependent tangent and vertex-alpha decisions.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The document-level measurement of this primitive's signed-lane lowering, or null.</param>
    /// <param name="tangentsRead">Whether the consuming material samples a normal texture.</param>
    /// <param name="unitAlpha">Whether COLOR_0 alpha is written as one because the material's vertex alpha is not opacity.</param>
    /// <param name="unitColor">Whether explicitly ignored RGB requires unit RGB output.</param>
    /// <param name="cancellationToken">Cancellation during every source scan.</param>
    /// <returns>Combined geometry and color evidence with the same rows that ApplyCore resolves.</returns>
    private static ModelGltfPrimitivePlan PlanCore(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, SceneSkinLaneEvidence? signedLanes, bool tangentsRead,
        bool unitAlpha, bool unitColor, CancellationToken cancellationToken)
    {
        ValidateInputs(source, primitiveTarget, outputMetersPerUnit, cancellationToken);
        var colors = ModelGltfVertexColors.Plan(source, primitiveTarget.Index!.Value,
            primitiveTarget.PrimitiveIndex!.Value, cancellationToken);
        var geometry = ModelGltfGeometry.PlanDetailed(source, primitiveTarget, outputMetersPerUnit,
            colors.StorageFidelity, reverseWinding, signedLanes, tangentsRead, cancellationToken);
        var limitation = geometry.Limitation;
        if (!colors.IsSupported)
        {
            var colorLimitation = $"Primary vertex-color conversion is unavailable ({colors.LimitationCode}).";
            limitation = limitation is null ? colorLimitation : limitation + " " + colorLimitation;
        }

        var colorRows = colors.Fidelity;
        if (unitColor && colors.IsSupported)
        {
            colorRows = [.. colors.Fidelity, IgnoredColorRow(source, primitiveTarget, colors, unitAlpha, cancellationToken)];
        }
        else if (unitAlpha && colors.IsSupported)
        {
            colorRows = [.. colors.Fidelity, UnitAlphaRow(source, primitiveTarget, colors, cancellationToken)];
        }

        return new ModelGltfPrimitivePlan(Combine(geometry.Fidelity, colorRows, cancellationToken), limitation);
    }

    /// <summary>Applies geometry and color storage with explicit material-dependent tangent and vertex-alpha decisions.</summary>
    /// <param name="source">The retained immutable source primitive.</param>
    /// <param name="primitiveTarget">Its original indexed identity.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="reverseWinding">Whether missing normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The document-level measurement of this primitive's signed-lane lowering, or null.</param>
    /// <param name="tangentsRead">Whether the consuming material samples a normal texture.</param>
    /// <param name="unitAlpha">Whether COLOR_0 alpha is written as one because the material's vertex alpha is not opacity.</param>
    /// <param name="unitColor">Whether explicitly ignored RGB requires unit RGB output.</param>
    /// <param name="cancellationToken">Cancellation during every source scan and any output construction.</param>
    /// <returns>A derived primitive with unchanged non-color geometry channels and combined fidelity evidence.</returns>
    /// <exception cref="NotSupportedException">An explicitly selected primary color stream cannot be interpreted.</exception>
    /// <exception cref="InvalidDataException">Safe geometry cannot be produced or lowerers disagree about the vertex domain.</exception>
    private static ModelGltfPrimitiveResult ApplyCore(ScenePrimitive source, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, bool reverseWinding, SceneSkinLaneEvidence? signedLanes, bool tangentsRead,
        bool unitAlpha, bool unitColor, CancellationToken cancellationToken)
    {
        ValidateInputs(source, primitiveTarget, outputMetersPerUnit, cancellationToken);
        var colors = ModelGltfVertexColors.Apply(source, primitiveTarget.Index!.Value,
            primitiveTarget.PrimitiveIndex!.Value, cancellationToken);
        if (!colors.IsSupported)
        {
            throw new NotSupportedException(
                $"Primary vertex-color conversion is unavailable ({colors.LimitationCode}).");
        }

        var geometry = ModelGltfGeometry.Apply(source, primitiveTarget, outputMetersPerUnit,
            colors.StorageFidelity, reverseWinding, signedLanes, tangentsRead, cancellationToken);
        var colorRows = colors.Fidelity;
        var replaceAlpha = false;
        if (unitColor)
        {
            colorRows = [.. colors.Fidelity, IgnoredColorRow(source, primitiveTarget, colors, unitAlpha, cancellationToken)];
            replaceAlpha = unitAlpha;
        }
        else if (unitAlpha)
        {
            var alphaRow = UnitAlphaRow(source, primitiveTarget, colors, cancellationToken);
            colorRows = [.. colors.Fidelity, alphaRow];
            replaceAlpha = alphaRow.Outcome != ModelFidelityOutcome.Exact;
        }

        var fidelity = Combine(geometry.Fidelity, colorRows, cancellationToken);
        if (colors.Colors is null && !replaceAlpha && !unitColor)
        {
            return new ModelGltfPrimitiveResult(geometry.Primitive, fidelity);
        }

        var lowered = geometry.Primitive;
        if (colors.Colors is not null && colors.Colors.Count != lowered.Vertices.Count)
        {
            throw new InvalidDataException("Geometry and primary colors disagree about the retained vertex domain.");
        }

        var result = new ScenePrimitive(lowered.Name,
            ReplaceColors(lowered.Vertices, colors.Colors, replaceAlpha, unitColor, cancellationToken),
            lowered.Indices, lowered.MaterialIndex, colors.ColorEncoding, lowered.MorphTargets, lowered.ExtrasJson,
            lowered.SkinInfluences, lowered.Tangents, lowered.AdditionalTextureCoordinates, lowered.NormalMode)
        {
            Faces = lowered.Faces, PointIndices = lowered.PointIndices, Attributes = lowered.Attributes,
            PrimaryColorAttributeIndex = lowered.PrimaryColorAttributeIndex,
            Purpose = lowered.Purpose, NormalProvenance = lowered.NormalProvenance
        };
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfPrimitiveResult(result, fidelity);
    }

    /// <summary>Checks shared argument shape before either lowerer may inspect or allocate proportional source content.</summary>
    /// <param name="source">The retained source primitive.</param>
    /// <param name="target">The required exact primitive identity.</param>
    /// <param name="scale">The positive finite output multiplier.</param>
    /// <param name="cancellationToken">Prevents work after caller cancellation.</param>
    private static void ValidateInputs(ScenePrimitive source, SceneElementRef target, double scale,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Kind != SceneElementKind.Primitive)
        {
            throw new ArgumentException("Primitive composition requires an exact primitive target.", nameof(target));
        }

        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Combines independent fixed-key rows under the shared fidelity count, text and identity limits.</summary>
    /// <param name="geometry">The exact geometry-conversion and source-omission evidence.</param>
    /// <param name="colors">The distinct color-storage and pending-shading evidence.</param>
    /// <param name="cancellationToken">Cancels copying and key validation.</param>
    /// <returns>An immutable row snapshot with geometry first and color rows last.</returns>
    private static IReadOnlyList<ModelFidelityRow> Combine(IReadOnlyList<ModelFidelityRow> geometry,
        IReadOnlyList<ModelFidelityRow> colors, CancellationToken cancellationToken)
    {
        return new ModelFidelityReport(geometry.Concat(colors), cancellationToken).Rows;
    }

    /// <summary>
    ///     Reports COLOR_0 alpha written as one for a material whose vertex alpha is not opacity, measured over the alpha
    ///     values the ordinary color path would otherwise write.
    /// </summary>
    /// <param name="source">The admitted source primitive.</param>
    /// <param name="target">Its exact primitive identity.</param>
    /// <param name="colors">The supported color admission, selecting the primary stream or the legacy vertex colors.</param>
    /// <param name="cancellationToken">Cancels at bounded vertex intervals.</param>
    /// <returns>
    ///     Exact when every such alpha is already one; otherwise Dropped, naming the replaced count and largest
    ///     difference.
    /// </returns>
    /// <remarks>
    ///     glTF multiplies COLOR_0 alpha into base-color alpha, which Mask and Blend use as coverage. A source that
    ///     declares vertex alpha not to be opacity draws without it, so writing one keeps the drawn coverage and color; the
    ///     replaced values, such as a wind weight, carry no drawn meaning in glTF and are not carried.
    /// </remarks>
    private static ModelFidelityRow UnitAlphaRow(ScenePrimitive source, SceneElementRef target,
        ModelGltfVertexColorResult colors, CancellationToken cancellationToken)
    {
        var replaced = 0;
        double largest = 0;
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var alpha = colors.SourceAttributeIndex is null
                ? source.Vertices[vertex].Color.W
                : Math.Clamp(ModelGltfVertexColors.ReadSourceColor(source, vertex).W, 0f, 1f);
#pragma warning disable S1244 // Any stored alpha other than exact one is replaced and must be counted as dropped.
            if (alpha == 1)
            {
                continue;
            }
#pragma warning restore S1244
            replaced++;
            largest = Math.Max(largest, Math.Abs(1d - alpha));
        }

        return replaced == 0
            ? new ModelFidelityRow(target, VertexAlphaFeatureId, ModelFidelityOutcome.Exact,
                "colors.non-opacity-alpha-unit",
                "The consuming material declares that vertex alpha is not opacity. Every COLOR_0 alpha this primitive writes is already one, so COLOR_0 cannot change coverage and no value is replaced.")
            : new ModelFidelityRow(target, VertexAlphaFeatureId, ModelFidelityOutcome.Dropped,
                "colors.non-opacity-alpha-omitted",
                string.Create(CultureInfo.InvariantCulture,
                    $"The consuming material declares that vertex alpha is not opacity, but glTF multiplies COLOR_0 alpha into base-color alpha. COLOR_0 alpha is therefore written as one: {replaced} of {source.Vertices.Count} vertices carry another source alpha (largest difference {largest:R}), whose meaning, such as a wind weight, is not drawn by glTF and is not carried. RGB is unchanged, so the drawn color and coverage follow the source."));
    }

    /// <summary>Reports source RGB and any unused source alpha that the writer replaces with one.</summary>
    /// <param name="source">The original primitive, including any explicitly selected primary color stream.</param>
    /// <param name="target">The exact primitive identity.</param>
    /// <param name="colors">The already admitted color storage; unknown or nonfinite primary storage stays refused.</param>
    /// <param name="unitAlpha">Whether the material also ignores alpha.</param>
    /// <param name="cancellationToken">Cancels at bounded vertex intervals.</param>
    /// <returns>Exact for already unit channels; otherwise Dropped with changed-vertex count and source-component distance.</returns>
    private static ModelFidelityRow IgnoredColorRow(ScenePrimitive source, SceneElementRef target,
        ModelGltfVertexColorResult colors, bool unitAlpha, CancellationToken cancellationToken)
    {
        var replaced = 0;
        double largest = 0;
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            if ((vertex & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var color = colors.SourceAttributeIndex is null
                ? source.Vertices[vertex].Color
                : ModelGltfVertexColors.ReadSourceColor(source, vertex);
            if (!unitAlpha)
            {
                color.W = 1;
            }

            if (color == Vector4.One)
            {
                continue;
            }

            replaced++;
            largest = Math.Max(largest, Math.Max(Math.Max(Math.Abs(1d - color.X), Math.Abs(1d - color.Y)),
                Math.Max(Math.Abs(1d - color.Z), Math.Abs(1d - color.W))));
        }

        var channels = unitAlpha ? "rgba" : "rgb";
        var opacity = unitAlpha ? "declares vertex alpha not to be opacity" : "uses the retained vertex alpha for opacity";
        return new ModelFidelityRow(target, IgnoredColorFeatureId,
            replaced == 0 ? ModelFidelityOutcome.Exact : ModelFidelityOutcome.Dropped,
            $"colors.ignored-{channels}-{(replaced == 0 ? "unit" : "omitted")}",
            string.Create(CultureInfo.InvariantCulture,
                $"The consuming material ignores vertex RGB and {opacity}. COLOR_0 {channels.ToUpperInvariant()} is written as one: {replaced} of {source.Vertices.Count} source vertices differ (largest source-component difference {largest:R}). This reports the omitted source values without asserting lighting equivalence."));
    }

    /// <summary>Streams color-only replacements into the primitive constructor's single owned vertex snapshot.</summary>
    /// <param name="vertices">The geometry lowerer's unchanged vertex order and non-color fields.</param>
    /// <param name="colors">The parallel owned linear colors from the original source stream, or null for legacy colors.</param>
    /// <param name="unitAlpha">Whether every written alpha becomes one because the material's vertex alpha is not opacity.</param>
    /// <param name="unitColor">Whether the material ignores RGB, requiring unit RGB values.</param>
    /// <param name="cancellationToken">Cancels at each copied vertex.</param>
    /// <returns>Value-type vertices that differ only in Color; no intermediate complete vertex array is retained here.</returns>
    private static IEnumerable<SceneVertex> ReplaceColors(IReadOnlyList<SceneVertex> vertices,
        IReadOnlyList<Vector4>? colors, bool unitAlpha, bool unitColor, CancellationToken cancellationToken)
    {
        for (var index = 0; index < vertices.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var color = colors?[index] ?? vertices[index].Color;
            if (unitColor)
            {
                color = new Vector4(1f, 1f, 1f, color.W);
            }

            yield return vertices[index] with { Color = unitAlpha ? color with { W = 1 } : color };
        }
    }
}
