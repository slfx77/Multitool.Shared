using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Small authored normal-map scenes with analytic endpoint lighting and no generated pixel expectations.</summary>
internal static class ScenePipelineDeformedInputs
{
    private static readonly float[] Times = [0, 1];
    private static readonly float[] MorphWeights = [0, 1];
    private static readonly SceneVertex[] Vertices =
    [
        new(new Vector3(-0.75f, -0.75f, 0.5f), Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(new Vector3(0.75f, -0.75f, 0.5f), Vector3.UnitZ, Vector4.One, Vector2.Zero),
        new(new Vector3(0, 0.75f, 0.5f), Vector3.UnitZ, Vector4.One, Vector2.Zero)
    ];
    private static readonly SceneTangents Tangents = new(
        [new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1), new Vector4(1, 0, 0, 1)]);

    /// <summary>Creates one or five skin slots whose last joint rotates the authored basis around Z.</summary>
    /// <param name="image">Borrowed immutable gray128 encoded normal-map image.</param>
    /// <param name="jointCount">One for a 90-degree rigid skin or five for a dominant fifth-slot 180-degree rotation.</param>
    /// <returns>A clip whose +X-lit normal map changes from gray200 to black without losing center coverage.</returns>
    internal static ModelDocument Skinned(SceneImage image, int jointCount)
    {
        if (jointCount is not (1 or 5)) throw new ArgumentOutOfRangeException(nameof(jointCount));
        var nodes = new List<SceneNode> { new("root", Matrix4x4.Identity, children: Enumerable.Range(1, jointCount)) };
        for (var joint = 0; joint < jointCount; joint++)
            nodes.Add(new SceneNode("joint" + joint, new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)));
        nodes.Add(new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        var joints = new int[Vertices.Length * jointCount];
        var weights = new float[joints.Length];
        for (var vertex = 0; vertex < Vertices.Length; vertex++)
        for (var joint = 0; joint < jointCount; joint++)
        {
            joints[vertex * jointCount + joint] = joint;
            weights[vertex * jointCount + joint] = jointCount == 1 ? 1 : joint == 4 ? 0.6f : 0.1f;
        }
        var primitive = new ScenePrimitive("authored", Vertices, [0, 1, 2], 0,
            skinInfluences: new SceneSkinInfluences(jointCount, joints, weights), tangents: Tangents);
        // A normalized quarter-turn and an exact half-turn avoid an approximate sine(pi) endpoint.
        var end = jointCount == 1 ? Quaternion.Normalize(new Quaternion(0, 0, 1, 1)) : new Quaternion(0, 0, 1, 0);
        var animation = new SceneAnimation("turn", [], transformTracks:
            [new SceneTransformTrack(jointCount, SceneTransformProperty.Rotation, Times,
                [0, 0, 0, 1, end.X, end.Y, end.Z, end.W])], durationSeconds: 1);
        var skin = new SceneSkin("complete", Enumerable.Range(1, jointCount),
            Enumerable.Repeat(Matrix4x4.Identity, jointCount));
        return Document("skin" + jointCount, image, nodes, primitive, animation, [skin]);
    }

    /// <summary>Creates independent authored tangent or normal deltas without moving the visible triangle.</summary>
    /// <param name="image">Borrowed immutable gray128 encoded normal-map image.</param>
    /// <param name="normalDelta">True changes N from +Z to -Z; false changes T from +X to +Y.</param>
    /// <returns>A one-target absolute morph clip with unchanged positions and handedness.</returns>
    internal static ModelDocument Morphed(SceneImage image, bool normalDelta)
    {
        var delta = normalDelta ? new Vector3(0, 0, -2) : new Vector3(-1, 1, 0);
        var target = new SceneMorphTarget("basis", [Vector3.Zero, Vector3.Zero, Vector3.Zero],
            normalDeltas: normalDelta ? [delta, delta, delta] : null,
            tangentDeltas: normalDelta ? null : [delta, delta, delta]);
        var primitive = new ScenePrimitive("authored", Vertices, [0, 1, 2], 0,
            morphTargets: [target], tangents: Tangents);
        var animation = new SceneAnimation("basis", [new SceneMorphTrack(0, 1, Times, MorphWeights)], durationSeconds: 1);
        return Document(normalDelta ? "morph-normal" : "morph-tangent", image,
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], primitive, animation, []);
    }

    /// <summary>Builds a single lit material and retains a shared identity joint ancestor without changing skin transforms.</summary>
    /// <param name="name">The fixed fixture identity.</param>
    /// <param name="image">The existing encoded single-pixel normal map.</param>
    /// <param name="nodes">The exact mesh and optional joint nodes.</param>
    /// <param name="primitive">Three complete vertices and their authored basis.</param>
    /// <param name="animation">The one-second absolute clip.</param>
    /// <param name="skins">The optional complete joint palette.</param>
    /// <returns>An immutable source snapshot consumed by the production evaluators and renderer.</returns>
    private static ModelDocument Document(string name, SceneImage image, List<SceneNode> nodes,
        ScenePrimitive primitive, SceneAnimation animation, IEnumerable<SceneSkin> skins)
    {
        var material = new SceneMaterial("normal", Vector4.One, unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, 0)
        };
        var sampler = new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge,
            SceneTextureFilter.Nearest, SceneTextureFilter.Nearest);
        return new ModelDocument("native-deformed-material-probe", name,
            [new SceneDefinition("all", nodes.Count == 1 ? [0] : [0, nodes.Count - 1])], nodes,
            [new SceneMesh("one", [primitive])], [material], [image], [sampler], [animation], skins: skins);
    }
}
