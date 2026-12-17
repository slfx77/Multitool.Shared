// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks the actual packed normal-only correction targets, explicit map order and bounded preparation.</summary>
public sealed class ModelGltfNormalCorrectionBasisTests
{
    private static readonly Vector3[] Normals = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
    private static readonly float[] ExpectedWeights = [-4, -2, -1, 1, -3, -5, -2, 5, 11];
    private static readonly Vector3[] ExpectedCorrected = [new(-3, -2, -1), new(1, -2, -5), new(-2, 5, 12)];

    /// <summary>Written nine-lane accessors reproduce a literal noncommuting matrix product while positions remain unchanged.</summary>
    [Fact]
    public void PackedTargetsReproduceExplicitSourceOutputDestinationProduct()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var originalVertices = source.Vertices;
        var originalIndices = source.Indices;
        long charged = 0;
        var targets = ModelGltfNormalCorrectionBasis.BuildTargets(source, bytes => charged += bytes, token);
        var s = new Matrix4x4(2, 1, 0, 0, 0, 1, -1, 0, 1, 0, 3, 0, 100, 200, 300, 1);
        var o = new Matrix4x4(0, -1, 0, 0, 1, 0, 0, 0, 0, 0, 2, 0, 0, 0, 0, 1);
        var d = new Matrix4x4(1, 2, 0, 0, 0, 1, 1, 0, -1, 0, 2, 0, -5, 7, 9, 1);
        var weights = ModelGltfNormalCorrectionBasis.Weights(s, o, d, token);
        Assert.Equal(ExpectedWeights, weights);
        Assert.Equal(ModelGltfNormalCorrectionBasis.WorkingBytes(3), charged);
        Assert.Equal(9, targets.Count);
        var replacement = new ScenePrimitive(source.Name, source.Vertices, source.Indices,
            morphTargets: targets, extrasJson: source.ExtrasJson);
        var document = new ModelDocument("correction", "test", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [replacement], morphWeights: weights)]);
        var graph = ModelRoot.ParseGLB(
            GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token));
        var output = Assert.Single(Assert.Single(graph.LogicalMeshes).Primitives);
        var positions = output.GetVertexAccessor("POSITION").AsVector3Array();
        var baseNormals = output.GetVertexAccessor("NORMAL").AsVector3Array();
        Assert.Equal(source.Vertices.Select(vertex => vertex.Position), positions);
        Assert.Equal(Normals, baseNormals);
        Assert.Equal(source.Vertices.Select(vertex => vertex.TexCoord),
            output.GetVertexAccessor("TEXCOORD_0").AsVector2Array());
        for (var vertex = 0; vertex < 3; vertex++)
        {
            var actual = baseNormals[vertex];
            for (var target = 0; target < 9; target++)
            {
                var accessors = output.GetMorphTargetAccessors(target);
                Assert.Equal(Vector3.Zero, accessors["POSITION"].AsVector3Array()[vertex]);
                var delta = accessors["NORMAL"].AsVector3Array()[vertex];
                var expected = Vector3.Zero;
                expected[target % 3] = baseNormals[vertex][target / 3];
                Assert.Equal(expected, delta);
                actual += delta * weights[target];
            }

            Assert.Equal(ExpectedCorrected[vertex], actual);
        }

        Assert.Same(originalVertices, source.Vertices);
        Assert.Same(originalIndices, source.Indices);
        Assert.Empty(source.MorphTargets);
        Assert.Equal("{\"owned\":true}", source.ExtrasJson);
    }

    /// <summary>The caller's exact admitted storage is charged once before allocation and its refusal stays authoritative.</summary>
    [Fact]
    public void CallerBudgetAndCancellationOwnPreparation()
    {
        var source = Primitive();
        var token = TestContext.Current.CancellationToken;
        var budgetFailure = new InvalidOperationException("caller budget exhausted");
        var charge = 0L;
        var calls = 0;
        Assert.Same(budgetFailure, Assert.Throws<InvalidOperationException>(() =>
            ModelGltfNormalCorrectionBasis.BuildTargets(source, bytes =>
            {
                calls++;
                charge = bytes;
                throw budgetFailure;
            }, token)));
        Assert.Equal(1, calls);
        Assert.Equal(4816, charge);
        using var canceled = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfNormalCorrectionBasis.BuildTargets(source, _ => canceled.Cancel(), canceled.Token));
        calls = 0;
        Assert.Throws<OperationCanceledException>(() =>
            ModelGltfNormalCorrectionBasis.BuildTargets(source, _ => calls++, canceled.Token));
        Assert.Equal(0, calls);
        Assert.Empty(source.MorphTargets);
    }

    /// <summary>Unreferenced vertices remain in the target domain and invalid directions cannot be silently skipped.</summary>
    [Fact]
    public void InvalidBaseDomainAndMapOverflowAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Primitive();
        var bad = new ScenePrimitive("unreferenced-invalid", source.Vertices.Append(
            new SceneVertex(Vector3.One, new Vector3(float.NaN, 0, 0), Vector4.One, Vector2.Zero)), source.Indices);
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalCorrectionBasis.BuildTargets(bad, _ => { }, token));
        var flat = new ScenePrimitive("flat", source.Vertices, source.Indices, normalMode: SceneNormalMode.Flat);
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalCorrectionBasis.BuildTargets(flat, _ => { }, token));
        var nonfinite = Matrix4x4.Identity;
        nonfinite.M41 = float.NaN;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfNormalCorrectionBasis.Weights(nonfinite, Matrix4x4.Identity, Matrix4x4.Identity, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalCorrectionBasis.Weights(
            Matrix4x4.CreateScale(float.MaxValue),
            Matrix4x4.CreateScale(2), Matrix4x4.Identity, token));
        Assert.All(ModelGltfNormalCorrectionBasis.Weights(Matrix4x4.CreateTranslation(1, 2, 3),
            Matrix4x4.Identity, Matrix4x4.CreateTranslation(-7, 9, 10), token), weight => Assert.Equal(0, weight));
    }

    /// <summary>A window contains all crossed segment values, while held keys retain their exact stored copies.</summary>
    [Fact]
    public void GeneratedTrackRetainsHeldEndpointsAndSignedSegmentImages()
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[27];
        Array.Fill(values, -2f, 0, 9);
        Array.Fill(values, 2f, 9, 9);
        Array.Fill(values, -4f, 18, 9);
        var track = new SceneMorphTrack(3, 9, [1, 2, 4], values);
        var range = ModelGltfNormalCorrectionBasis.EncloseWeights(track, 1.5f, 3, token);
        Assert.All(range, value =>
        {
            Assert.InRange(-1d, value.Low, value.High);
            Assert.InRange(2d, value.Low, value.High);
            Assert.InRange(value.Low, -1.0001, -1);
            Assert.InRange(value.High, 2, 2.0001);
        });
        Assert.All(ModelGltfNormalCorrectionBasis.EncloseWeights(track, -3, 0, token), value =>
        {
            Assert.Equal(-2, value.Low);
            Assert.Equal(-2, value.High);
        });
        Assert.All(ModelGltfNormalCorrectionBasis.EncloseWeights(track, 5, 7, token), value =>
        {
            Assert.Equal(-4, value.Low);
            Assert.Equal(-4, value.High);
        });
        var adjacent = new SceneMorphTrack(0, 9, [0, float.Epsilon], values.Take(18));
        Assert.All(ModelGltfNormalCorrectionBasis.EncloseWeights(adjacent, 0, float.Epsilon, token), value =>
        {
            Assert.Equal(-2, value.Low);
            Assert.Equal(2, value.High);
        });
    }

    /// <summary>Malformed data outside the requested time window and unsupported interpolation still prevent certification.</summary>
    [Fact]
    public void TrackValidationChecksTheCompleteRetainedDomain()
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[27];
        values[^1] = float.PositiveInfinity;
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(
            new SceneMorphTrack(0, 9, [0, 1, 2], values), 0, 0, token));
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(
            new SceneMorphTrack(0, 9, [0, 1], new float[9]), 0, 0, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(
            new SceneMorphTrack(0, 9, [0], new float[9], SceneInterpolation.Step), 0, 0, token));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(
            new SceneMorphTrack(0, 9, [0], new float[9]), 0, 0, canceled.Token));
    }

    /// <summary>Creates a three-vertex prepared primitive with distinct unit normals, positions and UV values.</summary>
    /// <returns>The immutable primitive whose original data must remain unchanged.</returns>
    private static ScenePrimitive Primitive()
    {
        return new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Normals[0], Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Normals[1], Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Normals[2], Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], extrasJson: "{\"owned\":true}");
    }
}
