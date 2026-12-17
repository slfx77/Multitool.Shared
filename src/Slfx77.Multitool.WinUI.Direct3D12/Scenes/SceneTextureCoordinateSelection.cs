using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Resolves a draw's immutable UV domains once, without limiting source set indices to GPU slots.</summary>
/// <remarks>
///     Each map applies its own optional affine transform after selecting its original UV domain.
///     Original coordinate arrays remain untouched; no wrapping or clamping precedes texture sampling.
/// </remarks>
internal readonly struct SceneTextureCoordinateSelection
{
    private readonly SceneTextureCoordinateChannel _baseColor;
    private readonly SceneTextureCoordinateChannel _normal;
    private readonly SceneTextureCoordinateChannel _occlusion;
    private readonly SceneTextureCoordinateChannel _metallicRoughness;
    private readonly SceneTextureCoordinateChannel _specular;
    private readonly SceneTextureCoordinateChannel _emissive;
    private readonly SceneTextureCoordinateChannel _specularColor;
    private readonly SceneTextureCoordinateChannel _transmission;
    private readonly SceneTextureCoordinateChannel _clearcoat;
    private readonly SceneTextureCoordinateChannel _clearcoatRoughness;
    private readonly SceneTextureCoordinateChannel _clearcoatNormal;

    /// <summary>Borrows the eleven map domains from one validated primitive and its exact material.</summary>
    /// <param name="primitive">The source geometry whose extra UV sets match its complete vertex domain.</param>
    /// <param name="material">The bound material, or null for the native default surface.</param>
    /// <param name="sampledPose">Optional coherent pose supplying transforms for exact original layer occurrences.</param>
    /// <param name="materialIndex">Original material identity in the supplied pose document.</param>
    /// <exception cref="InvalidDataException">A binding names an absent or negative coordinate set.</exception>
    internal SceneTextureCoordinateSelection(ScenePrimitive primitive, SceneMaterial? material,
        ScenePoseWorkspace? sampledPose = null, int materialIndex = -1)
    {
        if (sampledPose is not null && material is not null &&
            ((uint)materialIndex >= (uint)sampledPose.Document.Materials.Count ||
             !ReferenceEquals(material, sampledPose.Document.Materials[materialIndex])))
        {
            throw new InvalidOperationException("Native texture sampling requires the exact pose material identity.");
        }

        _baseColor = Channel(primitive, material, material?.Texture, SceneTextureLayerRole.BaseColor, sampledPose,
            materialIndex);
        _normal = Channel(primitive, material, material?.NormalTexture, SceneTextureLayerRole.Normal, sampledPose,
            materialIndex);
        _occlusion = Channel(primitive, material, material?.OcclusionTexture, SceneTextureLayerRole.Occlusion,
            sampledPose, materialIndex);
        _metallicRoughness = Channel(primitive, material, material?.MetallicRoughnessTexture,
            SceneTextureLayerRole.MetallicRoughness, sampledPose, materialIndex);
        _specular = Channel(primitive, material, material?.SpecularTexture, SceneTextureLayerRole.Specular, sampledPose,
            materialIndex);
        _emissive = Channel(primitive, material, material?.EmissiveTexture, SceneTextureLayerRole.Glow, sampledPose,
            materialIndex);
        _specularColor = Channel(primitive, material, material?.SpecularColorTexture,
            SceneTextureLayerRole.SpecularColor, sampledPose, materialIndex);
        _transmission = Channel(primitive, material, material?.TransmissionTexture, SceneTextureLayerRole.Transmission,
            sampledPose, materialIndex);
        _clearcoat = Channel(primitive, material, material?.ClearcoatTexture, SceneTextureLayerRole.Clearcoat,
            sampledPose, materialIndex);
        _clearcoatRoughness = Channel(primitive, material, material?.ClearcoatRoughnessTexture,
            SceneTextureLayerRole.ClearcoatRoughness, sampledPose, materialIndex);
        _clearcoatNormal = Channel(primitive, material, material?.ClearcoatNormalTexture,
            SceneTextureLayerRole.ClearcoatNormal, sampledPose, materialIndex);
    }

    /// <summary>Resolves one original layer ordinal before borrowing its sampled transform once for the draw.</summary>
    /// <param name="primitive">The original geometry and parallel UV domains.</param>
    /// <param name="material">The selected source-retaining material, or the native default.</param>
    /// <param name="binding">This shader map's exact rest binding.</param>
    /// <param name="role">The source role identifying the map independently of image equality.</param>
    /// <param name="sampledPose">The coherent pose whose material identity was already checked.</param>
    /// <param name="materialIndex">The original selected material ordinal.</param>
    /// <returns>One constant-size channel with immutable source coordinates and current transform coefficients.</returns>
    private static SceneTextureCoordinateChannel Channel(ScenePrimitive primitive, SceneMaterial? material,
        SceneTextureBinding? binding, SceneTextureLayerRole role, ScenePoseWorkspace? sampledPose, int materialIndex)
    {
        var layer = material is not null && sampledPose is not null
            ? SceneAnimatedMaterialSource.ResolveLayer(material, binding, role)
            : -1;
        return new SceneTextureCoordinateChannel(primitive, binding,
            layer >= 0 ? sampledPose!.GetTextureLayerTransform(materialIndex, layer) : null);
    }

    /// <summary>Reads the eleven independently selected coordinates for the original vertex identity.</summary>
    /// <param name="vertexIndex">The original vertex index in each validated parallel domain.</param>
    /// <param name="primary">That vertex's unchanged primary coordinates.</param>
    /// <returns>One fixed-size value retaining authored coordinates, including values outside [0,1].</returns>
    internal SceneGpuTextureCoordinates Read(int vertexIndex, Vector2 primary)
    {
        return new SceneGpuTextureCoordinates(
            _baseColor.Read(vertexIndex, primary), _normal.Read(vertexIndex, primary),
            _occlusion.Read(vertexIndex, primary), _metallicRoughness.Read(vertexIndex, primary),
            _specular.Read(vertexIndex, primary), _emissive.Read(vertexIndex, primary),
            _specularColor.Read(vertexIndex, primary), _transmission.Read(vertexIndex, primary),
            _clearcoat.Read(vertexIndex, primary), _clearcoatRoughness.Read(vertexIndex, primary),
            _clearcoatNormal.Read(vertexIndex, primary));
    }
}
