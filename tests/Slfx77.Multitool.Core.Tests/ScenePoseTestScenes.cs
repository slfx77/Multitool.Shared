using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Small exact-input fixtures shared by direct pose tests; no exporter or external sampler is an oracle.</summary>
internal static class ScenePoseTestScenes
{
    /// <summary>Three ordered vertices include the origin and both planar unit axes.</summary>
    internal static SceneVertex[] Vertices()
    {
        return
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
    }

    /// <summary>Creates one reusable primitive with optional complete skin and morph domains.</summary>
    /// <param name="influences">Optional three-vertex skin buffer.</param>
    /// <param name="targets">Ordered three-vertex relative morph targets.</param>
    /// <returns>A triangle whose source vertex indices are 0, 1 and 2.</returns>
    internal static SceneMesh Triangle(SceneSkinInfluences? influences = null,
        IEnumerable<SceneMorphTarget>? targets = null)
    {
        return new SceneMesh("same",
            [new ScenePrimitive("same", Vertices(), [0, 1, 2], morphTargets: targets, skinInfluences: influences)]);
    }

    /// <summary>Repeats the exact supplied joint slots and weights for all three vertices.</summary>
    /// <param name="joints">One complete source palette-index vector.</param>
    /// <param name="weights">One complete source weight vector.</param>
    /// <returns>Owned vertex-major buffers with no generated padding or normalization.</returns>
    internal static SceneSkinInfluences Influences(int[] joints, float[] weights)
    {
        return new SceneSkinInfluences(joints.Length,
            Enumerable.Range(0, 3).SelectMany(_ => joints), Enumerable.Range(0, 3).SelectMany(_ => weights));
    }

    /// <summary>Builds a single explicit TRS triangle node and optional complete clips.</summary>
    /// <param name="clips">Clips whose exact indices are preserved.</param>
    /// <param name="mesh">Optional replacement triangle fixture.</param>
    /// <returns>A validated-by-consumer scene with one root.</returns>
    internal static ModelDocument Single(IEnumerable<SceneAnimation>? clips = null, SceneMesh? mesh = null)
    {
        return new ModelDocument("fixture", "same",
            [new SceneDefinition("same", [0])],
            [new SceneNode("same", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [mesh ?? Triangle()], animations: clips);
    }

    /// <summary>Compares independent geometric coordinates with a single-precision arithmetic tolerance.</summary>
    /// <param name="expected">Hand-computed point.</param>
    /// <param name="actual">Actual direct evaluator output.</param>
    internal static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < 0.00002f, $"Expected {expected}, actual {actual}.");
    }
}
