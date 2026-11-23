// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares deterministic key counting and publication without retaining an admission-time key list.</summary>
internal sealed class ModelGltfQuaternionSplineOutput(float[]? times, float[]? values)
{
    internal int Count { get; private set; }
    internal float LastTime { get; private set; }
    internal Quaternion LastValue { get; private set; }
    internal double MaximumErrorRadians { get; set; }

    /// <summary>Counts or writes one complete key, refusing overflow and rounded duplicate times.</summary>
    /// <param name="time">The finite Float32 source boundary or accepted subdivision boundary.</param>
    /// <param name="value">The independently normalized Float32 output quaternion.</param>
    internal void Add(float time, Quaternion value)
    {
        if (Count >= ModelGltfQuaternionSpline.MaximumKeys)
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
        LastValue = value;
    }
}
