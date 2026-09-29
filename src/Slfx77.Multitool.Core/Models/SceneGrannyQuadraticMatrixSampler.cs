using System.Numerics;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates retained Granny 2 quadratic matrix controls with their authored terminal duration.</summary>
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
internal static class SceneGrannyQuadraticMatrixSampler
{
    /// <summary>Combines three original controls using noncycling Granny 2 degree-two coefficients.</summary>
    /// <param name="track">A validated quadratic track with at least two controls.</param>
    /// <param name="seconds">Finite absolute source time, without playback clamping or looping.</param>
    /// <param name="knot">The first strictly later knot, clamped to the final control.</param>
    /// <returns>A finite affine matrix preserving shear and source endpoint behavior.</returns>
    /// <exception cref="ArithmeticException">Extrapolated components exceed the finite single-precision domain.</exception>
    internal static Matrix4x4 Sample(SceneMatrixTrack track, float seconds, int knot)
    {
        var previous = Math.Max(0, knot - 1);
        var earlier = Math.Max(0, knot - 2);
        double time2 = track.Times[earlier];
        double time1 = track.Times[previous];
        double knotTime = track.Times[knot];
        double nextTime = track.Times[(knot + 1) % track.Times.Count];
        // This terminal virtual knot applies even when control-index cycling is disabled.
        if (nextTime < knotTime)
            nextTime += track.CurveDurationSeconds > 0 ? track.CurveDurationSeconds : track.Times[^1];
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
        var a = track.Matrices[earlier];
        var b = track.Matrices[previous];
        var c = track.Matrices[knot];
        return new Matrix4x4(
            Blend(a.M11, b.M11, c.M11, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M12, b.M12, c.M12, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M13, b.M13, c.M13, coefficient2, coefficient1, coefficientCurrent), 0,
            Blend(a.M21, b.M21, c.M21, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M22, b.M22, c.M22, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M23, b.M23, c.M23, coefficient2, coefficient1, coefficientCurrent), 0,
            Blend(a.M31, b.M31, c.M31, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M32, b.M32, c.M32, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M33, b.M33, c.M33, coefficient2, coefficient1, coefficientCurrent), 0,
            Blend(a.M41, b.M41, c.M41, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M42, b.M42, c.M42, coefficient2, coefficient1, coefficientCurrent),
            Blend(a.M43, b.M43, c.M43, coefficient2, coefficient1, coefficientCurrent), 1);
    }

    /// <summary>Rounds one double-precision weighted component once and rejects nonfinite output.</summary>
    /// <param name="a">The earlier control component.</param>
    /// <param name="b">The preceding control component.</param>
    /// <param name="c">The next control component.</param>
    /// <param name="weightA">Earlier-control coefficient.</param>
    /// <param name="weightB">Preceding-control coefficient.</param>
    /// <param name="weightC">Next-control coefficient.</param>
    /// <returns>A finite single-precision component.</returns>
    /// <exception cref="ArithmeticException">The weighted value exceeds the finite single-precision domain.</exception>
    private static float Blend(float a, float b, float c, double weightA, double weightB, double weightC)
    {
        var value = (float)(weightA * a + weightB * b + weightC * c);
        if (!float.IsFinite(value))
            throw new ArithmeticException("Quadratic matrix curve extrapolation is not finite.");
        return value;
    }
}
