using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>One derivative-normal fixture and an optional independently authored constant-basis control.</summary>
/// <param name="Id">Stable capture prefix.</param>
/// <param name="Document">Source with no authored tangents.</param>
/// <param name="Reference">Equivalent authored-basis source, or null for the anisotropic cotangent case.</param>
/// <param name="Light">Unit surface-to-light direction.</param>
/// <param name="ExpectedGray">Independent sRGB bytes at the rest sample or the absolute 0-to-1-to-0 clip samples.</param>
/// <param name="ReferenceExpectedGray">Independent control expectations when its authored back-face convention differs.</param>
internal sealed record ScenePipelineDerivativeCase(string Id, SceneDocument Document,
    SceneDocument? Reference, Vector3 Light, IReadOnlyList<int> ExpectedGray,
    IReadOnlyList<int>? ReferenceExpectedGray = null);
