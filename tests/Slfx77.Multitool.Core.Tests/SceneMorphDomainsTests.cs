using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit completion of a shared ordinal domain without changing authored scene data.</summary>
public sealed class SceneMorphDomainsTests
{
    /// <summary>Short and static primitives gain only missing targets while every authored attribute retains its identity.</summary>
    [Fact]
    public void CompletionPreservesAuthoredBuffersMetadataAndOrdinalLabels()
    {
        var authored = new SceneMorphTarget("first ordinal label", Enumerable.Repeat(Vector3.UnitX, 4),
            Enumerable.Repeat(Vector3.UnitY, 4), Enumerable.Repeat(Vector3.UnitZ, 4));
        var shorter = DetailedPrimitive(authored);
        var full = Triangle("full", [Target("different zero label", Vector3.UnitX),
            Target("duplicate label", Vector3.UnitY), Target("duplicate label", Vector3.UnitZ)]);
        var rigid = Triangle("static", []);
        var source = new SceneMesh("authored mesh", [shorter, full, rigid], "{\"mesh\":17}", [.25f, -.5f, 2]);
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(source), token));

        var completed = SceneMorphDomains.CompleteTrailingTargets(source, token);

        Assert.NotSame(source, completed);
        Assert.Equal(source.Name, completed.Name);
        Assert.Equal(source.ExtrasJson, completed.ExtrasJson);
        Assert.Equal(source.MorphWeights, completed.MorphWeights);
        Assert.Same(full, completed.Primitives[1]);
        Assert.Same(authored, completed.Primitives[0].MorphTargets[0]);
        var changed = completed.Primitives[0];
        Assert.Equal(shorter.Name, changed.Name);
        Assert.Same(shorter.Vertices, changed.Vertices);
        Assert.Same(shorter.Indices, changed.Indices);
        Assert.Equal(shorter.MaterialIndex, changed.MaterialIndex);
        Assert.Equal(shorter.ColorEncoding, changed.ColorEncoding);
        Assert.Same(shorter.SkinInfluences, changed.SkinInfluences);
        Assert.Same(shorter.Tangents, changed.Tangents);
        Assert.Same(shorter.AdditionalTextureCoordinates, changed.AdditionalTextureCoordinates);
        Assert.Equal(shorter.ExtrasJson, changed.ExtrasJson);
        Assert.Equal(["first ordinal label", "duplicate label", "duplicate label"],
            completed.Primitives[2].MorphTargets.Select(static target => target.Name));
        Assert.Equal("different zero label", completed.Primitives[1].MorphTargets[0].Name);
        for (var index = 0; index < source.Primitives.Count; index++)
        {
            var before = source.Primitives[index];
            var after = completed.Primitives[index];
            Assert.Equal(3, after.MorphTargets.Count);
            foreach (var target in after.MorphTargets.Skip(before.MorphTargets.Count))
            {
                Assert.Equal(before.Vertices.Count, target.PositionDeltas.Count);
                Assert.All(target.PositionDeltas, static delta => Assert.Equal(Vector3.Zero, delta));
                Assert.Null(target.NormalDeltas);
                Assert.Null(target.TangentDeltas);
            }
        }
        Assert.Single(shorter.MorphTargets);
        Assert.Empty(rigid.MorphTargets);
        Assert.Same(authored, shorter.MorphTargets[0]);
        SceneValidation.Validate(Document(completed), token);
        Assert.Same(completed, SceneMorphDomains.CompleteTrailingTargets(completed, token));
    }

    /// <summary>Empty, static and already complete meshes retain their exact object identity without interpreting labels.</summary>
    [Fact]
    public void CompleteDomainsReuseTheOriginalMesh()
    {
        SceneMesh[] meshes = [new("empty", []), new("static", [Triangle("a", []), Triangle("b", [])]),
            new("complete", [Triangle("a", [Target("one", Vector3.UnitX)]),
                Triangle("b", [Target("different", Vector3.UnitY)])])];
        foreach (var mesh in meshes)
            Assert.Same(mesh, SceneMorphDomains.CompleteTrailingTargets(mesh, TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation is observed even for no-op meshes and never changes any original target list.</summary>
    [Fact]
    public void CancellationAndNullInputsAreRejectedWithoutMutation()
    {
        var shorter = Triangle("static", []);
        var full = Triangle("full", [Target("target", Vector3.UnitX)]);
        var source = new SceneMesh("mesh", [shorter, full]);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => SceneMorphDomains.CompleteTrailingTargets(source, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => SceneMorphDomains.CompleteTrailingTargets(new("empty", []), canceled.Token));
        Assert.Throws<ArgumentNullException>(() => SceneMorphDomains.CompleteTrailingTargets(null!, TestContext.Current.CancellationToken));
        Assert.Empty(shorter.MorphTargets);
        Assert.Single(full.MorphTargets);
        Assert.Same(shorter, source.Primitives[0]);
        Assert.Same(full, source.Primitives[1]);
    }

    /// <summary>Padding target ordinals cannot trim or otherwise repair malformed authored position or direction domains.</summary>
    /// <param name="channel">The malformed authored delta channel.</param>
    /// <param name="count">Its deliberately incorrect vertex count.</param>
    [Theory]
    [InlineData("position", 2)]
    [InlineData("position", 4)]
    [InlineData("normal", 4)]
    [InlineData("tangent", 4)]
    public void MalformedAuthoredDeltasRemainForStrictValidation(string channel, int count)
    {
        var authored = new SceneMorphTarget("invalid", new Vector3[channel == "position" ? count : 3],
            new Vector3[channel == "normal" ? count : 3], new Vector3[channel == "tangent" ? count : 3]);
        var source = new SceneMesh("mesh", [Triangle("short", [authored]),
            Triangle("full", [Target("zero", Vector3.UnitX), Target("one", Vector3.UnitY)])]);
        var token = TestContext.Current.CancellationToken;
        var completed = SceneMorphDomains.CompleteTrailingTargets(source, token);
        Assert.Same(authored, completed.Primitives[0].MorphTargets[0]);
        Assert.Equal(count, (channel == "position" ? authored.PositionDeltas :
            channel == "normal" ? authored.NormalDeltas! : authored.TangentDeltas!).Count);
        Assert.Equal(2, completed.Primitives[0].MorphTargets.Count);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(completed), token));
    }

    /// <summary>Authored rest vectors are preserved exactly even when their lengths or values require final rejection.</summary>
    /// <param name="fault">The malformed rest-vector property.</param>
    [Theory]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("nonfinite")]
    public void InvalidMeshWeightsArePreservedForStrictValidation(string fault)
    {
        float[] weights = fault switch { "short" => [.5f], "long" => [.5f, .25f, .75f], _ => [.5f, float.NaN] };
        var source = new SceneMesh("mesh", [Triangle("static", []),
            Triangle("full", [Target("zero", Vector3.UnitX), Target("one", Vector3.UnitY)])], morphWeights: weights);
        var token = TestContext.Current.CancellationToken;
        var completed = SceneMorphDomains.CompleteTrailingTargets(source, token);
        Assert.Equal(weights, completed.MorphWeights);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(completed), token));
    }

    /// <summary>The full mesh weight vector deforms authored ordinals while completed targets keep static and short surfaces still.</summary>
    [Fact]
    public void CompletedTargetsPreserveStaticAndAuthoredRestAndClipPoses()
    {
        var source = new SceneMesh("mesh", [Triangle("static", []),
            Triangle("short", [Target("short zero", 3 * Vector3.UnitX)]),
            Triangle("full", [Target("full zero", Vector3.UnitX), Target("full one", 2 * Vector3.UnitY)])],
            morphWeights: [.25f, .5f]);
        var token = TestContext.Current.CancellationToken;
        var completed = SceneMorphDomains.CompleteTrailingTargets(source, token);
        var document = Document(completed, [new("clip", [new SceneMorphTrack(0, 2, [0, 2], [0, 0, 1, 1])])]);
        SceneValidation.Validate(document, token);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateRest(pose, token);
        Assert.Equal([.25f, .5f], pose.GetMorphWeights(0).ToArray());
        AssertPositions(pose, source, [Vector3.Zero, new(.75f, 0, 0), new(.25f, 1, 0)]);
        evaluator.EvaluateClip(pose, 0, 1, token);
        Assert.Equal([.5f, .5f], pose.GetMorphWeights(0).ToArray());
        AssertPositions(pose, source, [Vector3.Zero, new(1.5f, 0, 0), new(.5f, 1, 0)]);
        evaluator.EvaluateRest(pose, token);
        AssertPositions(pose, source, [Vector3.Zero, new(.75f, 0, 0), new(.25f, 1, 0)]);
    }

    /// <summary>Checks every original vertex against independently specified per-primitive morph offsets.</summary>
    private static void AssertPositions(ScenePoseWorkspace pose, SceneMesh source, Vector3[] offsets)
    {
        for (var index = 0; index < source.Primitives.Count; index++)
            Assert.Equal(source.Primitives[index].Vertices.Select(vertex => vertex.Position + offsets[index]),
                pose.GetWorldPositions(index).ToArray());
    }

    /// <summary>Builds a repeated uniform displacement without introducing an identity derived from its label.</summary>
    private static SceneMorphTarget Target(string name, Vector3 delta) => new(name, Enumerable.Repeat(delta, 3));

    /// <summary>Builds an indexed triangle with authored tangents available for direction-domain validation.</summary>
    private static ScenePrimitive Triangle(string name, SceneMorphTarget[] targets) => new(name,
        [new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
         new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
         new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)], [0, 1, 2], morphTargets: targets,
        tangents: new SceneTangents(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 3)));

    /// <summary>Includes coincident unused geometry, repeated triangles, skin slots, two extra UV sets and scoped metadata.</summary>
    private static ScenePrimitive DetailedPrimitive(SceneMorphTarget target) => new("authored primitive",
        [new(Vector3.Zero, Vector3.UnitZ, new(.2f, .3f, .4f, .5f), new(.1f, .2f)),
         new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
         new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY),
         new(Vector3.Zero, Vector3.UnitZ, Vector4.One, new(2, 3))], [2, 0, 1, 1, 0, 2],
        materialIndex: 0, colorEncoding: SceneColorEncoding.UnsignedShortNormalized, morphTargets: [target],
        extrasJson: "{\"primitive\":23}",
        skinInfluences: new SceneSkinInfluences(2, [0, 1, 0, 1, 0, 1, 0, 1], [.25f, .75f, .5f, .5f, 0, 1, 1, 0]),
        tangents: new SceneTangents([new(1, 0, 0, 1), new(1, 0, 0, -1), new(1, 0, 0, 1), new(1, 0, 0, -1)]),
        additionalTextureCoordinates: [new([Vector2.Zero, Vector2.UnitX, Vector2.UnitY, new(2, 3)]),
            new([new(-1, 2), new(3, 4), new(5, 6), new(7, 8)])]);

    /// <summary>Places the mesh once with a valid material domain and optional morph animation.</summary>
    private static ModelDocument Document(SceneMesh mesh, SceneAnimation[]? animations = null) => new(
        "fixture", "morph domains", [new("scene", [0])], [new("node", Matrix4x4.Identity, meshIndex: 0)],
        [mesh], materials: [new("material", Vector4.One)], animations: animations);
}
