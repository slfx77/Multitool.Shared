using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Explicit source inputs and an independent analytic expectation for one specular-color capture.</summary>
/// <param name="Id">Stable capture identifier.</param><param name="Image">One encoded source image.</param>
/// <param name="Material">Explicit dielectric factors and independent map bindings.</param>
/// <param name="Samplers">Authored sampler policies, in source index order.</param>
/// <param name="Parameters">Constant orthographic light and view directions.</param>
/// <param name="Primitive">Original clip geometry with explicitly authored coordinates.</param>
/// <param name="ExpectedRgb">Independent output RGB bytes for all sampled interior pixels.</param>
/// <param name="PixelBytes">Exact decoded source payload, excluding the private fallback.</param>
internal sealed record ScenePipelineSpecularCase(string Id, SceneImage Image, SceneMaterial Material,
    IReadOnlyList<SceneSampler> Samplers, SceneRenderParameters Parameters, ScenePrimitive Primitive,
    Vector3 ExpectedRgb, int PixelBytes = 4);
