using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>A bounded flat-normal source and analytic pixel observations independent of production evaluation.</summary>
/// <param name="Id">Stable source and evidence identifier.</param>
/// <param name="Document">Immutable indexed geometry, optional animation and optional normal map.</param>
/// <param name="Light">Unit surface-to-light direction.</param>
/// <param name="Pixels">Interior sample positions with one or three expected sRGB values each.</param>
internal sealed record ScenePipelineFlatNormalCase(string Id, ModelDocument Document, Vector3 Light,
    IReadOnlyList<ScenePipelineFlatNormalPixel> Pixels);
