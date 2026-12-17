using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Explicit small texture inputs and independent output expectations for one native mip capture.</summary>
/// <param name="Id">The capture filename stem.</param><param name="Image">The one encoded source image.</param>
/// <param name="Material">Authored texture roles and factors.</param><param name="Samplers">Referenced source samplers.</param>
/// <param name="Parameters">Fixed orthographic lighting.</param><param name="Primitive">Frozen geometry with explicit UV derivatives.</param>
/// <param name="ExpectedRgb">Independent center and interior byte expectations.</param>
/// <param name="PixelBytes">Retained base pixels plus generated color/data chains, excluding fallback.</param>
/// <param name="Variants">Expected physical source-image variants, excluding fallback.</param>
/// <param name="Levels">Expected mip count per source-image variant.</param>
internal sealed record ScenePipelineMipCase(string Id, SceneImage Image, SceneMaterial Material,
    IReadOnlyList<SceneSampler> Samplers, SceneRenderParameters Parameters, ScenePrimitive Primitive,
    Vector3 ExpectedRgb, int PixelBytes = 340, int Variants = 1, int Levels = 4);
