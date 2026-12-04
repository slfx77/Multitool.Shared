// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Plans exact cardinal basis conversion and appends coordinate parents without baking indexed source data.</summary>
internal static class ModelGltfCoordinates
{
    /// <summary>Plans source-unit scaling and a heading-preserving cardinal rotation into glTF's right-handed Y-up space.</summary>
    /// <param name="document">The borrowed source document; only its units and basis are retained.</param>
    /// <param name="options">The validated common conversion options.</param>
    /// <param name="cancellationToken">Cancels before metadata interpretation and before returning.</param>
    /// <returns>A metadata-only decision with explicit unknown assumptions and unsupported cases.</returns>
    /// <exception cref="ArgumentNullException">The document or options are null.</exception>
    /// <exception cref="OperationCanceledException">Planning is canceled.</exception>
    /// <remarks>
    ///     Cardinal quarter-turns use signed permutation matrices without trigonometric rounding. Source heading
    ///     is preserved rather than forcing every declared forward direction onto one glTF front convention. A declared
    ///     left-handed source receives a reflection along its forward axis before rotation; that is an explicit writer
    ///     convention, not proof of any game's interpretation. NormalizedByReader never overrides actual declared axes.
    /// </remarks>
    internal static ModelGltfCoordinateResult Plan(ModelDocument document, ModelConvertOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();
        var units = document.Units;
        var basis = document.SourceBasis;
        var establishedUnits = units is { Provenance: not SceneValueProvenance.Unknown };
        var establishedBasis = basis is
        {
            Up: not null, Forward: not null, Handedness: not SceneHandedness.Unknown,
            Provenance: not SceneValueProvenance.Unknown
        };
        var factor = (units?.MetersPerUnit ?? 1) * options.Scale;
        var rounded = (float)factor;
        if (!double.IsFinite(factor) || !float.IsFinite(rounded) || rounded <= 0)
        {
            const string description =
                "The requested unit scale has no positive finite float32 coordinate-parent representation.";
            return new ModelGltfCoordinateResult(units, basis, options.Scale, factor, null, Matrix4x4.Identity,
                establishedUnits, establishedBasis,
                "coordinates.scale-unrepresentable", description,
                [Row("units", ModelFidelityOutcome.Degraded, "coordinates.scale-unrepresentable", description)]);
        }

        var unitDescription =
            FormattableString.Invariant($"Requested factor {factor:R}; stored float32 factor {rounded:R}. ") +
            (establishedUnits
                ? "Source-unit scale and the caller multiplier are applied once on coordinate parents."
                : "Source units remain Unknown; the declared arithmetic factor, or one when absent, is not verified meter scale.");
        var unitRow = Row("units", establishedUnits ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Degraded,
            establishedUnits ? "coordinates.units-float32" : "coordinates.units-unknown", unitDescription);
        var orientation = Orientation(basis, out var limitation, out var basisDescription);
        if (limitation is not null)
        {
            return new ModelGltfCoordinateResult(units, basis, options.Scale, factor, rounded, Matrix4x4.Identity,
                establishedUnits, establishedBasis,
                limitation, basisDescription,
                [unitRow, Row("basis", ModelFidelityOutcome.Degraded, limitation, basisDescription)]);
        }

        var reflected = basis?.Handedness == SceneHandedness.LeftHanded;
        var basisRow = Row("basis", !establishedBasis ? ModelFidelityOutcome.Degraded :
            reflected ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact,
            !establishedBasis ? "coordinates.basis-unknown" :
            reflected ? "coordinates.basis-reflected" : "coordinates.basis-cardinal",
            basisDescription);
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfCoordinateResult(units, basis, options.Scale, factor, rounded,
            orientation * Matrix4x4.CreateScale(rounded),
            establishedUnits, establishedBasis, null, basisDescription, [unitRow, basisRow]);
    }

    /// <summary>Applies the coordinate graph with one wrapper per distinct source root.</summary>
    internal static ModelDocument Apply(ModelDocument document, ModelGltfCoordinateResult plan,
        CancellationToken cancellationToken = default) =>
        Apply(document, plan, omitIdentitySkinnedRootParents: false, cancellationToken);

    /// <summary>Applies the coordinate graph while preserving source node indices and scene membership.</summary>
    /// <param name="document">
    ///     The structurally valid source graph, with the same unit and basis declarations used for
    ///     planning.
    /// </param>
    /// <param name="plan">The supported metadata decision; its original declarations remain available for output extras.</param>
    /// <param name="omitIdentitySkinnedRootParents">Keeps identity skinned roots parentless when the caller
    /// does not require coordinate parent evidence.</param>
    /// <param name="cancellationToken">Cancels during graph validation, root mapping, and collection construction.</param>
    /// <returns>
    ///     A derived document whose source nodes and all payload objects remain unchanged, with units and basis markers
    ///     cleared.
    /// </returns>
    /// <exception cref="ArgumentException">The supplied document's unit or basis declaration differs from the plan.</exception>
    /// <exception cref="InvalidDataException">The graph has invalid, repeated, parented, or cyclic roots/children.</exception>
    /// <exception cref="NotSupportedException">The coordinate plan is unsupported.</exception>
    /// <exception cref="OperationCanceledException">Graph conversion is canceled.</exception>
    /// <remarks>
    ///     Skin inverse binds and joint indices are unchanged. Coordinate parents on joint roots transform skin
    ///     deformation once; glTF ignores the skinned mesh node's world transform but retains it for rigid children.
    ///     No scene receives another scene's roots. Original native/layer metadata is preserved for subsequent lowerers.
    /// </remarks>
    internal static ModelDocument Apply(ModelDocument document, ModelGltfCoordinateResult plan,
        bool omitIdentitySkinnedRootParents, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(plan);
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(plan.Description);
        }

