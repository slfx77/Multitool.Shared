// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers source primitive geometry without welding, pruning influences, or guessing attribute semantics.</summary>
/// <remarks>
///     Callers perform document structural validation and separately lower primary colors and materials.
///     Planning scans input with bounded evidence storage and creates no output geometry buffers. Missing-normal
///     reconstruction uses O(vertices) scratch storage and O(vertices + triangles) work, shared with native preparation.
///     Zero tangents additionally require an O(vertices) reference mask and an O(indices) scan.
/// </remarks>
internal static class ModelGltfGeometry
{
    private const double MaximumNormalDegrees = 0.1;
    private const double MaximumTangentDegrees = 0.1;
    private const double MaximumWeightSumError = 1.0 / 255;
    private const double MaximumPositionMeters = 0.0005;

    /// <summary>
    ///     The accepted skinned vertex displacement of the signed-lane lowering as a fraction of the model's rest
    ///     extent: 2^-11, about 0.94 px (exactly 0.9375 px) of a 1,920 px frame the model fills.
    /// </summary>
    private const double MaximumSkinDisplacementExtentRatio = 1.0 / 2048;

    private const double MaximumMorphUlp = 0.5;
    private const int MaximumRows = 65536;

    /// <summary>Measures conversion and omissions without allocating lowered vertices, weights, or morph arrays.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="cancellationToken">Cancels input scans and prevents publishing partial evidence.</param>
    /// <returns>Bounded rows, including explicit unsupported cases that Apply rejects.</returns>
    /// <exception cref="ArgumentException">The target is not a primitive or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">Input shape or evidence count is invalid.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Plan(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return PlanDetailed(primitive, primitiveTarget, outputMetersPerUnit, cancellationToken).Fidelity;
    }

    /// <summary>Measures geometry once and exposes executable support separately from descriptive fidelity classifications.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive.</param>
    /// <param name="primitiveTarget">The exact original mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="cancellationToken">Cancels input scans without creating output geometry buffers.</param>
    /// <returns>The same fidelity as Plan plus the explicit unsupported reason that Apply would reject.</returns>
    /// <exception cref="ArgumentException">The target or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">Input shape or evidence count is invalid.</exception>
    internal static ModelGltfGeometryPlan PlanDetailed(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return PlanDetailed(primitive, primitiveTarget, outputMetersPerUnit, null, false, cancellationToken);
    }

    /// <summary>Measures geometry while reusing the composite caller's existing primary-color storage evidence.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive used for color admission.</param>
    /// <param name="primitiveTarget">The exact original mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="primaryColorStorage">
    ///     Optional storage row already computed from this exact immutable source by the color lowerer;
    ///     null keeps independent geometry calls self-contained.
    /// </param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="cancellationToken">Cancels input scans without creating output geometry buffers.</param>
    /// <returns>The same fidelity as Plan plus the explicit unsupported reason that Apply would reject.</returns>
    /// <exception cref="ArgumentException">The target or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">Input shape or evidence count is invalid.</exception>
    internal static ModelGltfGeometryPlan PlanDetailed(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        CancellationToken cancellationToken)
    {
        return PlanDetailed(primitive, primitiveTarget, outputMetersPerUnit, primaryColorStorage, reverseWinding, null,
            cancellationToken);
    }

    /// <summary>Measures geometry with the document-level displacement evidence of this primitive's signed skin lanes.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive used for color admission.</param>
    /// <param name="primitiveTarget">The exact original mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="primaryColorStorage">Optional storage row already computed from this exact immutable source.</param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="signedLanes">
    ///     The measured displacement of the signed-lane lowering
    ///     (<see cref="ModelGltfSignedLanes.Measure" />), or null when it was not measured; only read when the primitive
    ///     carries
    ///     a signed lane.
    /// </param>
    /// <param name="cancellationToken">Cancels input scans without creating output geometry buffers.</param>
    /// <returns>The same fidelity as Plan plus the explicit unsupported reason that Apply would reject.</returns>
    /// <exception cref="ArgumentException">The target or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">Input shape or evidence count is invalid.</exception>
    internal static ModelGltfGeometryPlan PlanDetailed(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes,
        CancellationToken cancellationToken)
    {
        return PlanDetailed(primitive, primitiveTarget, outputMetersPerUnit, primaryColorStorage, reverseWinding,
            signedLanes, true, cancellationToken);
    }

    /// <summary>Measures geometry for a consuming material that may leave the tangent basis unread.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive used for color admission.</param>
    /// <param name="primitiveTarget">The exact original mesh and primitive indices.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier.</param>
    /// <param name="primaryColorStorage">Optional storage row already computed from this exact immutable source.</param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="signedLanes">The measured displacement of the signed-lane lowering, or null when it was not measured.</param>
    /// <param name="tangentsRead">
    ///     Whether the consuming material samples a normal texture (<see cref="ModelGltfMaterials.ReadsTangents" />).
    ///     When false, a tangent basis that glTF cannot store is omitted with explicit Dropped rows instead of refusing;
    ///     every other input keeps the behavior of a reading material.
    /// </param>
    /// <param name="cancellationToken">Cancels input scans without creating output geometry buffers.</param>
    /// <returns>The same fidelity as Apply plus the explicit unsupported reason that Apply would reject.</returns>
    /// <exception cref="ArgumentException">The target or scale is invalid.</exception>
    /// <exception cref="InvalidDataException">Input shape or evidence count is invalid.</exception>
    internal static ModelGltfGeometryPlan PlanDetailed(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes, bool tangentsRead, CancellationToken cancellationToken)
    {
        var rows = Evaluate(primitive, primitiveTarget, outputMetersPerUnit, false, primaryColorStorage, reverseWinding,
            signedLanes, tangentsRead, cancellationToken, out _, out var limitation);
        return new ModelGltfGeometryPlan(rows, limitation);
    }

    /// <summary>Creates a derived primitive while preserving source order, triangle indices, and all influence slots.</summary>
    /// <param name="primitive">The immutable, structurally validated source primitive.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="cancellationToken">Cancels scans and derived buffer construction.</param>
    /// <returns>Geometry and the same measured evidence produced by Plan.</returns>
    /// <exception cref="InvalidDataException">Safe strict geometry cannot be produced from the retained source geometry.</exception>
    internal static ModelGltfGeometryResult Apply(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, CancellationToken cancellationToken = default)
    {
        return Apply(primitive, primitiveTarget, outputMetersPerUnit, null, false, cancellationToken);
    }

    /// <summary>Creates derived geometry and reuses storage evidence from color application to the same immutable source.</summary>
    /// <param name="primitive">The structurally validated source retained by the composite caller.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="primaryColorStorage">
    ///     Optional storage row from color application to this same source;
    ///     its exact outcome, reason and bound are reused without scanning color tuples again.
    /// </param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="cancellationToken">Cancels scans and derived buffer construction.</param>
    /// <returns>Geometry and the same measured evidence produced by Plan.</returns>
    /// <exception cref="InvalidDataException">Safe strict geometry cannot be produced from the retained source geometry.</exception>
    internal static ModelGltfGeometryResult Apply(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        CancellationToken cancellationToken)
    {
        return Apply(primitive, primitiveTarget, outputMetersPerUnit, primaryColorStorage, reverseWinding, null,
            cancellationToken);
    }

    /// <summary>Creates derived geometry with the document-level displacement evidence of this primitive's signed skin lanes.</summary>
    /// <param name="primitive">The structurally validated source retained by the composite caller.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="primaryColorStorage">Optional storage row from color application to this same source.</param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="signedLanes">The measured displacement of the signed-lane lowering, or null when it was not measured.</param>
    /// <param name="cancellationToken">Cancels scans and derived buffer construction.</param>
    /// <returns>Geometry and the same measured evidence produced by Plan.</returns>
    /// <exception cref="InvalidDataException">Safe strict geometry cannot be produced from the retained source geometry.</exception>
    internal static ModelGltfGeometryResult Apply(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes,
        CancellationToken cancellationToken)
    {
        return Apply(primitive, primitiveTarget, outputMetersPerUnit, primaryColorStorage, reverseWinding, signedLanes,
            true, cancellationToken);
    }

    /// <summary>Creates derived geometry for a consuming material that may leave the tangent basis unread.</summary>
    /// <param name="primitive">The structurally validated source retained by the composite caller.</param>
    /// <param name="primitiveTarget">The exact mesh and primitive indices in the original document.</param>
    /// <param name="outputMetersPerUnit">The positive finite output position multiplier, including requested scale.</param>
    /// <param name="primaryColorStorage">Optional storage row from color application to this same source.</param>
    /// <param name="reverseWinding">Whether missing directions follow the reversed output triangle winding.</param>
    /// <param name="signedLanes">The measured displacement of the signed-lane lowering, or null when it was not measured.</param>
    /// <param name="tangentsRead">
    ///     Whether the consuming material samples a normal texture; when false, an unstorable tangent basis and its
    ///     morph deltas are omitted with Dropped rows.
    /// </param>
    /// <param name="cancellationToken">Cancels scans and derived buffer construction.</param>
    /// <returns>Geometry and the same measured evidence produced by the matching plan.</returns>
    /// <exception cref="InvalidDataException">Safe strict geometry cannot be produced from the retained source geometry.</exception>
    internal static ModelGltfGeometryResult Apply(ScenePrimitive primitive, SceneElementRef primitiveTarget,
        double outputMetersPerUnit, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes, bool tangentsRead, CancellationToken cancellationToken)
    {
        var rows = Evaluate(primitive, primitiveTarget, outputMetersPerUnit, true, primaryColorStorage, reverseWinding,
            signedLanes, tangentsRead, cancellationToken, out var lowered, out _);
        return new ModelGltfGeometryResult(lowered!, rows);
    }

    /// <summary>Uses identical arithmetic for planning and output and rejects unsupported output before returning it.</summary>
    /// <param name="source">The source primitive.</param>
    /// <param name="target">Its original indexed identity.</param>
    /// <param name="scale">The output meters per input position unit.</param>
    /// <param name="apply">Whether derived geometry storage is permitted.</param>
    /// <param name="primaryColorStorage">Already computed primary color evidence, or null for independent admission.</param>
    /// <param name="reverseWinding">Whether reconstructed normals must follow reversed output triangles.</param>
    /// <param name="signedLanes">The measured displacement of the signed-lane lowering, or null.</param>
    /// <param name="tangentsRead">Whether the consuming material samples a normal texture, the only reader of TANGENT.</param>
    /// <param name="token">Cancellation for every bounded scan.</param>
    /// <param name="lowered">The derived primitive only when application succeeds.</param>
    /// <param name="unsupported">Receives the explicit executable limitation independently of fidelity reason codes.</param>
    /// <returns>A read-only, bounded row collection.</returns>
    private static ReadOnlyCollection<ModelFidelityRow> Evaluate(ScenePrimitive source, SceneElementRef target,
        double scale, bool apply, ModelFidelityRow? primaryColorStorage, bool reverseWinding,
        SceneSkinLaneEvidence? signedLanes, bool tangentsRead,
        CancellationToken token, out ScenePrimitive? lowered, out string? unsupported)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        if (target.Kind != SceneElementKind.Primitive)
        {
            throw new ArgumentException("Geometry fidelity requires an exact primitive target.", nameof(target));
        }

        if (!double.IsFinite(scale) || scale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        token.ThrowIfCancellationRequested();
        if (primaryColorStorage is not null && (source.PrimaryColorAttributeIndex is null ||
                                                !primaryColorStorage.Target.Equals(target) ||
                                                primaryColorStorage.FeatureId !=
                                                ModelGltfVertexColors.StorageFeatureId))
        {
            throw new ArgumentException(
                "Precomputed primary color evidence must identify this primitive's selected storage feature.",
                nameof(primaryColorStorage));
        }

        if (16L + source.Attributes.Count + (source.PrimaryColorAttributeIndex.HasValue ? 1L : 0L) +
            4L * source.MorphTargets.Count > MaximumRows)
        {
            throw new InvalidDataException("Primitive geometry evidence exceeds the bounded fidelity row budget.");
        }

        if (source.Vertices.Count == 0 || source.Indices.Count == 0 || source.Indices.Count % 3 != 0)
        {
            throw new InvalidDataException("Geometry requires a nonempty vertex domain and complete triangle triples.");
        }

        SceneGltfVertexAttributes.ValidateIdentity(source, token);
        var rows = new List<ModelFidelityRow>();
        unsupported = null;
        lowered = null;
        var vertices = NormalizeNormals(source, target, rows, apply, reverseWinding, token, ref unsupported,
            out var normalsChanged);
        var tangents = NormalizeTangents(source, target, rows, apply, tangentsRead, token, ref unsupported,
            out var tangentsChanged, out var tangentsOmitted);
        var influences = NormalizeWeights(source, target, scale, signedLanes, rows, apply, token, ref unsupported);
        var morphs = LowerMorphs(source, target, scale, rows, apply, normalsChanged, tangentsChanged, tangentsOmitted,
            token, ref unsupported);
        for (var index = 0; index < source.Indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if ((uint)source.Indices[index] >= (uint)source.Vertices.Count)
            {
                throw new InvalidDataException("A triangle index is outside its original vertex domain.");
            }
        }

        rows.Add(new ModelFidelityRow(target, "geometry/vertex-domain", ModelFidelityOutcome.Exact,
            "geometry.vertex-domain-preserved",
            "Positions, vertex order, primary color values, UV0, and additional UV sets are retained without welding. Primary color interpretation is handled separately."));
        rows.Add(new ModelFidelityRow(target, "geometry/triangles", ModelFidelityOutcome.Exact,
            "geometry.reader-triangles-preserved",
            "The reader-supplied triangle indices and their winding are retained exactly; this does not establish correspondence to source polygons."));
        RecordOmissions(source, target, rows, primaryColorStorage, token);
        token.ThrowIfCancellationRequested();
        if (apply)
        {
            if (unsupported is not null)
            {
                throw new InvalidDataException(unsupported);
            }

            var attributes = SceneGltfVertexAttributes.Prepare(source, out var extrasJson, token);
            // Source topology and primary-color layout remain explicit omissions; supported auxiliary
            // streams keep their exact immutable bytes and validated source identities.
            lowered = new ScenePrimitive(source.Name, vertices ?? source.Vertices, source.Indices,
                source.MaterialIndex, source.ColorEncoding, morphs ?? source.MorphTargets, extrasJson,
                influences, tangents,
                source.AdditionalTextureCoordinates, source.NormalMode) { Attributes = attributes };
            token.ThrowIfCancellationRequested();
        }

        return rows.AsReadOnly();
    }

    /// <summary>Normalizes nonunit directions and explicitly reconstructs missing directions from incident geometry.</summary>
    /// <param name="source">The source primitive.</param>
    /// <param name="target">Its exact identity.</param>
    /// <param name="rows">Bounded evidence output.</param>
    /// <param name="apply">Whether a changed vertex buffer may be allocated.</param>
    /// <param name="reverseWinding">
    ///     Whether missing directions follow reversed output triangles; authored directions stay
    ///     unchanged.
    /// </param>
    /// <param name="token">Cancels the vertex and incident-triangle scans.</param>
    /// <param name="unsupported">Receives a reason when no source direction exists.</param>
    /// <param name="changed">Whether any base normal needs normalization or successful geometric reconstruction.</param>
    /// <returns>A derived buffer only when requested and changed.</returns>
    private static SceneVertex[]? NormalizeNormals(ScenePrimitive source, SceneElementRef target,
        List<ModelFidelityRow> rows, bool apply, bool reverseWinding, CancellationToken token, ref string? unsupported,
        out bool changed)
    {
        SceneVertex[]? vertices = null;
        changed = false;
        var invalid = false;
        double maximumDegrees = 0;
        for (var index = 0; index < source.Vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var vertex = source.Vertices[index];
            if (!Finite(vertex.Position) || !Finite(vertex.Normal))
            {
                throw new InvalidDataException("Position and normal components must be finite.");
            }

            if (source.NormalMode == SceneNormalMode.Flat)
            {
                continue;
            }

            var squared = LengthSquared(vertex.Normal);
            if (squared == 0)
            {
                invalid = true;
                continue;
            }

            if (squared == 1)
            {
                continue;
            }

            changed = true;
            var normal = ModelGltfDirectionStorage.Normal(vertex.Normal);
            maximumDegrees = Math.Max(maximumDegrees, DirectionDegrees(vertex.Normal, normal));
            if (apply)
            {
                vertices ??= source.Vertices.ToArray();
                vertices[index] = vertex with { Normal = normal };
            }
        }

        if (invalid)
        {
            // Reconstruct only absent directions from the effective output winding. Planning uses
            // normal scratch storage, never an output vertex buffer; source attributes stay borrowed.
            var repaired = SceneVertexNormals.ReconstructMissing(source.Vertices, source.Indices, reverseWinding,
                true, out var unreferencedCount, token);
            if (repaired is null)
            {
                unsupported ??=
                    "A referenced zero vertex normal has no nonzero incident area sum; no arbitrary direction is substituted for rendered geometry.";
                rows.Add(new ModelFidelityRow(target, "geometry/normals", ModelFidelityOutcome.Degraded,
                    "geometry.normal-direction-absent",
                    "At least one referenced zero normal has degenerate or cancelling incident triangles. Reconstruction is unavailable; application is unsupported."));
            }
            else
            {
                changed = true;
                var repairedCount = 0;
                for (var index = 0; index < source.Vertices.Count; index++)
                {
                    if ((index & 1023) == 0)
                    {
                        token.ThrowIfCancellationRequested();
                    }

                    if (source.Vertices[index].Normal != Vector3.Zero)
                    {
                        continue;
                    }

                    repairedCount++;
                    if (!apply)
                    {
                        continue;
                    }

                    vertices ??= source.Vertices.ToArray();
                    vertices[index] = source.Vertices[index] with { Normal = repaired[index] };
                }

                var reconstructedCount = repairedCount - unreferencedCount;
                rows.Add(new ModelFidelityRow(target, "geometry/normals", ModelFidelityOutcome.Degraded,
                    reconstructedCount == 0
                        ? "geometry.unreferenced-normals-filled"
                        : "geometry.zero-normals-reconstructed",
                    FormattableString.Invariant(
                        $"Reconstructed {reconstructedCount} zero normal(s) from area-weighted incident triangles in output winding, without welding seams. Filled {unreferencedCount} unused zero-normal slots with UnitY solely for strict GLB validation. Authored unit normals are unchanged; nonunit directions are normalized. No source direction exists for changed zero lanes, so no angular error bound is claimed.")));
                if (unreferencedCount > 0)
                {
                    rows.Add(new ModelFidelityRow(target, "geometry/unreferenced-normal-slots",
                        ModelFidelityOutcome.Degraded,
                        "geometry.unreferenced-normal-placeholders",
                        FormattableString.Invariant(
                            $"Exactly {unreferencedCount} zero-normal vertex slot(s) have no index references and receive (0, 1, 0) only for strict unit-normal storage. They do not participate in drawn triangles. Vertex count, order, positions, indices and side channels are retained; no coincident vertex supplies an inferred normal.")));
                }
            }
        }
        else if (changed)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/normals", maximumDegrees <= MaximumNormalDegrees
                    ? ModelFidelityOutcome.Approximated
                    : ModelFidelityOutcome.Degraded,
                "geometry.normals-normalized",
                "Nonunit normal lengths are removed; the maximum source-to-output direction change is measured after float32 rounding. Source shading may have depended on length.",
                new ModelFidelityBounds("normal direction", "degrees", MaximumNormalDegrees, maximumDegrees)));
        }
        else
        {
            rows.Add(new ModelFidelityRow(target, "geometry/normals", ModelFidelityOutcome.Exact,
                "geometry.normals-preserved",
                source.NormalMode == SceneNormalMode.Flat
                    ? "Flat normal mode is preserved; stored vertex normals are not interpreted as authored shading normals."
                    : "Unit vertex normal components are retained exactly."));
        }

        return vertices;
    }

    /// <summary>Preserves accepted tangent bases, normalizes nonzero directions, and fills only unused zero-direction slots.</summary>
    /// <param name="source">The source primitive.</param>
    /// <param name="target">Its exact identity.</param>
    /// <param name="rows">Bounded evidence output.</param>
    /// <param name="apply">Whether a changed tangent buffer may be allocated.</param>
    /// <param name="tangentsRead">
    ///     Whether the consuming material samples a normal texture. When false, a basis that glTF cannot store is
    ///     omitted instead of refused, because no glTF viewer reads TANGENT without a normal texture.
    /// </param>
    /// <param name="token">Cancels tangent and index scanning.</param>
    /// <param name="unsupported">Receives an unsupported basis reason.</param>
    /// <param name="changed">Whether a base tangent needs normalization or an unused zero-direction placeholder.</param>
    /// <param name="omitted">Whether the unreadable basis is omitted, so morph tangent deltas must be omitted with it.</param>
    /// <returns>
    ///     The original tangent domain, derived directions with unchanged handedness when application was requested, or
    ///     null when the source has no basis or an unread, unstorable basis is omitted.
    /// </returns>
    private static SceneTangents? NormalizeTangents(ScenePrimitive source, SceneElementRef target,
        List<ModelFidelityRow> rows,
        bool apply, bool tangentsRead, CancellationToken token, ref string? unsupported, out bool changed,
        out bool omitted)
    {
        changed = false;
        omitted = false;
        if (source.Tangents is not { } tangents)
        {
            return null;
        }

        if (tangents.Values.Count != source.Vertices.Count)
        {
            throw new InvalidDataException("Tangent count must match the original vertex domain.");
        }

        Vector4[]? values = null;
        bool[]? referenced = null;
        var invalid = false;
        var invalidCount = 0;
        var normalizedCount = 0;
        var unreferencedCount = 0;
        double maximumDegrees = 0;
        for (var index = 0; index < tangents.Values.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var value = tangents.Values[index];
            var direction = new Vector3(value.X, value.Y, value.Z);
            if (!Finite(direction) || value.W is not (1f or -1f))
            {
                invalid = true;
                invalidCount++;
                continue;
            }

            var squared = LengthSquared(direction);
            if (squared == 0)
            {
                referenced ??= ReferencedVertices(source, token);
                if (referenced[index])
                {
                    invalid = true;
                    invalidCount++;
                    continue;
                }

                unreferencedCount++;
                changed = true;
                if (apply)
                {
                    values ??= tangents.Values.ToArray();
                    values[index] = new Vector4(1, 0, 0, value.W);
                }

                continue;
            }

            // Retain the exact float32 tolerance used by strict scene validation and earlier exports.
            if (MathF.Abs(direction.LengthSquared() - 1) <= 0.0001f)
            {
                continue;
            }

            changed = true;
            normalizedCount++;
            var stored = ModelGltfDirectionStorage.Tangent(value);
            var normalized = new Vector3(stored.X, stored.Y, stored.Z);
            maximumDegrees = Math.Max(maximumDegrees, DirectionDegrees(direction, normalized));
            if (apply)
            {
                values ??= tangents.Values.ToArray();
                values[index] = stored;
            }
        }

        if (invalid && !tangentsRead)
        {
            // No glTF viewer reads TANGENT without a normal texture, so omitting the attribute leaves drawing unchanged.
            changed = false;
            omitted = true;
            rows.Add(new ModelFidelityRow(target, "geometry/tangents", ModelFidelityOutcome.Dropped,
                "geometry.unread-tangents-omitted",
                string.Create(CultureInfo.InvariantCulture,
                    $"{invalidCount} of {tangents.Values.Count} tangents have a zero direction on a referenced vertex, a nonfinite direction or no exact +/-1 handedness, which a glTF TANGENT attribute cannot store. The consuming material samples no normal texture and glTF reads TANGENT only for normal mapping, so the attribute is omitted: the drawn result is unchanged and no direction is invented. The source tangent values are not carried.")));
            token.ThrowIfCancellationRequested();
            return null;
        }

        if (invalid)
        {
            unsupported ??=
                "Referenced zero tangent directions, nonfinite directions, or absent handedness cannot produce a strict tangent basis without inventing source data.";
            rows.Add(new ModelFidelityRow(target, "geometry/tangents", ModelFidelityOutcome.Degraded,
                "geometry.tangent-basis-unsupported",
                "A referenced tangent has a zero direction, or a tangent has a nonfinite direction or lacks an exact handedness sign. No direction is invented for drawn geometry and no sign is invented; application is unsupported."));
        }
        else if (unreferencedCount > 0)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/tangents", ModelFidelityOutcome.Degraded,
                "geometry.unreferenced-tangents-filled",
                FormattableString.Invariant(
                    $"Filled {unreferencedCount} unused zero-tangent slots with UnitX solely for strict GLB validation, retaining authored handedness. Finite nonzero directions outside unit-length tolerance are normalized separately. Zero lanes have no source direction, so no overall angular error bound is claimed.")));
        }
        else if (normalizedCount == 0)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/tangents", ModelFidelityOutcome.Exact,
                "geometry.tangents-preserved",
                "All authored tangent components and handedness signs are retained in vertex order."));
        }

        if (unreferencedCount > 0)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/unreferenced-tangent-slots", ModelFidelityOutcome.Degraded,
                "geometry.unreferenced-tangent-placeholders",
                FormattableString.Invariant(
                    $"Exactly {unreferencedCount} zero-tangent vertex slot(s) have no index references and receive (1, 0, 0) with their authored +/-1 handedness only for strict unit-tangent storage. They do not participate in drawn triangles. Vertex count, order, positions, indices and side channels are retained; no coincident vertex supplies an inferred tangent.")));
        }

        if (normalizedCount > 0 && !invalid)
        {
            rows.Add(new ModelFidelityRow(target,
                unreferencedCount > 0 ? "geometry/tangent-normalization" : "geometry/tangents",
                maximumDegrees <= MaximumTangentDegrees
                    ? ModelFidelityOutcome.Approximated
                    : ModelFidelityOutcome.Degraded,
                "geometry.tangents-normalized",
                "Tangent directions outside the strict unit-length tolerance are normalized; accepted components and every handedness sign are retained exactly. The maximum source-to-output direction change is measured after float32 rounding. Source shading may have depended on length.",
                new ModelFidelityBounds("tangent direction", "degrees", MaximumTangentDegrees, maximumDegrees)));
        }

        token.ThrowIfCancellationRequested();
        return values is null ? tangents : new SceneTangents(values);
    }

    /// <summary>Marks original vertex indices without inferring connections from coincident positions.</summary>
    /// <param name="source">The primitive whose complete index domain determines whether a slot is used.</param>
    /// <param name="token">Cancels the index scan.</param>
    /// <returns>One flag per vertex, using O(vertices) storage and O(vertices + indices) work.</returns>
    /// <exception cref="InvalidDataException">An index lies outside the original vertex domain.</exception>
    private static bool[] ReferencedVertices(ScenePrimitive source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var referenced = new bool[source.Vertices.Count];
        for (var index = 0; index < source.Indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var vertex = source.Indices[index];
            if ((uint)vertex >= (uint)referenced.Length)
            {
                throw new InvalidDataException("A triangle index is outside its original vertex domain.");
            }

            referenced[vertex] = true;
        }

        token.ThrowIfCancellationRequested();
        return referenced;
    }

    /// <summary>
    ///     Normalizes nonnegative sums, explicitly lowers signed lanes, and merges duplicate positive lanes of one joint,
    ///     without pruning slots or joint indices.
    /// </summary>
    /// <param name="source">The source primitive.</param>
    /// <param name="target">Its exact identity.</param>
    /// <param name="scale">The output meters per source position unit.</param>
    /// <param name="signedLanes">The measured displacement of the signed-lane lowering, or null.</param>
    /// <param name="rows">Bounded evidence output.</param>
    /// <param name="apply">Whether a normalized weight buffer may be allocated.</param>
    /// <param name="token">Cancels every vertex and influence scan.</param>
    /// <param name="unsupported">Receives a reason when preserving all slots cannot produce strict weights.</param>
    /// <returns>The original immutable weights, or normalized weights when application was requested.</returns>
    /// <remarks>
    ///     A signed lane (<see cref="ModelGltfSignedLanes" />) keeps its slot and joint with weight 0 and its vertex's
    ///     positive lanes are divided by their sum; the original-sum row measures the signed sum like any other, and a
    ///     separate
    ///     row bounds the skinned displacement. A vertex without a signed lane whose only defect is two or more positive
    ///     lanes on one joint, which glTF forbids, has those lanes merged into the joint's first positive slot
    ///     (<see cref="ModelGltfSignedLanes.TryMergeDuplicateJoints" />) before the same sum normalization; a separate row
    ///     reports the merge and its normalized per-joint Float32 rounding.
    /// </remarks>
    private static SceneSkinInfluences? NormalizeWeights(ScenePrimitive source, SceneElementRef target, double scale,
        SceneSkinLaneEvidence? signedLanes, List<ModelFidelityRow> rows, bool apply, CancellationToken token,
        ref string? unsupported)
    {
        if (source.SkinInfluences is not { } skin)
        {
            return null;
        }

        var stride = skin.InfluencesPerVertex;
        if (stride <= 0 || (long)stride * source.Vertices.Count != skin.Weights.Count ||
            skin.JointIndices.Count != skin.Weights.Count)
        {
            throw new InvalidDataException("Skin influence shape must match the exact vertex domain.");
        }

        float[]? weights = null;
        double[]? merged = null;
        var changed = false;
        var invalid = false;
        double maximumSumError = 0, maximumDropped = 0, maximumMoved = 0, maximumMergeRounding = 0;
        var signedCount = 0;
        var mergedCount = 0;
        var positiveJoints = new HashSet<int>();
        for (var vertex = 0; vertex < source.Vertices.Count; vertex++)
        {
            token.ThrowIfCancellationRequested();
            var offset = vertex * stride;
            var (validVertex, signed, sum, positiveSum, dropped) =
                ModelGltfSignedLanes.Classify(skin, vertex, positiveJoints);
            var merging = false;
            if (!validVertex)
            {
                merged ??= new double[stride];
                if (!ModelGltfSignedLanes.TryMergeDuplicateJoints(skin, vertex, merged, out var rounding))
                {
                    invalid = true;
                    continue;
                }

                merging = true;
                mergedCount++;
                maximumMergeRounding = Math.Max(maximumMergeRounding, rounding);
            }

            maximumSumError = Math.Max(maximumSumError, Math.Abs(sum - 1));
            if (!signed && !merging && sum == 1)
            {
                continue;
            }
            // A merge alone moves weight between slots of one joint; only normalization changes the per-vertex sum.
#pragma warning disable S1244 // Only an exact unit sum preserves the original normalization branch and fidelity outcome.
            if (signed || sum != 1)
            {
                changed = true;
            }
#pragma warning restore S1244
            if (signed)
            {
                signedCount++;
                maximumDropped = Math.Max(maximumDropped, dropped);
            }

            if (apply)
            {
                weights ??= skin.Weights.ToArray();
            }

            double gained = 0, lost = 0;
            for (var slot = 0; slot < stride; slot++)
            {
                if ((slot & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var weight = skin.Weights[offset + slot];
                var contribution = merging ? merged![slot] : weight;
                var normalized = merging
                    ? ModelGltfSignedLanes.MergedWeight(contribution, sum)
                    : ModelGltfSignedLanes.WrittenWeight(weight, signed, sum, positiveSum);
                // Losing a positive influence to float32 underflow violates slot fidelity even if the sum remains valid.
                if (contribution > 0 && normalized == 0)
                {
                    invalid = true;
                }

                if (weights is not null)
                {
                    weights[offset + slot] = normalized;
                }

                // The weight a signed vertex's lowering moves between joints. Per slot equals per joint here: a signed lane
                // never shares a joint with a positive lane (Classify), so no joint both gains and loses.
                var difference = (double)normalized - weight;
                if (difference > 0)
                {
                    gained += difference;
                }
                else
                {
                    lost -= difference;
                }
            }

            if (signed)
            {
                maximumMoved = Math.Max(maximumMoved, Math.Max(gained, lost));
            }
        }

        if (invalid)
        {
            unsupported ??=
                "Weights contain signed lanes on a joint that also carries a positive lane, zero-sum, duplicate-positive, or unrepresentable contributions; no influences are fabricated or removed.";
            rows.Add(new ModelFidelityRow(target, "geometry/skin-weights", ModelFidelityOutcome.Degraded,
                "geometry.skin-weights-unsupported",
                "A negative weight on a joint that also carries a positive lane, nonfinite, zero-sum or duplicate-positive joint slots, invalid joints, or positive-weight underflow cannot be lowered while preserving every contribution. Application is unsupported."));
        }
        else
        {
            rows.Add(new ModelFidelityRow(target, "geometry/skin-weights", !changed ? ModelFidelityOutcome.Exact :
                maximumSumError <= MaximumWeightSumError ? ModelFidelityOutcome.Approximated :
                ModelFidelityOutcome.Degraded,
                changed ? "geometry.skin-weights-normalized" : "geometry.skin-weights-preserved",
                "Every influence slot and joint index is preserved in its original order, including more than four slots. The measured error is the original per-vertex sum's distance from one, before normalization; a signed lane counts in that sum." +
                (signedCount == 0
                    ? ""
                    : " A signed lane is written as weight 0 in its own slot and the vertex's positive lanes are divided by their sum; geometry/skin-weights-signed-lane bounds the skinned displacement.") +
                (mergedCount == 0
                    ? ""
                    : " Positive lanes repeating one joint are merged into that joint's first positive slot; geometry/skin-weights-duplicate-joints reports the merge."),
                new ModelFidelityBounds("original skin weight sum", "weight", MaximumWeightSumError, maximumSumError)));
            if (signedCount != 0)
            {
                rows.Add(SignedLaneRow(target, source, signedCount, maximumDropped, maximumMoved, scale, signedLanes));
            }

            if (mergedCount != 0)
            {
                rows.Add(DuplicateJointRow(target, source, mergedCount, maximumMergeRounding));
            }
        }

        return weights is null ? skin : new SceneSkinInfluences(stride, skin.JointIndices, weights);
    }

    /// <summary>Reports duplicate-joint merging and the Float32 rounding of its normalized per-joint contributions.</summary>
    /// <param name="target">The primitive's exact identity.</param>
    /// <param name="source">The source primitive.</param>
    /// <param name="mergedCount">The vertices whose duplicate lanes were merged.</param>
    /// <param name="maximumRounding">
    ///     The largest distance between a normalized binary64 joint contribution and its written
    ///     Float32 value.
    /// </param>
    /// <returns>
    ///     Converted when every computed normalized contribution is representable, Approximated within one eight-bit
    ///     weight step, else Degraded.
    /// </returns>
    /// <remarks>
    ///     This is a per-joint storage-error bound, not total moved weight or a world-space displacement certificate.
    ///     Multiple joint errors may accumulate, and independently rounded contributions need not sum exactly to one.
    ///     Original-sum normalization remains a separate geometry/skin-weights row.
    /// </remarks>
    private static ModelFidelityRow DuplicateJointRow(SceneElementRef target, ScenePrimitive source, int mergedCount,
        double maximumRounding)
    {
        var outcome = ModelFidelityOutcome.Converted;
#pragma warning disable S1244 // Only exact zero rounding preserves every computed normalized contribution.
        if (maximumRounding != 0)
        {
            outcome = maximumRounding <= MaximumWeightSumError
                ? ModelFidelityOutcome.Approximated
                : ModelFidelityOutcome.Degraded;
        }
#pragma warning restore S1244

        return new ModelFidelityRow(target, "geometry/skin-weights-duplicate-joints", outcome,
            "geometry.skin-weights-duplicate-joints-merged",
            string.Create(CultureInfo.InvariantCulture,
                $"{mergedCount} of {source.Vertices.Count} vertices carry two or more positive lanes on the same joint, which glTF forbids (a joint holds at most one nonzero weight per vertex). Each such joint's positive weights are summed in binary64 into its first positive slot, and its later slots keep their joint index with weight 0, so no slot or joint is removed. Each retained contribution is divided by the original binary64 vertex sum when that sum is not exactly one, then rounded to Float32. The largest difference from the computed binary64 normalized per-joint contribution is {maximumRounding:R}. This bounds per-joint storage rounding, not total moved weight, regrouping error or posed displacement. The geometry/skin-weights row separately reports original-sum normalization."),
            new ModelFidelityBounds("normalized merged skin weight rounding", "weight", MaximumWeightSumError,
                maximumRounding));
    }

    /// <summary>Bounds the skinned displacement of the signed-lane lowering, measured over the document's poses.</summary>
    /// <param name="target">The primitive's exact identity.</param>
    /// <param name="source">The source primitive.</param>
    /// <param name="signedCount">The vertices carrying a signed lane.</param>
    /// <param name="maximumDropped">The largest total signed weight dropped from one vertex.</param>
    /// <param name="maximumMoved">
    ///     The largest skin weight the lowering moves between joints on one vertex: the larger of the
    ///     summed increases and the summed decreases from the source lanes to the written lanes, both applied as stored.
    /// </param>
    /// <param name="scale">The output meters per source position unit.</param>
    /// <param name="evidence">The measurement, or null when none was made.</param>
    /// <returns>Approximated within the bound, Degraded above it or when nothing was measured.</returns>
    /// <remarks>
    ///     When the document has clips, the bound is the displacement measured over their poses, against a
    ///     scale-relative allowance of 2^-11 of the model's rest extent (<see cref="SceneSkinLaneEvidence.ModelRestExtent" />,
    ///     framed by what the GLB draws in its default scene, <see cref="ModelGltfSignedLanes.DefaultSceneDraws" />, and about
    ///     0.94 px when the model fills a 1,920 px frame); the ratio is independent of the output scale, which scales the
    ///     displacement and the extent alike, and the text states the extent, the ratio and the primitive's own skinned rest
    ///     extent. When nothing was measured the extent is unknown, so the row states an allowance of 0 m. When the document
    ///     has no clip, the rest pose is the only pose measured, where the displacement r (p_z - p) of a dropped weight r is
    ///     near zero by construction whatever r is, while a viewer can pose the skin anywhere; the bound is then the moved
    ///     weight against the GLB's weight bound of one eight-bit step (the design's "|r| (weight)" rule), and the rest-pose
    ///     distance is stated and must itself be within the absolute half-millimeter position bound (this static rule is
    ///     unchanged by the scale-relative allowance). At any pose a vertex moves by at most the moved weight times the
    ///     largest
    ///     distance between the positions its joints' matrices give it, plus its source sum's deviation from one (the
    ///     original-sum row) times its distance from the origin.
    /// </remarks>
    private static ModelFidelityRow SignedLaneRow(SceneElementRef target, ScenePrimitive source, int signedCount,
        double maximumDropped, double maximumMoved, double scale, SceneSkinLaneEvidence? evidence)
    {
        var text = FormattableString.Invariant(
            $"{signedCount} of {source.Vertices.Count} vertices carry a negative (signed) lane on a joint none of their positive lanes uses. glTF stores no negative weight, so the lane is written as weight 0 in its own slot and the vertex's positive lanes are divided by their binary64 sum (then Float32); the largest dropped weight is {maximumDropped:R}, and the largest skin weight moved between joints on one vertex is {maximumMoved:R}. ");
        if (evidence is not { IsMeasured: true } measured)
        {
            return new ModelFidelityRow(target, "geometry/skin-weights-signed-lane", ModelFidelityOutcome.Degraded,
                "geometry.skin-weights-signed-lane",
                text + FormattableString.Invariant(
                    $"The skinned displacement could not be measured ({evidence?.Failure ?? "no measurement was supplied for this primitive"}), so no bound is claimed, and without the model's rest extent the allowance (2^-11 of that extent) is stated as 0 m; the lanes are still written as described."),
                new ModelFidelityBounds("skinned vertex displacement", "meters", 0));
        }

        var meters = measured.MaximumDistance!.Value * scale;
        var extent = (measured.RestExtent ?? 0) * scale;
        if (measured.PoseCount == 1)
        {
            var within = meters <= MaximumPositionMeters;
            var weightWithin = maximumMoved <= MaximumWeightSumError;
            return new ModelFidelityRow(target, "geometry/skin-weights-signed-lane",
                weightWithin && within ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
                "geometry.skin-weights-signed-lane",
                text + FormattableString.Invariant(
                    $"The document has no clip, so the rest pose is the only pose measured, and there the displacement of a moved weight is near zero by construction whatever the weight, while a viewer can pose the skin anywhere. The bound is therefore the moved weight itself, against the GLB's weight bound of {MaximumWeightSumError:R}: at any pose an affected vertex moves by at most that weight times the largest distance between the positions its joints' matrices give it") +
                (extent > 0
                    ? FormattableString.Invariant(
                        $" ({maximumMoved * extent:R} m where they separate by the primitive's skinned rest extent of {extent:R} m)")
                    : "") +
                FormattableString.Invariant(
                    $". At the rest pose, measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices, the displacement is {meters:R} m, ") +
                (within
                    ? "within the position bound."
                    : "above the position bound (the bind is not the rest pose), so the row is Degraded.") +
                (weightWithin ? "" : " The moved weight exceeds the weight bound, so the row is Degraded.") +
                (weightWithin && within ? "" : " The lanes are still written as described."),
                new ModelFidelityBounds("skin weight moved between joints", "weight", MaximumWeightSumError,
                    maximumMoved));
        }

        var model = (measured.ModelRestExtent ?? 0) * scale;
        var allowance = MaximumSkinDisplacementExtentRatio * model;
        var inside = meters <= allowance;
        return new ModelFidelityRow(target, "geometry/skin-weights-signed-lane",
            inside ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Degraded,
            "geometry.skin-weights-signed-lane",
            text + FormattableString.Invariant(
                $"Measured against the source's own lanes (signed lanes applied as stored) through ScenePoseEvaluator joint matrices at {measured.PoseCount} poses (the rest pose, and every channel key time and 1/{ModelGltfSignedLanes.SamplesPerSecond} s over each clip's window; a sampled bound): the largest displacement is {meters:R} m") +
            (model > 0
                ? FormattableString.Invariant(
                    $", {meters / model:R} of the model's rest extent of {model:R} m (the bounding-box diagonal at the rest pose of every render primitive the GLB draws in its default scene), {meters / model * 1920:R} px when the model fills a 1,920 px frame")
                : ", and the model has no rest extent (the GLB's default scene draws no render primitive)") +
            (extent > 0
                ? FormattableString.Invariant($"; the primitive's own skinned rest extent is {extent:R} m. ")
                : ". ") +
            FormattableString.Invariant(
                $"The allowance is 2^-11 of the model's rest extent, {allowance:R} m (0.9375 px of such a frame). ") +
            (inside
                ? "The displacement is within it."
                : "The displacement exceeds it; the lanes are still written as described."),
            new ModelFidelityBounds("skinned vertex displacement", "meters", allowance, meters));
    }

    /// <summary>
    ///     Converts absolute target positions while measuring reconstructed output positions and preserving direction
    ///     deltas.
    /// </summary>
    /// <param name="source">The source primitive.</param>
    /// <param name="target">Its original primitive identity.</param>
    /// <param name="scale">Output meters per source unit.</param>
    /// <param name="rows">Bounded evidence output.</param>
    /// <param name="apply">Whether target buffers may be created.</param>
    /// <param name="normalsChanged">Whether the base normal domain was normalized or reconstructed.</param>
    /// <param name="tangentsChanged">Whether the base tangent domain was normalized or its unused zero slots filled.</param>
    /// <param name="tangentsOmitted">Whether the unread base tangent attribute is omitted, which omits tangent deltas too.</param>
    /// <param name="token">Cancels every target and vertex scan.</param>
    /// <param name="unsupported">Receives a reason when float32 deltas cannot be represented.</param>
    /// <returns>Derived targets only when application was requested.</returns>
    private static SceneMorphTarget[]? LowerMorphs(ScenePrimitive source, SceneElementRef target, double scale,
        List<ModelFidelityRow> rows, bool apply, bool normalsChanged, bool tangentsChanged, bool tangentsOmitted,
        CancellationToken token, ref string? unsupported)
    {
        var morphs = apply ? new SceneMorphTarget[source.MorphTargets.Count] : null;
        for (var ordinal = 0; ordinal < source.MorphTargets.Count; ordinal++)
        {
            token.ThrowIfCancellationRequested();
            var morph = source.MorphTargets[ordinal];
            var identity = new SceneElementRef(SceneElementKind.MorphTarget, target.Index, target.PrimitiveIndex,
                ordinal);
            // glTF requires a base attribute for every morph attribute, so an omitted base basis omits its deltas.
            var dropTangentDeltas = tangentsOmitted && morph.TangentDeltas is not null;
            if (normalsChanged && morph.NormalDeltas is not null)
            {
                rows.Add(new ModelFidelityRow(identity, "geometry/morph-normal-deformation",
                    ModelFidelityOutcome.Degraded,
                    "geometry.normalized-base-morph-unbounded",
                    "Relative normal deltas are retained exactly, but normalizing or reconstructing the base changes weighted normal deformation. An arbitrary animation-weight range has no established direction bound."));
            }

            if (tangentsChanged && morph.TangentDeltas is not null)
            {
                rows.Add(new ModelFidelityRow(identity, "geometry/morph-tangent-deformation",
                    ModelFidelityOutcome.Degraded,
                    "geometry.normalized-base-tangent-morph-unbounded",
                    "Relative tangent deltas are retained exactly, but base tangent directions changed through normalization or unused-slot substitution. Unused slots remain outside drawn triangles; no direction bound is established across the complete domain for an arbitrary animation-weight range."));
            }

            if (dropTangentDeltas)
            {
                rows.Add(new ModelFidelityRow(identity, "geometry/morph-tangent-deltas", ModelFidelityOutcome.Dropped,
                    "geometry.unread-morph-tangents-omitted",
                    "The primitive's base TANGENT attribute is omitted because no normal texture reads it, and glTF requires a base attribute for every morph attribute, so this target's tangent deltas are omitted with it. Position and normal deltas are unaffected, and no drawn result changes."));
            }

            if (morph.AbsolutePositions is not { } absolute)
            {
                rows.Add(new ModelFidelityRow(identity, "geometry/morph-positions", ModelFidelityOutcome.Exact,
                    "geometry.relative-morph-preserved",
                    dropTangentDeltas
                        ? "Relative position and normal deltas remain unchanged in their original vertex order; geometry/morph-tangent-deltas reports the omitted tangent deltas."
                        : "Relative position, normal, and tangent deltas remain unchanged in their original vertex order."));
                if (morphs is not null)
                {
                    morphs[ordinal] = dropTangentDeltas
                        ? new SceneMorphTarget(morph.Name, morph.PositionDeltas, morph.NormalDeltas)
                        : morph;
                }

                continue;
            }

            if (absolute.Count != source.Vertices.Count || morph.PositionDeltas.Count != 0)
            {
                throw new InvalidDataException(
                    "Absolute morph positions require the complete vertex domain and no relative position domain.");
            }

            var deltas = apply ? new Vector3[absolute.Count] : null;
            double maximumMeters = 0, maximumUlp = 0;
            var exactInteger = true;
            var valid = true;
            for (var index = 0; index < absolute.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var basis = source.Vertices[index].Position;
                var position = absolute[index];
                if (!Finite(position))
                {
                    throw new InvalidDataException("Absolute morph positions must be finite.");
                }

                var delta = new Vector3((float)((double)position.X - basis.X),
                    (float)((double)position.Y - basis.Y), (float)((double)position.Z - basis.Z));
                if (!Finite(delta))
                {
                    valid = false;
                    continue;
                }

                var reconstructed = basis + delta;
                if (!Finite(reconstructed))
                {
                    valid = false;
                    continue;
                }

                var x = (double)reconstructed.X - position.X;
                var y = (double)reconstructed.Y - position.Y;
                var z = (double)reconstructed.Z - position.Z;
                var meters = Math.Sqrt(x * x + y * y + z * z) * scale;
                if (!double.IsFinite(meters))
                {
                    valid = false;
                    continue;
                }

                maximumMeters = Math.Max(maximumMeters, meters);
                maximumUlp = Math.Max(maximumUlp, Math.Max(ComponentUlpError(position.X, reconstructed.X),
                    Math.Max(ComponentUlpError(position.Y, reconstructed.Y),
                        ComponentUlpError(position.Z, reconstructed.Z))));
                exactInteger &= ExactIntegerDifference(basis.X, position.X, delta.X) &&
                                ExactIntegerDifference(basis.Y, position.Y, delta.Y) &&
                                ExactIntegerDifference(basis.Z, position.Z, delta.Z);
                if (deltas is not null)
                {
                    deltas[index] = delta;
                }
            }

            if (!valid)
            {
                unsupported ??=
                    "Absolute morph positions require nonfinite float32 deltas or output errors; no replacement positions are invented.";
            }

            var within = valid && maximumMeters <= MaximumPositionMeters && maximumUlp <= MaximumMorphUlp;
            var outcome = !within
                ? ModelFidelityOutcome.Degraded
                : exactInteger
                    ? ModelFidelityOutcome.Converted
                    : ModelFidelityOutcome.Approximated;
            rows.Add(new ModelFidelityRow(identity, "geometry/morph-positions", outcome,
                valid ? "geometry.absolute-morph-relative" : "geometry.absolute-morph-unrepresentable",
                dropTangentDeltas
                    ? "Absolute positions become float32 relative deltas. The measured position error reconstructs base plus stored delta in float32 at unit morph weight, then applies output scale. Normal deltas remain exact and geometry/morph-tangent-deltas reports the omitted tangent deltas; arbitrary combined morph weights are outside this bound."
                    : "Absolute positions become float32 relative deltas. The measured position error reconstructs base plus stored delta in float32 at unit morph weight, then applies output scale. Normal and tangent deltas remain exact; arbitrary combined morph weights are outside this bound.",
                new ModelFidelityBounds("reconstructed morph position", "meters", MaximumPositionMeters,
                    valid ? maximumMeters : null)));
            rows.Add(new ModelFidelityRow(identity, "geometry/morph-rounding", outcome,
                valid ? "geometry.absolute-morph-rounding" : "geometry.absolute-morph-unrepresentable",
                exactInteger && valid
                    ? "Base and target components are exact integers below 2^24, stored subtraction is exact, and reconstruction is exact."
                    : "The maximum component error is measured after float32 reconstruction in ULPs of the authored absolute component; a representable subtraction alone does not establish reconstruction fidelity.",
                new ModelFidelityBounds("reconstructed morph component", "ulp", MaximumMorphUlp,
                    valid ? maximumUlp : null)));
            if (morphs is not null)
            {
                morphs[ordinal] = new SceneMorphTarget(morph.Name, deltas!, morph.NormalDeltas,
                    dropTangentDeltas ? null : morph.TangentDeltas);
            }
        }

        return morphs;
    }

    /// <summary>Separates mapped primary-color semantics from omitted native storage and other source-only declarations.</summary>
    /// <param name="source">The source declarations.</param>
    /// <param name="target">Their exact primitive identity.</param>
    /// <param name="rows">Bounded evidence output.</param>
    /// <param name="primaryColorStorage">The composite caller's existing color evidence, when available.</param>
    /// <param name="token">Cancels attribute enumeration and, for direct geometry calls only, primary color admission.</param>
    private static void RecordOmissions(ScenePrimitive source, SceneElementRef target, List<ModelFidelityRow> rows,
        ModelFidelityRow? primaryColorStorage, CancellationToken token)
    {
        if (source.Faces is not null)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/source-faces", ModelFidelityOutcome.Dropped,
                "geometry.source-polygon-topology-omitted",
                "Source polygon corner lists are not carried by the strict triangle primitive. Reader triangles are preserved, but their geometric correspondence to polygons is not established by the source contract."));
        }

        if (source.PointIndices is not null)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/source-points", ModelFidelityOutcome.Dropped,
                "geometry.source-point-domain-omitted",
                "The original source point domain, including unused points and vertex-to-point identity, is omitted. Vertex positions and triangle indices are retained without welding or multiplying the source domain."));
        }

        for (var ordinal = 0; ordinal < source.Attributes.Count; ordinal++)
        {
            token.ThrowIfCancellationRequested();
            if (source.PrimaryColorAttributeIndex == ordinal)
            {
                var storage = primaryColorStorage ?? ModelGltfVertexColors.Plan(source,
                        target.Index!.Value, target.PrimitiveIndex!.Value, token).StorageFidelity ??
                    throw new InvalidDataException(
                        "A selected primary color attribute requires explicit storage fidelity.");
                rows.Add(new ModelFidelityRow(target, $"geometry/source-attributes/{ordinal}", storage.Outcome,
                    storage.ReasonCode,
                    "The explicitly selected source attribute follows the COLOR_0 storage handling reported by vertex-colors/storage. " +
                    storage.Description + " This row does not establish material-dependent shading fidelity.",
                    storage.Bounds));
                rows.Add(new ModelFidelityRow(target, $"geometry/source-attributes/{ordinal}/native-layout",
                    ModelFidelityOutcome.Dropped,
                    "geometry.source-primary-color-layout-omitted",
                    "The original primary color stream's raw byte layout, tuple padding, source names and complete declaration record are not embedded in GLB. " +
                    "Color values referenced by rendered vertices follow the separate storage conversion; unused point-domain tuples and the original point identities are not carried. " +
                    "No native payload or underscore-prefixed custom attribute substitutes for COLOR_0."));
                continue;
            }

            if (SceneGltfVertexAttributes.CanEncode(source.Attributes[ordinal], source.Vertices.Count))
            {
                source.Attributes[ordinal].ValidateFiniteValues(token);
                rows.Add(new ModelFidelityRow(target, $"geometry/source-attributes/{ordinal}",
                    ModelFidelityOutcome.Exact,
                    "geometry.source-attribute-data-preserved",
                    "This auxiliary vertex stream's component bits, source tuple padding, storage declarations, source identity and order are preserved as a typed custom accessor. " +
                    "Only new four-byte row alignment padding is added. This is data preservation, not implementation or proof of game lighting, material or shader behavior; COLOR_0 selection remains explicit."));
                continue;
            }

            rows.Add(new ModelFidelityRow(target, $"geometry/source-attributes/{ordinal}", ModelFidelityOutcome.Dropped,
                "geometry.source-attribute-storage-omitted",
                "This unselected source attribute has no standard mapping: its values, raw bytes, tuple domain, storage encoding and declarations are omitted. " +
                "Names and semantic labels never overwrite normalized fields or select COLOR_0 implicitly."));
        }

        if (source.Purpose != ScenePrimitivePurpose.Render)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/source-purpose", ModelFidelityOutcome.Dropped,
                "geometry.source-purpose-omitted",
                "The source geometry purpose is omitted; no collision, shadow, occlusion, helper, or no-draw behavior is implemented by the strict render primitive. Writer admission must account for the original purpose."));
        }

        if (source.NormalProvenance is not null)
        {
            rows.Add(new ModelFidelityRow(target, "geometry/source-normal-provenance", ModelFidelityOutcome.Metadata,
                "geometry.normal-provenance-retained",
                "The exact authored or derived normal provenance and smoothing recipe are retained in the source-indexed multitoolFidelity carrier. Conversion evidence separately describes the retained normal vectors."));
        }

        if (SceneGltfVertexAttributes.HasUnmappedExtras(source.ExtrasJson, token))
        {
            rows.Add(new ModelFidelityRow(target, "geometry/source-extras", ModelFidelityOutcome.Dropped,
                "geometry.arbitrary-extras-omitted",
                "Arbitrary source extras are not copied into strict GLB geometry and are not treated as implementation of their possible semantics. Validated typed vertex attribute descriptors are retained separately as data identity only."));
        }
    }

    /// <summary>Computes squared length in double precision without overflowing finite float32 components.</summary>
    /// <param name="value">The source direction.</param>
    /// <returns>The nonnegative squared length.</returns>
    private static double LengthSquared(Vector3 value)
    {
        return (double)value.X * value.X + (double)value.Y * value.Y + (double)value.Z * value.Z;
    }

    /// <summary>
    ///     Measures the angle between source and rounded directions without interpreting vector lengths as direction
    ///     changes.
    /// </summary>
    /// <param name="source">A finite nonzero original direction.</param>
    /// <param name="output">Its finite nonzero float32 normalization.</param>
    /// <returns>The unsigned direction error in degrees.</returns>
    private static double DirectionDegrees(Vector3 source, Vector3 output)
    {
        var dot = (double)source.X * output.X + (double)source.Y * output.Y + (double)source.Z * output.Z;
        var x = (double)source.Y * output.Z - (double)source.Z * output.Y;
        var y = (double)source.Z * output.X - (double)source.X * output.Z;
        var z = (double)source.X * output.Y - (double)source.Y * output.X;
        return Math.Atan2(Math.Sqrt(x * x + y * y + z * z), dot) * (180 / Math.PI);
    }

    /// <summary>Measures reconstruction error against adjacent finite float32 spacing on the side of the error.</summary>
    /// <param name="source">The authored absolute component.</param>
    /// <param name="reconstructed">The actual float32 base-plus-delta component.</param>
    /// <returns>The measured nonnegative component error in source ULPs.</returns>
    private static double ComponentUlpError(float source, float reconstructed)
    {
        if (source == reconstructed)
        {
            return 0;
        }

        var adjacent = reconstructed > source ? MathF.BitIncrement(source) : MathF.BitDecrement(source);
        return Math.Abs((double)reconstructed - source) / Math.Abs((double)adjacent - source);
    }

    /// <summary>
    ///     Recognizes only observed exact integer subtraction and reconstruction, without claiming an unrecorded reader
    ///     encoding.
    /// </summary>
    /// <param name="basis">The base component.</param>
    /// <param name="absolute">The absolute target component.</param>
    /// <param name="delta">The stored relative component.</param>
    /// <returns>Whether both components are integers below 2^24 and subtraction and reconstruction are exact.</returns>
    private static bool ExactIntegerDifference(float basis, float absolute, float delta)
    {
        return Math.Abs((double)basis) < 16777216 && Math.Abs((double)absolute) < 16777216 &&
               MathF.Truncate(basis) == basis && MathF.Truncate(absolute) == absolute &&
               delta == (double)absolute - basis && basis + delta == absolute;
    }

    /// <summary>Checks all three components without normalizing or copying them.</summary>
    /// <param name="value">The source or derived vector.</param>
    /// <returns>Whether all components are finite.</returns>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
