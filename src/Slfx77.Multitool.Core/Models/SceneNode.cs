using System.Numerics;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models;

/// <summary>An indexed node retaining an authored row-vector transform and any explicit source composition policy.</summary>
public sealed class SceneNode
{
    /// <summary>Copies child identities and retains an authored affine transform without decomposition.</summary>
    /// <param name="name">The display label; the containing document's node index supplies identity.</param>
    /// <param name="localTransform">The exact local matrix, composed before its parent for row vectors.</param>
    /// <param name="children">Ordered child indices to snapshot; null supplies no children.</param>
    /// <param name="meshIndex">An optional reusable mesh index.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata copied independently.</param>
    /// <param name="skinIndex">An optional skin palette bound to this mesh instance.</param>
    /// <param name="presentation">Optional camera-dependent presentation; null preserves ordinary geometry.</param>
    /// <param name="morphWeights">Optional instance-specific rest weights; null inherits the mesh defaults.</param>
    /// <param name="cameraIndex">An optional authored camera definition attached to this exact node.</param>
    /// <remarks>Numeric values and document-relative references are checked by <see cref="SceneValidation.Validate" />.</remarks>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="ArgumentException">Metadata is valid JSON but is not an object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public SceneNode(string name, Matrix4x4 localTransform, IEnumerable<int>? children = null,
        int? meshIndex = null, string? extrasJson = null, int? skinIndex = null,
        SceneNodePresentation? presentation = null, IEnumerable<float>? morphWeights = null, int? cameraIndex = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        LocalTransform = localTransform;
        Children = SceneCollections.Copy(children ?? []);
        MeshIndex = meshIndex;
        SkinIndex = skinIndex;
        CameraIndex = cameraIndex;
        Presentation = presentation;
        MorphWeights = morphWeights is null ? null : SceneCollections.Copy(morphWeights);
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>Retains explicit authored transform components for channels that target individual components.</summary>
    /// <param name="name">The source label, which need not be unique.</param>
    /// <param name="transform">The authored translation, rotation and scale.</param>
    /// <param name="children">Ordered child node indices.</param>
    /// <param name="meshIndex">An optional reusable mesh index.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <param name="skinIndex">An optional skin index bound to this mesh instance.</param>
    /// <param name="presentation">Optional camera-dependent presentation inherited by descendants.</param>
    /// <param name="morphWeights">Optional complete rest weights overriding the mesh defaults for this placement.</param>
    /// <param name="cameraIndex">An optional authored camera definition placed by these transform components.</param>
    /// <remarks>The hierarchy uses these components for child transforms even when the node itself contains a skinned mesh.</remarks>
    public SceneNode(string name, SceneTrs transform, IEnumerable<int>? children = null,
        int? meshIndex = null, string? extrasJson = null, int? skinIndex = null,
        SceneNodePresentation? presentation = null, IEnumerable<float>? morphWeights = null, int? cameraIndex = null)
        : this(name, transform.ToMatrix(), children, meshIndex, extrasJson, skinIndex, presentation, morphWeights,
            cameraIndex)
    {
        LocalTrs = transform;
    }

    /// <summary>Retains a complete Granny 2 rest frame and its independent local and world arithmetic.</summary>
    /// <param name="name">The source label; document indices retain identity.</param>
    /// <param name="transform">Validated original components, presence bits and explicit arithmetic precision.</param>
    /// <param name="children">Ordered child identities to copy.</param>
    /// <param name="meshIndex">Optional reusable geometry.</param>
    /// <param name="extrasJson">Optional source metadata.</param>
    /// <param name="skinIndex">Optional exact skin binding.</param>
    /// <param name="presentation">Optional independent camera-facing presentation.</param>
    /// <param name="morphWeights">Optional per-instance authored rest weights.</param>
    /// <param name="cameraIndex">Optional authored camera.</param>
    /// <exception cref="ArgumentException">The frame is invalid, including a default value.</exception>
    /// <exception cref="ArithmeticException">The original local composite cannot be represented finitely.</exception>
    /// <remarks>No matrix decomposition, quaternion normalization or parent-composition shortcut is used.</remarks>
    public SceneNode(string name, SceneGranny2Frame transform, IEnumerable<int>? children = null,
        int? meshIndex = null, string? extrasJson = null, int? skinIndex = null,
        SceneNodePresentation? presentation = null, IEnumerable<float>? morphWeights = null, int? cameraIndex = null)
        : this(name, transform.ToLocalMatrix(), children, meshIndex, extrasJson, skinIndex, presentation,
            morphWeights, cameraIndex)
    {
        Granny2Transform = transform;
    }

