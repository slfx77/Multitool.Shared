// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Delegates glTF clock-lattice inspection to the destination-neutral shared implementation.</summary>
internal static class ModelGltfClockSampling
{
    /// <summary>Returns the first representable Float32 instant at or after the boundary.</summary>
    internal static float First(double boundary)
    {
        return SceneClockSampling.First(boundary);
    }

    /// <summary>Returns the last representable Float32 instant strictly before the boundary.</summary>
    internal static float Last(double boundary)
    {
        return SceneClockSampling.Last(boundary);
    }

    /// <summary>Evaluates the exact clip-then-track maps used by source playback.</summary>
    internal static float Map(SceneAnimationClock? clip, SceneAnimationClock? track, float seconds)
    {
        return SceneClockSampling.Map(clip, track, seconds);
    }

    /// <summary>Enumerates the shared inclusive monotone ranges on the Float32 output lattice.</summary>
    internal static IEnumerable<(float First, float Last)> MonotoneRanges(SceneAnimationClock? clip,
        SceneAnimationClock? track, float first, float last, int maximumRanges, CancellationToken token)
    {
        return SceneClockSampling.MonotoneRanges(clip, track, first, last, maximumRanges, token);
    }

    /// <summary>Finds the first changed value in an already partitioned monotone range.</summary>
    internal static float? NextChange<T>(float first, float last, Func<float, T> evaluate,
        CancellationToken token) where T : IEquatable<T>
    {
        return SceneClockSampling.NextChange(first, last, evaluate, token);
    }

    /// <summary>Returns the exact cycle-cell ordinal of a finite binary64 coordinate.</summary>
    internal static BigInteger Cell(double relative, double length)
    {
        return SceneClockSampling.Cell(relative, length);
    }
}
