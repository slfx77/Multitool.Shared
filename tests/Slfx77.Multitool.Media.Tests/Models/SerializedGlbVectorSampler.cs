// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Evaluates serialized vector keys independently of production lowering and vendor runtime interpolation.</summary>
internal static class SerializedGlbVectorSampler
{
    /// <summary>Evaluates actual serialized cubic tangents with the glTF interval multiplier absent from the vendor sampler.</summary>
    /// <param name="keys">Complete accessor-backed keys in their original strictly increasing time order.</param>
    /// <param name="time">The destination time to inspect, including endpoint holds.</param>
    /// <returns>The duration-scaled Hermite vector, using double arithmetic before the final Float32 result.</returns>
    internal static Vector3 SampleCubic(
        (float Key, (Vector3 TangentIn, Vector3 Value, Vector3 TangentOut) Value)[] keys,
        float time)
    {
        if (time <= keys[0].Key)
        {
            return keys[0].Value.Value;
        }

        for (var index = 1; index < keys.Length; index++)
        {
            if (time > keys[index].Key)
            {
                continue;
            }

            var previous = keys[index - 1];
            var next = keys[index];
            var duration = (double)next.Key - previous.Key;
            var u = ((double)time - previous.Key) / duration;
            var u2 = u * u;
            var u3 = u2 * u;
            var a = 2 * u3 - 3 * u2 + 1;
            var b = (u3 - 2 * u2 + u) * duration;
            var c = -2 * u3 + 3 * u2;
            var d = (u3 - u2) * duration;
            return new Vector3(
                (float)(a * previous.Value.Value.X + b * previous.Value.TangentOut.X + c * next.Value.Value.X +
                        d * next.Value.TangentIn.X),
                (float)(a * previous.Value.Value.Y + b * previous.Value.TangentOut.Y + c * next.Value.Value.Y +
                        d * next.Value.TangentIn.Y),
                (float)(a * previous.Value.Value.Z + b * previous.Value.TangentOut.Z + c * next.Value.Value.Z +
                        d * next.Value.TangentIn.Z));
        }

        return keys[^1].Value.Value;
    }
}
