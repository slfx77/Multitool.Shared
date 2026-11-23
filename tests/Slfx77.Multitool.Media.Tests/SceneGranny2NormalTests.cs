// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Exercises explicit four-byte source normal arithmetic through actual pose and normal publication.</summary>
public sealed class SceneGranny2NormalTests
{
    /// <summary>Duplicate slots and non-unit byte sums preserve the forward result and authored amplitude.</summary>
    [Fact]
    public void RawDirectionsRetainLengthAndDuplicateContributions()
    {
        var matrix = Matrix4x4.CreateScale(2, 3, 4);
        matrix.Translation = new Vector3(100, 200, 300);
        var source = Create([matrix], [0, 0, 0, 0], [255, 255, 0, 0], new Vector3(1, 2, 3));
        var result = SceneNormalTestScenes.Evaluate(source);
        Assert.Equal(SceneNormalStatus.Defined, result.Normals.GetStatus(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Exact(new Vector3(4, 12, 24), value));
        Assert.Equal(0, result.Normals.GetDiagnostic(0).AffectedVertexCount);
        Assert.Equal(-1, result.Normals.GetDiagnostic(0).FirstAffectedVertexIndex);
    }

    /// <summary>The native two-pair Float32 reduction differs from sequential reduction and generic inverse-map policy.</summary>
    [Fact]
    public void FourSlotsUseTheirOriginalPairedReduction()
    {
        const float large = 16777216;
        var source = Create([
            Matrix4x4.CreateScale(large, 1, 1), Matrix4x4.Identity,
            Matrix4x4.CreateScale(-large, 1, 1), Matrix4x4.CreateScale(-1, 1, 1)
        ], [0, 1, 2, 3], [255, 255, 255, 255], new Vector3(1, 1, 0));
        var result = SceneNormalTestScenes.Evaluate(source);
        // (large + 1) and (-large - 1) each round to an even Float32 endpoint; their sum is zero.
        Assert.Equal(SceneNormalStatus.Defined, result.Normals.GetStatus(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Exact(new Vector3(0, 4, 0), value));
    }

    /// <summary>Source forward directions do not inherit the generic inverse-map condition policy.</summary>
    /// <param name="singular">Whether the complete map is singular rather than merely ill-conditioned.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ForwardNormalsRemainDefinedWhereGenericPolicyRejects(bool singular)
    {
        var scale = new Vector3(2, singular ? 0 : 1e-20f, 1);
        var matrix = Matrix4x4.CreateScale(scale);
        var raw = SceneNormalTestScenes.Evaluate(Create([matrix], [0, 0, 0, 0], [255, 0, 0, 0],
            new Vector3(1, 1, 0)));
        Assert.Equal(SceneNormalStatus.Defined, raw.Normals.GetStatus(0));
        Exact(new Vector3(2, scale.Y, 0), raw.Normals.GetWorldNormals(0).Span[0]);
        var ordinary = SceneNormalTestScenes.Evaluate(Create([matrix], [0, 0, 0, 0], [255, 0, 0, 0],
            Vector3.Normalize(new Vector3(1, 1, 0)), true));
        Assert.Equal(singular ? SceneNormalStatus.SingularMap : SceneNormalStatus.IllConditionedMap,
            ordinary.Normals.GetStatus(0));
    }

    /// <summary>Overflow in a zero-byte slot remains required source arithmetic and disables the complete draw.</summary>
    [Fact]
    public void ZeroByteContributionIsNotPrunedBeforeArithmetic()
    {
        var vertices = SceneNormalTestScenes.Vertices(Vector3.UnitX);
        vertices[1] = vertices[1] with { Normal = new Vector3(float.MaxValue, 0, 0) };
        var source = Create([Matrix4x4.CreateScale(2), Matrix4x4.Identity], [0, 1, 1, 1], [0, 255, 0, 0],
            Vector3.UnitX, vertices: vertices);
        var result = SceneNormalTestScenes.Evaluate(source);
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.UndefinedNormalVector, 3, 0, 0, 1, 1),
            result.Normals.GetDiagnostic(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Exact(Vector3.Zero, value));
    }

    /// <summary>A finite zero source result is a vector diagnostic rather than an inverse-map failure.</summary>
    [Fact]
    public void ZeroResultUsesUndefinedVectorDiagnostic()
    {
        var result = SceneNormalTestScenes.Evaluate(Create([Matrix4x4.Identity], [0, 0, 0, 0], [0, 0, 0, 0],
            Vector3.UnitZ));
        Assert.Equal(new SceneNormalDiagnostic(SceneNormalStatus.UndefinedNormalVector, 3, 0, 0, 3, 0),
            result.Normals.GetDiagnostic(0));
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Exact(Vector3.Zero, value));
    }

