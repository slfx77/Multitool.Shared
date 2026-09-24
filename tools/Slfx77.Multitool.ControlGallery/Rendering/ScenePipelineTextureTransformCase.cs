using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Retains one transformed scene, independently baked coordinate control and unchanged-coordinate negative.</summary>
/// <param name="Id">Invariant identifier for the three native captures.</param>
/// <param name="Transformed">Authored coordinates and independent per-map transform occurrences.</param>
/// <param name="Baked">The same geometry and material with independently calculated final coordinates.</param>
/// <param name="Untransformed">The same selected coordinate sets without scale, rotation or offset.</param>
/// <param name="Parameters">Shared camera and light conditions for all three submissions.</param>
/// <param name="Repeat">Whether to resubmit the original renderer after the two controls replace the surface contents.</param>
internal sealed record ScenePipelineTextureTransformCase(string Id, ModelDocument Transformed, ModelDocument Baked,
    ModelDocument Untransformed, SceneRenderParameters Parameters, bool Repeat = false);
