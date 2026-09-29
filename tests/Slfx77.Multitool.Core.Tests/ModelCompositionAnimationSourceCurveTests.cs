// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source channels through placement rebasing and existing bounded row admission.</summary>
public sealed class ModelCompositionAnimationSourceCurveTests
{
    /// <summary>
    ///     Rebased spline tracks share exact immutable source controls and retain fallback values independently from
    ///     their curves.
    /// </summary>
    [Fact]
    public void CompositionSharesQuantizedAndFloatCurvePayloadsWithoutRetiming()
    {
        var source = SceneAnimationSourceCurveTestModel.CreateWithSplines();
        var result = Compose(source);
        foreach (var placement in result.Placements)
        {
            var output = result.Document.Animations[placement.AnimationOffset].TransformTracks;
            for (var index = 3; index < 5; index++)
            {
                var original = source.Animations[0].TransformTracks[index];
                var rebased = output[index];
                Assert.Equal(original.NodeIndex + placement.NodeOffset, rebased.NodeIndex);
                Assert.Equal(SceneInterpolation.BSpline, rebased.Interpolation);
                Assert.Equal(SceneAnimationChannelState.Keyed, rebased.State);
                Assert.Same(original.Spline, rebased.Spline);
                Assert.Same(original.Spline!.ControlPoints, rebased.Spline!.ControlPoints);
                Assert.Same(original.Spline.QuantizedControlPoints, rebased.Spline.QuantizedControlPoints);
                Assert.Same(original.StaticValue, rebased.StaticValue);
                Assert.Same(original.Clock, rebased.Clock);
                Assert.Empty(rebased.Times);
                Assert.Empty(rebased.Values);
            }
        }

        var quantized = source.Animations[0].TransformTracks[3].Spline!;
        Assert.Equal(short.MinValue, quantized.QuantizedControlPoints[0]);
        Assert.Equal(short.MaxValue, quantized.QuantizedControlPoints[4]);
        Assert.Equal(-2, quantized.StartSeconds);
        Assert.Equal(2, quantized.StopSeconds);
        Assert.Equal(4, quantized.ControlPointCount);
        Assert.Empty(quantized.ControlPoints);
    }

    /// <summary>
    ///     Not-driven channels remain present, constants remain independent of node defaults, and keyed fallbacks are
    ///     retained unchanged.
    /// </summary>
    [Fact]
    public void CompositionPreservesChannelStatesAndStaticFallbacks()
    {
        var source = SceneAnimationSourceCurveTestModel.Create();
        var result = Compose(source);
        foreach (var placement in result.Placements)
        {
            var output = result.Document.Animations[placement.AnimationOffset].TransformTracks;
            var original = source.Animations[0].TransformTracks;
            Assert.Equal(original.Count, output.Count);
            for (var index = 0; index < original.Count; index++)
            {
                Assert.Equal(original[index].NodeIndex + placement.NodeOffset, output[index].NodeIndex);
                Assert.Equal(original[index].State, output[index].State);
                Assert.Same(original[index].StaticValue, output[index].StaticValue);
                Assert.Same(original[index].Times, output[index].Times);
                Assert.Same(original[index].Values, output[index].Values);
                Assert.Null(output[index].Spline);
            }

            Assert.Null(output[0].StaticValue);
            Assert.Empty(output[0].Times);
            Assert.Empty(output[1].Values);
            Assert.Equal(2, output[2].StaticValue![0]);
            Assert.Equal(1, output[2].Values[0]);
        }

        Assert.Equal(0, source.Animations[0].TransformTracks[0].NodeIndex);
        Assert.Equal(new Vector3(4, 5, 6), source.Nodes[0].LocalTrs!.Value.Translation);
    }

    /// <summary>
    ///     Undriven tracks still occupy retained rows, so their absence of key payloads cannot bypass composition
    ///     admission.
    /// </summary>
    [Fact]
    public void UndrivenChannelsRemainSubjectToAggregateRowBudget()
    {
        var tracks = Enumerable.Range(0, 100).Select(index => new SceneTransformTrack(index,
            SceneTransformProperty.Translation, [], [], state: SceneAnimationChannelState.NotDriven)).ToArray();
        var source = SceneAnimationSourceCurveTestModel.CreateDocument(tracks);
        var produced = 0;
        var disposed = false;
        Assert.Throws<NotSupportedException>(() => ModelSceneComposer.Compose("bounded", Placements(),
            SceneUnits.Unknown,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.InRange(produced, 1, 300);
        Assert.True(disposed);
        Assert.Equal(100, source.Animations[0].TransformTracks.Count);

        /// <summary>Exposes enough small placements to hit row admission without constructing any composed output.</summary>
        /// <returns>A bounded lazy sequence that records disposal on early rejection.</returns>
        IEnumerable<ModelScenePlacement> Placements()
        {
            try
            {
                for (var index = 0; index < 300; index++)
                {
                    produced++;
                    yield return new ModelScenePlacement(index.ToString(CultureInfo.InvariantCulture), source,
                        Matrix4x4.Identity);
                }
            }
            finally
            {
                disposed = true;
            }
        }
    }

    /// <summary>Places the same original twice to expose accidental payload duplication or source mutation.</summary>
    /// <param name="source">The immutable source whose channel buffers should remain shared.</param>
    /// <returns>The public composition result with independent exact target indices.</returns>
    private static ModelCompositionResult Compose(ModelDocument source)
    {
        return ModelSceneComposer.Compose("composed",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
    }
}