        if (!ReferenceEquals(document.Units, plan.SourceUnits) ||
            !ReferenceEquals(document.SourceBasis, plan.SourceBasis))
        {
            throw new ArgumentException("Coordinate planning and application require the same source declarations.",
                nameof(document));
        }

        ValidateRoots(document, cancellationToken);
        var keepSkinnedRoots = omitIdentitySkinnedRootParents && plan.RootTransform.IsIdentity;
        var wrappers = new Dictionary<int, int>();
        var nodes = new List<SceneNode>(document.Nodes);
        var scenes = new List<SceneDefinition>(document.Scenes.Count);
        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roots = new int[scene.RootNodeIndices.Count];
            for (var index = 0; index < roots.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var original = scene.RootNodeIndices[index];
                if (keepSkinnedRoots &&
                    document.Nodes[original] is { MeshIndex: not null, SkinIndex: not null, LocalTransform.IsIdentity: true })
                {
                    roots[index] = original;
                    continue;
                }
                if (!wrappers.TryGetValue(original, out var wrapper))
                {
                    wrapper = nodes.Count;
                    wrappers.Add(original, wrapper);
                    nodes.Add(new SceneNode("multitool coordinates/" + original.ToString(CultureInfo.InvariantCulture),
                        plan.RootTransform, [original]));
                }

                roots[index] = wrapper;
            }

