// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Checks source-normal declarations and the renderer's bounded portable normal owner without a GPU.</summary>
public sealed class SceneSourceRouteNormalTests
{
    /// <summary>The existing constructor remains material-driven while explicit source policy snapshots the same bindings.</summary>
    [Fact]
    public void RoutePolicyIsExplicitAndPreservesExistingDefaults()
    {
        var binding = new NativeSceneVertexAttributeBinding(0, 1);
        NativeSceneVertexAttributeBinding[] bindings = [binding];
        var ordinary = new NativeScenePrimitiveDrawRoute(2, 3, bindings);
        var source = new NativeScenePrimitiveDrawRoute(2, 3, bindings, NativeSceneNormalPolicy.Source);
        bindings[0] = new NativeSceneVertexAttributeBinding(1, 2);

        Assert.Equal(NativeSceneNormalPolicy.Material, ordinary.NormalPolicy);
        Assert.Equal(NativeSceneNormalPolicy.Source, source.NormalPolicy);
        Assert.Equal((2, 3), (source.MeshIndex, source.PrimitiveIndex));
        Assert.Same(binding, Assert.Single(ordinary.Attributes));
        Assert.Same(binding, Assert.Single(source.Attributes));
    }

    /// <summary>Undefined enum values cannot silently select a material or source policy.</summary>
    /// <param name="value">An integer outside the two declared policies.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void UnknownRoutePoliciesAreRejected(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NativeScenePrimitiveDrawRoute(0, 0, [], (NativeSceneNormalPolicy)value));
    }

    /// <summary>Only the selected primitive receives analytic inverse-transpose normals despite sharing an unlit material.</summary>
    /// <param name="presented">Whether an unchanged camera presentation is supplied rather than ordinary pose evaluation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectedPrimitiveKeepsMaterialAndLiteralNormalMath(bool presented)
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var material = document.Materials[0];
        var primitive = document.Meshes[0].Primitives[0];
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        (int MeshIndex, int PrimitiveIndex)[] selected = [(0, 0)];
        var owner = new ScenePresentationNormals(pose, SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
            sourcePrimitives: selected);
        selected[0] = (0, 1);
        ScenePresentationWorkspace? presentation = null;
        if (presented)
        {
            presentation = new ScenePresentationWorkspace(document, 0, token);
            presentation.Update(pose, Camera(), token);
        }

        var normals = owner.Evaluate(pose, presentation, token);

        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.Defined, 3, 0, 0, 0, -1), normals.GetDiagnostic(0));
        foreach (var normal in normals.GetWorldNormals(0).ToArray())
        {
            Near(new Vector3(.6f, .8f, 0), normal);
        }

        Assert.Equal(SceneNormalStatus.Unlit, normals.GetStatus(1));
        Assert.All(normals.GetWorldNormals(1).ToArray(), normal => Assert.Equal(Vector3.Zero, normal));
        Assert.Equal(pose.Version, normals.PoseVersion);
        Assert.Same(presentation, normals.Presentation);
        Assert.Equal(presentation?.Version ?? 0, normals.PresentationVersion);
        Assert.Same(material, document.Materials[0]);
        Assert.True(material.Unlit);
        Assert.Equal(new Vector4(.2f, .4f, .6f, 1), material.BaseColor);
        Assert.Same(primitive, document.Meshes[0].Primitives[0]);
        Assert.Equal(Vector3.Normalize(new Vector3(3, 2, 0)), primitive.Vertices[0].Normal);
        Assert.Equal(new Vector3(2, 0, 0), pose.GetWorldPositions(0).Span[1]);

        var ordinary = new ScenePresentationNormals(pose, SceneNormalEvaluator.DefaultMinimumReciprocalCondition);
        var ordinaryNormals = ordinary.Evaluate(pose, null, token);
        Assert.Equal(SceneNormalStatus.Unlit, ordinaryNormals.GetStatus(0));
        Assert.All(ordinaryNormals.GetWorldNormals(0).ToArray(), normal => Assert.Equal(Vector3.Zero, normal));
    }

    /// <summary>Requesting source normals preserves singular, undefined-vector and flat-surface diagnostics.</summary>
    /// <param name="mode">The independently specified failure or derived-normal fixture.</param>
    /// <param name="expected">The original numeric diagnostic that the route must observe.</param>
    [Theory]
    [InlineData("singular", SceneNormalStatus.SingularMap)]
    [InlineData("zero", SceneNormalStatus.UndefinedNormalVector)]
    [InlineData("flat", SceneNormalStatus.SurfaceDerived)]
    public void SourcePolicyDoesNotManufactureDefinedNormals(string mode, SceneNormalStatus expected)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document(mode), token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        var owner = new ScenePresentationNormals(pose, SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
            sourcePrimitives: [(0, 0)]);

        var normals = owner.Evaluate(pose, null, token);

        Assert.Equal(expected, normals.GetStatus(0));
        Assert.All(normals.GetWorldNormals(0).ToArray(), normal => Assert.Equal(Vector3.Zero, normal));
        Assert.Equal(SceneNormalStatus.Unlit, normals.GetStatus(1));
        Assert.True(pose.Document.Materials[0].Unlit);
    }

    /// <summary>The owner reuses exactly two pose-bound publications and rejects a third identity without replacement.</summary>
    [Fact]
    public void AlternatingTwoPoseIdentitiesRemainExact()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document(), token);
        var firstPose = evaluator.CreateWorkspace(0, token);
        var secondPose = evaluator.CreateWorkspace(0, token);
        var thirdPose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(firstPose, token);
        evaluator.EvaluateRest(secondPose, token);
        evaluator.EvaluateRest(thirdPose, token);
        var owner = new ScenePresentationNormals(firstPose, SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
            sourcePrimitives: [(0, 0)]);
        var first = owner.Evaluate(firstPose, null, token);
        var second = owner.Evaluate(secondPose, null, token);

        Assert.NotSame(first, second);
        evaluator.EvaluateRest(firstPose, token);
        Assert.Same(first, owner.Evaluate(firstPose, null, token));
        evaluator.EvaluateRest(secondPose, token);
        Assert.Same(second, owner.Evaluate(secondPose, null, token));
        var version = first.Version;
        Assert.Throws<InvalidOperationException>(() => owner.Evaluate(thirdPose, null, token));
        Assert.Equal(version, first.Version);
        Assert.Equal(firstPose.Version, first.PoseVersion);
        Assert.Equal(secondPose.Version, second.PoseVersion);
        Near(new Vector3(.6f, .8f, 0), first.GetWorldNormals(0).Span[0]);
    }

    /// <summary>The total budget reserves both transactional workspaces rather than admitting only the first pose.</summary>
    [Fact]
    public void BudgetReservesBothPoseIdentities()
    {
        var token = TestContext.Current.CancellationToken;
        var document = Document();
        var evaluator = new ScenePoseEvaluator(document, token);
        var firstPose = evaluator.CreateWorkspace(0, token);
        var secondPose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(firstPose, token);
        evaluator.EvaluateRest(secondPose, token);
        var payload = new SceneNormalEvaluator(document).CreateWorkspace(firstPose, token).BufferByteCount;
        var budget = checked(payload * 2);
        Assert.Throws<InvalidOperationException>(() => new ScenePresentationNormals(firstPose,
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, budget - 1, [(0, 0)]));
        var owner = new ScenePresentationNormals(firstPose,
            SceneNormalEvaluator.DefaultMinimumReciprocalCondition, budget, [(0, 0)]);

        Assert.Equal(payload, owner.Evaluate(firstPose, null, token).BufferByteCount);
        Assert.Equal(payload, owner.Evaluate(secondPose, null, token).BufferByteCount);
    }

    /// <summary>Cancellation preserves published values and cannot consume the unallocated second pose identity.</summary>
    [Fact]
    public void CancellationPreservesPublicationAndAvailableIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(Document(), token);
        var firstPose = evaluator.CreateWorkspace(0, token);
        var canceledPose = evaluator.CreateWorkspace(0, token);
        var alternatePose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(firstPose, token);
        evaluator.EvaluateRest(canceledPose, token);
        evaluator.EvaluateRest(alternatePose, token);
        var owner = new ScenePresentationNormals(firstPose, SceneNormalEvaluator.DefaultMinimumReciprocalCondition,
            sourcePrimitives: [(0, 0)]);
        var published = owner.Evaluate(firstPose, null, token);
        var values = published.GetWorldNormals(0).ToArray();
        var version = published.Version;
        var poseVersion = published.PoseVersion;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        evaluator.EvaluateRest(firstPose, token);

        Assert.Throws<OperationCanceledException>(() => owner.Evaluate(firstPose, null, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => owner.Evaluate(canceledPose, null, canceled.Token));
        Assert.Equal(version, published.Version);
        Assert.Equal(poseVersion, published.PoseVersion);
        Assert.Equal(values, published.GetWorldNormals(0).ToArray());
        Assert.Equal(SceneNormalStatus.Defined, owner.Evaluate(alternatePose, null, token).GetStatus(0));
        Assert.Same(published, owner.Evaluate(firstPose, null, token));
        Assert.Equal(version + 1, published.Version);
        Assert.Equal(firstPose.Version, published.PoseVersion);
    }

    /// <summary>Creates two primitives sharing one unchanged unlit material beneath a known nonuniform scale.</summary>
    /// <param name="mode">Optional singular map, normal-canceling morph or flat-normal declaration.</param>
    /// <returns>A tiny complete document with no source resources, skin or animation dependencies.</returns>
    private static ModelDocument Document(string mode = "ordinary")
    {
        var normal = mode == "zero" ? Vector3.UnitX : Vector3.Normalize(new Vector3(3, 2, 0));
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, normal, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, normal, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, normal, Vector4.One, Vector2.UnitY)
        ];
        SceneMorphTarget[] targets = mode == "zero"
            ?
            [
                new SceneMorphTarget("cancel direction", new Vector3[3],
                    [-Vector3.UnitX, -Vector3.UnitX, -Vector3.UnitX])
            ]
            : [];
        var source = new ScenePrimitive("selected", vertices, [0, 1, 2], 0, morphTargets: targets,
            normalMode: mode == "flat" ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        var stock = new ScenePrimitive("stock", vertices, [0, 1, 2], 0, morphTargets: targets);
        return new ModelDocument("fixture", "source normals", [new SceneDefinition("main", [0])],
            [new SceneNode("pair", Matrix4x4.CreateScale(mode == "singular" ? 0 : 2, 1, 1), meshIndex: 0)],
            [new SceneMesh("pair", [source, stock], morphWeights: mode == "zero" ? [1f] : null)],
            [new SceneMaterial("shared unlit", new Vector4(.2f, .4f, .6f, 1), unlit: true)]);
    }

    /// <summary>Returns an ordinary camera presentation with no pose or normal transformation.</summary>
    /// <returns>A finite orthographic camera looking along negative Z.</returns>
    private static CameraFrame Camera()
    {
        return new CameraFrame(
            new CameraPose(new Vector3(0, 0, 5), -Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(4, .1f, 20), 1);
    }

    /// <summary>Compares a computed direction with independently calculated component values.</summary>
    /// <param name="expected">The literal analytic direction.</param>
    /// <param name="actual">The published normal.</param>
    private static void Near(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Math.Abs(expected.X - actual.X), 0, .000002f);
        Assert.InRange(Math.Abs(expected.Y - actual.Y), 0, .000002f);
        Assert.InRange(Math.Abs(expected.Z - actual.Z), 0, .000002f);
    }
}
