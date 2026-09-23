using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Resolves a draw's immutable UV domains once, without limiting source set indices to GPU slots.</summary>
/// <remarks>Each map applies its own optional affine transform after selecting its original UV domain.
/// Original coordinate arrays remain untouched; no wrapping or clamping precedes texture sampling.</remarks>
internal readonly struct SceneTextureCoordinateSelection
{
    private readonly SceneTextureCoordinateChannel _baseColor;
    private readonly SceneTextureCoordinateChannel _normal;
    private readonly SceneTextureCoordinateChannel _occlusion;
    private readonly SceneTextureCoordinateChannel _metallicRoughness;
    private readonly SceneTextureCoordinateChannel _specular;
    private readonly SceneTextureCoordinateChannel _emissive;
    private readonly SceneTextureCoordinateChannel _specularColor;

    /// <summary>Borrows the seven map domains from one validated primitive and its exact material.</summary>
    /// <param name="primitive">The source geometry whose extra UV sets match its complete vertex domain.</param>
    /// <param name="material">The bound material, or null for the native default surface.</param>
    /// <exception cref="InvalidDataException">A binding names an absent or negative coordinate set.</exception>
    internal SceneTextureCoordinateSelection(ScenePrimitive primitive, SceneMaterial? material)
    {
        _baseColor = new(primitive, material?.Texture);
        _normal = new(primitive, material?.NormalTexture);
        _occlusion = new(primitive, material?.OcclusionTexture);
        _metallicRoughness = new(primitive, material?.MetallicRoughnessTexture);
        _specular = new(primitive, material?.SpecularTexture);
        _emissive = new(primitive, material?.EmissiveTexture);
        _specularColor = new(primitive, material?.SpecularColorTexture);
    }

    /// <summary>Reads the seven independently selected coordinates for the original vertex identity.</summary>
    /// <param name="vertexIndex">The original vertex index in each validated parallel domain.</param>
    /// <param name="primary">That vertex's unchanged primary coordinates.</param>
    /// <returns>One fixed-size value retaining authored coordinates, including values outside [0,1].</returns>
    internal SceneGpuTextureCoordinates Read(int vertexIndex, Vector2 primary) => new(
        _baseColor.Read(vertexIndex, primary), _normal.Read(vertexIndex, primary),
        _occlusion.Read(vertexIndex, primary), _metallicRoughness.Read(vertexIndex, primary),
        _specular.Read(vertexIndex, primary), _emissive.Read(vertexIndex, primary),
        _specularColor.Read(vertexIndex, primary));
}
