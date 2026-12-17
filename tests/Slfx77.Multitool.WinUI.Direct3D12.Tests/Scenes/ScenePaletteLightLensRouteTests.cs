// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;
using static Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes.ScenePaletteLightTestScenes;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>CPU coverage of per-scene pose evaluation without a device or presenter.</summary>
public sealed class ScenePaletteLightLensRouteTests
{
    /// <summary>Non-finite fades saturate independently and a non-finite axis falls back to the camera forward.</summary>
    [Theory]
    [InlineData(float.NaN, float.NegativeInfinity, 1f, 0f)]
    [InlineData(float.PositiveInfinity, float.NaN, 1f, 1f)]
    [InlineData(-2f, 3f, 0f, 1f)]
    public void EvaluationSanitizesState(float fade, float artFade, float expectedFade, float expectedArtFade)
    {
        var control = new Control(new ScenePaletteLightLensState(fade, new Vector3(1, float.PositiveInfinity, 3),
            artFade));
        var evaluation = new ScenePaletteLightLensEvaluation(EnvironmentId, control);
        var state = evaluation.Evaluate(Vector3.UnitY, Vector3.UnitZ, true);
        Assert.Equal(new ScenePaletteLightLensState(expectedFade, Vector3.Zero, expectedArtFade), state);
    }

    /// <summary>The single-entry pose cache keys every float by its bits and the projection by its kind.</summary>
    [Fact]
    public void EvaluationCachesOnlyTheLastExactPose()
    {
        var control = new Control(new ScenePaletteLightLensState(.25f, new Vector3(2, 3, 4), .75f));
        var evaluation = new ScenePaletteLightLensEvaluation(EnvironmentId, control);
        Assert.Equal(control.State, evaluation.Evaluate(Vector3.Zero, Vector3.UnitZ, true));
        Assert.Equal(new ScenePaletteLightLensFrame(EnvironmentId, Vector3.Zero, Vector3.UnitZ, true), control.LastFrame);
        evaluation.Evaluate(Vector3.Zero, Vector3.UnitZ, true);
        Assert.Equal(1, control.Calls);
        var negativeZero = new Vector3(BitConverter.Int32BitsToSingle(int.MinValue), 0, 0);
        evaluation.Evaluate(negativeZero, Vector3.UnitZ, true);
        evaluation.Evaluate(negativeZero, Vector3.UnitX, true);
        evaluation.Evaluate(negativeZero, Vector3.UnitX, false);
        evaluation.Evaluate(Vector3.Zero, Vector3.UnitZ, true);
        Assert.Equal(5, control.Calls);
    }

    private sealed class Control(ScenePaletteLightLensState state) : IScenePaletteLightLensControl
    {
        public ScenePaletteLightLensState State { get; } = state;
        public ScenePaletteLightLensFrame LastFrame { get; private set; }
        public int Calls { get; private set; }

        public ScenePaletteLightLensState Evaluate(in ScenePaletteLightLensFrame frame)
        {
            Calls++;
            LastFrame = frame;
            return State;
        }
    }
}
