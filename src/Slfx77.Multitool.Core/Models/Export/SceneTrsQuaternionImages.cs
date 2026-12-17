// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses actual stored quaternion-matrix lanes for held inputs and qualified runtime intervals.</summary>
/// <remarks>
///     This uses the shared round-to-nearest/gradual-underflow arithmetic profile. Each potentially fused
///     intermediate includes both its exact-real result and its rounded image; every final lane must round.
///     Product-first and doubled-component forms remain separate because subnormal products do not obey a
///     general rounding/scaling identity. The input quaternion is never normalized or changed. Work is constant.
/// </remarks>
public static class SceneTrsQuaternionImages
{
    /// <summary>Bounds all declared polynomial schedules against the same unchanged exact-real reference.</summary>
    /// <param name="q">Four exact stored XYZW inputs, with no preceding quaternion error.</param>
    /// <param name="errors">Receives sixteen component bounds, or an empty array when the optional proof fails.</param>
    /// <returns>Whether exact Float32 inputs and finite intermediate images were proved.</returns>
    public static bool TryErrors(IReadOnlyList<B> q, out double[] errors)
    {
        errors = [];
        if (!TryImages(q, out var images))
        {
            return false;
        }

        var reference = SceneTrsMatrixArithmetic.Matrix(q);
        var result = new double[16];
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        {
            var lane = row * 4 + column;
            result[lane] = (images[lane] - reference[lane]).Magnitude();
            if (!double.IsFinite(result[lane]))
            {
                return false;
            }
        }

        errors = result;
        return true;
    }

    /// <summary>Retains actual stored matrix ranges without recentering them on the ideal polynomial.</summary>
    /// <param name="q">Four exact raw Float32 components in XYZW order; callers qualify any sanitation separately.</param>
    /// <param name="images">Receives sixteen actual component ranges, or an empty array on optional-proof failure.</param>
    /// <returns>Whether all supported construction schedules have finite Float32 images.</returns>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only an exact singleton equal to a stored Float32 value admits the image proof; approximate equality would discard input error.")]
    public static bool TryImages(IReadOnlyList<B> q, out B[] images)
    {
        images = [];
        if (q.Count != 4)
        {
            return false;
        }

        if (q.Any(static value => !value.Low.Equals(value.High) || !float.IsFinite((float)value.Low) ||
                                  !((double)(float)value.Low).Equals(value.Low)))
        {
            return false;
        }

        return TryRuntimeImages(q, out images);
    }

    /// <summary>Reuses every polynomial/store schedule for independently certified runtime quaternion intervals.</summary>
    /// <param name="q">Four finite component envelopes after the caller's complete sampling and normalization policy.</param>
    /// <param name="images">Receives actual stored matrix ranges, or an empty array when finite construction is unproved.</param>
    /// <returns>Whether every declared construction schedule remains finite over the supplied component domain.</returns>
    /// <remarks>
    ///     No quaternion normalization or unit-length assumption is introduced. Correlation between
    ///     components may be discarded conservatively; this overload never treats an interval as a held sample.
    /// </remarks>
    public static bool TryRuntimeImages(IReadOnlyList<B> q, out B[] images)
    {
        images = [];
        if (q.Count != 4 || q.Any(static value => !double.IsFinite(value.Low) ||
                                                  !double.IsFinite(value.High) || value.Magnitude() > float.MaxValue))
        {
            return false;
        }

        try
        {
            var result = new B[16];
            result[0] = Diagonal(q[1], q[2]);
            result[5] = Diagonal(q[0], q[2]);
            result[10] = Diagonal(q[0], q[1]);
            result[1] = OffDiagonal(q[0], q[1], q[2], q[3], false);
            result[4] = OffDiagonal(q[0], q[1], q[2], q[3], true);
            result[2] = OffDiagonal(q[0], q[2], q[1], q[3], true);
            result[8] = OffDiagonal(q[0], q[2], q[1], q[3], false);
            result[6] = OffDiagonal(q[1], q[2], q[0], q[3], false);
            result[9] = OffDiagonal(q[1], q[2], q[0], q[3], true);
            result[15] = B.Exact(1);
            images = result;
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Unions product-first construction with all three binary groupings of one and the negative doubled squares.</summary>
    /// <param name="a">First stored-component envelope.</param>
    /// <param name="b">Second stored-component envelope.</param>
    /// <returns>An enclosure of the mandatory final Float32 matrix entry.</returns>
    private static B Diagonal(B a, B b)
    {
        var one = B.Exact(1);
        var first = B.Exact(0) - DoubledProduct(a, a);
        var second = B.Exact(0) - DoubledProduct(b, b);
        var grouped = Hull(Store(Optional(one + first) + second), Store(Optional(one + second) + first));
        grouped = Hull(grouped, Store(one + Optional(first + second)));
        var productFirst = Store(one - B.Exact(2) * Optional(Optional(a * a) + Optional(b * b)));
        return Hull(grouped, productFirst);
    }

    /// <summary>Unions a doubled product-sum with the sum of independently doubled products, including fused stores.</summary>
    /// <param name="a">First product's first component.</param>
    /// <param name="b">Its second component.</param>
    /// <param name="c">Second product's first component.</param>
    /// <param name="d">Its second component.</param>
    /// <param name="subtract">Whether the second product is subtracted.</param>
    /// <returns>An enclosure of the mandatory final Float32 matrix entry.</returns>
    private static B OffDiagonal(B a, B b, B c, B d, bool subtract)
    {
        var first = Optional(a * b);
        var second = Optional(c * d);
        var productFirst = Store(B.Exact(2) * Optional(subtract ? first - second : first + second));
        first = DoubledProduct(a, b);
        second = DoubledProduct(c, d);
        return Hull(productFirst, Store(subtract ? first - second : first + second));
    }

    /// <summary>Keeps both legal placements of doubling instead of assuming they commute with subnormal rounding.</summary>
    /// <param name="a">First Float32 operand envelope.</param>
    /// <param name="b">Second Float32 operand envelope.</param>
    /// <returns>Every rounded or fused doubled-product result in the declared profile.</returns>
    private static B DoubledProduct(B a, B b)
    {
        return Hull(B.Exact(2) * Optional(a * b), Optional(B.Exact(2) * a * b));
    }

    /// <summary>Allows an intermediate store to execute or disappear through fusion.</summary>
    /// <param name="value">The complete unrounded real-result interval.</param>
    /// <returns>Both execution possibilities.</returns>
    private static B Optional(B value)
    {
        return Hull(value, Store(value));
    }

    /// <summary>Uses monotone correctly rounded endpoint conversion for a mandatory stored result.</summary>
    /// <param name="value">Every possible real input including earlier rounding choices.</param>
    /// <returns>Exact widened Float32 endpoints enclosing all stored values.</returns>
    /// <exception cref="NotSupportedException">An input or endpoint image is nonfinite.</exception>
    public static B Store(B value)
    {
        var low = (float)value.Low;
        var high = (float)value.High;
        if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || !float.IsFinite(low) ||
            !float.IsFinite(high))
        {
            throw new NotSupportedException("Held quaternion construction has no finite Float32 image.");
        }

        return B.FromBounds(low, high);
    }

    /// <summary>Retains two independently enclosed execution alternatives without further arithmetic.</summary>
    /// <param name="first">First finite image.</param>
    /// <param name="second">Second finite image.</param>
    /// <returns>The smallest closed interval containing both inputs.</returns>
    private static B Hull(B first, B second)
    {
        return B.FromBounds(Math.Min(first.Low, second.Low), Math.Max(first.High, second.High));
    }
}
