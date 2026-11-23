// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks skin enclosures against independent literal arithmetic oracles and varying original runtime palettes.</summary>
public sealed class SceneGranny2SkinBoundsTests
{
    private static readonly bool[] PositionModes = [false, true];
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly int[] OrderedJoints = [0, 1, 2, 3];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly byte[] FullWeights = [255, 255, 255, 255];
    private static readonly int[] ExpectedVaryingIndices = [2, 0, 2, 1];
    private static readonly byte[] ExpectedVaryingWeights = [23, 0, 151, 41];

    private static readonly SceneAffineMatrixEnvelope[] IdentityPalette =
        [SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity)];

    /// <summary>The exact reciprocal multiplication retains the independent one-bit-sensitive byte conversion oracle.</summary>
    /// <param name="weight">The original byte.</param>
    /// <param name="expectedBits">The independently rounded product bits.</param>
    [Theory]
    [InlineData(3, 0x3c40c0c2)]
    [InlineData(7, 0x3ce0e0e2)]
    public void StoredReciprocalMatchesLiteralBits(byte weight, int expectedBits)
    {
        foreach (var position in PositionModes)
        {
            var result = Sentinels();
            Apply(position, Vector3.UnitX, SameJoint, [weight, 0, 0, 0], IdentityPalette, result);
            AssertBits(expectedBits, 0, 0, result);
            Assert.Equal(94, result[3].Low);
            Assert.Equal(95, result[4].High);
        }
    }

    /// <summary>Pair grouping, source slot order and intermediate cancellation retain independent exact point results.</summary>
    [Fact]
    public void OriginalPairsAndSlotOrderRemainDistinct()
    {
        SceneAffineMatrixEnvelope[] palette =
        [
            Contribution(16777216), Contribution(1), Contribution(-16777216), Contribution(1)
        ];
        foreach (var position in PositionModes)
        {
            var value = position ? Vector3.Zero : Vector3.UnitX;
            var result = Sentinels();
            Apply(position, value, OrderedJoints, FullWeights, palette, result);
            AssertBits(BitConverter.SingleToInt32Bits(1), 0, 0, result);
            Apply(position, value, [0, 2, 1, 3], FullWeights, palette, result);
            AssertBits(BitConverter.SingleToInt32Bits(2), 0, 0, result);
            palette[3] = Contribution(-1);
            Apply(position, value, OrderedJoints, FullWeights, palette, result);
            AssertBits(0, 0, 0, result);
            palette[3] = Contribution(1);
        }
    }

    /// <summary>Translation precedes cancellation, and a product store prevents accidental multiply-add contraction.</summary>
    [Fact]
    public void TranslationOrderAndUnfusedProductsMatchLiteralResults()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = 16777216;
        matrix.M21 = -16777216;
        matrix.M31 = 1;
        matrix.M41 = 1;
        var result = Sentinels();
        Apply(true, Vector3.One, SameJoint, SingleWeight, [SceneAffineMatrixEnvelope.FromMatrix(matrix)], result);
        AssertBits(BitConverter.SingleToInt32Bits(1), BitConverter.SingleToInt32Bits(1),
            BitConverter.SingleToInt32Bits(1), result);
        matrix = Matrix4x4.Identity;
        matrix.M11 = BitConverter.Int32BitsToSingle(0x3f7ffffe);
        matrix.M41 = -1;
        Apply(true, new Vector3(BitConverter.Int32BitsToSingle(0x3f800001), 0, 0), SameJoint,
            SingleWeight, [SceneAffineMatrixEnvelope.FromMatrix(matrix)], result);
        AssertBits(0, 0, 0, result);
    }

    /// <summary>
    ///     Duplicate slots, nonunit sums and directions preserve forward scale instead of inverse transpose or
    ///     normalization.
    /// </summary>
    [Fact]
    public void RepeatedJointsPreserveWeightAndDirectionAmplitude()
    {
        var matrix = Matrix4x4.CreateScale(2, 3, 4);
        matrix.Translation = new Vector3(9, 10, 11);
        SceneAffineMatrixEnvelope[] palette = [SceneAffineMatrixEnvelope.FromMatrix(matrix)];
        var result = Sentinels();
        Apply(true, Vector3.One, SameJoint, [255, 255, 0, 0], palette, result);
        AssertVector(new Vector3(22, 26, 30), result);
        Apply(false, Vector3.One, SameJoint, [255, 255, 0, 0], palette, result);
        AssertVector(new Vector3(4, 6, 8), result);
        Apply(true, Vector3.One, SameJoint, [0, 0, 0, 0], palette, result);
        AssertBits(0, 0, 0, result);
    }

    /// <summary>Point intervals preserve gradual underflow and the all-negative-zero native direction result.</summary>
    [Fact]
    public void SubnormalAndSignedZeroEncodingsSurvive()
    {
        var result = Sentinels();
        Apply(true, new Vector3(float.Epsilon, 0, 0), SameJoint, SingleWeight, IdentityPalette, result);
        AssertBits(1, 0, 0, result);
        var negativeZero = BitConverter.Int32BitsToSingle(int.MinValue);
        Apply(false, new Vector3(negativeZero), SameJoint, FullWeights, IdentityPalette, result);
        AssertBits(int.MinValue, int.MinValue, int.MinValue, result);
    }

    /// <summary>Non-singleton independent palettes enclose each real four-slot runtime output without changing caller buffers.</summary>
    [Fact]
    public void VaryingPalettesEncloseRuntimePositionsAndDirections()
    {
        Matrix4x4[] starts = [Matrix4x4.Identity, Matrix4x4.CreateScale(-2, 3, .5f), Matrix4x4.CreateScale(4, -1, 2)];
        Matrix4x4[] stops =
            [Matrix4x4.CreateScale(3, -2, 2), Matrix4x4.CreateScale(1, -4, 2), Matrix4x4.CreateScale(-3, 2, 1)];
        for (var joint = 0; joint < starts.Length; joint++)
        {
            starts[joint].Translation = new Vector3(-4 + joint, 2 * joint, 1 - joint);
            stops[joint].Translation = new Vector3(8 - joint, -4 * joint, 3 + joint);
            starts[joint].M21 = -.5f;
            stops[joint].M21 = .75f;
            starts[joint].M32 = 1;
            stops[joint].M32 = -.5f;
        }

        var bounds = new SceneAffineMatrixEnvelope[starts.Length];
        for (var joint = 0; joint < bounds.Length; joint++)
        {
            bounds[joint] = Hull(starts[joint], stops[joint]);
        }

        int[] indices = [2, 0, 2, 1];
        byte[] weights = [23, 0, 151, 41];
        var value = new Vector3(.25f, -2, 3.5f);
        var token = TestContext.Current.CancellationToken;
        foreach (var position in PositionModes)
        {
            var result = Sentinels();
            Apply(position, value, indices, weights, bounds, result);
            for (var sample = 0; sample < 33; sample++)
            {
                var palette = new Matrix4x4[starts.Length];
                for (var joint = 0; joint < palette.Length; joint++)
                {
                    palette[joint] = Matrix4x4.Lerp(starts[joint], stops[joint], (sample * 7 + joint * 3) % 33 / 32f);
                }

                var actual = position
                    ? SceneGranny2SkinMath.TransformPosition(value, indices, weights, palette, token)
                    : SceneGranny2SkinMath.TransformDirection(value, indices, weights, palette, token);
                for (var axis = 0; axis < 3; axis++)
                {
                    Assert.InRange(actual[axis], result[axis].Low, result[axis].High);
                }
            }

            Assert.Equal(94, result[3].Low);
            Assert.Equal(95, result[4].High);
        }

        Assert.Equal(ExpectedVaryingIndices, indices);
        Assert.Equal(ExpectedVaryingWeights, weights);
        Assert.Equal(-.5, bounds[0].Components[4].Low);
        Assert.Equal(.75, bounds[0].Components[4].High);
    }

    /// <summary>Malformed lane counts, nonfinite source and a short destination all fail without a partial write.</summary>
    [Fact]
    public void MalformedArgumentsLeaveDestinationUnchanged()
    {
        foreach (var position in PositionModes)
        {
            var result = Sentinels();
            foreach (var counts in new[] { (3, 4), (5, 4), (4, 3), (4, 5) })
            {
                Assert.Throws<ArgumentException>(() => Apply(position, Vector3.One, new int[counts.Item1],
                    new byte[counts.Item2], IdentityPalette, result));
            }

            Assert.Throws<ArgumentNullException>(() =>
                Apply(position, Vector3.One, SameJoint, SingleWeight, null!, result));
            Assert.Throws<ArgumentException>(() =>
                Apply(position, new Vector3(float.NaN, 0, 0), SameJoint, SingleWeight, IdentityPalette, result));
            var shortOutput = new[] { Bound.Exact(10), Bound.Exact(20) };
            Assert.Throws<ArgumentException>(() =>
                Apply(position, Vector3.One, SameJoint, SingleWeight, IdentityPalette, shortOutput));
            Assert.Equal(10, shortOutput[0].Low);
            Assert.Equal(20, shortOutput[1].High);
            AssertUnchanged(result);
        }
    }

    /// <summary>Every zero-weight slot still requires a valid matrix and executes potentially overflowing arithmetic.</summary>
    [Fact]
    public void ZeroWeightSlotsCannotHideInvalidIndicesMatricesOrOverflow()
    {
        foreach (var position in PositionModes)
        {
            var result = Sentinels();
            foreach (var invalid in new[] { -1, 1 })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => Apply(position, Vector3.One, [0, 0, 0, invalid],
                    SingleWeight, IdentityPalette, result));
            }

            SceneAffineMatrixEnvelope[] missing = [IdentityPalette[0], null!];
            Assert.Throws<ArgumentException>(() =>
                Apply(position, Vector3.One, [0, 0, 0, 1], SingleWeight, missing, result));
            SceneAffineMatrixEnvelope[] overflowing =
                [IdentityPalette[0], SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue))];
            Assert.Throws<ArithmeticException>(() =>
                Apply(position, new Vector3(2, 0, 0), [0, 1, 0, 0], SingleWeight, overflowing, result));
            AssertUnchanged(result);
        }
    }

    /// <summary>Cancellation before validation and during palette access prevents the final atomic copy for either channel.</summary>
    [Fact]
    public void CancellationBeforeAndDuringWorkPreservesEveryDestinationLane()
    {
        foreach (var position in PositionModes)
        {
            var result = Sentinels();
            var canceled = new CancellationToken(true);
            Assert.Equal(canceled,
                Assert.Throws<OperationCanceledException>(() =>
                    Apply(position, Vector3.One, [], [], null!, result, canceled)).CancellationToken);
            using var cancellation = new CancellationTokenSource();
            var palette = new CancelingPalette(cancellation);
            Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() => Apply(position,
                Vector3.One,
                SameJoint, SingleWeight, palette, result, cancellation.Token)).CancellationToken);
            AssertUnchanged(result);
        }
    }

    /// <summary>Calls one public enclosure entry point while keeping test inputs as capturable arrays.</summary>
    private static void Apply(bool position, Vector3 value, int[] indices, byte[] weights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Bound[] destination, CancellationToken? token = null)
    {
        var cancellation = token ?? TestContext.Current.CancellationToken;
        if (position)
        {
            SceneGranny2SkinBounds.TransformPosition(value, indices, weights, palette, destination, cancellation);
        }
        else
        {
            SceneGranny2SkinBounds.TransformDirection(value, indices, weights, palette, destination, cancellation);
        }
    }

    /// <summary>
    ///     Forms exact affine lane hulls of two stored palettes without treating their endpoint values as samples of a
    ///     proof.
    /// </summary>
    private static SceneAffineMatrixEnvelope Hull(Matrix4x4 first, Matrix4x4 last)
    {
        var a = SceneAffineMatrixEnvelope.FromMatrix(first).Components;
        var b = SceneAffineMatrixEnvelope.FromMatrix(last).Components;
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            lanes[lane] = Bound.FromBounds(Math.Min(a[lane].Low, b[lane].Low), Math.Max(a[lane].High, b[lane].High));
        }

        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Creates a matrix whose x-axis direction and origin each give one specified contribution.</summary>
    private static SceneAffineMatrixEnvelope Contribution(float value)
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = value;
        matrix.M41 = value;
        return SceneAffineMatrixEnvelope.FromMatrix(matrix);
    }

    /// <summary>Creates distinct sentinels for output lanes and the untouched trailing domain.</summary>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(91), Bound.Exact(92), Bound.Exact(93), Bound.Exact(94), Bound.Exact(95)];
    }

    /// <summary>Checks both endpoints of every destination lane after an operation that must not publish.</summary>
    private static void AssertUnchanged(Bound[] actual)
    {
        for (var lane = 0; lane < actual.Length; lane++)
        {
            Assert.Equal(91 + lane, actual[lane].Low);
            Assert.Equal(91 + lane, actual[lane].High);
        }
    }

    /// <summary>Checks the stored encodings of one independently expected finite result.</summary>
    private static void AssertVector(Vector3 expected, Bound[] actual)
    {
        AssertBits(BitConverter.SingleToInt32Bits(expected.X),
            BitConverter.SingleToInt32Bits(expected.Y), BitConverter.SingleToInt32Bits(expected.Z), actual);
    }

    /// <summary>Checks both singleton endpoint bit patterns, including signed zero and subnormal values.</summary>
    private static void AssertBits(int x, int y, int z, Bound[] actual)
    {
        int[] expected = [x, y, z];
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(expected[axis], BitConverter.SingleToInt32Bits((float)actual[axis].Low));
            Assert.Equal(expected[axis], BitConverter.SingleToInt32Bits((float)actual[axis].High));
        }
    }

    /// <summary>Cancels deterministically after initial admission while returning a valid immutable palette envelope.</summary>
    private sealed class CancelingPalette(CancellationTokenSource cancellation)
        : IReadOnlyList<SceneAffineMatrixEnvelope>
    {
        /// <summary>The one valid palette identity.</summary>
        public int Count => 1;

        /// <summary>Requests cancellation inside work without changing the referenced valid matrix.</summary>
        public SceneAffineMatrixEnvelope this[int index]
        {
            get
            {
                cancellation.Cancel();
                return IdentityPalette[index];
            }
        }

        /// <summary>Enumerates the same unchanged identity matrix when requested.</summary>
        public IEnumerator<SceneAffineMatrixEnvelope> GetEnumerator()
        {
            return ((IEnumerable<SceneAffineMatrixEnvelope>)IdentityPalette).GetEnumerator();
        }

        /// <summary>Provides the nongeneric palette enumeration.</summary>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
