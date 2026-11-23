using System.Numerics;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Covers the exact determinant-sign test used to choose native triangle winding.</summary>
/// <remarks>
///     Every case uses integer-valued Float32 entries below 2^24, so each entry is exact and the
///     expected sign follows from BigInteger arithmetic on the same integers. That oracle shares no code
///     with the implementation's Double error filter or its scaled dyadic fallback.
/// </remarks>
public sealed class SceneRigidOrientationTests
{
    /// <summary>Sixteen Double unit roundoffs, matching the implementation's conservative filter.</summary>
    private const double ErrorFactor = 16d / 9007199254740992d;

    /// <summary>Computes the exact 3x3 determinant sign of an integer matrix independently.</summary>
    /// <param name="values">Row-major integer rows.</param>
    /// <returns>The mathematically exact sign.</returns>
    private static int ExactSign(long[][] values)
    {
        // <summary>Converts one captured integer matrix entry to an exact arbitrary-precision integer.</summary>
        // <param name="row">Zero-based row in the captured matrix.</param>
        // <param name="column">Zero-based column in that row.</param>
        BigInteger Value(int row, int column)
        {
            return new BigInteger(values[row][column]);
        }

        var determinant =
            Value(0, 0) * (Value(1, 1) * Value(2, 2) - Value(1, 2) * Value(2, 1)) -
            Value(0, 1) * (Value(1, 0) * Value(2, 2) - Value(1, 2) * Value(2, 0)) +
            Value(0, 2) * (Value(1, 0) * Value(2, 1) - Value(1, 1) * Value(2, 0));
        return determinant.Sign;
    }

    /// <summary>Builds an affine transform whose linear block holds the given exact integers.</summary>
    /// <param name="values">Row-major integer rows, each magnitude below 2^24.</param>
    /// <returns>A transform with an exactly represented linear block.</returns>
    private static Matrix4x4 Linear(long[][] values)
    {
        foreach (var row in values)
        foreach (var value in row)
        {
            Assert.True(Math.Abs(value) < 1 << 24, "Entries must stay exactly representable in Float32.");
        }

        return new Matrix4x4(
            values[0][0], values[0][1], values[0][2], 0,
            values[1][0], values[1][1], values[1][2], 0,
            values[2][0], values[2][1], values[2][2], 0,
            0, 0, 0, 1);
    }

    /// <summary>Multiplies two integer 3x3 matrices exactly.</summary>
    private static long[][] Multiply(long[][] left, long[][] right)
    {
        var result = new[] { new long[3], new long[3], new long[3] };
        for (var row = 0; row < 3; row++)
        for (var column = 0; column < 3; column++)
        for (var inner = 0; inner < 3; inner++)
        {
            result[row][column] += left[row][inner] * right[inner][column];
        }

        return result;
    }

    /// <summary>Reports whether the Double error filter alone cannot decide this matrix's sign.</summary>
    /// <param name="values">Row-major integer rows.</param>
    /// <returns>True when the implementation must fall back to exact dyadic arithmetic.</returns>
    /// <remarks>
    ///     This mirrors only the filter's own summation so a case can assert that it genuinely
    ///     reaches the exact path. Without it, growing entries could silently stop exercising the fallback.
    /// </remarks>
    private static bool DoubleFilterIsInconclusive(long[][] values)
    {
        var a = (double)values[0][0] * values[1][1] * values[2][2];
        var b = (double)values[0][1] * values[1][2] * values[2][0];
        var c = (double)values[0][2] * values[1][0] * values[2][1];
        var d = (double)values[0][2] * values[1][1] * values[2][0];
        var e = (double)values[0][1] * values[1][0] * values[2][2];
        var f = (double)values[0][0] * values[1][2] * values[2][1];
        var determinant = a + b + c - d - e - f;
        var magnitude = Math.Abs(a) + Math.Abs(b) + Math.Abs(c) + Math.Abs(d) + Math.Abs(e) + Math.Abs(f);
        return magnitude != 0 && Math.Abs(determinant) <= magnitude * ErrorFactor;
    }

    /// <summary>Returns a determinant-one integer matrix the Double filter provably cannot decide.</summary>
    /// <remarks>
    ///     Found by composing integer shears, each of determinant one, until the six triple products
    ///     summed to roughly 8.2 * 10^15 while every entry stayed below 2^24 and therefore exact in Float32.
    ///     The resulting filter threshold is about 14.6 against a true determinant of one, so only the exact
    ///     dyadic path can resolve the sign. Callers assert that precondition rather than assuming it.
    /// </remarks>
    private static long[][] LargeUnimodular()
    {
        return
        [
            [192680, -173705, -2959419],
            [44326, -39932, -680323],
            [-11573, 10422, 177560]
        ];
    }

