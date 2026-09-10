namespace Slfx77.Multitool.Core.Models;

/// <summary>Exact source identity of one primitive drawn through a node in the selected scene.</summary>
/// <param name="NodeIndex">The original document node index, independent of its name.</param>
/// <param name="MeshIndex">The reusable source mesh index.</param>
/// <param name="PrimitiveIndex">The primitive index within that mesh.</param>
/// <param name="SkinIndex">This instance's skin index, or null for rigid geometry.</param>
public readonly record struct ScenePoseInstance(int NodeIndex, int MeshIndex, int PrimitiveIndex, int? SkinIndex);
