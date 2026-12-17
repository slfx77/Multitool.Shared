using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Authored coordinates selected independently for each implemented native material map.</summary>
/// <param name="BaseColor">Coordinates selected by the base-color binding.</param>
/// <param name="Normal">Coordinates selected by the normal binding, without changing its authored tangent basis.</param>
/// <param name="Occlusion">Coordinates selected by the ambient-occlusion binding.</param>
/// <param name="MetallicRoughness">Coordinates selected by the packed metallic-roughness binding.</param>
/// <param name="Specular">Coordinates selected by the specular-strength binding.</param>
/// <param name="Emissive">Coordinates selected by the emissive binding.</param>
/// <param name="SpecularColor">Coordinates selected by the specular-color binding, independent of strength.</param>
/// <param name="Transmission">Coordinates selected by the transmission binding, independent of its factor.</param>
/// <param name="Clearcoat">Coordinates selected by the linear clearcoat-strength binding.</param>
/// <param name="ClearcoatRoughness">Coordinates selected by the linear clearcoat-roughness binding.</param>
/// <param name="ClearcoatNormal">Coordinates selected by the independent clearcoat-normal binding.</param>
internal readonly record struct SceneGpuTextureCoordinates(
    Vector2 BaseColor,
    Vector2 Normal,
    Vector2 Occlusion,
    Vector2 MetallicRoughness,
    Vector2 Specular,
    Vector2 Emissive,
    Vector2 SpecularColor,
    Vector2 Transmission,
    Vector2 Clearcoat,
    Vector2 ClearcoatRoughness,
    Vector2 ClearcoatNormal);
