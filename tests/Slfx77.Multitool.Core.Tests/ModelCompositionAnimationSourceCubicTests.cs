// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks source cubic channels through real placement rebasing without copying or synthesizing their payloads.</summary>
public sealed class ModelCompositionAnimationSourceCubicTests
{
    /// <summary>
    ///     Transform and morph targets rebase independently while exact keys, parameters and explicit endpoint buffers
    ///     remain shared.
    /// </summary>
    [Fact]
    public void CompositionSharesHermiteAndTbcPayloadsForTransformAndMorphTargets()
    {
        var source = SceneAnimationSourceCubicTestModel.Create();
        var composed = ModelSceneComposer.Compose("two placements",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        foreach (var placement in composed.Placements)
        {
            for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
            {
                var original = source.Animations[clipIndex];
                var output = composed.Document.Animations[placement.AnimationOffset + clipIndex];
                var transform = Assert.Single(output.TransformTracks);
                var sourceTransform = original.TransformTracks[0];
                Assert.Equal(placement.NodeOffset, transform.NodeIndex);
                Assert.Equal(sourceTransform.Property, transform.Property);
                Assert.Equal(sourceTransform.Interpolation, transform.Interpolation);
                Assert.Same(sourceTransform.Times, transform.Times);
                Assert.Same(sourceTransform.Values, transform.Values);
                Assert.Same(sourceTransform.TbcParameters, transform.TbcParameters);
                Assert.Same(sourceTransform.TbcEndpoints, transform.TbcEndpoints);
                var morph = Assert.Single(output.MorphTracks);
                var sourceMorph = original.MorphTracks[0];
                Assert.Equal(placement.NodeOffset, morph.NodeIndex);
                Assert.Equal(1, morph.TargetCount);
                Assert.Equal(sourceMorph.Interpolation, morph.Interpolation);
                Assert.Same(sourceMorph.Times, morph.Times);
                Assert.Same(sourceMorph.Weights, morph.Weights);
                Assert.Same(sourceMorph.TbcParameters, morph.TbcParameters);
                Assert.Same(sourceMorph.TbcEndpoints, morph.TbcEndpoints);
            }

            var outputTbc = composed.Document.Animations[placement.AnimationOffset + 1];
            Assert.Equal(3, outputTbc.TransformTracks[0].TbcEndpoints!.StartOutgoing.Count);
            Assert.Single(outputTbc.MorphTracks[0].TbcEndpoints!.StartOutgoing);
            Assert.Null(composed.Document.Animations[placement.AnimationOffset + 2].MorphTracks[0].TbcEndpoints);
        }

        Assert.NotEqual(composed.Placements[0].NodeOffset, composed.Placements[1].NodeOffset);
        Assert.All(source.Animations, clip =>
        {
            Assert.Equal(0, clip.TransformTracks[0].NodeIndex);
            Assert.Equal(0, clip.MorphTracks[0].NodeIndex);
        });
    }
}
