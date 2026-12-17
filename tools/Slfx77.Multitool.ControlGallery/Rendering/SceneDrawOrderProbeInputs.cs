using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Literal coplanar colors and original identities distinguish authored priority from source traversal.</summary>
internal static class SceneDrawOrderProbeInputs
{
    /// <summary>Creates opposite priorities for opaque and masked draws sharing one node or occupying two original nodes.</summary>
    /// <returns>Six fixed scenes with independently specified final red/green bytes and original instance-plus-one.</returns>
    /// <remarks>The production LessEqual depth test lets the later coplanar draw win. Original source order is always
    /// red then green; reversed priority must instead leave red visible. No material contains animation or textures.</remarks>
    internal static (string Id, ModelDocument Document, byte Red, byte Green, uint InstancePlusOne)[] Create() =>
    [
        Case("draw-order-opaque-reversed", false, false, 255, 0, 1),
        Case("draw-order-opaque-swapped", true, false, 0, 255, 2),
        Case("draw-order-mask-reversed", false, true, 255, 0, 1),
        Case("draw-order-mask-swapped", true, true, 0, 255, 2),
        Case("draw-order-cross-node-reversed", false, true, 255, 0, 1, crossNode: true),
        Case("draw-order-cross-node-swapped", true, true, 0, 255, 2, crossNode: true)
    ];

    /// <summary>Authors two independently colored primitives without deriving the supplied expected winner.</summary>
    /// <param name="id">Stable evidence filename stem.</param><param name="swapped">Whether red precedes green by priority.</param>
    /// <param name="mask">Whether the green material uses the masked world pass.</param>
    /// <param name="red">Literal expected red byte.</param><param name="green">Literal expected green byte.</param>
    /// <param name="instancePlusOne">Literal original primitive occurrence plus one.</param>
    /// <param name="crossNode">Whether the red and green primitives have independent original node identities.</param>
    /// <returns>The exact source and independent raster expectations.</returns>
    private static (string Id, ModelDocument Document, byte Red, byte Green, uint InstancePlusOne) Case(
        string id, bool swapped, bool mask, byte red, byte green, uint instancePlusOne, bool crossNode = false)
    {
        var redMaterial = new SceneMaterial("red", new Vector4(1, 0, 0, 1), unlit: true)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(swapped ? -7 : 7))
        };
        var greenMaterial = new SceneMaterial("green", new Vector4(0, 1, 0, 1),
            alphaMode: mask ? SceneAlphaMode.Mask : SceneAlphaMode.Opaque, unlit: true)
        {
            RenderState = new SceneRenderState(drawOrder: new SceneDrawOrder(swapped ? 7 : -7))
        };
        int[] roots = crossNode ? [0, 1] : [0];
        SceneNode[] nodes = crossNode
            ? [new SceneNode("red-node", Matrix4x4.Identity, meshIndex: 0),
                new SceneNode("green-node", Matrix4x4.Identity, meshIndex: 1)]
            : [new SceneNode("same-node", Matrix4x4.Identity, meshIndex: 0)];
        SceneMesh[] meshes = crossNode
            ? [new SceneMesh("red", [Triangle(0)]), new SceneMesh("green", [Triangle(1)])]
            : [new SceneMesh("coplanar", [Triangle(0), Triangle(1)])];
        return (id, new ModelDocument("native-draw-order-probe", id, [new SceneDefinition("scene", roots)],
            nodes, meshes, [redMaterial, greenMaterial]),
            red, green, instancePlusOne);
    }

    /// <summary>Creates one exact front-facing center-covering triangle at source Z zero.</summary>
    /// <param name="material">The unchanged original material index.</param><returns>One unmodified source triangle.</returns>
    private static ScenePrimitive Triangle(int material) => new("coplanar-triangle",
    [
        new(new Vector3(-.9f, -.9f, 0), Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(new Vector3(.9f, -.9f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitX),
        new(new Vector3(0, .9f, 0), Vector3.UnitZ, Vector4.One, Vector2.UnitY)
    ], [0, 1, 2], material);
}