    /// <summary>Authored source bases diagnose explicitly while flat and unlit normal bypasses retain their policy.</summary>
    /// <param name="tangents">Whether an authored tangent basis requires qualification.</param>
    /// <param name="unlit">Whether lighting is explicitly disabled.</param>
    /// <param name="flat">Whether the normal is derived from posed triangles.</param>
    /// <param name="expected">The complete draw's declared outcome.</param>
    [Theory]
    [InlineData(true, false, false, SceneNormalStatus.UnsupportedSourceTangents)]
    [InlineData(true, true, false, SceneNormalStatus.UnsupportedSourceTangents)]
    [InlineData(true, false, true, SceneNormalStatus.SurfaceDerived)]
    [InlineData(false, true, false, SceneNormalStatus.Unlit)]
    public void SourceTangentsAreExplicitlyUnsupported(bool tangents, bool unlit, bool flat, SceneNormalStatus expected)
    {
        var result = SceneNormalTestScenes.Evaluate(Create([Matrix4x4.Identity], [0, 0, 0, 0], [255, 0, 0, 0],
            Vector3.UnitZ, tangents: tangents, unlit: unlit, flat: flat));
        var diagnostic = result.Normals.GetDiagnostic(0);
        Assert.Equal(expected, diagnostic.Status);
        Assert.Equal(3, diagnostic.ReferencedVertexCount);
        Assert.Equal(expected == SceneNormalStatus.UnsupportedSourceTangents ? 3 : 0, diagnostic.AffectedVertexCount);
        Assert.Equal(expected == SceneNormalStatus.UnsupportedSourceTangents ? 0 : -1,
            diagnostic.FirstAffectedVertexIndex);
        Assert.Equal(0, diagnostic.UndefinedVectorVertexCount);
        Assert.All(result.Normals.GetWorldNormals(0).ToArray(), value => Exact(Vector3.Zero, value));
        Assert.All(result.Normals.GetWorldTangents(0).ToArray(), value => Exact(Vector3.Zero, value));
        Assert.All(result.Normals.GetWorldBitangents(0).ToArray(), value => Exact(Vector3.Zero, value));
    }

    /// <summary>Camera changes refuse only affected raw skins; cancellation preserves the previous borrowed publication.</summary>
    /// <param name="billboard">Whether the joint is camera-affected and needs an unqualified palette.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PresentationAdmissionAndCancellationPreserveSourcePolicy(bool billboard)
    {
        var token = TestContext.Current.CancellationToken;
        var source = Create([Matrix4x4.CreateScale(2, 3, 4)], [0, 0, 0, 0], [255, 255, 0, 0], Vector3.UnitY,
            billboard: billboard);
        var poseEvaluator = new ScenePoseEvaluator(source, token);
        var pose = poseEvaluator.CreateWorkspace(0, token);
        poseEvaluator.EvaluateRest(pose, token);
        var evaluator = new SceneNormalEvaluator(source, cancellationToken: token);
        var normals = evaluator.CreateWorkspace(pose, token);
        evaluator.Evaluate(pose, normals, token);
        var borrowed = normals.GetWorldNormals(0);
        Exact(new Vector3(0, 6, 0), borrowed.Span[0]);
        var presentation = new ScenePresentationWorkspace(source, 0, token);
        var camera = new CameraFrame(new CameraPose(new Vector3(10, 0, 0), -Vector3.UnitX, Vector3.UnitY),
            CameraLens.Perspective(1, .1f, 100), 1);
        presentation.Update(pose, camera, token);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => evaluator.EvaluatePresentation(pose, normals, presentation,
            canceled.Token));
        Assert.Equal(1, normals.Version);
        Assert.Equal(borrowed, normals.GetWorldNormals(0));
        Exact(new Vector3(0, 6, 0), borrowed.Span[0]);

