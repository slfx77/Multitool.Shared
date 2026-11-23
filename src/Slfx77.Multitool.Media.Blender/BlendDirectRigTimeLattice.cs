// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Constructs editable continuous curves whose stored time polynomials use the proved native affine branch.</summary>
/// <remarks>Only key and handle times change. No values, key counts, source declarations, rests or clip durations
/// are fitted. An eleven-step lattice search is bounded independently of native frame count. Its time limit is
/// an eligibility ceiling, never a replacement for the original-source surface and normal limits.</remarks>
internal static class BlendDirectRigTimeLattice
{
    private const float FramesPerSecond = BlendDirectRigCurveEvaluator.FramesPerSecond;

    /// <summary>Finds the finest admitted common lattice in the bounded Float32-scale search, or keeps the caller's route.</summary>
    internal static bool TryCreate(IReadOnlyList<BlendDirectRigActions> source, CancellationToken token,
        out BlendDirectRigActions[] result)
    {
        token.ThrowIfCancellationRequested();
        result = [];
        double maximumFrame = 0;
        foreach (var rig in source)
        {
            foreach (var action in rig.Actions)
            {
                foreach (var channel in action.Channels)
                {
                    token.ThrowIfCancellationRequested();
                    if (channel.Times.Count <= 1)
                    {
                        continue;
                    }
                    // Discontinuous STEP keys retain their exact ownership, and are not retimed here.
                    if (channel.SegmentInterpolations.Any(static mode => mode is not ("BEZIER" or "LINEAR")))
                    {
                        return false;
                    }
                    maximumFrame = Math.Max(maximumFrame, (double)channel.Times[^1] * FramesPerSecond);
                }
            }
        }
        if (!(maximumFrame > 0) || !double.IsFinite(maximumFrame))
        {
            return false;
        }

        // Start well below the maximum frame's Float32 spacing, then try successively coarser grids.
        // The largest unit count is 2^31: double snapping and exact-third construction stay inexpensive.
        var exponent = Math.ILogB(maximumFrame);
        for (var offset = -30; offset <= -20; offset++)
        {
            token.ThrowIfCancellationRequested();
            var step = Math.ScaleB(3d, exponent + offset);
            if (Fits(source, step, token))
            {
                result = Create(source, step, token);
                return true;
            }
        }
        return false;
    }

    private static bool Fits(IReadOnlyList<BlendDirectRigActions> rigs, double step, CancellationToken token)
    {
        foreach (var rig in rigs)
        {
            foreach (var action in rig.Actions)
            {
                foreach (var channel in action.Channels)
                {
                    if (channel.Times.Count <= 1)
                    {
                        continue;
                    }
                    var prior = 0f;
                    for (var key = 0; key < channel.Times.Count; key++)
                    {
                        token.ThrowIfCancellationRequested();
                        var frame = Snap(channel.Times[key], action.DurationSeconds, step);
                        var stored = (float)frame;
                        var seconds = stored / FramesPerSecond;
                        if (!float.IsFinite(stored) || (double)stored != frame || seconds * FramesPerSecond != stored ||
                            seconds < 0 || seconds > action.DurationSeconds ||
                            Math.Abs((double)seconds - channel.Times[key]) > SceneClockPrecision.ImperceptibleTimeSeconds ||
                            (key > 0 && stored <= prior))
                        {
                            return false;
                        }
                        if (key > 0 && channel.SegmentInterpolations[key - 1] == "BEZIER" && !Affine(prior, stored))
                        {
                            return false;
                        }
                        prior = stored;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>Checks the actual post-update native handles and every coefficient operation, rather than assuming thirds suffice.</summary>
    private static bool Affine(float first, float last)
    {
        var third = ((double)last - first) / 3;
        var right = first + third;
        var left = last - third;
        if ((double)(float)right != right || (double)(float)left != left ||
            right < MathF.BitIncrement(first + .001f) || left > MathF.BitDecrement(last - .001f))
        {
            return false;
        }
        return BlendDirectRigAffineTime.TryEnclose(first, (float)right, (float)left, last, first, last, out _);
    }

    private static BlendDirectRigActions[] Create(IReadOnlyList<BlendDirectRigActions> source, double step,
        CancellationToken token)
    {
        var rigs = new BlendDirectRigActions[source.Count];
        for (var rig = 0; rig < rigs.Length; rig++)
        {
            var actions = new BlendDirectRigAction[source[rig].Actions.Count];
            for (var clip = 0; clip < actions.Length; clip++)
            {
                token.ThrowIfCancellationRequested();
                var original = source[rig].Actions[clip];
                var channels = new BlendDirectRigChannel[original.Channels.Count];
                var maximumShift = 0d;
                for (var channel = 0; channel < channels.Length; channel++)
                {
                    channels[channel] = CreateChannel(original.Channels[channel], original.DurationSeconds,
                        step, ref maximumShift, token);
                }
                actions[clip] = original with
                {
                    Channels = Array.AsReadOnly(channels),
                    FrameLatticeStep = step,
                    MaximumKeyTimeShiftSeconds = maximumShift
                };
            }
            rigs[rig] = source[rig] with
            {
                Actions = Array.AsReadOnly(actions),
                // Optional ideal proofs require unchanged original cell endpoints. Runtime surface/world
                // comparison instead reads the original source and this candidate independently at the same time.
                ConversionTracks = []
            };
        }
        token.ThrowIfCancellationRequested();
        return rigs;
    }

    private static BlendDirectRigChannel CreateChannel(BlendDirectRigChannel original, float duration,
        double step, ref double maximumShift, CancellationToken token)
    {
        if (original.Times.Count <= 1)
        {
            return original;
        }
        var times = new float[original.Times.Count];
        for (var key = 0; key < times.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            times[key] = (float)Snap(original.Times[key], duration, step) / FramesPerSecond;
            maximumShift = Math.Max(maximumShift, Math.Abs((double)times[key] - original.Times[key]));
        }
        var left = (float[])times.Clone();
        var right = (float[])times.Clone();
        for (var key = 0; key < times.Length - 1; key++)
        {
            token.ThrowIfCancellationRequested();
            var third = ((double)times[key + 1] - times[key]) / 3;
            right[key] = (float)(times[key] + third);
            left[key + 1] = (float)(times[key + 1] - third);
        }
        return original with
        {
            Times = Array.AsReadOnly(times),
            HandleLeftTimes = Array.AsReadOnly(left),
            HandleRightTimes = Array.AsReadOnly(right)
        };
    }

    /// <summary>Retains playback endpoints; a final key may precede the unchanged end under native constant extrapolation.</summary>
    private static double Snap(float seconds, float duration, double step)
    {
        var nearest = Math.Round((double)seconds * FramesPerSecond / step) * step;
        var final = Math.Floor((double)duration * FramesPerSecond / step) * step;
        return Math.Clamp(nearest, 0, final);
    }
}