    /// <summary>
    ///     Retains stored components whose rotation slot is the exact source matrix, for channels that replace whole
    ///     slots.
    /// </summary>
    /// <param name="name">The source label, which need not be unique.</param>
    /// <param name="transform">The stored translation, rotation slot and scale; never decomposed or normalized.</param>
    /// <param name="children">Ordered child node indices.</param>
    /// <param name="meshIndex">An optional reusable mesh index.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <param name="skinIndex">An optional skin index bound to this mesh instance.</param>
    /// <param name="presentation">Optional camera-dependent presentation inherited by descendants.</param>
    /// <param name="morphWeights">Optional complete rest weights overriding the mesh defaults for this placement.</param>
    /// <param name="cameraIndex">An optional authored camera definition placed by these components.</param>
    /// <exception cref="ArgumentException">
    ///     The components are invalid, including a default value, which is checked before the label; or metadata is
    ///     valid JSON but is not an object.
    /// </exception>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    /// <remarks>
    ///     <see cref="LocalTransform" /> is <see cref="SceneLinearTrs.ToMatrix" />, so rest is the stored matrix;
    ///     <see cref="LocalTrs" /> stays null, so a consumer that requires quaternion components keeps refusing this node.
    ///     Transform, Euler and basis channels may target it.
    /// </remarks>
    public SceneNode(string name, SceneLinearTrs transform, IEnumerable<int>? children = null,
        int? meshIndex = null, string? extrasJson = null, int? skinIndex = null,
        SceneNodePresentation? presentation = null, IEnumerable<float>? morphWeights = null, int? cameraIndex = null)
        : this(name, LinearRest(transform), children, meshIndex, extrasJson, skinIndex, presentation, morphWeights,
            cameraIndex)
    {
        LocalLinearTrs = transform;
    }

    /// <summary>The unchanged Granny 2 rest frame, or null for ordinary matrix/component nodes.</summary>
    /// <remarks>Its native world dispatch is applied even at a root. It cannot be reconstructed from LocalTransform.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneGranny2Frame? Granny2Transform { get; }

    /// <summary>The node label; repeated names are allowed.</summary>
    public string Name { get; }

    /// <summary>The authored local rest visibility, inherited by descendants unless changed by a visibility track.</summary>
    /// <remarks>
    ///     Defaults to visible. A visible child remains hidden while an ancestor is hidden;
    ///     visibility does not remove transforms, skin joints, animation targets or source identities.
    /// </remarks>
    public bool Visible { get; init; } = true;

    /// <summary>The authored model-space local matrix.</summary>
    public Matrix4x4 LocalTransform { get; }

    /// <summary>The explicit local-to-parent arithmetic used for rest and every clip; unrelated nodes keep the default.</summary>
    /// <remarks>
    ///     This policy is not inferred from a label, source format, parent or descendant. It does not defer
    ///     presentation transforms: a basis-conversion ancestor still participates in the ordinary hierarchy order.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public SceneWorldComposition WorldComposition { get; init; }

    /// <summary>Explicit authored quaternion components, or null for a matrix-only, linear-slot or Granny 2 node.</summary>
    public SceneTrs? LocalTrs { get; }

    /// <summary>Stored components with a general linear rotation slot, or null for TRS, Granny 2 and matrix-only nodes.</summary>
    /// <remarks>
    ///     Exclusive with <see cref="LocalTrs" /> and <see cref="Granny2Transform" /> by construction, and
    ///     <see cref="LocalTransform" /> equals <see cref="SceneLinearTrs.ToMatrix" /> bit for bit. A translation or scale
    ///     channel replaces that component and keeps the stored slot; a quaternion or Euler channel replaces the whole slot;
    ///     a transform basis multiplies after the composed components; undriven components keep these values.
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneLinearTrs? LocalLinearTrs { get; }

    /// <summary>Optional evidence for the local rest transform, including invented or assumed source data.</summary>
    /// <remarks>
    ///     Null means unreported provenance. This declaration neither changes the transform nor establishes
    ///     a skin bind pose; consumers must disclose assumptions instead of treating them as authored data.
    /// </remarks>
    public SceneRestPoseProvenance? RestPoseProvenance { get; init; }

    /// <summary>Exact child node indices, in source order.</summary>
    public IReadOnlyList<int> Children { get; }

    /// <summary>The reusable mesh index, or no geometry.</summary>
    public int? MeshIndex { get; }

    /// <summary>The exact skin palette used by this mesh instance, or no skin.</summary>
    public int? SkinIndex { get; }

    /// <summary>Optional complete world transform selected from a parent's skin palette, without vertex skinning.</summary>
    /// <remarks>The authored local matrix must be identity. This declaration requires pose evaluation or explicit lowering.</remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SceneRigidSkinBinding? RigidSkinBinding { get; init; }

    /// <summary>The exact authored camera index attached to this node, independent of mesh or skin presence.</summary>
    public int? CameraIndex { get; }

    /// <summary>Optional explicit camera-facing and camera-centered presentation, independent of source metadata.</summary>
    public SceneNodePresentation? Presentation { get; }

    /// <summary>Optional exact source purpose; null preserves the existing ordinary-node convention.</summary>
    /// <remarks>Behavior-bearing roles require explicit lowering before legacy rendering or export.</remarks>
    public SceneNodeRole? Role { get; init; }

    /// <summary>Optional exact source facing state, retained until explicit presentation lowering.</summary>
    /// <remarks>
    ///     The legacy <see cref="Presentation" /> may carry a derived, expressible billboard policy;
    ///     structural validation checks agreement when that policy is present. No node transform is changed.
    /// </remarks>
    public SceneBillboard? Billboard { get; init; }

    /// <summary>Copied instance rest weights, or null to inherit the reusable mesh's defaults.</summary>
    public IReadOnlyList<float>? MorphWeights { get; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }

    /// <summary>Validates the components, then composes the exact rest matrix.</summary>
    /// <param name="transform">The stored components, including a default value that validation rejects.</param>
    /// <returns>The element-rule composite of the validated components.</returns>
    /// <exception cref="ArgumentException">The components are invalid.</exception>
    private static Matrix4x4 LinearRest(in SceneLinearTrs transform)
    {
        SceneLinearTrs.Validate(transform, nameof(transform));
        return transform.ToMatrix();
    }
}
