// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds the caller's Float32 time store over the original closed interval of unrounded source seconds.</summary>
internal static class SceneGranny1SrtCertificateTime
{
    /// <summary>Preserves the continuous parameter and derivatives while charging only reachable Float32 rounding cells.</summary>
    /// <param name="start">An inclusive finite source endpoint, exactly representable as Float32.</param>
    /// <param name="stop">An inclusive finite Float32 endpoint at least the start.</param>
    /// <returns>The unchanged continuous reference and derivatives with a bounded time-store error.</returns>
    /// <remarks>
    /// A singleton Float32 time stores exactly. Otherwise every reachable value lies between two adjacent Float32
    /// values inside this closed endpoint interval, so its round-to-nearest error is at most half their gap. Float32
    /// gap widths increase with magnitude; the maximum inside the interval is therefore the larger of the gap after
    /// the lower endpoint and the gap before the upper endpoint. A power-of-two upper endpoint does not admit the
    /// larger gap above the domain. Adjacent Float32 differences and their halves are exact binary64 values, including
    /// half a Float32 subnormal. This remains a continuous-time proof; interior times are not assumed to be Float32.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification = "Only equal Float32 endpoints form an exact singleton; an epsilon comparison would discard a real caller-time interval.")]
    internal static Node Enclose(float start, float stop)
    {
        var parameter = Node.Parameter(Node.Enclose(start, stop), 0);
        var original = SceneGranny1SrtCertificateArithmetic.Store(parameter);
        var error = 0d;
        if (start != stop)
        {
            var firstGap = (double)MathF.BitIncrement(start) - start;
            var lastGap = (double)stop - MathF.BitDecrement(stop);
            error = Math.Max(firstGap, lastGap) * .5;
        }
        return new Node(original.Value, original.First, original.Second, Math.Min(original.Error, error));
    }
}
