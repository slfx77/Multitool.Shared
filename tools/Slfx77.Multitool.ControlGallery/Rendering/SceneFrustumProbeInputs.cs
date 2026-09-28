using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Builds independent full and visible-only scenes with analytically separated frustum placements.</summary>
internal static class SceneFrustumProbeInputs
{
    /// <summary>Creates repeated geometry beyond all six clipping planes followed by two visible placements.</summary>
    /// <returns>Twenty-six original node occurrences, with the center triangle at original occurrence twenty-four.</returns>
    internal static ModelDocument Full()
    {
        var nodes = new List<SceneNode>();
        for (var group = 0; group < 4; group++)
        {
            var distance = 8 + group * 3;
            nodes.Add(Node("left-" + group, new Vector3(-distance, 0, 0)));
            nodes.Add(Node("right-" + group, new Vector3(distance, 0, 0)));
            nodes.Add(Node("above-" + group, new Vector3(0, distance, 0)));
            nodes.Add(Node("below-" + group, new Vector3(0, -distance, 0)));
            nodes.Add(Node("before-near-" + group, new Vector3(0, 0, 3 + group)));
            nodes.Add(Node("beyond-far-" + group, new Vector3(0, 0, -8 - group)));
        }
        nodes.Add(Node("visible-center", Vector3.Zero));
        nodes.Add(Node("visible-right-edge", new Vector3(1.8f, 0, -0.5f)));
        return Document("frustum-full", nodes);
    }

    /// <summary>Authors only the two visible placements without filtering or consulting the full scene.</summary>
    /// <returns>The literal reference image, including geometry intersecting the right clipping plane.</returns>
    internal static ModelDocument VisibleOnly() => Document("frustum-visible-only",
        [Node("visible-center", Vector3.Zero), Node("visible-right-edge", new Vector3(1.8f, 0, -0.5f))]);

    /// <summary>Creates one translated occurrence of the same original mesh.</summary>
    /// <param name="name">The original placement label.</param><param name="translation">The authored world translation.</param>
    /// <returns>An independent rigid mesh instance without camera-facing extensions.</returns>
    private static SceneNode Node(string name, Vector3 translation) =>
        new(name, Matrix4x4.CreateTranslation(translation), meshIndex: 0);

    /// <summary>Shares one unlit white triangle across all supplied original placement identities.</summary>
    /// <param name="identity">Independent document identity.</param><param name="nodes">Literal placement definitions.</param>
    /// <returns>A complete normalized scene with no texture or external input dependencies.</returns>
    private static ModelDocument Document(string identity, IReadOnlyList<SceneNode> nodes)
    {
        var primitive = new ScenePrimitive("triangle",
            new[] { new Vector3(-0.9f, -0.9f, 0), new Vector3(0.9f, -0.9f, 0), new Vector3(0, 0.9f, 0) }
                .Select(static position => new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero)),
            [0, 1, 2], 0);
        return new ModelDocument("native-frustum-probe", identity,
            [new SceneDefinition("placements", Enumerable.Range(0, nodes.Count))], nodes,
            [new SceneMesh("repeated-triangle", [primitive])], [new SceneMaterial("white", Vector4.One)],
            sourceIdentity: identity);
    }
}