            scenes.Add(new SceneDefinition(scene.Name, roots, scene.ExtrasJson));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var converted = new ModelDocument(document.SourceFormat, document.Name, scenes, nodes, document.Meshes,
                document.Materials, document.Images, document.Samplers, document.Animations, document.DefaultSceneIndex,
                document.SourceIdentity, document.ExtrasJson, document.Skins, document.Diagnostics,
                nativeStates: document.NativeStates, layerSets: document.LayerSets, palettes: document.Palettes,
                cameras: ModelGltfCameras.Convert(document, plan.RoundedFactor!.Value, cancellationToken))
            { SourceProvenance = document.SourceProvenance };
        cancellationToken.ThrowIfCancellationRequested();
        return converted;
    }

    /// <summary>Builds an exact orientation from orthogonal unit cardinal axes without guessing missing handedness.</summary>
    /// <param name="basis">The original optional declaration.</param>
    /// <param name="limitation">Receives an unsupported reason code, or null when the explicit policy can be applied.</param>
    /// <param name="description">Receives the exact transform policy and any unverified assumptions.</param>
    /// <returns>A signed permutation matrix, or an unusable identity accompanying an explicit limitation.</returns>
    private static Matrix4x4 Orientation(SceneSourceBasis? basis, out string? limitation, out string description)
    {
        limitation = null;
        if (basis?.Up is not { } up || basis.Forward is not { } forward)
        {
            if (basis?.Handedness == SceneHandedness.LeftHanded)
            {
                limitation = "coordinates.reflection-axis-unknown";
                description =
                    "A left-handed declaration without an authored forward axis cannot select the writer's reflection axis.";
                return Matrix4x4.Identity;
            }

            description =
                "Source basis remains Unknown; identity is an explicit arithmetic fallback, not verified orientation.";
            return Matrix4x4.Identity;
        }

        if (!IsCardinal(up) || !IsCardinal(forward) || Vector3.Dot(up, forward) != 0 ||
            (basis.Right is { } right &&
             (!IsCardinal(right) || Vector3.Dot(right, up) != 0 || Vector3.Dot(right, forward) != 0)))
        {
            limitation = "coordinates.basis-not-orthogonal-cardinal";
            description =
                "Coordinate conversion requires orthogonal unit cardinal declarations; arbitrary, scaled, or skewed axes need a separate validated lowering.";
            return Matrix4x4.Identity;
        }

        Matrix4x4 rotation;
        if (up == Vector3.UnitY)
        {
            rotation = Matrix4x4.Identity;
        }
        else if (up == -Vector3.UnitY)
        {
            var axis = basis.Right ?? forward;
            rotation = FromRows(2 * axis * Vector3.Dot(axis, Vector3.UnitX) - Vector3.UnitX,
                2 * axis * Vector3.Dot(axis, Vector3.UnitY) - Vector3.UnitY,
                2 * axis * Vector3.Dot(axis, Vector3.UnitZ) - Vector3.UnitZ);
        }
        else
        {
            var axis = Vector3.Cross(up, Vector3.UnitY);
            rotation = FromRows(Vector3.Cross(axis, Vector3.UnitX) + axis * Vector3.Dot(axis, Vector3.UnitX),
                Vector3.Cross(axis, Vector3.UnitY) + axis * Vector3.Dot(axis, Vector3.UnitY),
                Vector3.Cross(axis, Vector3.UnitZ) + axis * Vector3.Dot(axis, Vector3.UnitZ));
        }

        description = up == -Vector3.UnitY
            ? "Exact cardinal half-turn about the authored right axis, or forward when right is absent, maps source up to +Y."
            : "Exact minimum cardinal rotation maps source up to +Y while preserving source heading; no universal front is invented.";
        if (basis.NormalizedByReader)
        {
            description +=
                " Reader normalization is recorded; actual declared axes determine this remaining conversion.";
        }

        if (basis.Handedness == SceneHandedness.Unknown || basis.Provenance == SceneValueProvenance.Unknown)
        {
            description +=
                " Source orientation evidence remains Unknown; this does not establish the game's coordinate interpretation.";
        }

        if (basis.Handedness != SceneHandedness.LeftHanded)
        {
            return rotation;
        }

        description +=
            " The declared left-handed domain is reflected along its authored forward axis before rotation, an explicit writer convention requiring reader parity evidence.";
        var reflection = Matrix4x4.CreateScale(1 - 2 * forward.X * forward.X, 1 - 2 * forward.Y * forward.Y,
            1 - 2 * forward.Z * forward.Z);
        return reflection * rotation;
    }

    /// <summary>Recognizes exactly one signed unit component without normalizing or rounding authored axes.</summary>
    /// <param name="value">The exact declared source direction.</param>
    /// <returns>True only for one of the six unit cardinal directions.</returns>
    private static bool IsCardinal(Vector3 value)
    {
        return value == Vector3.UnitX || value == -Vector3.UnitX ||
               value == Vector3.UnitY || value == -Vector3.UnitY || value == Vector3.UnitZ || value == -Vector3.UnitZ;
    }

    /// <summary>Creates a row-vector affine orientation from three exactly transformed coordinate unit vectors.</summary>
    /// <param name="x">The transformed positive X direction.</param>
    /// <param name="y">The transformed positive Y direction.</param>
    /// <param name="z">The transformed positive Z direction.</param>
    /// <returns>An affine matrix with no translation.</returns>
    private static Matrix4x4 FromRows(Vector3 x, Vector3 y, Vector3 z)
    {
        return new Matrix4x4(
            x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1);
    }

    /// <summary>Creates a uniquely keyed document-level coordinate feature classification.</summary>
    /// <param name="feature">The coordinate subdomain, units or basis.</param>
    /// <param name="outcome">The established conversion or limitation classification.</param>
    /// <param name="code">The invariant handling identity.</param>
    /// <param name="description">The exact handling and assumptions.</param>
    /// <returns>One immutable document-level fidelity row.</returns>
    private static ModelFidelityRow Row(string feature, ModelFidelityOutcome outcome, string code, string description)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Document), "coordinates/" + feature, outcome,
            code,
            description);
    }

    /// <summary>Rejects incoherent ancestry before wrappers could alter scene membership or introduce second parents.</summary>
    /// <param name="document">The source hierarchy; payload validation belongs to the complete writer pipeline.</param>
    /// <param name="cancellationToken">Cancellation checked at each node, edge, and scene root.</param>
    /// <exception cref="InvalidDataException">An index, root, parent relation, or cycle is invalid.</exception>
    private static void ValidateRoots(ModelDocument document, CancellationToken cancellationToken)
    {
        if ((uint)document.DefaultSceneIndex >= (uint)document.Scenes.Count)
        {
            throw new InvalidDataException("Coordinate conversion requires a valid default scene.");
        }

        var parents = new int[document.Nodes.Count];
        Array.Fill(parents, -1);
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var child in document.Nodes[node].Children)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)child >= (uint)parents.Length || parents[child] >= 0)
                {
                    throw new InvalidDataException(
                        "Coordinate conversion requires valid children with exactly one parent.");
                }

                parents[child] = node;
            }
        }

        foreach (var scene in document.Scenes)
        {
            var roots = new HashSet<int>();
            foreach (var root in scene.RootNodeIndices)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if ((uint)root >= (uint)parents.Length || parents[root] >= 0 || !roots.Add(root))
                {
                    throw new InvalidDataException(
                        "Coordinate conversion requires distinct topological scene roots; parented roots cannot be flattened.");
                }
            }
        }

        var pending = new Stack<int>();
        for (var node = 0; node < parents.Length; node++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (parents[node] < 0)
            {
                pending.Push(node);
            }
        }

        var visited = 0;
        while (pending.TryPop(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            visited++;
            foreach (var child in document.Nodes[node].Children)
            {
                pending.Push(child);
            }
        }

        if (visited != document.Nodes.Count)
        {
            throw new InvalidDataException("Coordinate conversion cannot preserve a cyclic source hierarchy.");
        }
    }
}
