// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks timestamp storage sharing through actual GLB encoding, without changing channel identities.</summary>
public sealed class SceneGltfAnimationInputTests
{
    /// <summary>Ordinary and property-aware writers share equal times across clips and different interpolation modes.</summary>
    /// <param name="writer">Whether to publish through the registered writer, including visibility channels.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedTimesRetainChannelsAndStoredValues(bool writer)
    {
        var source = Document(writer);
        var token = TestContext.Current.CancellationToken;
        byte[] bytes;
        if (writer)
        {
            var folder = Directory.CreateTempSubdirectory("mt-time-sharing-");
            try
            {
                var registry = new ModelWriterRegistry([new ModelGlbWriter()]);
                var options = new ModelConvertOptions();
                var environment = await registry.PreflightAsync(options, token);
                var plan = registry.Plan(source, environment, options, token);
                var path = Path.Combine(folder.FullName, "model.glb");
                var result = await registry.WriteAsync(new ModelWriteRequest(plan, path), token);
                Assert.Equal(ModelItemOutcome.Converted, result.Outcome);
                bytes = await File.ReadAllBytesAsync(path, token);
            }
            finally
            {
                DeleteOwnedFolder(folder.FullName);
            }
        }
        else
        {
            bytes = GlbImportFixture.Encode(source);
        }

        var graph = ModelRoot.ParseGLB(bytes);
        var json = Json(bytes);
        var inputs = json["animations"]!.AsArray()
            .SelectMany(clip => clip!["samplers"]!.AsArray())
            .Select(sampler => sampler!["input"]!.GetValue<int>()).ToArray();
        Assert.Equal(writer ? 6 : 4, inputs.Length);
        Assert.Equal(inputs.Length, inputs.Distinct().Count());
        Assert.Single(inputs.Select(input => json["accessors"]![input]!["bufferView"]!.GetValue<int>()).Distinct());
        Assert.All(inputs, input => Assert.Equal(new[] { 0, .5f, 1 }, graph.LogicalAccessors[input].AsScalarArray()));
        Assert.Equal(2, graph.LogicalAnimations.Count);
        Assert.All(graph.LogicalAnimations, clip => Assert.Equal("same name", clip.Name));
        var interpolations = json["animations"]!.AsArray()
            .SelectMany(clip => clip!["samplers"]!.AsArray())
            .Select(sampler => sampler!["interpolation"]?.GetValue<string>() ?? "LINEAR").ToArray();
        Assert.Contains("LINEAR", interpolations);
        Assert.Contains("STEP", interpolations);
        Assert.Contains("CUBICSPLINE", interpolations);
        // Morph channels are emitted first, followed by the source transform and optional visibility.
        var firstSamplers = json["animations"]![0]!["samplers"]!;
        var translationOutput = firstSamplers[1]!["output"]!.GetValue<int>();
        Assert.Equal(new[] { Vector3.Zero, Vector3.UnitX, new Vector3(2, 0, 0) },
            graph.LogicalAccessors[translationOutput].AsVector3Array());
        var secondSamplers = json["animations"]![1]!["samplers"]!;
        var cubicOutput = secondSamplers[1]!["output"]!.GetValue<int>();
        Assert.Equal(new[]
            {
                Vector3.Zero, Vector3.One, Vector3.Zero,
                Vector3.Zero, new Vector3(2), Vector3.Zero, Vector3.Zero, Vector3.One, Vector3.Zero
            },
            graph.LogicalAccessors[cubicOutput].AsVector3Array());
    }

