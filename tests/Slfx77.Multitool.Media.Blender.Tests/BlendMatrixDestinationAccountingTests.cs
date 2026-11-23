// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks affine query work against the unchanged complete numeric path, including native key-search branches.</summary>
public sealed class BlendMatrixDestinationAccountingTests
{
    private static readonly float[] Times = [0, 1, 2];

    /// <summary>Only discarded border operations disappear; every other interval endpoint remains bit-identical.</summary>
    /// <param name="query">Selects a full, interpolated, snapped, boundary or held-tail time range.</param>
    /// <param name="step">Uses STEP controls rather than LINEAR controls.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, false)]
    [InlineData(7, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(7, true)]
    public void AffineQueriesPreserveBitsAndChargeOnlyRetainedArithmetic(int query, bool step)
    {
        var token = TestContext.Current.CancellationToken;
        var values = Values();
        var interpolation = step ? SceneInterpolation.Step : SceneInterpolation.Linear;
        var numeric = BlendNumericDestinationCertificate.Prepare(Times, values, 16, interpolation, null, token, 3);
        var matrix = BlendMatrixDestinationCertificate.Prepare(Times, values, interpolation, null, token, 3);
        var (first, last, saved) = Window(query);
        var numericWork = 0;
        var matrixWork = 0;
        var expected = numeric.Enclose(first, last, token, count => numericWork += count);
        var actual = matrix.Enclose(first, last, token, count => matrixWork += count);

        AssertBounds(expected, actual);
        Assert.True(matrixWork > 0);
        Assert.Equal(saved, numericWork - matrixWork);
        Assert.Equal(numeric.Values, matrix.Values);
        Assert.Equal(numeric.NativeErrors, matrix.NativeErrors);
        if (query is 2 or 4)
        {
            Assert.Equal(0, actual.Components[0].Low);
            Assert.Equal(float.Epsilon, actual.Components[0].High);
            Assert.Equal(-(double)float.Epsilon, actual.Components[1].Low);
            Assert.Equal(0, actual.Components[1].High);
            Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(matrix.Values[20]));
        }
    }

    /// <summary>Every retained work boundary preserves exact refusal identity or cancellation without publishing a window.</summary>
    /// <param name="query">Selects the chord, exact-key, narrow-snap or nonsnapped singleton branch.</param>
    /// <param name="cancel">Cancels inside the observer instead of throwing a resource refusal.</param>
    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void AffineWorkFailureAndCancellationPublishNothing(int query, bool cancel)
    {
        var token = TestContext.Current.CancellationToken;
        var matrix =
            BlendMatrixDestinationCertificate.Prepare(Times, Values(), SceneInterpolation.Linear, null, token, 3);
        var (first, last, _) = Window(query);
        var completeWork = 0;
        var expected = matrix.Enclose(first, last, token, count => completeWork += count);
        Assert.True(completeWork > 0);
        for (var stopAt = 1; stopAt <= completeWork; stopAt++)
        {
            var refusal = SceneBoundResourceFailure.Create("Fixture affine query allowance exhausted.");
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            SceneAffineMatrixEnvelope? published = null;
            var admitted = 0;
            var failure = Record.Exception(() => published = matrix.Enclose(first, last, cancellation.Token, count =>
            {
                if (admitted + count == stopAt)
                {
                    if (cancel)
                    {
                        cancellation.Cancel();
                    }
                    else
                    {
                        throw refusal;
                    }
                }

                admitted += count;
            }));
            Assert.Null(published);
            if (cancel)
            {
                Assert.Equal(cancellation.Token, Assert.IsType<OperationCanceledException>(failure).CancellationToken);
            }
            else
            {
                Assert.Same(refusal, failure);
                Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
            }

            Assert.Equal(cancel ? stopAt : stopAt - 1, admitted);
        }

        AssertBounds(expected.Components, matrix.Enclose(first, last, token));
    }

    /// <summary>Sixteen-component numeric data remains unrestricted while invalid affine controls cannot reach the shortcut.</summary>
    [Fact]
    public void GenericNumericBorderRemainsDataAndInvalidMatrixBorderIsRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var values = Values();
        values[3] = .25f;
        var numeric =
            BlendNumericDestinationCertificate.Prepare(Times, values, 16, SceneInterpolation.Linear, null, token, 3);
        Assert.Equal(.25, numeric.Enclose(0, 0, token)[3].Low);
        Assert.Equal(.25, numeric.Enclose(0, 0, token)[3].High);
        Assert.Throws<NotSupportedException>(() =>
            BlendMatrixDestinationCertificate.Prepare(Times, values, SceneInterpolation.Linear, null, token, 3));
    }

    /// <summary>Returns fixed source-independent controls with meaningful subnormal and signed-zero interior key lanes.</summary>
    private static float[] Values()
    {
        var values = new float[48];
        for (var key = 0; key < Times.Length; key++)
        {
            for (var lane = 0; lane < 16; lane++)
            {
                var value = (key * 17 + lane) / 8f;
                if ((lane & 3) == 3)
                {
                    value = lane == 15 ? 1 : 0;
                }

                values[key * 16 + lane] = value;
            }
        }

        values[16] = float.Epsilon;
        values[17] = -float.Epsilon;
        values[20] = BitConverter.Int32BitsToSingle(int.MinValue);
        return values;
    }

    /// <summary>Supplies ranges that distinguish stored-load searches from the two-endpoint chord and native-error path.</summary>
    /// <param name="query">The fixed range identity.</param>
    /// <returns>Stored endpoints and the exact number of discarded border operations avoided.</returns>
    private static (float First, float Last, int Saved) Window(int query)
    {
        return query switch
        {
            0 => (0, 3, 4),
            1 => (.25f, .75f, 12),
            2 => (1, 1, 0),
            3 => (.5f, .5f, 12),
            4 => (MathF.BitDecrement(1), MathF.BitIncrement(1), 0),
            5 => (.5f, MathF.BitIncrement(.5f), 12),
            6 => (.999996f, MathF.BitDecrement(1), 12),
            7 => (2.25f, 3, 12),
            _ => throw new ArgumentOutOfRangeException(nameof(query))
        };
    }

    /// <summary>Checks every retained endpoint bit and independently asserts the four exact affine constants.</summary>
    /// <param name="expected">Unrestricted numeric bounds or a previous complete affine result.</param>
    /// <param name="actual">The affine result under test.</param>
    private static void AssertBounds(IReadOnlyList<SceneClockInterval> expected, SceneAffineMatrixEnvelope actual)
    {
        Assert.Equal(16, actual.Components.Count);
        for (var lane = 0; lane < 16; lane++)
        {
            var low = expected[lane].Low;
            var high = expected[lane].High;
            if ((lane & 3) == 3)
            {
                low = high = lane == 15 ? 1d : 0d;
            }

            Assert.Equal(BitConverter.DoubleToInt64Bits(low),
                BitConverter.DoubleToInt64Bits(actual.Components[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(high),
                BitConverter.DoubleToInt64Bits(actual.Components[lane].High));
        }
    }
}
