// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Evaluates one environment's lens on the route's owner thread, sharing the last pose across draws and passes.</summary>
internal sealed class ScenePaletteLightLensEvaluation(string environmentId, IScenePaletteLightLensControl control)
{
    private ScenePaletteLightLensFrame? _lastFrame;
    private ScenePaletteLightLensState _lastState;

    /// <summary>Reads the borrowed control for the uncorrected eye, normalized forward and projection of this draw.</summary>
    internal ScenePaletteLightLensState Evaluate(Vector3 eye, Vector3 forward, bool isPerspective)
    {
        if (_lastFrame is { } last && last.IsPerspective == isPerspective &&
            SameBits(last.Eye, eye) && SameBits(last.Forward, forward))
        {
            return _lastState;
        }

        var frame = new ScenePaletteLightLensFrame(environmentId, eye, forward, isPerspective);
        var state = control.Evaluate(in frame);
        var ahead = state.Ahead;
        if (!float.IsFinite(ahead.X) || !float.IsFinite(ahead.Y) || !float.IsFinite(ahead.Z))
        {
            ahead = Vector3.Zero;
        }

        _lastState = new ScenePaletteLightLensState(Fade(state.Fade), ahead, Fade(state.ArtFade));
        _lastFrame = frame;
        return _lastState;
    }

    private static float Fade(float value) => float.IsNaN(value) ? 1f : Math.Clamp(value, 0f, 1f);

    private static bool SameBits(Vector3 first, Vector3 second) =>
        BitConverter.SingleToInt32Bits(first.X) == BitConverter.SingleToInt32Bits(second.X) &&
        BitConverter.SingleToInt32Bits(first.Y) == BitConverter.SingleToInt32Bits(second.Y) &&
        BitConverter.SingleToInt32Bits(first.Z) == BitConverter.SingleToInt32Bits(second.Z);
}
