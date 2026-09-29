// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Binds one document image and sampler to a UV set, exactly as the material declares it.</summary>
/// <param name="Image">The document image index.</param>
/// <param name="Sampler">The document sampler index.</param>
/// <param name="TextureCoordinateSet">The authored coordinate set: 0 is the vertex set, k the additional set k − 1.</param>
/// <param name="EffectiveTextureCoordinateSet">The set actually sampled after the transform's override, if any.</param>
/// <param name="Transform">The optional UV transform, or null for identity.</param>
public sealed record BlenderPackageTextureBindingManifest(
    int Image,
    int Sampler,
    int TextureCoordinateSet,
    int EffectiveTextureCoordinateSet,
    BlenderPackageTextureTransformManifest? Transform);
