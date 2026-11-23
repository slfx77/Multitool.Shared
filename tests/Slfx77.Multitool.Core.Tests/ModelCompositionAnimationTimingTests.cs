// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks that placement composition retains source clocks, timing evidence and exact event order within its
///     budget.
/// </summary>
public sealed class ModelCompositionAnimationTimingTests
{
    private static readonly float[] EventTimes = [2f, -.5f, 2f, -0f, 1f];
    private static readonly string[] EventTexts = ["step\r\n", "start", "step\r\n", "", "A\uD800B"];

    /// <summary>
    ///     Rebasing exact targets preserves independent clocks and shared immutable metadata without resampling keys or
    ///     events.
    /// </summary>
    [Fact]
    public void ComposedPlacementsRetainClipAndTrackTimingMetadata()
    {
        var source = SceneAnimationTimingTestModel.Create();
        var original = source.Animations[0];
        var composed = ModelSceneComposer.Compose("both",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);

        foreach (var placement in composed.Placements)
        {
            var clip = composed.Document.Animations[placement.AnimationOffset];
            Assert.Same(original.Clock, clip.Clock);
            Assert.Same(original.Timing, clip.Timing);
            Assert.Equal(original.Name, clip.Name);
            Assert.Equal(original.DurationSeconds, clip.DurationSeconds);
            Assert.Equal(original.ExtrasJson, clip.ExtrasJson);
            Assert.NotSame(original.Events, clip.Events);
            Assert.Equal(original.Events.Count, clip.Events.Count);
            for (var index = 0; index < original.Events.Count; index++)
            {
                Assert.Same(original.Events[index], clip.Events[index]);
            }

            var morph = Assert.Single(clip.MorphTracks);
            var transform = Assert.Single(clip.TransformTracks);
            var matrix = Assert.Single(clip.MatrixTracks);
            Assert.Equal(placement.NodeOffset, morph.NodeIndex);
            Assert.Equal(placement.NodeOffset + 1, transform.NodeIndex);
            Assert.Equal(placement.NodeOffset + 2, matrix.NodeIndex);
            Assert.Same(original.MorphTracks[0].Clock, morph.Clock);
            Assert.Same(original.TransformTracks[0].Clock, transform.Clock);
            Assert.Same(original.MatrixTracks[0].Clock, matrix.Clock);
            Assert.Same(original.MorphTracks[0].Times, morph.Times);
            Assert.Same(original.TransformTracks[0].Values, transform.Values);
            Assert.Same(original.MatrixTracks[0].Matrices, matrix.Matrices);
        }

        Assert.Equal(EventTimes, original.Events.Select(item => item.TimeSeconds));
        Assert.Equal(EventTexts, original.Events.Select(item => item.Text));
        Assert.Equal(0, original.MorphTracks[0].NodeIndex);
        Assert.Equal(1, original.TransformTracks[0].NodeIndex);
        Assert.Equal(2, original.MatrixTracks[0].NodeIndex);
    }

    /// <summary>
    ///     Repeated placements reserve copied event references before allocating their output arrays and retire the input
    ///     iterator on rejection.
    /// </summary>
    [Fact]
    public void EventReferencesParticipateInCompositionAdmission()
    {
        const int eventsPerClip = 65_536;
        var repeated = new SceneAnimationEvent(-1, "same event");
        var source = SceneAnimationTimingTestModel.Create(Enumerable.Repeat(repeated, eventsPerClip));
        var produced = 0;
        var disposed = false;
        Assert.Throws<NotSupportedException>(() => ModelSceneComposer.Compose("bounded", Placements(),
            SceneUnits.Unknown,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.InRange(produced, 1, 257);
        Assert.True(disposed);
        Assert.Equal(eventsPerClip, source.Animations[0].Events.Count);
        Assert.Same(repeated, source.Animations[0].Events[0]);
        Assert.Same(repeated, source.Animations[0].Events[^1]);

        // <summary>Shares one small source and its event objects while exposing enough placements to exceed reference admission.</summary>
        // <returns>Unique placements whose enumeration records its own cleanup without retaining an output collection.</returns>
        IEnumerable<ModelScenePlacement> Placements()
        {
            try
            {
                for (var index = 0; index < 257; index++)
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
}
