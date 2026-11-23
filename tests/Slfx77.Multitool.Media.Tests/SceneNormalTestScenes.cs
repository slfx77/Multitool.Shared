using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Owned hand fixtures for CPU normal tests; no exporter, inverse implementation or graphics runtime supplies
///     expected results.
/// </summary>
internal static class SceneNormalTestScenes
{
    /// <summary>Creates three ordered source vertices carrying the supplied authored unit normal.</summary>
    /// <param name="normal">The unchanged unit direction used for the triangle.</param>
    /// <returns>Origin and planar unit-axis vertices with full Float32 source attributes.</returns>
    internal static SceneVertex[] Vertices(Vector3 normal)
    {
        return
        [
            new SceneVertex(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Creates a rigid matrix-only triangle with an explicit lit or unlit material.</summary>
    /// <param name="matrix">The exact authored local matrix.</param>
    /// <param name="normal">The authored unit direction.</param>
    /// <param name="unlit">Whether the material explicitly bypasses lighting.</param>
    /// <returns>A one-instance source whose material index is zero.</returns>
    internal static ModelDocument Rigid(Matrix4x4 matrix, Vector3 normal, bool unlit = false)
    {
        return new ModelDocument("fixture", "normals", [new SceneDefinition("same", [0])],
            [new SceneNode("same", matrix, meshIndex: 0)],
            [new SceneMesh("same", [new ScenePrimitive("same", Vertices(normal), [0, 1, 2], 0)])],
            [new SceneMaterial("same", Vector4.One, unlit: unlit)]);
    }

    /// <summary>Builds a complete rooted joint palette with optional per-vertex slot identities and explicit bind matrices.</summary>
    /// <param name="matrices">Local joint matrices beneath an identity root.</param>
    /// <param name="slots">Original slot palette indices, including any zero-weight repeated slots.</param>
    /// <param name="weights">Parallel unchanged slot weights repeated for every source vertex.</param>
    /// <param name="normal">Authored unit normal.</param>
    /// <param name="binds">Optional exact inverse binds; identity when omitted.</param>
    /// <returns>A complete skin instance whose own nonidentity matrix must not be applied again.</returns>
    internal static ModelDocument Skinned(Matrix4x4[] matrices, int[] slots, float[] weights, Vector3 normal,
        Matrix4x4[]? binds = null)
    {
        var nodes = new List<SceneNode> { new("root", Matrix4x4.Identity, Enumerable.Range(1, matrices.Length)) };
        nodes.AddRange(matrices.Select(matrix => new SceneNode("same", matrix)));
        nodes.Add(new SceneNode("same", Matrix4x4.CreateScale(7, 11, 13), meshIndex: 0, skinIndex: 0));
        var influences = new SceneSkinInfluences(slots.Length, Enumerable.Range(0, 3).SelectMany(_ => slots),
            Enumerable.Range(0, 3).SelectMany(_ => weights));
        return new ModelDocument("fixture", "normals", [new SceneDefinition("same", [0, nodes.Count - 1])], nodes,
            [
                new SceneMesh("same",
                    [new ScenePrimitive("same", Vertices(normal), [0, 1, 2], 0, skinInfluences: influences)])
            ],
            [new SceneMaterial("same", Vector4.One, unlit: false)],
            skins:
            [
                new SceneSkin("same", Enumerable.Range(1, matrices.Length),
                    binds ?? Enumerable.Repeat(Matrix4x4.Identity, matrices.Length).ToArray())
            ]);
    }

    /// <summary>Samples the authored rest pose and prepares normals with the requested explicit condition policy.</summary>
    /// <param name="source">Immutable source validated by the actual pose evaluator.</param>
    /// <param name="threshold">The normal condition policy.</param>
    /// <returns>Complete pose and normal workspaces retaining their exact shared source.</returns>
    internal static (ScenePoseWorkspace Pose, SceneNormalWorkspace Normals) Evaluate(ModelDocument source,
        double threshold = SceneNormalEvaluator.DefaultMinimumReciprocalCondition)
    {
        var poseEvaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = poseEvaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        poseEvaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var normalEvaluator = new SceneNormalEvaluator(source, threshold, TestContext.Current.CancellationToken);
        var normals = normalEvaluator.CreateWorkspace(pose, TestContext.Current.CancellationToken);
        normalEvaluator.Evaluate(pose, normals, TestContext.Current.CancellationToken);
        return (pose, normals);
    }

    /// <summary>Compares a hand-derived direction using a Float32 output tolerance and verifies its finite unit length.</summary>
    /// <param name="expected">Independent analytic direction.</param>
    /// <param name="actual">Actual CPU normal result.</param>
    internal static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.000002f, $"Expected {expected}, actual {actual}.");
        Assert.InRange(actual.LengthSquared(), .999999f, 1.000001f);
    }
}
