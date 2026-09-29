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
    /// <summary>Whether minification explicitly requires mip levels; Automatic retains its existing level-zero policy.</summary>
    public bool UsesMipmaps => MinFilter is SceneTextureFilter.NearestMipmapNearest or
        SceneTextureFilter.LinearMipmapNearest or SceneTextureFilter.NearestMipmapLinear or
        SceneTextureFilter.LinearMipmapLinear;
}
