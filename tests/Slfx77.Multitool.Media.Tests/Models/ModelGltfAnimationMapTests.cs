// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source clip identity through prepared geometry, pointer insertion and actual encoded metadata.</summary>
public sealed class ModelGltfAnimationMapTests
{
    private const string TemporaryDirectoryPrefix = "multitool-animation-map-";
    private static readonly int?[] ExpectedPreparedClips = [null, null, null, 0, 1];
    private static readonly int?[] ExpectedOutputClips = [null, 0, null, 1, 2];
    private static readonly int[] ExpectedPropertySources = [1, 4];
    private static readonly int?[] ExpectedPreparedUnion = [null, null, 0, null, 1, null];
    private static readonly int?[] ExpectedOutputUnion = [null, 0, 1, null, 2, 3];
    private static readonly int[][] InvalidPreparedSources = [[1, 1], [2, 1], [-1], [3]];
    private static readonly int[] InvalidPointerSources = [-1, 3];

    /// <summary>
    ///     Duplicate names cannot conflate metadata, pointer-only, geometry-only and combined clips at either lowering
    ///     stage.
    /// </summary>
    /// <param name="singleton">Whether the geometry-only clip uses ordinary singleton matrix factoring.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EncodedClipsFollowThePreparedAndFinalSourceMaps(bool singleton)
    {
        var token = TestContext.Current.CancellationToken;
        var componentNode = singleton ? 1 : 0;
        var geometry = singleton
            ? new SceneAnimation("same", [], matrixTracks:
                [
                    new SceneMatrixTrack(0, [0], [Matrix4x4.CreateTranslation(4, 0, 0)],
                        SceneMatrixInterpolation.LinearClamped)
                ],
                durationSeconds: 2, events: [new SceneAnimationEvent(0, "source 3")])
            : new SceneAnimation("same", [], transformTracks: [Translation(4)],
                events: [new SceneAnimationEvent(0, "source 3")]);
        var source = Document([
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "source 0")]),
            new SceneAnimation("same", [], propertyTracks: [Alpha(.2f, .4f)],
                events: [new SceneAnimationEvent(0, "source 1")]),
            new SceneAnimation("same", [], events: [new SceneAnimationEvent(0, "source 2")]),
            geometry,
            new SceneAnimation("same", [], transformTracks: [Translation(8, componentNode)],
                propertyTracks: [Alpha(.6f, .8f), Visibility()],
                events: [new SceneAnimationEvent(0, "source 4")])
        ]);
        var writer = new ModelGlbWriter();
        var environment = Assert.IsType<ModelGlbEnvironment>(
            await writer.PreflightAsync(new Dictionary<string, string>(), token));
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var prepared = ModelGltfLowering.Apply(plan, environment.MaximumImageWorkingBytes, token);
        var map = prepared.AnimationMap;
        Assert.Equal(5, map.SourceCount);
        Assert.Equal(2, map.PreparedCount);
        Assert.Equal(3, map.OutputCount);
        Assert.Equal(ExpectedPreparedClips, Enumerable.Range(0, 5).Select(map.PreparedIndex));
        Assert.Equal(ExpectedOutputClips, Enumerable.Range(0, 5).Select(map.OutputIndex));
        map.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count);
        Assert.Equal(ExpectedPropertySources,
            prepared.PropertyChannels.Select(static channel => channel.SourceAnimation));
        Assert.Equal(4, Assert.Single(prepared.VisibilityChannels).SourceAnimation);

        var directory = Directory.CreateTempSubdirectory(TemporaryDirectoryPrefix).FullName;
        try
        {
            var path = Path.Combine(directory, "mapped.glb");
            var result = await writer.WriteAsync(new ModelWriteRequest(plan, path), token);
            Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
            var graph = ModelRoot.Load(path);
            map.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count,
                graph.LogicalAnimations.Count);
            Assert.Equal(3, graph.LogicalAnimations.Count);
            Assert.All(graph.LogicalAnimations, static clip => Assert.Equal("same", clip.Name));
            var pointerOnly = graph.LogicalAnimations[0];
            Assert.Equal(PropertyPath.pointer, Assert.Single(pointerOnly.Channels).TargetNodePath);
            Assert.InRange(AlphaSampler(pointerOnly).CreateCurveSampler().GetPoint(1).W, .299999f, .300001f);
            var geometryOnly = graph.LogicalAnimations[1];
            Assert.DoesNotContain(geometryOnly.Channels,
                static channel => channel.TargetNodePath == PropertyPath.pointer);
            Assert.InRange(graph.LogicalNodes[0].GetWorldMatrix(geometryOnly, 1).Translation.X,
                singleton ? 3.99999f : 1.99999f, singleton ? 4.00001f : 2.00001f);
            var combined = graph.LogicalAnimations[2];
            Assert.Equal(2, combined.Channels.Count(static channel => channel.TargetNodePath == PropertyPath.pointer));
            Assert.InRange(AlphaSampler(combined).CreateCurveSampler().GetPoint(1).W, .699999f, .700001f);
            var translation = Assert.Single(combined.Channels,
                static channel => channel.TargetNodePath == PropertyPath.translation);
            Assert.Same(graph.LogicalNodes[componentNode], translation.TargetNode);
            Assert.InRange(graph.LogicalNodes[componentNode].GetWorldMatrix(combined, 1).Translation.X, 3.99999f,
                4.00001f);
            var json = JsonNode.Parse(graph.GetJsonPreview())!;
            var metadata = json["extras"]!["multitoolAnimationMetadata"]!["clips"]!.AsArray();
            Assert.Equal(source.Animations.Count, metadata.Count);
            for (var index = 0; index < source.Animations.Count; index++)
            {
                var row = metadata[index]!;
                Assert.Equal(index, row["sourceAnimation"]!.GetValue<int>());
                Assert.Equal(map.OutputIndex(index), row["outputAnimation"]?.GetValue<int>());
                Assert.Equal("source " + index, row["events"]![0]!["text"]!.GetValue<string>());
            }

            if (singleton)
            {
                var retained =
                    Assert.Single(json["extras"]![ModelGltfSingletonMatrixMetadata.ExtrasName]!["clips"]!.AsArray())!;
                Assert.Equal(3, retained["clip"]!.GetValue<int>());
                Assert.Equal(map.OutputIndex(3), retained["animation"]!.GetValue<int>());
            }
        }
        finally
        {
            DeleteTestDirectory(directory);
        }

        Assert.Same(geometry, source.Animations[3]);
        Assert.Equal(5, source.Animations.Count);
    }

    /// <summary>Overlapping and repeated pointers use source order, and later caller edits cannot change either frozen map.</summary>
    [Fact]
    public void PointerUnionAndPreparedOrderRemainIndependentOfCallerArrays()
    {
        int[] prepared = [2, 4];
        int[] pointers = [4, 1, 1, 5];
        var map = ModelGltfAnimationMap.Create(6, prepared, pointers, TestContext.Current.CancellationToken);
        prepared[0] = 0;
        pointers[1] = 0;
        Assert.Equal(ExpectedPreparedUnion, Enumerable.Range(0, 6).Select(map.PreparedIndex));
        Assert.Equal(ExpectedOutputUnion, Enumerable.Range(0, 6).Select(map.OutputIndex));
        Assert.Equal(2, map.PreparedCount);
        Assert.Equal(4, map.OutputCount);
        map.RequireCounts(6, 2, 4);
    }

    /// <summary>Malformed source ordinals and mismatched stage counts fail instead of silently renumbering clips.</summary>
    [Fact]
    public void InvalidOrdinalsOrderAndStageCountsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<ArgumentNullException>(() => ModelGltfAnimationMap.Create(3, null!, [], token));
        Assert.Throws<ArgumentNullException>(() => ModelGltfAnimationMap.Create(3, [], null!, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfAnimationMap.Create(-1, [], [], token));
        foreach (var prepared in InvalidPreparedSources)
        {
            Assert.Throws<ArgumentException>(() => ModelGltfAnimationMap.Create(3, prepared, [], token));
        }

        foreach (var pointer in InvalidPointerSources)
        {
            Assert.Throws<ArgumentException>(() => ModelGltfAnimationMap.Create(3, [], [pointer], token));
        }

        var map = ModelGltfAnimationMap.Create(3, [1], [2], token);
        Assert.Throws<ArgumentOutOfRangeException>(() => map.PreparedIndex(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.OutputIndex(3));
        Assert.Throws<InvalidDataException>(() => map.RequireCounts(4, 1));
        Assert.Throws<InvalidDataException>(() => map.RequireCounts(3, 2));
        Assert.Throws<InvalidDataException>(() => map.RequireCounts(3, 1, 1));
    }

    /// <summary>Both source allocation and repeated pointer traversal obey the explicit finite work ceiling.</summary>
    [Fact]
    public void SourceAndPointerVisitCeilingsRemainBounded()
    {
        var token = TestContext.Current.CancellationToken;
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimationMap.Create(1_048_577, [], [], token));
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimationMap.Create(1, [0, 0], [], token));
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfAnimationMap.Create(1, [], Enumerable.Repeat(0, 1_048_577), token));
        var empty = ModelGltfAnimationMap.Create(0, [], [], token);
        empty.RequireCounts(0, 0, 0);
        Assert.Equal(0, empty.OutputCount);
    }

    /// <summary>Cancellation before creation and during pointer enumeration cannot publish partially populated maps.</summary>
    [Fact]
    public void CancellationBeforeAndDuringEnumerationIsObserved()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            ModelGltfAnimationMap.Create(1, [0], [], canceled.Token)).CancellationToken);
        using var during = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Assert.Equal(during.Token, Assert.Throws<OperationCanceledException>(() =>
            ModelGltfAnimationMap.Create(2, [], CancelingPointers(during), during.Token)).CancellationToken);
    }

    /// <summary>A raw Granny 2 clip receives explicit prepared and final identities instead of becoming omitted metadata.</summary>
    [Fact]
    public async Task SourceOnlyRawGranny2CannotBecomeAnOmittedSupportedClip()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 1, 0, 0]), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.Translation |
                                                                  SceneGranny2TransformComponents.Rotation |
                                                                  SceneGranny2TransformComponents.ScaleShear,
            SceneGranny2Precision.Pc53);
        var source = Document([new SceneAnimation("source only", [], matrixTracks: [new SceneMatrixTrack(0, raw)])],
            rest);
        SceneValidation.ValidateStructure(source, token);
        var writer = new ModelGlbWriter();
        var environment = Assert.IsType<ModelGlbEnvironment>(
            await writer.PreflightAsync(new Dictionary<string, string>(), token));
        var plan = Assert.IsType<ModelGlbPlan>(writer.Plan(source, environment, new ModelConvertOptions(), token));
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        var prepared = ModelGltfLowering.Apply(plan, environment.MaximumImageWorkingBytes, token);
        prepared.AnimationMap.RequireCounts(1, 1, 1);
        Assert.Equal(0, prepared.AnimationMap.PreparedIndex(0));
        Assert.Equal(0, prepared.AnimationMap.OutputIndex(0));
        var clip = Assert.Single(prepared.Document.Animations);
        Assert.NotEmpty(clip.TransformTracks);
        Assert.Equal(0, prepared.Fidelity.PendingCount);
        // The clip is no longer proved per clip; the document's saved-pose row is planned for the saved-file check.
        Assert.DoesNotContain(prepared.Fidelity.Rows, static row => row.FeatureId.StartsWith(
            "transform/granny2-animated-", StringComparison.Ordinal));
        var savedPose = Assert.Single(prepared.Fidelity.Rows,
            static row => row.FeatureId == ModelGlbSavedPoseFidelity.FeatureId);
        Assert.Equal(ModelGlbSavedPoseFidelity.PlannedReason, savedPose.ReasonCode);
        Assert.Same(raw, Assert.Single(source.Animations[0].MatrixTracks).Granny2Srt);
    }

    /// <summary>Cancels between two otherwise valid pointer entries.</summary>
    /// <param name="cancellation">Cancellation observed by the map builder.</param>
    /// <returns>A partially traversable sequence.</returns>
    private static IEnumerable<int> CancelingPointers(CancellationTokenSource cancellation)
    {
        yield return 0;
        cancellation.Cancel();
        yield return 1;
    }

    /// <summary>Deletes only a resolved direct child of the system temporary directory carrying this fixture's prefix.</summary>
    /// <param name="directory">The unique temporary directory created by this test invocation.</param>
    /// <exception cref="InvalidOperationException">The resolved path does not match this fixture's temporary ownership.</exception>
    private static void DeleteTestDirectory(string directory)
    {
        var resolved = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var temporaryRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()));
        if (!string.Equals(Path.GetDirectoryName(resolved), temporaryRoot, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith(TemporaryDirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The animation map test does not own this temporary directory.");
        }

        Directory.Delete(resolved, true);
    }

    /// <summary>Finds the unique numeric alpha pointer independently of any adjacent visibility channel.</summary>
    /// <param name="animation">An encoded animation containing one material alpha curve.</param>
    /// <returns>The encoded four-component material sampler.</returns>
    private static IAnimationSampler<Vector4> AlphaSampler(Animation animation)
    {
        var channel = Assert.Single(animation.Channels, static channel =>
            channel.TargetPointerPath == "/materials/0/pbrMetallicRoughness/baseColorFactor");
        return Assert.IsAssignableFrom<IAnimationSampler<Vector4>>(channel.GetSamplerOrNull<Vector4>());
    }

    /// <summary>Creates a distinct ordinary translation whose midpoint identifies its source clip.</summary>
    /// <param name="end">Final X translation at two seconds.</param>
    /// <param name="nodeIndex">The actual ordinary node, independent of any node factored by another clip.</param>
    /// <returns>The authored translation channel.</returns>
    private static SceneTransformTrack Translation(float end, int nodeIndex = 0)
    {
        return new SceneTransformTrack(nodeIndex, SceneTransformProperty.Translation, [0, 2], [0, 0, 0, end, 0, 0]);
    }

    /// <summary>Creates a material alpha curve whose midpoint identifies the pointer source clip.</summary>
    /// <param name="first">Initial alpha.</param>
    /// <param name="last">Final alpha.</param>
    /// <returns>The authored alpha pointer.</returns>
    private static ScenePropertyTrack Alpha(float first, float last)
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.MaterialAlpha, 0),
            new SceneCurve(1, [0, 2], [first, last]));
    }

    /// <summary>Supplies a second pointer kind on a clip that also retains geometry playback.</summary>
    /// <returns>A supported boolean node visibility controller.</returns>
    private static ScenePropertyTrack Visibility()
    {
        return new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
            new SceneCurve(1, [0, 2], [1, 0], SceneInterpolation.Step));
    }

    /// <summary>Creates drawable geometry, a used blend material and explicit coordinates without obscuring clip identity.</summary>
    /// <param name="clips">The original ordered source animations.</param>
    /// <param name="rawRest">Optional retained native rest on node zero for a structurally valid raw Granny 2 source.</param>
    /// <returns>An independently owned writer fixture with a separate ordinary component target.</returns>
    private static ModelDocument Document(SceneAnimation[] clips, SceneGranny2Frame? rawRest = null)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var node = rawRest is { } retained
            ? new SceneNode("node", retained, meshIndex: 0)
            : new SceneNode("node", identity, meshIndex: 0);
        return new ModelDocument("synthetic", "clip identity", [new SceneDefinition("scene", [0, 1])],
            [node, new SceneNode("component", identity)],
            [new SceneMesh("mesh", [new ScenePrimitive("triangle", vertices, [0, 1, 2], 0)])],
            [new SceneMaterial("material", Vector4.One, alphaMode: SceneAlphaMode.Blend)], animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }
}
