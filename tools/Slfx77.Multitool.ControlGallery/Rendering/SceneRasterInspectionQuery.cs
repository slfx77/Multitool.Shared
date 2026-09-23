using System.Numerics;
using Slfx77.Multitool.Core.Inspection;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Expected per-node native identities at one normalized location in the fixed physical viewport.</summary>
/// <param name="Id">Stable query suffix.</param>
/// <param name="Position">Normalized requested point; the renderer samples its containing pixel center.</param>
/// <param name="Instances">Original instance plus one, with zero denoting a miss, for every candidate.</param>
/// <param name="Triangles">Original triangle plus one, with zero denoting a miss.</param>
/// <param name="WorldZ">Independent source-plane depth for each hit; ignored for misses.</param>
/// <param name="Faces">Requested posed-world orientation, independently of material culling.</param>
internal sealed record SceneRasterInspectionQuery(string Id, Vector2 Position, uint[] Instances,
    uint[] Triangles, float[] WorldZ, InspectionTriangleFaces Faces = InspectionTriangleFaces.Both);
