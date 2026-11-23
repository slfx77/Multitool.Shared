// SPDX-License-Identifier: 0BSD

using System.Collections;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks complete stored-palette skin execution domains, including every intermediate store and zero-weight
///     slot.
/// </summary>
public sealed class SceneGranny2SkinDefinedBoundsTests
{
    private static readonly int[] SameJoint = [0, 0, 0, 0];
    private static readonly int[] FourJoints = [0, 1, 2, 3];
    private static readonly int[] ZeroWeightJoint = [0, 1, 0, 0];
    private static readonly int[] DuplicateJoints = [1, 0, 1, 0];
    private static readonly byte[] SingleWeight = [255, 0, 0, 0];
    private static readonly byte[] DoubleWeight = [255, 255, 0, 0];
    private static readonly byte[] FourWeights = [255, 255, 255, 255];
    private static readonly byte[] RawWeights = [23, 0, 151, 41];

    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly SceneAffineMatrixEnvelope[] IdentityPalette = [Identity];

    /// <summary>Defined entries preserve legacy bounds and enclose native samples across independent varying stored palettes.</summary>
    /// <param name="position">Whether translation contributes before the source component additions.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WholePaletteBoxesRetainRawNativeOutputs(bool position)
    {
        var token = TestContext.Current.CancellationToken;
        Matrix4x4[] first =
        [
            Matrix4x4.CreateScale(2, 3, 4) with { M21 = -.5f, M41 = 2 },
            Matrix4x4.CreateScale(-2, 4, 3) with { M32 = .25f, M42 = -1 }
        ];
        Matrix4x4[] last =
        [
            Matrix4x4.CreateScale(3, -2, 2) with { M21 = .75f, M41 = -3 },
            Matrix4x4.CreateScale(1, 2, 4) with { M32 = -.5f, M42 = 5 }
        ];
        SceneAffineMatrixEnvelope[] palette = [Hull(first[0], last[0]), Hull(first[1], last[1])];
        var value = new Vector3(.25f, -2, 3.5f);
        var defined = Sentinels();
        Apply(position, value, DuplicateJoints, RawWeights, palette, defined, token);
        var legacy = Sentinels();
        if (position)
        {
            SceneGranny2SkinBounds.TransformPosition(value, DuplicateJoints, RawWeights, palette, legacy, token);
        }
        else
        {
            SceneGranny2SkinBounds.TransformDirection(value, DuplicateJoints, RawWeights, palette, legacy, token);
        }

        Assert.Equal(legacy, defined);
        for (var sample = 0; sample <= 16; sample++)
        {
            Matrix4x4[] actual =
            [
                Matrix4x4.Lerp(first[0], last[0], sample / 16f),
                Matrix4x4.Lerp(first[1], last[1], sample * 7 % 17 / 16f)
            ];
            var result = position
                ? SceneGranny2SkinMath.TransformPosition(value, DuplicateJoints, RawWeights, actual, token)
                : SceneGranny2SkinMath.TransformDirection(value, DuplicateJoints, RawWeights, actual, token);
            for (var lane = 0; lane < 3; lane++)
            {
                Assert.InRange(result[lane], defined[lane].Low, defined[lane].High);
            }
        }

        Assert.Equal(94, defined[3].Low);
    }

    /// <summary>Crossing signed zero and Float32 subnormals introduces no PC24-only interior rejection in this SSE kernel.</summary>
    /// <param name="position">Whether to exercise the position or raw direction entry.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedSubnormalInteriorsRemainDefined(bool position)
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = Bound.FromBounds(-2d * float.Epsilon, 2d * float.Epsilon);
        var bounds = Sentinels();
        Apply(position, Vector3.UnitX, SameJoint, DoubleWeight, [new SceneAffineMatrixEnvelope(lanes)], bounds, token);
        for (var sample = -2; sample <= 2; sample++)
        {
            Matrix4x4[] palette = [Matrix4x4.Identity with { M11 = sample * float.Epsilon }];
            var actual = position
                ? SceneGranny2SkinMath.TransformPosition(Vector3.UnitX, SameJoint, DoubleWeight, palette, token)
                : SceneGranny2SkinMath.TransformDirection(Vector3.UnitX, SameJoint, DoubleWeight, palette, token);
            Assert.InRange(actual.X, bounds[0].Low, bounds[0].High);
        }

