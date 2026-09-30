// SPDX-License-Identifier: 0BSD

using System.Numerics;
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
    /// <exception cref="ArgumentNullException">A list is null.</exception>
    public BlendRecipe(Matrix4x4 rootMatrix, double rootScale, Vector3 rootRotationAxis, double rootRotationRadians,
        IEnumerable<BlenderPackageImagePacking> imagePacking, IEnumerable<BlendMaterialRecipe?> materials,
        IEnumerable<BlendBindProjection?>? bindProjections = null, BlendGrannySrtPreparation? grannySrtPreparation = null)
    {
        ArgumentNullException.ThrowIfNull(imagePacking);
        ArgumentNullException.ThrowIfNull(materials);
        RootMatrix = rootMatrix;
        RootScale = rootScale;
        RootRotationAxis = rootRotationAxis;
        RootRotationRadians = rootRotationRadians;
        ImagePacking = Array.AsReadOnly(imagePacking.ToArray());
        Materials = Array.AsReadOnly(materials.ToArray());
        BindProjections = Array.AsReadOnly(bindProjections?.ToArray() ?? []);
        GrannySrtPreparation = grannySrtPreparation ?? new BlendGrannySrtPreparation();
    }

    /// <summary>Bounded successful SRT preparation reused by admission, fidelity and package construction.</summary>
    internal BlendGrannySrtPreparation GrannySrtPreparation { get; }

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
}
