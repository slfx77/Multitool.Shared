// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Shares deterministic key counting and publication between Squad admission and emission without retaining an
///     admission-time key list.
/// </summary>
/// <remarks>
///     Mirrors the counting and refusal rules of Media's GLB cubic quaternion output accumulator, with the same key
///     budget and messages, so moving the Squad certificate into Core leaves its admission and emitted keys unchanged.
/// </remarks>
/// <param name="times">Optional exactly sized key-time storage; null counts keys without writing them.</param>
/// <param name="values">Optional exactly sized XYZW storage, four components per key.</param>
internal sealed class SceneGamebryoSquadOutput(float[]? times, float[]? values)
{
    /// <summary>The number of keys counted or written so far.</summary>
    internal int Count { get; private set; }

    /// <summary>The time of the most recent key, which the next key must strictly exceed.</summary>
    internal float LastTime { get; private set; }

    /// <summary>The largest outward angular certificate over every accepted leaf, in radians.</summary>
    internal double MaximumErrorRadians { get; set; }

    /// <summary>
    ///     The largest Xbox 360 hardware-estimate term over every accepted leaf, in radians; zero for the PC Float32
    ///     policy.
    /// </summary>
    internal double MaximumEstimateRadians { get; set; }

    /// <summary>Counts or writes one complete key, refusing overflow and rounded duplicate times.</summary>
    /// <param name="time">The finite Float32 source boundary or accepted subdivision boundary.</param>
    /// <param name="value">The independently normalized Float32 output quaternion.</param>
    /// <exception cref="NotSupportedException">The key budget is exhausted or the time does not increase.</exception>
    internal void Add(float time, Quaternion value)
    {
        if (Count >= SceneGamebryoSquadCertificate.MaximumKeys)
        {
            throw new NotSupportedException("Quaternion spline conversion exceeds 1,048,576 output keys.");
        }

        if (Count > 0 && !(time > LastTime))
        {
            throw new NotSupportedException(
                "Quaternion spline boundaries collapse to a nonincreasing Float32 key time.");
        }

        if (times is not null && values is not null)
        {
            times[Count] = time;
            var offset = Count * 4;
            values[offset] = value.X;
            values[offset + 1] = value.Y;
            values[offset + 2] = value.Z;
            values[offset + 3] = value.W;
        }

        Count++;
        LastTime = time;
    }
}
