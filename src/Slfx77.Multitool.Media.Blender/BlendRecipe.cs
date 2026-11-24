// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>The typed root, image, material and bounded bind decisions made for one document.</summary>
/// <remarks>
///     The recipe owns projection matrices and references source payloads by index;
///     it holds no decoded pixels, process or parser handles.
/// </remarks>
internal sealed class BlendRecipe
{
    /// <summary>Snapshots the recipe lists.</summary>
    /// <param name="rootMatrix">The float32 root matrix: scale then the source-up-to-+Z rotation, row-vector convention.</param>
    /// <param name="rootScale">The exact root scale, meters per unit times the output scale.</param>
    /// <param name="rootRotationAxis">The unit rotation axis, or zero for identity.</param>
    /// <param name="rootRotationRadians">The rotation angle about the axis.</param>
    /// <param name="imagePacking">One packing decision per document image.</param>
    /// <param name="materials">One compiled blend recipe per document material, or null for an opaque or undeclared blend.</param>
    /// <param name="bindProjections">
    ///     Optional static bind projections in skin order; null entries retain the existing bind
    ///     handling.
    /// </param>
    /// <param name="grannySrtPreparation">The bounded completed conversions shared with requests from this plan.</param>
    /// <param name="nativeHierarchyLayout">Optional exact-source native layout, paired with completed hierarchy evidence.</param>
    /// <param name="staticArmatureBounds">Optional complete native static receipts in original skin order.</param>
    /// <param name="nativeHierarchyResult">Optional completed transform evidence tied to the same preparation owner.</param>
    /// <param name="nativeGeometryResult">Optional completed geometry retaining that exact hierarchy and measured skin lanes.</param>
    /// <param name="directRigs">Editable pose actions associated with their own measured rest bones.</param>
    /// <param name="directPreparation">Optional direct construction of a writer plan, whose rows await the saved-file sample.</param>
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    public BlendRecipe(Matrix4x4 rootMatrix, double rootScale, Vector3 rootRotationAxis, double rootRotationRadians,
        IEnumerable<BlenderPackageImagePacking> imagePacking, IEnumerable<BlendMaterialRecipe?> materials,
        IEnumerable<BlendBindProjection?>? bindProjections = null,
        BlendGrannySrtPreparation? grannySrtPreparation = null,
        BlendNativeHierarchyLayout? nativeHierarchyLayout = null,
        IReadOnlyList<BlendArmatureStaticBounds>? staticArmatureBounds = null,
        BlendNativeHierarchyResult? nativeHierarchyResult = null,
        BlendNativeSceneGeometryResult? nativeGeometryResult = null, BlendDirectRigSet? directRigs = null,
        BlendDirectRigPreparation? directPreparation = null)
    {
        ArgumentNullException.ThrowIfNull(imagePacking);
        ArgumentNullException.ThrowIfNull(materials);
        RootMatrix = rootMatrix;
        RootScale = rootScale;
        RootRotationAxis = rootRotationAxis;
        RootRotationRadians = rootRotationRadians;
        ImagePacking = Array.AsReadOnly(imagePacking.ToArray());
        Materials = Array.AsReadOnly(materials.ToArray());
        BindProjections = Array.AsReadOnly(bindProjections?.ToArray() ??
                                           new BlendBindProjection?[nativeHierarchyResult?.Source.Skins.Count ?? 0]);
        GrannySrtPreparation = grannySrtPreparation ?? new BlendGrannySrtPreparation();
        NativeHierarchyLayout = nativeHierarchyLayout;
        NativeHierarchyResult = nativeHierarchyResult;
        StaticArmatureBounds = ValidateNativeOwners(nativeHierarchyLayout, nativeHierarchyResult, staticArmatureBounds);
        nativeGeometryResult?.RequireSource(nativeHierarchyResult?.Source ?? nativeGeometryResult.Hierarchy.Source,
            nativeHierarchyResult, GrannySrtPreparation);
        NativeGeometryResult = nativeGeometryResult;
        if (directRigs is not null && (nativeHierarchyLayout is not null || staticArmatureBounds is not null ||
            nativeGeometryResult is not null || BindProjections.Any(static value => value is not null)))
        {
            throw new ArgumentException("Direct pose actions and matrix-writer binding evidence describe different armatures.", nameof(directRigs));
        }
        DirectRigs = directRigs;
        if (directPreparation is not null)
        {
            ArgumentNullException.ThrowIfNull(directRigs);
            directPreparation.RequireSource(directRigs.Source, directRigs.OptionScale, directRigs, CancellationToken.None);
        }
        DirectPreparation = directPreparation;
    }

    /// <summary>The source-knot actions and measured native bone rests for a direct editable armature.</summary>
    internal BlendDirectRigSet? DirectRigs { get; }

    /// <summary>The writer plan's direct construction for the exact editable candidate; it carries no proof.</summary>
    internal BlendDirectRigPreparation? DirectPreparation { get; }

    /// <summary>Bounded successful SRT preparation reused by admission, fidelity and package construction.</summary>
    internal BlendGrannySrtPreparation GrannySrtPreparation { get; }

    /// <summary>The exact native layout whose complete transform evidence is retained by this recipe.</summary>
    internal BlendNativeHierarchyLayout? NativeHierarchyLayout { get; }

