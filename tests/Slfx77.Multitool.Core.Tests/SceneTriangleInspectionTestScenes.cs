using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Literal geometric fixtures and real evaluator helpers, with no expected-hit implementation.</summary>
internal static class SceneTriangleInspectionTestScenes
{
    /// <summary>Creates a vertex with explicit normal/color/UV and the supplied literal position.</summary>
    /// <param name="position">Authored model coordinate.</param>
    /// <returns>An immutable source vertex.</returns>
    internal static SceneVertex Vertex(Vector3 position)
    {
        return new SceneVertex(position, Vector3.UnitZ, Vector4.One, Vector2.Zero);
    }

    /// <summary>Creates a counterclockwise triangle centered about the negative-Z viewing axis.</summary>
    /// <param name="depth">Positive distance behind the origin, or zero for a later node transform.</param>
    /// <param name="extent">Finite planar extent used to test scale independently from distance.</param>
    /// <param name="reverse">Whether to reverse source triangle winding.</param>
    /// <param name="material">Optional original material index.</param>
    /// <param name="influences">Optional complete source influence buffer.</param>
    /// <param name="morphs">Optional authored relative position targets.</param>
    /// <returns>One source triangle in exact vertex/index order.</returns>
    internal static ScenePrimitive Triangle(float depth = 2, float extent = 1, bool reverse = false,
        int? material = null, SceneSkinInfluences? influences = null, IEnumerable<SceneMorphTarget>? morphs = null)
    {
        return new ScenePrimitive("same",
            [
                Vertex(new Vector3(-extent, -extent, -depth)), Vertex(new Vector3(extent, -extent, -depth)),
                Vertex(new Vector3(0, extent, -depth))
            ],
            reverse ? [0, 2, 1] : [0, 1, 2], material, skinInfluences: influences, morphTargets: morphs);
    }

    /// <summary>Creates placements of one mesh, retaining identical display labels across every domain.</summary>
    /// <param name="primitives">Exact mesh primitives.</param>
    /// <param name="placements">Original node transforms; null supplies one identity placement.</param>
    /// <param name="materials">Optional material domain.</param>
    /// <returns>An immutable source consumed by the real pose evaluator.</returns>
    internal static ModelDocument Scene(IEnumerable<ScenePrimitive> primitives,
        IEnumerable<Matrix4x4>? placements = null, IEnumerable<SceneMaterial>? materials = null)
    {
        var nodes = (placements ?? [Matrix4x4.Identity]).Select(matrix => new SceneNode("same", matrix, meshIndex: 0))
            .ToArray();
        return new ModelDocument("fixture", "same", [new SceneDefinition("same", Enumerable.Range(0, nodes.Length))],
            nodes, [new SceneMesh("same", primitives)], materials);
    }

    /// <summary>Evaluates the actual complete rest pose; no geometry is injected into a workspace.</summary>
    /// <param name="source">Exact immutable fixture document.</param>
    /// <param name="sceneIndex">Original scene selecting draw instances.</param>
    /// <returns>The real evaluator and its successfully populated workspace.</returns>
    internal static (ScenePoseEvaluator Evaluator, ScenePoseWorkspace Pose) Rest(ModelDocument source,
        int sceneIndex = 0)
    {
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(sceneIndex, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        return (evaluator, pose);
    }

    /// <summary>Uses explicit small count limits unless a budget boundary is the subject of the test.</summary>
    /// <param name="layout">Real validated draw layout.</param>
    /// <param name="limits">Optional focused budget override.</param>
    /// <returns>A distinct stable source/provider domain.</returns>
    internal static SceneTriangleInspectionProvider Provider(ScenePoseWorkspace layout,
        SceneTriangleInspectionLimits? limits = null)
    {
        return new SceneTriangleInspectionProvider(new object(), 0, layout,
            limits ?? new SceneTriangleInspectionLimits(64, 128, 4096, 64),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates an exact axis ray through an explicit camera eye with positive clipping.</summary>
    /// <param name="x">World-space camera X.</param>
    /// <param name="y">World-space camera Y.</param>
    /// <param name="near">Near clipping distance.</param>
    /// <param name="far">Far clipping distance.</param>
    /// <returns>The center ray of a real orthographic camera frame.</returns>
    internal static CameraRay Ray(float x = 0, float y = 0, float near = 1, float far = 10)
    {
        return new CameraFrame(new CameraPose(new Vector3(x, y, 0), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, near, far), 1).CreateRay(new Vector2(.5f));
    }

    /// <summary>Runs the public typed provider contract against the supplied currently valid pose.</summary>
    /// <param name="provider">Actual concrete provider, called through its shared interface.</param>
    /// <param name="pose">Borrowed complete current workspace.</param>
    /// <param name="ray">Optional actual camera ray.</param>
    /// <param name="faces">Explicit geometric winding policy.</param>
    /// <returns>Owned actual results, without computing expected intersection values.</returns>
    internal static IReadOnlyList<InspectionResult> Query(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose,
        CameraRay? ray = null, InspectionTriangleFaces faces = InspectionTriangleFaces.Both)
    {
        return provider.Query(
            new SceneTriangleInspectionRequest(provider.Domain, pose, pose.Version, ray ?? Ray(), faces),
            TestContext.Current.CancellationToken);
    }

    /// <summary>Repeats every supplied influence for each of the three original vertices.</summary>
    /// <param name="joints">Complete palette-index order.</param>
    /// <param name="weights">Complete parallel source weights.</param>
    /// <returns>Owned three-vertex skin data without pruning or normalization.</returns>
    internal static SceneSkinInfluences Influences(int[] joints, float[] weights)
    {
        return new SceneSkinInfluences(joints.Length, Enumerable.Range(0, 3).SelectMany(_ => joints),
            Enumerable.Range(0, 3).SelectMany(_ => weights));
    }
}
