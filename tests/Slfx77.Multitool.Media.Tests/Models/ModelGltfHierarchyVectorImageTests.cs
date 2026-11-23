// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks narrowed ordinary translation proofs against both actual source and encoded samplers.</summary>
public sealed class ModelGltfHierarchyVectorImageTests
{
    /// <summary>Key points and adjacent stored-time windows avoid the unrelated complete-segment rounding floor.</summary>
    [Fact]
    public void LargeAsymmetricTranslationWindowsRetainExactKeysAndEncloseBothSamplers()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [.125f, .875f];
        float[] values = [1024, -4096, 8192, 1024.125f, -4096.25f, 8192.5f];
        var node = new SceneNode("translation", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, times, values);
        var clip = new SceneAnimation("original translation", [], transformTracks: [track], durationSeconds: 1);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var complete = ModelGltfHierarchyTrsLocals.Enclose(node, [track], written, null, times[0], times[1], token);
        var source = new ModelDocument("fixture", "translation images", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(source, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var sampler = Assert.Single(animation.Channels).GetTranslationSampler();
        var keys = sampler.GetLinearKeys().ToArray();
        Assert.Equal(times, keys.Select(static key => key.Key));
        Assert.Equal(values, keys.SelectMany(static key => new[] { key.Value.X, key.Value.Y, key.Value.Z }));
        var evaluator = new ScenePoseEvaluator(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        (float First, float Last, bool RequireTightBound)[] windows =
        [
            (times[0], times[0], true), (times[0], MathF.BitIncrement(times[0]), false),
            (.5f, .5f, true), (MathF.BitDecrement(times[1]), times[1], false)
        ];
        foreach (var window in windows)
        {
            var proof = ModelGltfHierarchyTrsLocals.Enclose(node, [track], written, null, window.First, window.Last,
                token);
            for (var lane = 12; lane < 15; lane++)
            {
                var limit = complete.MaximumLocalComponentErrors[lane];
                if (window.RequireTightBound)
                {
                    limit /= 10;
                }

                Assert.True(proof.MaximumLocalComponentErrors[lane] <= limit,
                    $"Translation lane {lane} over {window}: {proof.MaximumLocalComponentErrors[lane]:R} versus {limit:R}.");
            }

            float[] samples = [window.First, (float)(((double)window.First + window.Last) / 2), window.Last];
            foreach (var seconds in samples)
            {
                evaluator.EvaluateClip(pose, 0, seconds, token);
                var original = pose.LocalMatrices.Span[0];
                var encoded = graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Matrix;
                Check(original, proof.SourceLocal);
                Check(encoded, Assert.Single(proof.DestinationFactors));
                for (var lane = 0; lane < 3; lane++)
                {
                    Assert.InRange(Math.Abs((double)original[3, lane] - encoded[3, lane]),
                        0, proof.MaximumLocalComponentErrors[12 + lane]);
                }
            }
        }

        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
        Assert.Same(track, Assert.Single(clip.TransformTracks));
    }

    /// <summary>Optional image tightening cannot admit an overflowing difference-form Lerp at a finite midpoint.</summary>
    [Fact]
    public void OppositeMaximumTranslationsPreserveOriginalFiniteDomainRefusal()
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("overflow", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            [-float.MaxValue, 0, 0, float.MaxValue, 0, 0]);
        var clip = new SceneAnimation("overflow", [], transformTracks: [track], durationSeconds: 1);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfHierarchyTrsLocals.Enclose(node, [track], written, null, .5f, .5f, token));
        Assert.Equal(-float.MaxValue, track.Values[0]);
        Assert.Equal(float.MaxValue, track.Values[3]);
    }

    /// <summary>Checks every actual affine component against the corresponding complete runtime enclosure.</summary>
    private static void Check(Matrix4x4 actual, SceneAffineMatrixEnvelope envelope)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var lane = envelope.Components[row * 4 + column];
                Assert.InRange(actual[row, column], lane.Low, lane.High);
            }
        }
    }
}