    /// <summary>Complete original-order native static receipts, independently rechecked by the importer.</summary>
    internal IReadOnlyList<BlendArmatureStaticBounds>? StaticArmatureBounds { get; }

    /// <summary>Completed transform evidence; full geometry admission remains a separate writer obligation.</summary>
    internal BlendNativeHierarchyResult? NativeHierarchyResult { get; }

    /// <summary>Complete conditional geometry evidence and the exact lane buffers the package must consume.</summary>
    internal BlendNativeSceneGeometryResult? NativeGeometryResult { get; }

    /// <summary>The root matrix the script applies once on the root empty.</summary>
    public Matrix4x4 RootMatrix { get; }

    /// <summary>The exact double root scale before float32 rounding.</summary>
    public double RootScale { get; }

    /// <summary>The unit axis of the source-up-to-+Z rotation, or zero when no rotation is applied.</summary>
    public Vector3 RootRotationAxis { get; }

    /// <summary>The rotation angle in radians, zero for identity.</summary>
    public double RootRotationRadians { get; }

    /// <summary>The per-image packing decision, parallel to the document images.</summary>
    public IReadOnlyList<BlenderPackageImagePacking> ImagePacking { get; }

    /// <summary>The per-material compiled blend graph, parallel to the document materials; null when not blended.</summary>
    public IReadOnlyList<BlendMaterialRecipe?> Materials { get; }

    /// <summary>The owned static bind projections, parallel to document skins when supplied by admission.</summary>
    public IReadOnlyList<BlendBindProjection?> BindProjections { get; }

    /// <summary>Requires the exact source and requested option scale before a plan consumes native recipe owners.</summary>
    /// <param name="document">The immutable document supplied by the writer plan.</param>
    /// <param name="optionScale">The plan's requested scale before source-unit conversion.</param>
    /// <param name="token">Cancels before validating the exact immutable associations.</param>
    /// <exception cref="ArgumentException">The plan has a foreign source or output scale.</exception>
    /// <exception cref="InvalidOperationException">Native candidates changed after completed hierarchy evidence.</exception>
    internal void RequireNativeSource(ModelDocument document, double optionScale, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        DirectRigs?.RequireSource(document, optionScale, token);
        DirectPreparation?.RequireSource(document, optionScale, DirectRigs, token);
        if (NativeHierarchyResult is not { } result)
        {
            return;
        }

        NativeHierarchyLayout!.RequireSource(document);
        if (!ReferenceEquals(result.Source, document) ||
            BitConverter.DoubleToInt64Bits(result.OptionScale) != BitConverter.DoubleToInt64Bits(optionScale))
        {
            throw new ArgumentException("Native recipe owners must retain the plan's exact source and output scale.",
                nameof(document));
        }

        result.RequireCurrentPreparation(GrannySrtPreparation);
        result.RequireRoot(StaticArmatureBounds);
        NativeGeometryResult?.RequireSource(document, result, GrannySrtPreparation);
    }

    /// <summary>Snapshots complete static owners only after every native association and retained recipe budget agrees.</summary>
    private ReadOnlyCollection<BlendArmatureStaticBounds>? ValidateNativeOwners(BlendNativeHierarchyLayout? layout,
        BlendNativeHierarchyResult? result, IReadOnlyList<BlendArmatureStaticBounds>? bounds)
    {
        if (layout is null && result is null && bounds is null)
        {
            return null;
        }

        if (result is null || !ReferenceEquals(result.Layout, layout))
        {
            throw new ArgumentException("A native writer recipe requires its exact completed hierarchy and layout.",
                nameof(result));
        }

        result.Layout.RequireSource(result.Source);
        result.RequireCurrentPreparation(GrannySrtPreparation);
        result.RequireRoot(bounds);
        var rootScale = (result.Source.Units?.MetersPerUnit ?? 1) * result.OptionScale;
        if (BitConverter.DoubleToInt64Bits(rootScale) != BitConverter.DoubleToInt64Bits(RootScale) ||
            BindProjections.Any(static projection => projection is not null))
        {
            throw new ArgumentException(
                "Native recipe scale and unprojected bindings must match completed hierarchy evidence.",
                nameof(result));
        }

        if (result.Source.Skins.Count == 0)
        {
            if (bounds is not null)
            {
                throw new ArgumentException("An unskinned native recipe has no static armature receipts.",
                    nameof(bounds));
            }

            return null;
        }

        if (bounds is null || bounds.Count != result.Source.Skins.Count)
        {
            throw new ArgumentException("A native writer recipe requires static receipts for every original skin.",
                nameof(bounds));
        }

        if (bounds.Count > 65_536)
        {
            throw SceneBoundResourceFailure.Create("Native writer recipes exceed the bounded original skin domain.");
        }

        var retained = 4096L + bounds.Count * (long)IntPtr.Size;
        var copy = new BlendArmatureStaticBounds[bounds.Count];
        for (var skin = 0; skin < copy.Length; skin++)
        {
            var receipt = bounds[skin] ??
                          throw new ArgumentException("A native static receipt is missing.", nameof(bounds));
            receipt.RequireSource(result.Source, skin, result.OptionScale);
            retained += receipt.RetainedBytes;
            if (retained > 256L * 1024 * 1024)
            {
                throw SceneBoundResourceFailure.Create("Native writer recipes exceed the 256 MiB retained allowance.");
            }

            copy[skin] = receipt;
        }

        return Array.AsReadOnly(copy);
    }
}
