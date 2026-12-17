namespace Slfx77.Multitool.Core.Models;

/// <summary>Specifies whether shading directions are authored per vertex or derived from each posed triangle.</summary>
public enum SceneNormalMode
{
    /// <summary>Use the authored vertex normals and any authored tangent basis, including their morph deltas.</summary>
    Vertex = 0,

    /// <summary>Derive one geometric normal per posed triangle; ignore stored vertex normals, tangents and tangent deltas.</summary>
    /// <remarks>
    ///     The vertex and index domains remain unchanged. Renderers must derive the surface after deformation,
    ///     without averaging neighboring faces or transforming a rest-pose normal through an averaged skin matrix.
    /// </remarks>
    Flat = 1
}
