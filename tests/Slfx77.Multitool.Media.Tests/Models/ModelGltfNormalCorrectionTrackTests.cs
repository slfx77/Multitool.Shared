// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks validated generated-channel ownership against the complete standalone enclosure contract.</summary>
public sealed class ModelGltfNormalCorrectionTrackTests
{
    /// <summary>Owned queries retain every bit of standalone bounds across held endpoints, exact keys and crossed segments.</summary>
    /// <param name="keyCount">One key, a short curve or a larger retained domain with distant keys.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(257)]
    public void OwnedWindowsMatchStandaloneImages(int keyCount)
    {
        var token = TestContext.Current.CancellationToken;
        var times = new float[keyCount];
        var weights = new float[keyCount * 9];
        for (var key = 0; key < keyCount; key++)
        {
            times[key] = key + 1;
            for (var lane = 0; lane < 9; lane++)
            {
                weights[key * 9 + lane] = ((key * 7 + lane * 3) % 17 - 8) / 8f;
            }
        }

        weights[0] = BitConverter.Int32BitsToSingle(int.MinValue);
        var track = new SceneMorphTrack(4, 9, times, weights);
        var owner = new ModelGltfNormalCorrectionTrack(track, token);
        Assert.Same(track, owner.Track);
        (float First, float Last)[] windows =
        [
            (-2, 0), (1, 1), (1.25f, 1.75f), (0, keyCount + 2),
            (keyCount, keyCount), (keyCount + .25f, keyCount + .5f), (keyCount - .25f, keyCount + .25f)
        ];
        foreach (var (first, last) in windows)
        {
            var expected = ModelGltfNormalCorrectionBasis.EncloseWeights(track, first, last, token);
            EqualBits(expected, owner.Enclose(first, last, token));
            EqualBits(expected, owner.Enclose(first, last, token));
        }
    }

    /// <summary>Adjacent Float32 keys retain the unchanged copy-only endpoint path without interpolation widening.</summary>
    [Fact]
    public void AdjacentKeysKeepIdenticalStoredImages()
    {
        var token = TestContext.Current.CancellationToken;
        var values = new float[18];
        Array.Fill(values, -.25f, 9, 9);
        values[0] = BitConverter.Int32BitsToSingle(int.MinValue);
        var track = new SceneMorphTrack(0, 9, [0, float.Epsilon], values);
        var owner = new ModelGltfNormalCorrectionTrack(track, token);
        EqualBits(ModelGltfNormalCorrectionBasis.EncloseWeights(track, 0, 0, token), owner.Enclose(0, 0, token));
        EqualBits(ModelGltfNormalCorrectionBasis.EncloseWeights(track, 0, float.Epsilon, token),
            owner.Enclose(0, float.Epsilon, token));
        EqualBits(ModelGltfNormalCorrectionBasis.EncloseWeights(track, float.Epsilon, 1, token),
            owner.Enclose(float.Epsilon, 1, token));
    }

    /// <summary>Ownership validates the entire immutable domain before any narrow query can omit invalid distant data.</summary>
    /// <param name="defect">Distant nonfinite value, repeated terminal key, wrong value count or invalid node identity.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MalformedDistantDataPreventsOwnership(int defect)
    {
        var token = TestContext.Current.CancellationToken;
        var times = new float[257];
        for (var key = 0; key < times.Length; key++)
        {
            times[key] = key;
        }

        var values = new float[times.Length * 9 - (defect == 2 ? 1 : 0)];
        if (defect == 0)
        {
            values[^1] = float.NaN;
        }

        if (defect == 1)
        {
            times[^1] = times[^2];
        }

        var track = new SceneMorphTrack(defect == 3 ? -1 : 0, 9, times, values);
        Assert.Throws<InvalidDataException>(() => new ModelGltfNormalCorrectionTrack(track, token));
        Assert.Throws<InvalidDataException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(track, 0, 0, token));
        // The standalone entry historically rejects its window before inspecting a malformed track.
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfNormalCorrectionBasis.EncloseWeights(track, 1, 0, token));
    }

    /// <summary>Validation is not skipped for channels whose interpolation is outside the generated linear profile.</summary>
    /// <param name="interpolation">A policy which cannot be owned by this linear correction implementation.</param>
    [Theory]
    [InlineData(SceneInterpolation.Step)]
    [InlineData(SceneInterpolation.CubicSpline)]
    public void UnsupportedPolicyPreventsOwnership(SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMorphTrack(0, 9, [0], new float[9], interpolation);
        Assert.Throws<NotSupportedException>(() => new ModelGltfNormalCorrectionTrack(track, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfNormalCorrectionBasis.EncloseWeights(track, 0, 0, token));
    }

    /// <summary>Each cached-domain query still validates its own time window with the same public parameter identity.</summary>
    /// <param name="first">Invalid starting endpoint or start beyond the end.</param>
    /// <param name="last">Requested ending endpoint.</param>
    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0f, float.PositiveInfinity)]
    [InlineData(1f, 0f)]
    public void OwnedQueriesRejectInvalidWindows(float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMorphTrack(0, 9, [0], new float[9]);
        var owner = new ModelGltfNormalCorrectionTrack(track, token);
        var original = Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfNormalCorrectionBasis.EncloseWeights(track, first, last, token));
        var retained = Assert.Throws<ArgumentOutOfRangeException>(() => owner.Enclose(first, last, token));
        Assert.Equal(original.ParamName, retained.ParamName);
    }

    /// <summary>Cancellation applies to owner construction and to already used owners and windows.</summary>
    [Fact]
    public async Task OwnedQueriesNeverBypassCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneMorphTrack(0, 9, [0, 1], new float[18]);
        var owner = new ModelGltfNormalCorrectionTrack(track, token);
        Assert.Equal(9, owner.Enclose(0, 0, token).Count);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();
        var query = Assert.Throws<OperationCanceledException>(() => owner.Enclose(0, 0, canceled.Token));
        var creation =
            Assert.Throws<OperationCanceledException>(() => new ModelGltfNormalCorrectionTrack(track, canceled.Token));
        Assert.Equal(canceled.Token, query.CancellationToken);
        Assert.Equal(canceled.Token, creation.CancellationToken);
    }

    /// <summary>The owner retains the original immutable channel rather than borrowing the caller's constructor buffers.</summary>
    [Fact]
    public void MutatingConstructorInputsCannotInvalidateOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, 1];
        var values = new float[18];
        Array.Fill(values, .25f, 9, 9);
        var track = new SceneMorphTrack(2, 9, times, values);
        var owner = new ModelGltfNormalCorrectionTrack(track, token);
        var before = owner.Enclose(.25f, .75f, token);
        times[1] = -5;
        values[^1] = float.NaN;
        Assert.Same(track, owner.Track);
        Assert.Equal(1, owner.Track.Times[1]);
        Assert.Equal(.25f, owner.Track.Weights[^1]);
        EqualBits(before, owner.Enclose(.25f, .75f, token));
    }

    /// <summary>Requires identical enclosures instead of accepting numerically close or widened bounds.</summary>
    /// <param name="expected">The existing standalone or earlier immutable query result.</param>
    /// <param name="actual">The owned query result.</param>
    private static void EqualBits(IReadOnlyList<SceneClockInterval> expected, IReadOnlyList<SceneClockInterval> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var lane = 0; lane < expected.Count; lane++)
        {
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].Low),
                BitConverter.DoubleToInt64Bits(actual[lane].Low));
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected[lane].High),
                BitConverter.DoubleToInt64Bits(actual[lane].High));
        }
    }
}
