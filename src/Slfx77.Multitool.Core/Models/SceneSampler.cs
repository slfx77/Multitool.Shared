namespace Slfx77.Multitool.Core.Models;

/// <summary>Explicit texture sampling for a material binding; images carry no implicit sampler.</summary>
/// <param name="WrapU">Horizontal wrapping.</param>
/// <param name="WrapV">Vertical wrapping.</param>
/// <param name="MinFilter">Minification filtering without an authored mip chain.</param>
/// <param name="MagFilter">Magnification filtering.</param>
public readonly record struct SceneSampler(SceneTextureWrap WrapU, SceneTextureWrap WrapV,
    SceneTextureFilter MinFilter = SceneTextureFilter.Automatic,
    SceneTextureFilter MagFilter = SceneTextureFilter.Automatic);
