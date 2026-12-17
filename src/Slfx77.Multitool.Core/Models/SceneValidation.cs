using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Validates exact indexed graph and buffer domains before a media writer allocates output.</summary>
public static class SceneValidation
{
    /// <summary>Rejects unresolved source-material interpretation before a consumer plans or emits a rendered result.</summary>
    /// <param name="document">The complete source document; no material, image or source owner is changed.</param>
    /// <param name="cancellationToken">Cancels before traversal and between materials.</param>
    /// <remarks>
    ///     Structure validation intentionally accepts these requirements for inspection. This separate guard
    ///     performs no decoding and does not replace structural validation or renderer-specific capability admission.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="NotSupportedException">A source material still requires reader preparation.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    public static void RequirePreparedMaterials(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < document.Materials.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (document.Materials[index].Source?.RequiredPreparation is { } requirement)
            {
                throw new NotSupportedException(FormattableString.Invariant(
                    $"Material {index} requires source preparation ({requirement.Code}): {requirement.Reason}"));
            }
        }
    }

    /// <summary>Rejects invalid references, topology, transforms, materials and morph timing.</summary>
    /// <remarks>Legacy consumers require relative morph positions and already lowered units and basis.</remarks>
    public static void Validate(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ValidateCore(document, true, cancellationToken);
    }

    /// <summary>Applies ordinary scene admission while retaining explicitly declared auxiliary vertex channels.</summary>
    /// <param name="document">The complete immutable scene, including uninterpreted vertex-domain streams.</param>
    /// <param name="cancellationToken">Cancels all existing graph, numeric and attribute checks.</param>
    /// <remarks>
    ///     Units, basis, topology, primary color selection, materials, skins and animation retain the ordinary
    ///     <see cref="Validate" /> requirements. A consumer must separately admit each channel's encoding and layout;
    ///     successful validation assigns no shader, color or material meaning to its name, semantic or values.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">An ordinary scene rule, channel count or finite-value rule fails.</exception>
    /// <exception cref="OperationCanceledException">The supplied token is canceled.</exception>
    public static void ValidateWithVertexAttributes(ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        ValidateCore(document, true, cancellationToken, sourceInterpretation: (false, false, true));
    }

    /// <summary>
    ///     Validates source structure and finite numeric domains without lowering topology, attributes or source
    ///     coordinates.
    /// </summary>
    /// <param name="document">Owned source state; no geometry, units, basis or morph values are changed.</param>
    /// <param name="cancellationToken">Cancellation observed throughout graph and buffer traversal.</param>
    /// <remarks>
    ///     This does not establish legacy writer or renderer support. Those consumers must continue calling
    ///     <see cref="Validate" /> after explicit lowering. Raw attribute bits remain uninterpreted, while source colors
    ///     and normal/tangent directions may require range or length conversion before legacy consumption.
    /// </remarks>
    /// <exception cref="InvalidDataException">An index, source domain or numeric value is invalid.</exception>
    public static void ValidateStructure(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ValidateCore(document, false, cancellationToken);
    }

    /// <summary>Admits pre-facing geometry and numeric source-property output without claiming rendering or culling support.</summary>
    /// <param name="document">The complete scene whose geometry still requires the existing pose interpretation.</param>
    /// <param name="cancellationToken">Cancellation observed throughout validation.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">A source domain or required pose interpretation is invalid.</exception>
    /// <exception cref="OperationCanceledException">Validation was canceled.</exception>
    /// <remarks>
    ///     This is the same admission used by ScenePoseEvaluator. Typed facing and reflected-face
    ///     declarations are retained for later presentation and renderer checks; acceptance here does not
    ///     establish their renderer or interchange-format support. Source layer sets are checked and kept on every
    ///     pose admission, because a pose consumer resolves them through <see cref="SceneLayerVisibility" />;
    ///     <see cref="Validate" /> still refuses them.
    /// </remarks>
    public static void ValidatePose(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ValidatePose(document, false, cancellationToken);
    }

    /// <summary>Retains auxiliary vertex channels under the existing pre-facing pose admission.</summary>
    /// <param name="document">The complete immutable scene with explicit vertex-domain channels.</param>
    /// <param name="cancellationToken">Cancels all existing pose, numeric and attribute checks.</param>
    /// <remarks>
    ///     This differs from <see cref="ValidatePose(ModelDocument, CancellationToken)" /> only in retaining auxiliary
    ///     vertex streams. Existing presentation, property-track, material and skin policies are unchanged. It does not
    ///     admit unlowered polygons, point mappings, primary color selection or a consumer's unsupported channel format.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="InvalidDataException">An existing pose or channel-domain requirement fails.</exception>
    /// <exception cref="OperationCanceledException">The supplied token is canceled.</exception>
    public static void ValidatePoseWithVertexAttributes(ModelDocument document,
        CancellationToken cancellationToken = default)
    {
        ValidatePoseCore(document, false, false, false, cancellationToken, retainVertexAttributes: true);
    }

    /// <summary>
    ///     Preserves pose domains while optionally retaining source coordinates, materials and joint-local identity
    ///     binds.
    /// </summary>
    /// <param name="document">The exact owned document; no numeric or metadata payload is changed.</param>
    /// <param name="sourceSpaceEvaluation">
    ///     True only for numerical source evaluation; output material interpretation remains a
    ///     separate requirement.
    /// </param>
    /// <param name="cancellationToken">Cancels all existing pose validation stages.</param>
    internal static void ValidatePose(ModelDocument document, bool sourceSpaceEvaluation,
        CancellationToken cancellationToken)
    {
        ValidatePose(document, sourceSpaceEvaluation, false, cancellationToken);
    }

    /// <summary>Separates explicit material retention from coordinate and joint-local identity admission.</summary>
    /// <param name="document">The unchanged source document.</param>
    /// <param name="sourceSpaceEvaluation">Whether broader numerical source evaluation is explicitly selected.</param>
    /// <param name="retainSourceMaterials">Whether only material interpretation is deferred to a separate consumer.</param>
    /// <param name="cancellationToken">Cancels all existing validation stages.</param>
    internal static void ValidatePose(ModelDocument document, bool sourceSpaceEvaluation,
        bool retainSourceMaterials, CancellationToken cancellationToken)
    {
        ValidatePoseCore(document, sourceSpaceEvaluation, sourceSpaceEvaluation, retainSourceMaterials,
            cancellationToken);
    }

    /// <summary>Defers only coordinate interpretation while retaining ordinary pose material and skin admission.</summary>
    /// <param name="document">The exact source, with unchanged unit and basis declarations.</param>
    /// <param name="cancellationToken">Cancels all existing validation stages.</param>
    internal static void ValidatePoseInSourceCoordinates(ModelDocument document, CancellationToken cancellationToken)
    {
        ValidatePoseInSourceCoordinates(document, false, cancellationToken);
    }

    /// <summary>Defers coordinates and optionally material interpretation while keeping ordinary geometry guards.</summary>
    /// <param name="document">The unchanged source document.</param>
    /// <param name="retainSourceMaterials">Whether structurally valid source materials remain uninterpreted.</param>
    /// <param name="cancellationToken">Cancels all existing validation stages.</param>
    internal static void ValidatePoseInSourceCoordinates(ModelDocument document, bool retainSourceMaterials,
        CancellationToken cancellationToken)
    {
        ValidatePoseCore(document, false, true, retainSourceMaterials, cancellationToken);
    }

    /// <summary>Retains structurally valid auxiliary source geometry without changing ordinary numerical pose admission.</summary>
    /// <param name="document">The exact immutable document, including source materials and auxiliary geometry.</param>
    /// <param name="useSourceCoordinates">Whether only unit and basis interpretation remains caller-owned.</param>
    /// <param name="cancellationToken">Cancels all existing structural and numerical validation stages.</param>
    /// <remarks>Acceptance does not map authored faces or corners to rendering triangles or establish renderer support.</remarks>
    internal static void ValidatePoseRetainingSourceGeometry(ModelDocument document, bool useSourceCoordinates,
        CancellationToken cancellationToken)
    {
        ValidatePoseCore(document, false, useSourceCoordinates, true, cancellationToken, true);
    }

    /// <summary>Shares pose validation without coupling coordinate retention to broader numerical source admission.</summary>
    /// <param name="document">The exact immutable source document.</param>
    /// <param name="sourceSpaceEvaluation">Whether numerical source materials and joint-local identity binds are admitted.</param>
    /// <param name="retainSourceCoordinates">Whether units and basis remain uninterpreted.</param>
    /// <param name="retainSourceMaterials">Whether materials require structural validation without consumer interpretation.</param>
    /// <param name="cancellationToken">Cancels all existing validation stages.</param>
    /// <param name="retainSourceGeometry">Whether structurally valid auxiliary geometry remains for an explicit consumer.</param>
    /// <param name="retainVertexAttributes">Whether only otherwise-valid auxiliary vertex channels remain for a consumer.</param>
    private static void ValidatePoseCore(ModelDocument document, bool sourceSpaceEvaluation,
        bool retainSourceCoordinates, bool retainSourceMaterials, CancellationToken cancellationToken,
        bool retainSourceGeometry = false, bool retainVertexAttributes = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        var properties = false;
        foreach (var clip in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            properties |= clip.PropertyTracks.Count != 0;
        }

        ValidateCore(document, true, cancellationToken, properties || sourceSpaceEvaluation || retainSourceMaterials,
            true, retainSourceCoordinates, (sourceSpaceEvaluation, retainSourceGeometry, retainVertexAttributes),
            true);
    }

    /// <summary>Shares structural checks while preserving stricter interpretation admission for existing consumers.</summary>
    /// <param name="document">The complete immutable source graph.</param>
    /// <param name="requireLegacyInterpretation">Whether absolute morphs and unlowered coordinates are unsupported.</param>
    /// <param name="cancellationToken">Cancellation checked across graph and buffer domains.</param>
    /// <param name="retainSourceMaterials">Whether numeric property evaluation retains original material/layer declarations.</param>
    /// <param name="retainSourcePresentation">
    ///     Whether pre-facing pose sampling retains source facing and culling for a later
    ///     presentation owner.
    /// </param>
    /// <param name="retainSourceCoordinates">
    ///     Whether only unit/basis interpretation guards are deferred to an explicit output
    ///     owner.
    /// </param>
    /// <param name="sourceInterpretation">
    ///     Independent admission for joint-world binds, retained source geometry or auxiliary
    ///     vertex channels.
    /// </param>
    /// <param name="admitLayerSets">
    ///     Whether source layer sets are checked and kept for a consumer that resolves them itself, as the pose path
    ///     does through <see cref="SceneLayerVisibility" />. It changes the layer-set check only; every other legacy
    ///     requirement stays as <paramref name="requireLegacyInterpretation" /> sets it.
    /// </param>
    private static void ValidateCore(ModelDocument document, bool requireLegacyInterpretation,
        CancellationToken cancellationToken,
        bool retainSourceMaterials = false, bool retainSourcePresentation = false, bool retainSourceCoordinates = false,
        (bool AllowJointLocalIdentity, bool RetainSourceGeometry, bool RetainVertexAttributes) sourceInterpretation =
            default, bool admitLayerSets = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        SceneDocumentMetadataValidation.Validate(document, cancellationToken, requireLegacyInterpretation,
            retainSourcePresentation, retainSourceCoordinates);
        SceneCameraValidation.Validate(document, cancellationToken);
        RequireIndex(document.DefaultSceneIndex, document.Scenes.Count, "default scene");
        ValidateHierarchy(document, cancellationToken);
        SceneNodeSourceValidation.Validate(document, requireLegacyInterpretation, cancellationToken,
            retainSourcePresentation);
        SceneLayerSetValidation.Validate(document, cancellationToken, requireLegacyInterpretation && !admitLayerSets);
        ValidateMaterials(document, requireLegacyInterpretation && !retainSourceMaterials, cancellationToken);
        var targetCounts = new int[document.Meshes.Count];
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mesh = document.Meshes[meshIndex];
            if (mesh.Primitives.Count == 0)
            {
                Fail($"Mesh {meshIndex} has no primitives.");
            }

            targetCounts[meshIndex] = mesh.Primitives[0].MorphTargets.Count;
            ValidateRestWeights(mesh.MorphWeights, targetCounts[meshIndex], cancellationToken);
            foreach (var primitive in mesh.Primitives)
            {
                ValidatePrimitive(primitive, document.Materials, targetCounts[meshIndex], requireLegacyInterpretation,
                    retainSourcePresentation && primitive.SkinInfluences?.Granny2FourWeightBytes is not null,
                    cancellationToken,
                    (sourceInterpretation.RetainSourceGeometry, sourceInterpretation.RetainVertexAttributes));
            }

            SceneSourceGeometryValidation.ValidatePointDomains(mesh, cancellationToken);
        }

        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (node.MorphWeights is not null && node.MeshIndex is null)
            {
                Fail("Node morph defaults require a mesh placement.");
            }

            ValidateRestWeights(node.MorphWeights, node.MeshIndex is { } mesh ? targetCounts[mesh] : 0,
                cancellationToken);
        }

        SceneSkinValidation.Validate(document, cancellationToken, requireLegacyInterpretation,
            retainSourcePresentation, sourceInterpretation.AllowJointLocalIdentity);
        SceneAnimationValidation.Validate(document, targetCounts, cancellationToken);
        SceneMaterialLayerStackValidation.ValidateLayerTracks(document, cancellationToken);
        SceneRigidSkinValidation.Validate(document, requireLegacyInterpretation && !retainSourcePresentation,
            cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Checks complete finite authored weights without restricting extrapolating morphs to unit range.</summary>
    /// <param name="weights">An optional copied rest vector.</param>
    /// <param name="targetCount">The exact mesh-wide target count.</param>
    /// <param name="cancellationToken">Cancellation observed throughout long vectors.</param>
    private static void ValidateRestWeights(IReadOnlyList<float>? weights, int targetCount,
        CancellationToken cancellationToken)
    {
        if (weights is null)
        {
            return;
        }

        if (weights.Count != targetCount)
        {
            Fail("Morph rest weights must match the complete mesh target domain.");
        }

        for (var index = 0; index < weights.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!float.IsFinite(weights[index]))
            {
                Fail("Morph rest weights must be finite.");
            }
        }
    }

    /// <summary>Counts triangle instances reachable from any declared scene without double-counting shared roots.</summary>
    /// <remarks>
    ///     The document must have passed <see cref="ValidateStructure" />,
    ///     <see cref="ValidatePose(ModelDocument, CancellationToken)" /> or
    ///     <see cref="Validate" /> before counting. Counting does not establish presentation or export support.
    /// </remarks>
    public static int CountSceneTriangles(ModelDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        var visited = new bool[document.Nodes.Count];
        var pending = new Stack<int>(document.Scenes.SelectMany(static scene => scene.RootNodeIndices));
        var perMesh = document.Meshes.Select(static mesh =>
            mesh.Primitives.Sum(static primitive => primitive.Indices.Count / 3)).ToArray();
        var count = 0;
        while (pending.TryPop(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            RequireIndex(index, document.Nodes.Count, "scene node");
            if (visited[index])
            {
                continue;
            }

            visited[index] = true;
            var node = document.Nodes[index];
            if (node.MeshIndex is { } mesh)
            {
                RequireIndex(mesh, perMesh.Length, "node mesh");
                count = checked(count + perMesh[mesh]);
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }

        return count;
    }

    /// <summary>Validates parent identity and rejects cycles iteratively, including unreachable components.</summary>
    private static void ValidateHierarchy(ModelDocument document, CancellationToken cancellationToken)
    {
        var parents = new int[document.Nodes.Count];
        foreach (var node in document.Nodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsFiniteAffine(node.LocalTransform))
            {
                Fail("Node transforms must be finite affine matrices.");
            }

            if (node.LocalTrs is { } transform && !SceneAnimationValidation.IsUnitRotation(transform.Rotation))
            {
                Fail("Authored local rotations must be unit quaternions within 0.0001 squared-length tolerance.");
            }

            if (node.MeshIndex is { } mesh)
            {
                RequireIndex(mesh, document.Meshes.Count, "node mesh");
            }

            if (node.CameraIndex is { } camera)
            {
                RequireIndex(camera, document.Cameras.Count, "node camera");
            }

            foreach (var child in node.Children)
            {
                RequireIndex(child, parents.Length, "child node");
                if (++parents[child] != 1)
                {
                    Fail("A node has more than one parent or a repeated child reference.");
                }
            }
        }

        foreach (var scene in document.Scenes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roots = new HashSet<int>();
            foreach (var root in scene.RootNodeIndices)
            {
                RequireIndex(root, parents.Length, "scene root");
                if (parents[root] != 0 || !roots.Add(root))
                {
                    Fail("Scene roots must be distinct topological roots.");
                }
            }
        }

        var ready = new Queue<int>();
        for (var index = 0; index < parents.Length; index++)
        {
            if (parents[index] == 0)
            {
                ready.Enqueue(index);
            }
        }

        var visited = 0;
        while (ready.TryDequeue(out var index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            visited++;
            foreach (var child in document.Nodes[index].Children)
            {
                if (--parents[child] == 0)
                {
                    ready.Enqueue(child);
                }
            }
        }

        if (visited != document.Nodes.Count)
        {
            Fail("The scene graph contains a cycle.");
        }
    }

    /// <summary>Validates encoded-image format, sampling values and material bindings.</summary>
    private static void ValidateMaterials(ModelDocument document, bool requireLegacyInterpretation,
        CancellationToken cancellationToken)
    {
        SceneImageSourceValidation.Validate(document, requireLegacyInterpretation, cancellationToken);
        foreach (var sampler in document.Samplers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Enum.IsDefined(sampler.WrapU) || !Enum.IsDefined(sampler.WrapV) ||
                !Enum.IsDefined(sampler.MinFilter) || !Enum.IsDefined(sampler.MagFilter))
            {
                Fail("Unknown texture sampling policy.");
            }

            if (sampler.MagFilter is not (SceneTextureFilter.Automatic or SceneTextureFilter.Nearest
                or SceneTextureFilter.Linear))
            {
                Fail("Magnification cannot use mip-level filtering.");
            }

            if (sampler.Anisotropy is { Maximum: <= 0 })
            {
                Fail("An authored anisotropy maximum must be positive when provided.");
            }

            if (sampler.Anisotropy is not null && sampler.MinFilter is not
                    (SceneTextureFilter.Automatic or SceneTextureFilter.LinearMipmapLinear))
            {
                Fail("Authored anisotropy requires an unspecified or matching trilinear minification filter.");
            }
        }

        for (var materialIndex = 0; materialIndex < document.Materials.Count; materialIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var material = document.Materials[materialIndex];
            if (requireLegacyInterpretation && material.RenderState is not null)
            {
                Fail("Source render state requires explicit lowering before legacy material consumption.");
            }

            if (requireLegacyInterpretation && material.Source is not null)
            {
                Fail("Source material values and layers require explicit lowering before legacy material consumption.");
            }

            if (material.Source is { } source)
            {
                SceneMaterialLayerStackValidation.ValidateMaterial(document, materialIndex, source, cancellationToken);
                var summary =
                    SceneMaterialSummary.Derive(material.Name, source, material.RenderState, material.ExtrasJson);
                if (!SceneMaterialSummary.Matches(material, summary.Material))
                {
                    Fail(
                        "Portable material fields must agree with the shared derivation of their source values and layers.");
                }

                foreach (var layer in source.Layers)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    RequireBinding(document, layer.Binding, "source material layer");
                }
            }

            if (!(requireLegacyInterpretation ? IsUnitColor(material.BaseColor) : IsFinite(material.BaseColor)) ||
                !Enum.IsDefined(material.AlphaMode) ||
                !float.IsFinite(material.AlphaCutoff) || material.AlphaCutoff is < 0 or > 1)
            {
                Fail("Materials require finite unit-range colors and valid portable alpha values.");
            }

            if (SceneMaterialAlphaValidation.Problem(material) is { } alphaProblem)
            {
                Fail(alphaProblem);
            }

            if (!Enum.IsDefined(material.LightingModel))
            {
                Fail("Unknown scene lighting model.");
            }

            if (requireLegacyInterpretation &&
                material.LightingModel is not (SceneLightingModel.Lambert or SceneLightingModel.MetallicRoughness))
            {
                Fail("Source specular lighting models require explicit lowering before legacy consumption.");
            }

            // Unlit export has no lighting channels; preserving incompatible inputs requires an explicit adapter policy.
            if (requireLegacyInterpretation && material.Unlit &&
                (material.HasLightingMaps || material.EmissiveFactor != Vector3.Zero ||
                 material.EmissiveStrength != 1f || material.SpecularColorFactor != Vector3.One ||
                 material.IndexOfRefraction != 1.5f || material.TransmissionFactor != 0 || material.HasClearcoat))
            {
                Fail(
                    "An unlit material cannot carry lighting maps, active specular color, emission, nondefault emission strength, transmission, clearcoat or index of refraction.");
            }

            if (!IsUnitFactor(material.MetallicFactor) || !IsUnitFactor(material.RoughnessFactor)
                                                       || !IsUnitFactor(material.SpecularFactor)
                                                       || !IsUnitFactor(material.OcclusionStrength)
                                                       || !(requireLegacyInterpretation
                                                           ? IsUnitFactor(material.EmissiveFactor.X) &&
                                                             IsUnitFactor(material.EmissiveFactor.Y) &&
                                                             IsUnitFactor(material.EmissiveFactor.Z)
                                                           : IsFinite(material.EmissiveFactor))
                                                       || !float.IsFinite(material.NormalScale))
            {
                Fail("Material factors require finite values, and unit range where the format defines one.");
            }

            if (!IsFinite(material.SpecularColorFactor) || material.SpecularColorFactor.X < 0 ||
                material.SpecularColorFactor.Y < 0 || material.SpecularColorFactor.Z < 0)
            {
                Fail("Specular color factors must be finite and nonnegative.");
            }

            if (!float.IsFinite(material.EmissiveStrength) || material.EmissiveStrength < 0)
            {
                Fail("Emissive strength must be finite and nonnegative.");
            }

            if (!float.IsFinite(material.IndexOfRefraction) ||
                (material.IndexOfRefraction != 0 && material.IndexOfRefraction < 1))
            {
                Fail("Index of refraction must be finite and either zero or at least one.");
            }

            if (!IsUnitFactor(material.TransmissionFactor))
            {
                Fail("Transmission factor must be finite and within [0,1].");
            }

            if (!IsUnitFactor(material.ClearcoatFactor) || !IsUnitFactor(material.ClearcoatRoughnessFactor))
            {
                Fail("Clearcoat factors must be finite and within [0,1].");
            }

            if (!float.IsFinite(material.ClearcoatNormalScale))
            {
                Fail("Clearcoat normal scale must be finite.");
            }

            RequireBinding(document, material.Texture, "material");
            RequireBinding(document, material.NormalTexture, "material normal");
            RequireBinding(document, material.MetallicRoughnessTexture, "material metallic-roughness");
            RequireBinding(document, material.SpecularTexture, "material specular");
            RequireBinding(document, material.SpecularColorTexture, "material specular color");
            RequireBinding(document, material.TransmissionTexture, "material transmission");
            RequireBinding(document, material.ClearcoatTexture, "material clearcoat");
            RequireBinding(document, material.ClearcoatRoughnessTexture, "material clearcoat roughness");
            RequireBinding(document, material.ClearcoatNormalTexture, "material clearcoat normal");
            RequireBinding(document, material.OcclusionTexture, "material occlusion");
            RequireBinding(document, material.EmissiveTexture, "material emissive");
        }
    }

    /// <summary>Checks one optional texture binding against the document's image and sampler arrays.</summary>
    internal static void RequireBinding(ModelDocument document, SceneTextureBinding? binding, string role)
    {
        if (binding is not { } texture)
        {
            return;
        }

        RequireIndex(texture.ImageIndex, document.Images.Count, role + " image");
        RequireIndex(texture.SamplerIndex, document.Samplers.Count, role + " sampler");
        if (texture.TextureCoordinateSet < 0)
        {
            Fail($"Invalid {role} texture-coordinate set {texture.TextureCoordinateSet}.");
        }

        if (texture.Transform is { } transform)
        {
            _ = transform.ToMatrix();
        }
    }

    /// <summary>Whether a scalar material factor is finite and within the unit range the formats define.</summary>
    private static bool IsUnitFactor(float value)
    {
        return float.IsFinite(value) && value is >= 0 and <= 1;
    }

    /// <summary>Checks complete triangle indices and all parallel vertex and morph buffers without deduplication.</summary>
    /// <param name="primitive">The complete immutable source primitive.</param>
    /// <param name="materials">Document materials addressed by the primitive.</param>
    /// <param name="targetCount">The containing mesh's common morph-target count.</param>
    /// <param name="requireLegacyInterpretation">Whether ordinary attributes must already use legacy interpretation.</param>
    /// <param name="retainSourceNormals">Whether the declared source skin policy retains authored normal amplitude.</param>
    /// <param name="cancellationToken">Cancels vertex and attribute traversal.</param>
    /// <param name="sourceGeometry">Independent retention of source geometry or otherwise-valid auxiliary vertex channels.</param>
    private static void ValidatePrimitive(ScenePrimitive primitive, IReadOnlyList<SceneMaterial> materials,
        int targetCount,
        bool requireLegacyInterpretation, bool retainSourceNormals, CancellationToken cancellationToken,
        (bool RetainSourceGeometry, bool RetainVertexAttributes) sourceGeometry = default)
    {
        SceneSourceGeometryValidation.Validate(primitive,
            requireLegacyInterpretation && !sourceGeometry.RetainSourceGeometry,
            cancellationToken, sourceGeometry.RetainVertexAttributes);
        if (primitive.MaterialIndex is { } material)
        {
            RequireIndex(material, materials.Count, "primitive material");
            var source = materials[material];
            RequireTextureCoordinates(primitive, source.Texture);
            RequireTextureCoordinates(primitive, source.NormalTexture);
            RequireTextureCoordinates(primitive, source.MetallicRoughnessTexture);
            RequireTextureCoordinates(primitive, source.SpecularTexture);
            RequireTextureCoordinates(primitive, source.SpecularColorTexture);
            RequireTextureCoordinates(primitive, source.TransmissionTexture);
            RequireTextureCoordinates(primitive, source.ClearcoatTexture);
            RequireTextureCoordinates(primitive, source.ClearcoatRoughnessTexture);
            RequireTextureCoordinates(primitive, source.ClearcoatNormalTexture);
            RequireTextureCoordinates(primitive, source.OcclusionTexture);
            RequireTextureCoordinates(primitive, source.EmissiveTexture);
            foreach (var layer in source.Layers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RequireTextureCoordinates(primitive, layer.Binding);
            }

            SceneMaterialLayerStackValidation.ValidatePrimitive(primitive, material, source, cancellationToken);
        }

        if (!Enum.IsDefined(primitive.NormalMode))
        {
            Fail("Unknown scene normal mode.");
        }

        if (!Enum.IsDefined(primitive.ColorEncoding))
        {
            Fail("Unknown vertex color encoding.");
        }

        if (primitive.Vertices.Count == 0 || primitive.Indices.Count == 0 || primitive.Indices.Count % 3 != 0)
        {
            Fail("Triangle primitives require vertices and complete nonempty index triples.");
        }

        if (primitive.MorphTargets.Count != targetCount)
        {
            Fail("Every primitive in a mesh must carry the same target count and order.");
        }

        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            RequireIndex(primitive.Indices[index], primitive.Vertices.Count, "triangle vertex");
        }

        for (var index = 0; index < primitive.Vertices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var vertex = primitive.Vertices[index];
            if (!IsFinite(vertex.Position) || !IsFinite(vertex.Normal) || !IsFinite(vertex.Color) ||
                !float.IsFinite(vertex.TexCoord.X) || !float.IsFinite(vertex.TexCoord.Y))
            {
                Fail("Vertex positions, normals, colors and texture coordinates must be finite.");
            }

            if (requireLegacyInterpretation && !IsUnitColor(vertex.Color))
            {
                Fail("Portable vertex colors must remain within the unit range.");
            }

            // Native adapters normalize before this boundary. Permit single-precision roundoff,
            // but never invent a direction for a zero vector or silently rescale authored data.
            if (requireLegacyInterpretation && !retainSourceNormals && primitive.NormalMode == SceneNormalMode.Vertex &&
                MathF.Abs(vertex.Normal.LengthSquared() - 1) > 0.0001f)
            {
                Fail("Vertex normals must be unit length within 0.0001 squared-length tolerance.");
            }
        }

        foreach (var coordinates in primitive.AdditionalTextureCoordinates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (coordinates.Values.Count != primitive.Vertices.Count)
            {
                Fail("Texture-coordinate sets must match the exact primitive vertex domain.");
            }

            for (var index = 0; index < coordinates.Values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var coordinate = coordinates.Values[index];
                if (!float.IsFinite(coordinate.X) || !float.IsFinite(coordinate.Y))
                {
                    Fail("Texture-coordinate sets must be finite.");
                }
            }
        }

        if (primitive.Tangents is { } tangents)
        {
            if (tangents.Values.Count != primitive.Vertices.Count)
            {
                Fail("Authored tangents must match the exact primitive vertex domain.");
            }

            for (var index = 0; index < tangents.Values.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var tangent = tangents.Values[index];
                var direction = new Vector3(tangent.X, tangent.Y, tangent.Z);
                if (!IsFinite(direction) || !float.IsFinite(tangent.W))
                {
                    Fail("Tangents must be finite.");
                }

                // Same tolerance and reasoning as vertex normals: adapters normalize before this
                // boundary, so accept single-precision roundoff but never rescale authored data.
                if (requireLegacyInterpretation && MathF.Abs(direction.LengthSquared() - 1) > 0.0001f)
                {
                    Fail("Tangent directions must be unit length within 0.0001 squared-length tolerance.");
                }

                // glTF defines TANGENT.w as the bitangent sign. A source that authored no handedness
                // must have one chosen by its adapter rather than smuggled through as zero.
                if (requireLegacyInterpretation && tangent.W != 1f && tangent.W != -1f)
                {
                    Fail("Tangent handedness must be exactly +1 or -1.");
                }
            }
        }

        foreach (var target in primitive.MorphTargets)
        {
            if (target.AbsolutePositions is { } absolute)
            {
                if (target.PositionDeltas.Count != 0)
                {
                    Fail("Absolute morph positions cannot be combined with position deltas.");
                }

                ValidateAbsoluteMorphPositions(absolute, primitive.Vertices.Count, cancellationToken);
                if (requireLegacyInterpretation)
                {
                    Fail(
                        "Absolute morph positions require explicit lowering before legacy scene validation or pose evaluation.");
                }
            }
            else
            {
                ValidateMorphDeltas(target.PositionDeltas, primitive.Vertices.Count, cancellationToken);
            }

            if (target.NormalDeltas is { } normalDeltas)
            {
                if (primitive.NormalMode == SceneNormalMode.Flat)
                {
                    Fail("Flat primitives cannot author normal morph deltas without a base normal domain.");
                }

                ValidateMorphDeltas(normalDeltas, primitive.Vertices.Count, cancellationToken);
            }

            if (target.TangentDeltas is { } tangentDeltas)
            {
                if (primitive.Tangents is null)
                {
                    Fail("Tangent morph deltas require an authored base tangent domain.");
                }

                ValidateMorphDeltas(tangentDeltas, primitive.Vertices.Count, cancellationToken);
            }
        }
    }

    /// <summary>Requires each material slot to address an existing set on every primitive using that material.</summary>
    /// <param name="primitive">The exact vertex and additional coordinate domain.</param>
    /// <param name="binding">An optional already validated material slot.</param>
    internal static void RequireTextureCoordinates(ScenePrimitive primitive, SceneTextureBinding? binding)
    {
        if (binding is { } texture &&
            texture.EffectiveTextureCoordinateSet > primitive.AdditionalTextureCoordinates.Count)
        {
            Fail(
                $"Texture-coordinate set {texture.EffectiveTextureCoordinateSet} is absent from primitive '{primitive.Name}'.");
        }
    }

    /// <summary>Checks absolute source positions without converting them to relative deltas.</summary>
    /// <param name="positions">Owned absolute positions; no conversion to deltas is performed.</param>
    /// <param name="vertexCount">The exact primitive vertex domain.</param>
    /// <param name="cancellationToken">Cancellation checked during potentially large source arrays.</param>
    private static void ValidateAbsoluteMorphPositions(IReadOnlyList<Vector3> positions, int vertexCount,
        CancellationToken cancellationToken)
    {
        if (positions.Count != vertexCount)
        {
            Fail("Absolute morph positions must match the exact primitive vertex domain.");
        }

        for (var index = 0; index < positions.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!IsFinite(positions[index]))
            {
                Fail("Absolute morph positions must be finite.");
            }
        }
    }

    /// <summary>Validates one optional or required morph direction domain without inventing missing values.</summary>
    /// <param name="deltas">The copied source position, normal or tangent deltas.</param>
    /// <param name="vertexCount">The exact primitive vertex count.</param>
    /// <param name="cancellationToken">Cancellation checked throughout validation.</param>
    private static void ValidateMorphDeltas(IReadOnlyList<Vector3> deltas, int vertexCount,
        CancellationToken cancellationToken)
    {
        if (deltas.Count != vertexCount)
        {
            Fail("Morph deltas must match the exact primitive vertex domain.");
        }

        for (var index = 0; index < deltas.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!IsFinite(deltas[index]))
            {
                Fail("Morph deltas must be finite.");
            }
        }
    }

    /// <summary>Checks a signed index without accepting negative values through unsigned conversion.</summary>
    internal static void RequireIndex(int index, int count, string role)
    {
        if ((uint)index >= (uint)count)
        {
            Fail($"Invalid {role} index {index} for {count} entries.");
        }
    }

    /// <summary>Reports invalid normalized data without silently selecting a less strict exporter.</summary>
    internal static void Fail(string message)
    {
        throw new InvalidDataException(message);
    }

    /// <summary>Checks all vector components without normalization.</summary>
    internal static bool IsFinite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }

    /// <summary>Checks every four-component source value without applying color or tangent interpretation.</summary>
    /// <param name="value">The exact source tuple.</param>
    /// <returns>Whether every component is finite.</returns>
    private static bool IsFinite(Vector4 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
    }

    /// <summary>Checks finite standard glTF color factors without clamping native values.</summary>
    private static bool IsUnitColor(Vector4 value)
    {
        return value.X is >= 0 and <= 1 && value.Y is >= 0 and <= 1 &&
               value.Z is >= 0 and <= 1 && value.W is >= 0 and <= 1;
    }

    /// <summary>Checks the full authored affine matrix; shear and singular scales are retained.</summary>
    internal static bool IsFiniteAffine(Matrix4x4 matrix)
    {
        return IsFinite(new Vector3(matrix.M11, matrix.M12, matrix.M13)) &&
               IsFinite(new Vector3(matrix.M21, matrix.M22, matrix.M23)) &&
               IsFinite(new Vector3(matrix.M31, matrix.M32, matrix.M33)) &&
               IsFinite(new Vector3(matrix.M41, matrix.M42, matrix.M43)) &&
               matrix.M14 == 0 && matrix.M24 == 0 && matrix.M34 == 0 && matrix.M44 == 1;
    }
}
