using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Resolves a draw's immutable UV domains once, without limiting source set indices to GPU slots.</summary>
/// <remarks>Null domains use the vertex's existing UV0. No coordinates are copied, clamped or synthesized.</remarks>
internal readonly struct SceneTextureCoordinateSelection
{
    private readonly IReadOnlyList<Vector2>? _baseColor;
    private readonly IReadOnlyList<Vector2>? _normal;
    private readonly IReadOnlyList<Vector2>? _occlusion;
    private readonly IReadOnlyList<Vector2>? _metallicRoughness;
    private readonly IReadOnlyList<Vector2>? _specular;
    private readonly IReadOnlyList<Vector2>? _emissive;
    private readonly IReadOnlyList<Vector2>? _specularColor;

    /// <summary>Borrows the seven map domains from one validated primitive and its exact material.</summary>
    /// <param name="primitive">The source geometry whose extra UV sets match its complete vertex domain.</param>
    /// <param name="material">The bound material, or null for the native default surface.</param>
    /// <exception cref="InvalidDataException">A binding names an absent or negative coordinate set.</exception>
    internal SceneTextureCoordinateSelection(ScenePrimitive primitive, SceneMaterial? material)
    {
        _baseColor = Resolve(primitive, material?.Texture);
        _normal = Resolve(primitive, material?.NormalTexture);
        _occlusion = Resolve(primitive, material?.OcclusionTexture);
        _metallicRoughness = Resolve(primitive, material?.MetallicRoughnessTexture);
        _specular = Resolve(primitive, material?.SpecularTexture);
        _emissive = Resolve(primitive, material?.EmissiveTexture);
        _specularColor = Resolve(primitive, material?.SpecularColorTexture);
    }

    /// <summary>Reads the seven independently selected coordinates for the original vertex identity.</summary>
    /// <param name="vertexIndex">The original vertex index in each validated parallel domain.</param>
    /// <param name="primary">That vertex's unchanged primary coordinates.</param>
    /// <returns>One fixed-size value retaining authored coordinates, including values outside [0,1].</returns>
    internal SceneGpuTextureCoordinates Read(int vertexIndex, Vector2 primary) => new(
        _baseColor?[vertexIndex] ?? primary, _normal?[vertexIndex] ?? primary,
        _occlusion?[vertexIndex] ?? primary, _metallicRoughness?[vertexIndex] ?? primary,
        _specular?[vertexIndex] ?? primary, _emissive?[vertexIndex] ?? primary,
        _specularColor?[vertexIndex] ?? primary);

    /// <summary>Finds an authored side channel while keeping the UV0 fast path free of per-vertex searches.</summary>
    /// <param name="primitive">The source primitive borrowing no mutable coordinate arrays.</param>
    /// <param name="binding">One optional map binding.</param>
    /// <returns>The selected additional domain, or null for UV0 or an absent map.</returns>
    /// <exception cref="InvalidDataException">The selected domain is absent or incomplete.</exception>
    private static IReadOnlyList<Vector2>? Resolve(ScenePrimitive primitive, SceneTextureBinding? binding)
    {
        var index = binding?.TextureCoordinateSet ?? 0;
        if (index == 0) return null;
        if (index < 0 || index > primitive.AdditionalTextureCoordinates.Count)
            throw new InvalidDataException("A native material binding selects an absent texture-coordinate set.");
        var values = primitive.AdditionalTextureCoordinates[index - 1].Values;
        if (values.Count != primitive.Vertices.Count)
            throw new InvalidDataException("Texture coordinates differ from the original vertex domain.");
        return values;
    }
}