        evaluator.EvaluatePresentation(pose, normals, presentation, token);
        Assert.Equal(billboard ? SceneNormalStatus.UnsupportedSourcePresentation : SceneNormalStatus.Defined,
            normals.GetStatus(0));
        Assert.Equal(billboard ? 3 : 0, normals.GetDiagnostic(0).AffectedVertexCount);
        Assert.Equal(0, normals.GetDiagnostic(0).UndefinedVectorVertexCount);
        Assert.All(normals.GetWorldNormals(0).ToArray(),
            value => Exact(billboard ? Vector3.Zero : new Vector3(0, 6, 0), value));
        evaluator.Evaluate(pose, normals, token);
        Assert.Equal(SceneNormalStatus.Defined, normals.GetStatus(0));
        Assert.Null(normals.Presentation);
        Exact(new Vector3(0, 6, 0), normals.GetWorldNormals(0).Span[0]);
    }

    /// <summary>Creates a rooted typed GR2 joint palette and a separate nonidentity mesh instance.</summary>
    /// <param name="matrices">Finite affine translation and scale/shear matrices for the typed source joints.</param>
    /// <param name="slots">The four ordered palette slots repeated for each vertex.</param>
    /// <param name="bytes">The four original weights repeated for each vertex.</param>
    /// <param name="normal">The authored direction when explicit vertices are absent.</param>
    /// <param name="generic">Whether only decoded weights are retained to exercise unchanged generic policy.</param>
    /// <param name="tangents">Whether to retain an authored basis requiring an explicit unsupported diagnostic.</param>
    /// <param name="unlit">Whether the material bypasses normal lighting.</param>
    /// <param name="flat">Whether to derive normals from the posed triangle surface.</param>
    /// <param name="billboard">Whether the joint root faces the current camera.</param>
    /// <param name="vertices">Optional exact original vertex attributes.</param>
    /// <returns>A complete source document with one selected skinned draw and unchanged vertex order.</returns>
    private static ModelDocument Create(Matrix4x4[] matrices, int[] slots, byte[] bytes, Vector3 normal,
        bool generic = false, bool tangents = false, bool unlit = false, bool flat = false, bool billboard = false,
        SceneVertex[]? vertices = null)
    {
        var nodes = new List<SceneNode>
        {
            new("root", Matrix4x4.Identity, Enumerable.Range(1, matrices.Length))
            {
                Billboard = billboard
                    ? new SceneBillboard(SceneBillboardAim.CameraPlane, null, true, Vector3.Zero, Vector3.Zero,
                        front: Vector3.UnitZ, up: Vector3.UnitY, roll: SceneBillboardRoll.Camera)
                    : null
            }
        };
        foreach (var matrix in matrices)
        {
            var scale = matrix;
            scale.Translation = Vector3.Zero;
            var frame = new SceneGranny2Frame(new SceneGrannySrt(matrix.Translation, Quaternion.Identity, scale),
                SceneGranny2TransformComponents.Translation | SceneGranny2TransformComponents.ScaleShear,
                SceneGranny2Precision.Pc24);
            nodes.Add(new SceneNode("joint", frame));
        }

        nodes.Add(new SceneNode("mesh", Matrix4x4.CreateScale(7, 11, 13), meshIndex: 0, skinIndex: 0));
        var influences = SceneSkinInfluences.FromGranny2FourWeightSse(
            Enumerable.Range(0, 3).SelectMany(_ => slots), Enumerable.Range(0, 3).SelectMany(_ => bytes));
        if (generic)
        {
            influences = new SceneSkinInfluences(4, influences.JointIndices, influences.Weights);
        }

        var primitive = new ScenePrimitive("triangle", vertices ?? SceneNormalTestScenes.Vertices(normal), [0, 1, 2], 0,
            skinInfluences: influences,
            tangents: tangents ? new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3)) : null,
            normalMode: flat ? SceneNormalMode.Flat : SceneNormalMode.Vertex);
        return new ModelDocument("fixture", "raw-gr2-normals", [new SceneDefinition("scene", [0, nodes.Count - 1])],
            nodes,
            [new SceneMesh("mesh", [primitive])], [new SceneMaterial("material", Vector4.One, unlit: unlit)],
            skins:
            [
                new SceneSkin("skin", Enumerable.Range(1, matrices.Length),
                    Enumerable.Repeat(Matrix4x4.Identity, matrices.Length))
            ]);
    }

    /// <summary>Compares raw Float32 lanes without accepting normalization, amplitude changes or signed-zero changes.</summary>
    /// <param name="expected">The independently derived source result.</param>
    /// <param name="actual">The actual published direction.</param>
    private static void Exact(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.X), BitConverter.SingleToInt32Bits(actual.X));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Y), BitConverter.SingleToInt32Bits(actual.Y));
        Assert.Equal(BitConverter.SingleToInt32Bits(expected.Z), BitConverter.SingleToInt32Bits(actual.Z));
    }
}