        Assert.Equal(-4d * float.Epsilon, bounds[0].Low);
        Assert.Equal(4d * float.Epsilon, bounds[0].High);
    }

    /// <summary>A finite final cancellation or zero byte cannot hide an overflowing earlier product or pair sum.</summary>
    /// <param name="position">Whether to use position or direction contributions.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryIntermediateMustRemainFiniteBeforePublication(bool position)
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[0] = Bound.FromBounds(1, float.MaxValue);
        var output = Sentinels();
        Assert.Throws<ArithmeticException>(() => Apply(position, new Vector3(2, 0, 0), ZeroWeightJoint, SingleWeight,
            [Identity, new SceneAffineMatrixEnvelope(lanes)], output, token));
        AssertSentinels(output);

        var maximum = float.MaxValue * .75f;
        var positive = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M11 = maximum });
        var negative = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity with { M11 = -maximum });
        Assert.Throws<ArithmeticException>(() => Apply(position, Vector3.UnitX, FourJoints, FourWeights,
            [positive, positive, negative, negative], output, token));
        AssertSentinels(output);
    }

    /// <summary>Unused translation and zero-weight matrices still require a representable stored Float32 palette domain.</summary>
    [Fact]
    public void DefinedDomainRejectsUnstorableUnusedPaletteComponents()
    {
        var token = TestContext.Current.CancellationToken;
        var lanes = Identity.Components.ToArray();
        lanes[12] = Bound.Exact(Math.BitIncrement(float.MaxValue));
        SceneAffineMatrixEnvelope[] palette = [Identity, new(lanes)];
        var legacy = Sentinels();
        SceneGranny2SkinBounds.TransformDirection(Vector3.UnitX, ZeroWeightJoint, SingleWeight, palette, legacy, token);
        Assert.Equal(1, legacy[0].Low);
        var defined = Sentinels();
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneGranny2SkinBounds.TransformDirectionDefined(
            Vector3.UnitX, ZeroWeightJoint, SingleWeight, palette, defined, token));
        AssertSentinels(defined);
    }

    /// <summary>Validation and cancellation during referenced-palette access leave every caller lane unchanged.</summary>
    /// <param name="position">Whether to validate the position or direction entry.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAndMalformedSlotsPreserveAtomicOutput(bool position)
    {
        var token = TestContext.Current.CancellationToken;
        var result = Sentinels();
        Assert.Throws<ArgumentException>(() =>
            Apply(position, Vector3.One, [], SingleWeight, IdentityPalette, result, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Apply(position, Vector3.One, ZeroWeightJoint, SingleWeight, IdentityPalette, result, token));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
                Apply(position, Vector3.One, SameJoint, SingleWeight, IdentityPalette, result, canceled.Token))
            .CancellationToken);
        using var during = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Equal(during.Token, Assert.Throws<OperationCanceledException>(() =>
                Apply(position, Vector3.One, SameJoint, SingleWeight, new CancelingPalette(during), result,
                    during.Token))
            .CancellationToken);
        AssertSentinels(result);
    }

    /// <summary>Calls the selected whole-domain API with capturable arrays and the test's cancellation token.</summary>
    /// <param name="position">Whether translation participates.</param>
    /// <param name="value">Original tuple.</param>
    /// <param name="indices">Original four slots.</param>
    /// <param name="weights">Original four bytes.</param>
    /// <param name="palette">Already stored palette boxes.</param>
    /// <param name="destination">Caller output buffer.</param>
    /// <param name="token">Cancellation for the requested operation.</param>
    private static void Apply(bool position, Vector3 value, int[] indices, byte[] weights,
        IReadOnlyList<SceneAffineMatrixEnvelope> palette, Bound[] destination, CancellationToken token)
    {
        if (position)
        {
            SceneGranny2SkinBounds.TransformPositionDefined(value, indices, weights, palette, destination, token);
        }
        else
        {
            SceneGranny2SkinBounds.TransformDirectionDefined(value, indices, weights, palette, destination, token);
        }
    }

    /// <summary>Encloses every independent component between two finite stored palette matrices.</summary>
    /// <param name="first">First endpoint matrix.</param>
    /// <param name="last">Last endpoint matrix.</param>
    /// <returns>The complete affine component box.</returns>
    private static SceneAffineMatrixEnvelope Hull(Matrix4x4 first, Matrix4x4 last)
    {
        var values = new Bound[16];
        for (var lane = 0; lane < values.Length; lane++)
        {
            values[lane] = Bound.FromBounds(Math.Min(first[lane / 4, lane % 4], last[lane / 4, lane % 4]),
                Math.Max(first[lane / 4, lane % 4], last[lane / 4, lane % 4]));
        }

        return new SceneAffineMatrixEnvelope(values);
    }

    /// <summary>Allocates distinct caller-owned sentinel lanes, including one untouched trailing lane.</summary>
    /// <returns>The original output buffer.</returns>
    private static Bound[] Sentinels()
    {
        return [Bound.Exact(91), Bound.Exact(92), Bound.Exact(93), Bound.Exact(94)];
    }

    /// <summary>Checks atomic failure without accepting a partial write to any result or trailing lane.</summary>
    /// <param name="actual">The caller-owned output buffer after a refused operation.</param>
    private static void AssertSentinels(Bound[] actual)
    {
        for (var lane = 0; lane < actual.Length; lane++)
        {
            Assert.Equal(91 + lane, actual[lane].Low);
            Assert.Equal(91 + lane, actual[lane].High);
        }
    }

    /// <summary>Requests cancellation during palette access without introducing malformed matrix evidence.</summary>
    /// <param name="cancellation">The active operation's cancellation source.</param>
    private sealed class CancelingPalette(CancellationTokenSource cancellation)
        : IReadOnlyList<SceneAffineMatrixEnvelope>
    {
        /// <summary>The one valid palette slot.</summary>
        public int Count => 1;

        /// <summary>Returns valid evidence after deterministically canceling the active operation.</summary>
        public SceneAffineMatrixEnvelope this[int index]
        {
            get
            {
                cancellation.Cancel();
                return IdentityPalette[index];
            }
        }

        /// <summary>Enumerates the retained valid palette.</summary>
        /// <returns>The identity palette enumerator.</returns>
        public IEnumerator<SceneAffineMatrixEnvelope> GetEnumerator()
        {
            return ((IEnumerable<SceneAffineMatrixEnvelope>)IdentityPalette).GetEnumerator();
        }

        /// <summary>Provides the nongeneric palette enumerator.</summary>
        /// <returns>The same retained palette enumeration.</returns>
        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
