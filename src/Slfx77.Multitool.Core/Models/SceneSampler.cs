namespace Slfx77.Multitool.Core.Models;

/// <summary>Explicit texture sampling for a material binding; images carry no implicit sampler.</summary>
/// <param name="WrapU">Horizontal wrapping.</param>
/// <param name="WrapV">Vertical wrapping.</param>
/// <param name="MinFilter">Minification filtering, including explicit mip-level selection where authored.</param>
/// <param name="MagFilter">Magnification filtering; only Automatic, Nearest and Linear are valid.</param>
public readonly record struct SceneSampler(
    SceneTextureWrap WrapU,
    SceneTextureWrap WrapV,
    SceneTextureFilter MinFilter = SceneTextureFilter.Automatic,
    SceneTextureFilter MagFilter = SceneTextureFilter.Automatic)
{
    /// <summary>Gets the authored anisotropic trilinear request, or null for the independent ordinary filters.</summary>
    /// <remarks>MinFilter must be Automatic or LinearMipmapLinear; an explicit conflicting source filter is invalid.</remarks>
    public SceneTextureAnisotropy? Anisotropy { get; init; }

    /// <summary>Whether declared anisotropy or minification requires mips; ordinary Automatic remains level zero.</summary>
    public bool UsesMipmaps => Anisotropy is not null || MinFilter is SceneTextureFilter.NearestMipmapNearest or
        SceneTextureFilter.LinearMipmapNearest or SceneTextureFilter.NearestMipmapLinear or
        SceneTextureFilter.LinearMipmapLinear;
}
