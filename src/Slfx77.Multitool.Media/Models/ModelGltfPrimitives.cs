using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Composes geometry and explicit primary-color lowering without losing the source stream's identity.</summary>
internal static class ModelGltfPrimitives
{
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
        ValidateInputs(source, primitiveTarget, outputMetersPerUnit, cancellationToken);
        var colors = ModelGltfVertexColors.Plan(source, primitiveTarget.Index!.Value,
            primitiveTarget.PrimitiveIndex!.Value, cancellationToken);
        var geometry = ModelGltfGeometry.PlanDetailed(source, primitiveTarget, outputMetersPerUnit,
            colors.StorageFidelity, reverseWinding, signedLanes, cancellationToken);
        var limitation = geometry.Limitation;
        if (!colors.IsSupported)
        {
            var colorLimitation = $"Primary vertex-color conversion is unavailable ({colors.LimitationCode}).";
            limitation = limitation is null ? colorLimitation : limitation + " " + colorLimitation;
        }

        return new ModelGltfPrimitivePlan(Combine(geometry.Fidelity, colors.Fidelity, cancellationToken), limitation);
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
        ValidateInputs(source, primitiveTarget, outputMetersPerUnit, cancellationToken);
        var colors = ModelGltfVertexColors.Apply(source, primitiveTarget.Index!.Value,
            primitiveTarget.PrimitiveIndex!.Value, cancellationToken);
        if (!colors.IsSupported)
            throw new NotSupportedException(
                $"Primary vertex-color conversion is unavailable ({colors.LimitationCode}).");
        var geometry = ModelGltfGeometry.Apply(source, primitiveTarget, outputMetersPerUnit,
            colors.StorageFidelity, reverseWinding, signedLanes, cancellationToken);
        var fidelity = Combine(geometry.Fidelity, colors.Fidelity, cancellationToken);
        if (colors.Colors is null) return new ModelGltfPrimitiveResult(geometry.Primitive, fidelity);
        var lowered = geometry.Primitive;
        if (colors.Colors.Count != lowered.Vertices.Count)
            throw new InvalidDataException("Geometry and primary colors disagree about the retained vertex domain.");
        var result = new ScenePrimitive(lowered.Name, ReplaceColors(lowered.Vertices, colors.Colors, cancellationToken),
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
            throw new ArgumentException("Primitive composition requires an exact primitive target.", nameof(target));
        if (!double.IsFinite(scale) || scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale));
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

    /// <summary>Streams color-only replacements into the primitive constructor's single owned vertex snapshot.</summary>
    /// <param name="vertices">The geometry lowerer's unchanged vertex order and non-color fields.</param>
    /// <param name="colors">The parallel owned linear colors from the original source stream.</param>
    /// <param name="cancellationToken">Cancels at each copied vertex.</param>
    /// <returns>Value-type vertices that differ only in Color; no intermediate complete vertex array is retained here.</returns>
    private static IEnumerable<SceneVertex> ReplaceColors(IReadOnlyList<SceneVertex> vertices,
        IReadOnlyList<Vector4> colors, CancellationToken cancellationToken)
    {
        for (var index = 0; index < vertices.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return vertices[index] with { Color = colors[index] };
        }
    }
}