    /// <summary>Sharing saves exactly the repeated binary times and leaves no orphan views or changed sampler identity.</summary>
    [Fact]
    public void EncodedBinarySavingsEqualRepeatedTimestampBytes()
    {
        var baseline = RepeatedChannels(false);
        var shared = RepeatedChannels(true);
        Assert.Equal(baseline.LogicalAccessors.Count, shared.LogicalAccessors.Count);
        Assert.Equal(8, shared.LogicalAccessors.Count);
        Assert.Equal(8, baseline.LogicalBufferViews.Count);
        Assert.Equal(5, shared.LogicalBufferViews.Count);
        Assert.All(shared.LogicalBufferViews, view =>
            Assert.Contains(shared.LogicalAccessors, accessor => ReferenceEquals(accessor.SourceBufferView, view)));
        var original = baseline.WriteGLB().ToArray();
        var optimized = shared.WriteGLB().ToArray();
        Assert.Equal(3 * 3 * sizeof(float), BinBytes(original) - BinBytes(optimized));
        var restored = ModelRoot.ParseGLB(optimized);
        for (var index = 0; index < baseline.LogicalAccessors.Count; index++)
        {
            Assert.Equal(baseline.LogicalAccessors[index].SourceBufferView.Content.ToArray(),
                restored.LogicalAccessors[index].SourceBufferView.Content.ToArray());
        }

        Assert.Null(shared.AnimationInputBufferFactory);
    }

    /// <summary>Equal endpoints/counts are insufficient, and signed zero retains its exact storage identity.</summary>
    [Fact]
    public void CompleteFloatBitsAndCountDetermineSharing()
    {
        var model = ModelRoot.CreateModel();
        using var scope = new SceneGltfAnimationInputs(model, TestContext.Current.CancellationToken);
        var factory = model.AnimationInputBufferFactory!;
        var original = factory(new[] { 0, .5f, 1 });
        Assert.Same(original, factory(new[] { 0, .5f, 1 }));
        Assert.NotSame(original, factory(new[] { 0, MathF.BitIncrement(.5f), 1 }));
        Assert.NotSame(original, factory(new float[] { 0, 1 }));
        Assert.NotSame(original, factory(new[] { BitConverter.Int32BitsToSingle(int.MinValue), .5f, 1 }));
        Assert.Equal(4, model.LogicalBufferViews.Count);
    }

    /// <summary>Source edits do not mutate encoded storage; cancellation on a cache hit allocates nothing.</summary>
    [Fact]
    public void PoolOwnsBytesAndCancelsHitsThenRestoresPriorFactory()
    {
        var model = ModelRoot.CreateModel();
        Func<IReadOnlyList<float>, BufferView> previous = _ => throw new InvalidOperationException("prior factory");
        model.AnimationInputBufferFactory = previous;
        using var cancellation = new CancellationTokenSource();
        using (var scope = new SceneGltfAnimationInputs(model, cancellation.Token))
        {
            var times = new[] { 0, .5f, 1 };
            var view = model.AnimationInputBufferFactory(times);
            times[1] = .25f;
            Assert.Equal(BitConverter.SingleToInt32Bits(.5f),
                BinaryPrimitives.ReadInt32LittleEndian(view.Content.AsSpan()[4..]));
            cancellation.Cancel();
            Assert.Throws<OperationCanceledException>(() => model.AnimationInputBufferFactory(new[] { 0, .5f, 1 }));
            Assert.Single(model.LogicalBufferViews);
        }

        Assert.Same(previous, model.AnimationInputBufferFactory);
    }

    /// <summary>A custom factory cannot attach another graph's storage or an invalid binary layout.</summary>
    /// <param name="invalid">The violated view ownership or layout rule.</param>
    [Theory]
    [InlineData("foreign")]
    [InlineData("length")]
    [InlineData("stride")]
    [InlineData("target")]
    [InlineData("null")]
    public void InvalidFactoryViewFailsBeforeAccessorAllocation(string invalid)
    {
        var model = ModelRoot.CreateModel();
        var view = invalid switch
        {
            "foreign" => ModelRoot.CreateModel().CreateBufferView(8),
            "length" => model.CreateBufferView(4),
            "stride" => model.CreateBufferView(8, 4),
            "target" => model.CreateBufferView(8, target: BufferMode.ARRAY_BUFFER),
            _ => null
        };
        model.AnimationInputBufferFactory = _ => view!;
        var animation = model.CreateAnimation("invalid factory");
        var node = model.UseScene("scene").CreateNode("node");
        Assert.ThrowsAny<ArgumentException>(() => animation.CreateTranslationChannel(node,
            new Dictionary<float, Vector3> { [0] = Vector3.Zero, [1] = Vector3.One }));
        Assert.Empty(model.LogicalAccessors);
    }

