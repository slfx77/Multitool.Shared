using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>One immutable synthetic scene with independently authored raster-hit expectations.</summary>
/// <param name="Id">Stable evidence identity.</param>
/// <param name="Document">Exact original nodes, triangles and alpha inputs.</param>
/// <param name="Queries">Physical-pixel queries and literal original identities.</param>
/// <param name="Wireframe">Whether native triangle edges replace filled surfaces.</param>
/// <param name="Cycle">Whether to exercise selection history, canceled work and repeated GPU submission.</param>
internal sealed record SceneRasterInspectionCase(string Id, ModelDocument Document,
    SceneRasterInspectionQuery[] Queries, bool Wireframe = false, bool Cycle = false);
