// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>The versioned <c>manifest.json</c>: the document graph, streams, images and explicit writer projections.</summary>
/// <param name="PackageVersion">
///     The required schema and construction revision; versions five through fifteen name their
///     evaluation layout separately.
/// </param>
/// <param name="Name">The document label.</param>
/// <param name="SourceFormat">The adapter's source-family identifier, stored as <c>mt_source_format</c>.</param>
/// <param name="SourceIdentity">The adapter's exact source identity, or null; never an inferred file name.</param>
/// <param name="Units">The units declaration for <c>mt_units</c>.</param>
/// <param name="Basis">The basis declaration for <c>mt_basis</c>.</param>
/// <param name="Root">The one root transform the script applies on <c>mt_root</c>.</param>
/// <param name="LayerSelection">The conversion's layer policy.</param>
/// <param name="DefaultScene">The initially selected scene index.</param>
/// <param name="Scenes">Ordered scene definitions with their root nodes.</param>
/// <param name="Nodes">Nodes in exact index order with derived parents.</param>
/// <param name="Meshes">Reusable meshes in exact index order.</param>
/// <param name="Materials">Materials in exact index order.</param>
/// <param name="Images">Images in exact index order; stored bytes are shared by SHA-256.</param>
/// <param name="Samplers">Sampling policies in exact index order.</param>
/// <param name="Skins">Joint palettes in exact index order.</param>
/// <param name="LayerSets">Source node groups in original order.</param>
/// <param name="NativeStates">Native-state rows in source order, payloads verbatim.</param>
/// <param name="AnimationCount">The original number of document animations, including explicitly dropped clips.</param>
/// <param name="Fidelity">The feature report rows in writer order.</param>
/// <param name="Extras">The document's object-shaped extras JSON verbatim, or null.</param>
/// <param name="Animations">Complete admitted native numeric clips; null for historical static packages.</param>
/// <remarks>
///     The manifest carries no timestamps, machine identifiers or absolute paths. Every matrix is sixteen row-major
///     values of a row-vector matrix (v' = v × M; translation in elements 12–14); a column-vector consumer transposes it.
///     Every enum-valued field is the shared contract's member name.
/// </remarks>
public sealed record BlenderPackageManifest(
    int PackageVersion,
    string? Name,
    string? SourceFormat,
    string? SourceIdentity,
    BlenderPackageUnitsManifest Units,
    BlenderPackageBasisManifest Basis,
    BlenderPackageRootManifest Root,
    BlenderPackageLayerSelectionManifest LayerSelection,
    int DefaultScene,
    IReadOnlyList<BlenderPackageSceneManifest> Scenes,
    IReadOnlyList<BlenderPackageNodeManifest> Nodes,
    IReadOnlyList<BlenderPackageMeshManifest> Meshes,
    IReadOnlyList<BlenderPackageMaterialManifest> Materials,
    IReadOnlyList<BlenderPackageImageManifest> Images,
    IReadOnlyList<BlenderPackageSamplerManifest> Samplers,
    IReadOnlyList<BlenderPackageSkinManifest> Skins,
    IReadOnlyList<BlenderPackageLayerSetManifest> LayerSets,
    IReadOnlyList<BlenderPackageNativeStateManifest> NativeStates,
    int AnimationCount,
    IReadOnlyList<BlenderPackageFidelityManifest> Fidelity,
    [property: JsonConverter(typeof(BlenderPackageRawJsonConverter))]
    string? Extras,
    IReadOnlyList<BlenderPackageAnimationManifest>? Animations = null)
{
    /// <summary>The exact semantic marker for the separate native pose-bone action protocol; absent from older packages.</summary>
    public string? PackageType { get; init; }

    /// <summary>Prepared direct armatures in original skin order; absent from historical constraint-based packages.</summary>
    public IReadOnlyList<BlenderPackageDirectRigManifest>? DirectRigs { get; init; }

    /// <summary>Optional inspectable source helper forest; these objects do not drive direct skin deformation.</summary>
    public BlenderPackageDirectHierarchyManifest? DirectHierarchy { get; init; }

    /// <summary>Requires prepared native pose channels and actual edit-bone rest correspondence.</summary>
    public const int DirectRigPackageVersion = 20;

    /// <summary>Distinct semantic type accepted only with version twenty and evaluation version four.</summary>
    public const string DirectRigPackageType = "multitool.blender-direct-rig/1";

    /// <summary>The baseline package revision used when no evaluated bind projection is required.</summary>
    public const int CurrentPackageVersion = 2;

    /// <summary>Requires explicit bind projection and measured-output verification; older version-two importers reject it.</summary>
    public const int BindProjectionPackageVersion = 3;

    /// <summary>Requires source-indexed native numeric animation support; older static importers reject it.</summary>
    public const int AnimationPackageVersion = 4;

    /// <summary>Requires retained extended facing/culling declarations and their explicit fidelity admission.</summary>
    public const int FacingDeclarationPackageVersion = 5;

    /// <summary>Requires stock-constraint lowering of supported typed facing; earlier declaration-only importers reject it.</summary>
    public const int TypedFacingPackageVersion = 6;

    /// <summary>Requires per-instance reflection-culling lowering rather than declaration-only reflection metadata.</summary>
    public const int ReflectedFacesPackageVersion = 7;

    /// <summary>
    ///     Requires palette native-state target metadata on the scene while retaining existing evaluation and facing
    ///     construction.
    /// </summary>
    public const int PaletteNativeStatePackageVersion = 8;

    /// <summary>Requires authored hidden rest visibility, inherited by geometry without hiding transform controllers.</summary>
    public const int NodeVisibilityPackageVersion = 9;

    /// <summary>Requires authored camera declarations, node attachments and qualified native lens construction.</summary>
    public const int CameraPackageVersion = 10;

    /// <summary>
    ///     Requires source transmission factors and linear-red source layers, including exact animated sampling
    ///     occurrences.
    /// </summary>
    public const int SourceTransmissionPackageVersion = 11;

    /// <summary>Requires every original clip's metadata and explicit correspondence to any executable animation.</summary>
    public const int AnimationSourceMetadataPackageVersion = 12;

    /// <summary>Requires explicitly indexed direct matrix node layouts and complete hierarchy evidence.</summary>
    public const int NativeHierarchyLayoutPackageVersion = 13;

    /// <summary>
    ///     Requires evaluation version four, explicit native node layouts and complete actual stored rest/helper bounds
    ///     for every skin.
    /// </summary>
    /// <remarks>
    ///     At least one skin is required. All original animation metadata follows version thirteen, including
    ///     its zero-animation form. Earlier importers must reject this revision rather than ignore the static guards.
    /// </remarks>
    public const int StaticArmatureBoundsPackageVersion = 14;

    /// <summary>Requires original normal-influence streams and saved native transport after measured armature construction.</summary>
    /// <remarks>
    ///     Inherits version fourteen's complete static guards and native layout. Older importers reject it;
    ///     position vertex groups remain independent of the ordered original normal slots.
    /// </remarks>
    public const int NormalTransportPackageVersion = 15;

    /// <summary>Requires exact revalidation of the measured static output root consumed by native hierarchy bounds.</summary>
    public const int MeasuredRootPackageVersion = 16;

    /// <summary>Requires exact evaluated true-rest pose channels before animation actions are installed.</summary>
    public const int MeasuredRestChannelsPackageVersion = 17;

    /// <summary>Requires independent clearcoat material construction without changing prior hierarchy protocols.</summary>
    public const int ClearcoatPackageVersion = 18;

    /// <summary>Version of Core's exact original ModelDocument snapshot, independent of native package evaluation.</summary>
    public int? SourceSnapshotSchemaVersion { get; init; }

    /// <summary>Present only in a paired worker job whose scene definitions and identity come from the source snapshot.</summary>
    public bool? ReadDocumentSceneHeader { get; init; }

    /// <summary>When true, the worker uses the original primitive's vertices, triangle indices, polygon and point topology.</summary>
    public bool? ReadDocumentGeometry { get; init; }

    /// <summary>The package member containing the original immutable writer-input values and retained source bytes.</summary>
    public string? SourceSnapshotPath { get; init; }

    /// <summary>
    ///     For version eighteen, the original construction protocol from two through seventeen. Its complete admission
    ///     and evaluation requirements remain mandatory; absent for earlier packages.
    /// </summary>
    public int? ConstructionVersion { get; init; }

    /// <summary>All original clips in source order, including metadata-only clips without executable numeric actions.</summary>
    public IReadOnlyList<BlenderPackageAnimationSourceManifest>? AnimationSources { get; init; }

    /// <summary>Optional source reflection-culling declaration; actual lowering is classified separately by fidelity rows.</summary>
    public BlenderPackageReflectedFacesManifest? ReflectedFaces { get; init; }

    /// <summary>Ordered authored camera declarations; absent in historical packages without cameras.</summary>
    public IReadOnlyList<BlenderPackageCameraManifest>? Cameras { get; init; }

    /// <summary>
    ///     Required in versions five through fifteen: the static (2), projected-bind (3) or numeric-animation (4)
    ///     evaluation layout. Versions thirteen through fifteen require layout four even without numeric clips.
    /// </summary>
    public int? EvaluationVersion { get; init; }
}