    /// <summary>Creates four standard channels with identical timestamps and independent values.</summary>
    /// <param name="share">Whether to use the shared builder's temporary timestamp factory.</param>
    /// <returns>A graph with separate accessor identities and optionally shared input bytes.</returns>
    private static ModelRoot RepeatedChannels(bool share)
    {
        var model = ModelRoot.CreateModel();
        using var scope = share ? new SceneGltfAnimationInputs(model, TestContext.Current.CancellationToken) : null;
        var scene = model.UseScene("scene");
        var animation = model.CreateAnimation("clip");
        for (var index = 0; index < 4; index++)
        {
            animation.CreateTranslationChannel(scene.CreateNode("node"),
                new Dictionary<float, Vector3> { [0] = new(index), [.5f] = new(index + 1), [1] = new(index + 2) });
        }

        return model;
    }

    /// <summary>Builds independent clips with shared times and complete morph, cubic and optional visibility channels.</summary>
    /// <param name="visibility">Includes a property channel to exercise the model writer's alternate emission path.</param>
    /// <returns>A valid triangle scene containing no lossy conversion requirement.</returns>
    private static ModelDocument Document(bool visibility)
    {
        var times = new[] { 0, .5f, 1 };
        var visible = visibility
            ? new[]
            {
                new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
                    new SceneCurve(1, times, [1, 0, 1], SceneInterpolation.Step))
            }
            : [];
        return new ModelDocument("fixture", "shared animation times", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0)],
            [GlbImportFixture.Mesh(weights: [0, 0])], [new SceneMaterial("surface", Vector4.One)], animations:
            [
                new SceneAnimation("same name", [new SceneMorphTrack(0, 2, times, [0, 0, 1, 0, 0, 1])],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Translation, times,
                            [0, 0, 0, 1, 0, 0, 2, 0, 0])
                    ], propertyTracks: visible),
                new SceneAnimation("same name",
                    [new SceneMorphTrack(0, 2, times, [0, 0, .5f, .5f, 1, 1], SceneInterpolation.Step)],
                    transformTracks:
                    [
                        new SceneTransformTrack(0, SceneTransformProperty.Scale, times,
                            [0, 0, 0, 1, 1, 1, 0, 0, 0, 0, 0, 0, 2, 2, 2, 0, 0, 0, 0, 0, 0, 1, 1, 1, 0, 0, 0],
                            SceneInterpolation.CubicSpline)
                    ], propertyTracks: visible)
            ]);
    }

    /// <summary>Reads the actual encoded JSON chunk.</summary>
    /// <param name="bytes">A complete GLB emitted by the maintained writer.</param>
    /// <returns>The independent parsed metadata tree.</returns>
    private static JsonObject Json(byte[] bytes)
    {
        return JsonNode.Parse(bytes.AsSpan(20, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))))!.AsObject();
    }

    /// <summary>Reads the encoded binary chunk length independently of schema allocation counts.</summary>
    /// <param name="bytes">A GLB with JSON followed by BIN.</param>
    /// <returns>The complete binary payload length.</returns>
    private static int BinBytes(byte[] bytes)
    {
        return BinaryPrimitives.ReadInt32LittleEndian(
            bytes.AsSpan(20 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(12))));
    }

    /// <summary>Removes only the unique temporary directory created by this test.</summary>
    /// <param name="path">The owned test directory.</param>
    private static void DeleteOwnedFolder(string path)
    {
        var resolved = Path.GetFullPath(path);
        var root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) +
                   Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(resolved).StartsWith("mt-time-sharing-", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Unexpected animation test directory.");
        }

        Directory.Delete(resolved, true);
    }
}