    /// <summary>The identity transform has positive determinant sign.</summary>
    [Fact]
    public void IdentityIsPositivelyOriented()
    {
        Assert.Equal(1, SceneRigidOrientation.GetSign(Matrix4x4.Identity));
    }

    /// <summary>An all-zero linear transform is classified as exactly singular.</summary>
    [Fact]
    public void AZeroLinearBlockIsExactlySingular()
    {
        Assert.Equal(0, SceneRigidOrientation.GetSign(Linear([[0, 0, 0], [0, 0, 0], [0, 0, 0]])));
    }

    /// <summary>
    ///     Diagonal scaling agrees with the independent integer determinant sign for preserved orientation and
    ///     reflections.
    /// </summary>
    /// <param name="x">Scale along X.</param>
    /// <param name="y">Scale along Y.</param>
    /// <param name="z">Scale along Z.</param>
    /// <param name="expected">Expected determinant sign.</param>
    [Theory]
    // A single mirrored axis reflects; two mirrored axes restore orientation.
    [InlineData(-1, 1, 1, -1)]
    [InlineData(1, -1, 1, -1)]
    [InlineData(1, 1, -1, -1)]
    [InlineData(-1, -1, 1, 1)]
    [InlineData(-1, -1, -1, -1)]
    [InlineData(2, 3, 5, 1)]
    public void AxisScalesReportTheirOrientation(int x, int y, int z, int expected)
    {
        var values = new[] { new long[] { x, 0, 0 }, new long[] { 0, y, 0 }, new long[] { 0, 0, z } };
        Assert.Equal(expected, ExactSign(values));
        Assert.Equal(expected, SceneRigidOrientation.GetSign(Linear(values)));
    }

    /// <summary>A transform with duplicated rows has zero sign in both the exact oracle and the implementation.</summary>
    [Fact]
    public void ADuplicatedRowIsExactlySingular()
    {
        long[][] values = [[7, 11, 13], [7, 11, 13], [17, 19, 23]];
        Assert.Equal(0, ExactSign(values));
        Assert.Equal(0, SceneRigidOrientation.GetSign(Linear(values)));
    }

    /// <summary>A row that equals the sum of two others makes the transform exactly singular.</summary>
    [Fact]
    public void ALinearlyDependentRowIsExactlySingular()
    {
        long[][] values = [[1, 2, 3], [4, 5, 6], [5, 7, 9]];
        Assert.Equal(0, ExactSign(values));
        Assert.Equal(0, SceneRigidOrientation.GetSign(Linear(values)));
    }

    /// <summary>A determinant-one integer fixture reaches the inconclusive Double filter and is resolved with positive sign.</summary>
    [Fact]
    public void ResolvesAUnimodularTransformTheDoubleFilterCannotDecide()
    {
        var values = LargeUnimodular();
        Assert.True(DoubleFilterIsInconclusive(values), "This case must reach the exact dyadic path.");
        Assert.Equal(1, ExactSign(values));
        Assert.Equal(1, SceneRigidOrientation.GetSign(Linear(values)));
    }

    /// <summary>Swapping two rows of the difficult determinant-one fixture retains the fallback case and reverses its sign.</summary>
    [Fact]
    public void ResolvesTheReflectionOfThatTransform()
    {
        var values = LargeUnimodular();
        (values[0], values[1]) = (values[1], values[0]);
        Assert.True(DoubleFilterIsInconclusive(values), "This case must reach the exact dyadic path.");
        Assert.Equal(-1, ExactSign(values));
        Assert.Equal(-1, SceneRigidOrientation.GetSign(Linear(values)));
    }

    /// <summary>
    ///     Four hundred seeded integer transforms agree with an independent BigInteger oracle and cover both
    ///     orientations.
    /// </summary>
    [Fact]
    public void AgreesWithExactArithmeticAcrossManyLargeIntegerTransforms()
    {
        var random = new Random(20260911);
        var checkedSigns = new HashSet<int>();
        for (var iteration = 0; iteration < 400; iteration++)
        {
            var values = new[] { new long[3], new long[3], new long[3] };
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                values[row][column] = random.Next(-(1 << 20), 1 << 20);
            }

            var expected = ExactSign(values);
            checkedSigns.Add(expected);
            Assert.Equal(expected, SceneRigidOrientation.GetSign(Linear(values)));
        }

        // The sweep is only meaningful if it produced both orientations.
        Assert.Contains(1, checkedSigns);
        Assert.Contains(-1, checkedSigns);
    }

    /// <summary>Adding translation to an identity linear block leaves its positive orientation unchanged.</summary>
    [Fact]
    public void TranslationDoesNotChangeOrientation()
    {
        var matrix = Linear([[1, 0, 0], [0, 1, 0], [0, 0, 1]]);
        matrix.M41 = 5000f;
        matrix.M42 = -250f;
        matrix.M43 = 12.5f;
        Assert.Equal(1, SceneRigidOrientation.GetSign(matrix));
    }
}
