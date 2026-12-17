namespace Slfx77.Multitool.Core.Models;

/// <summary>Computes the retained Granny quadratic polynomial without changing its source arithmetic.</summary>
/// <remarks>
///     The quadratic coefficients adapt CarbonEngineJS <c>format-gr2</c>,
///     <c>src/core/curves.js</c>, retrieved at commit
///     <c>c88e9c63016b30cb021e7f204ba7af6f6f58b2d7</c>.
///     MIT License
///     Copyright (c) 2026 cppctamber / CarbonEngineJS contributors
///     Permission is hereby granted, free of charge, to any person obtaining a copy of this software
///     and associated documentation files (the "Software"), to deal in the Software without
///     restriction, including without limitation the rights to use, copy, modify, merge, publish,
///     distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
///     Software is furnished to do so, subject to the following conditions:
///     The above copyright notice and this permission notice shall be included in all copies or
///     substantial portions of the Software.
///     THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
///     BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
///     NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM,
///     DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
///     OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
/// </remarks>
internal static class SceneGrannyQuadraticCoefficients
{
    /// <summary>Computes the three weights with the source's zero-denominator and virtual terminal-knot conventions.</summary>
    /// <param name="times">Validated finite nondecreasing knots.</param>
    /// <param name="seconds">Finite absolute source time, without a playback clock.</param>
    /// <param name="knot">First strictly later knot, clamped to the final control.</param>
    /// <param name="curveDurationSeconds">The source terminal duration, already resolved by the caller.</param>
    /// <returns>Weights for controls max(0, knot - 2), max(0, knot - 1), and knot, respectively.</returns>
    internal static (double Earlier, double Previous, double Current) Calculate(IReadOnlyList<float> times,
        float seconds, int knot, float curveDurationSeconds)
    {
        var previous = Math.Max(0, knot - 1);
        var earlier = Math.Max(0, knot - 2);
        double time2 = times[earlier];
        double time1 = times[previous];
        double knotTime = times[knot];
        double nextTime = times[(knot + 1) % times.Count];
        // This terminal virtual knot applies even when control-index cycling is disabled.
        if (nextTime < knotTime)
        {
            nextTime += curveDurationSeconds;
        }

        var delta0 = knotTime - time1;
        var delta1A = knotTime - time2;
        var delta1B = nextTime - time1;
        var level0 = delta0 != 0 ? (seconds - time1) / delta0 : 0;
        var level1A = delta1A != 0 ? (seconds - time2) / delta1A : 0;
        var level1B = delta1B != 0 ? (seconds - time1) / delta1B : 0;
        var coefficient2 = level1A + level0 - level0 * level1A;
        var coefficientCurrent = level0 * level1B;
        var coefficient1 = coefficient2 - coefficientCurrent;
        coefficient2 = 1 - coefficient2;
        return (coefficient2, coefficient1, coefficientCurrent);
    }
}
