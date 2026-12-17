// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models.Export;

/// <summary>
///     Checks the shared comparator: the worst vertex over several times and clips with its place, zero for equal
///     positions, non-finite positions as failures with their place, a miss as a reportable measurement, and refused
///     mismatched spans.
/// </summary>
public sealed class SceneVertexDeviationScanTests
{
    /// <summary>Three source vertices shared by every case.</summary>
    private static readonly Vector3[] Source = [new(0, 0, 0), new(1, 0, 0), new(0, 1, 0)];

    /// <summary>The worst of several times and clips is kept with its clip, time, instance and vertex.</summary>
    /// <remarks>Offsets are 3-4-5 triangles and axis steps, so every distance is exact in binary64.</remarks>
    [Fact]
    public void WorstVertexAmongSeveralTimesIsReportedWithItsPlace()
    {
        var scan = new SceneVertexDeviationScan(10);
        Assert.True(scan.Observe(2, 0f, 0, Source, Offset(0, new Vector3(1, 0, 0))));
        Assert.True(scan.Observe(2, .5f, 1, Source, Offset(1, new Vector3(3, 4, 0))));
        Assert.True(scan.Observe(3, .25f, 0, Source, Offset(2, new Vector3(0, 0, 2))));

        Assert.False(scan.Failed);
        Assert.True(scan.HasWorst);
        Assert.Equal(5d, scan.WorstDistance);
        Assert.Equal(2, scan.WorstClipIndex);
        Assert.Equal(.5f, scan.WorstTimeSeconds);
        Assert.Equal(1, scan.WorstInstanceIndex);
        Assert.Equal(1, scan.WorstVertexIndex);
        Assert.Equal(9L, scan.PairCount);
        scan.ThrowIfFailed();

        // A later sample beyond the limit fails this call and the scan, and moves the worst place to it.
        Assert.False(scan.Observe(4, .75f, 0, Source, Offset(2, new Vector3(0, 12, 0))));
        Assert.True(scan.Failed);
        Assert.Equal(12d, scan.WorstDistance);
        Assert.Equal(4, scan.WorstClipIndex);
        Assert.Equal(.75f, scan.WorstTimeSeconds);
        Assert.Equal(2, scan.WorstVertexIndex);
        var failure = Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed(index => $"clip{index}"));
        Assert.Contains("vertex 2", failure.Message, StringComparison.Ordinal);
        Assert.Contains("clip 4 'clip4'", failure.Message, StringComparison.Ordinal);
        Assert.Contains("t = 0.75 s", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Equal positions measure zero and pass a zero limit; equal distances keep the earliest place.</summary>
    [Fact]
    public void EqualPositionsGiveZero()
    {
        var scan = new SceneVertexDeviationScan(0);
        Assert.True(scan.Observe(0, 0f, 0, Source, Source));
        Assert.True(scan.Observe(1, 1f, 0, Source, Source));
        Assert.True(scan.HasWorst);
        Assert.Equal(0d, scan.WorstDistance);
        Assert.False(scan.Failed);
        Assert.Equal(0, scan.WorstClipIndex);
        Assert.Equal(0f, scan.WorstTimeSeconds);
        Assert.Equal(0, scan.WorstVertexIndex);
        scan.ThrowIfFailed();
    }

    /// <summary>A NaN or infinity on either side fails with its place and side, never as the worst distance.</summary>
    /// <param name="inCandidate">Whether the non-finite position is in the candidate (otherwise the source).</param>
    /// <param name="component">The non-finite component value.</param>
    [Theory]
    [InlineData(false, float.NaN)]
    [InlineData(true, float.NaN)]
    [InlineData(true, float.PositiveInfinity)]
    [InlineData(false, float.NegativeInfinity)]
    public void NonFinitePositionIsAFailureWithItsPlace(bool inCandidate, float component)
    {
        var scan = new SceneVertexDeviationScan(1);
        Assert.True(scan.Observe(5, 0f, 0, Source, Source));
        var source = (Vector3[])Source.Clone();
        var candidate = Offset(0, new Vector3(.5f, 0, 0));
        (inCandidate ? candidate : source)[1] = new Vector3(0, component, 0);

        Assert.False(scan.Observe(5, .125f, 3, source, candidate));
        Assert.True(scan.Failed);
        Assert.True(scan.HasNonFinite);
        Assert.Equal(inCandidate, scan.NonFiniteInCandidate);
        Assert.Equal(5, scan.NonFiniteClipIndex);
        Assert.Equal(.125f, scan.NonFiniteTimeSeconds);
        Assert.Equal(3, scan.NonFiniteInstanceIndex);
        Assert.Equal(1, scan.NonFiniteVertexIndex);
        Assert.Equal(.5d, scan.WorstDistance);
        Assert.Equal(0, scan.WorstVertexIndex);

        // A later non-finite position does not replace the first one's place.
        Assert.False(scan.Observe(6, .25f, 0, candidate, source));
        Assert.Equal(5, scan.NonFiniteClipIndex);
        var failure = Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed());
        Assert.Contains("vertex 1", failure.Message, StringComparison.Ordinal);
        Assert.Contains("t = 0.125 s", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Spans of different length, invalid places and invalid limits are refused.</summary>
    [Fact]
    public void MismatchedSpansAndInvalidArgumentsAreRefused()
    {
        var scan = new SceneVertexDeviationScan(1);
        Assert.Throws<ArgumentException>(() => scan.Observe(0, 0f, 0, Source, Source.AsSpan(0, 2)));
        Assert.Throws<ArgumentException>(() => scan.Observe(0, float.NaN, 0, Source, Source));
        Assert.Throws<ArgumentOutOfRangeException>(() => scan.Observe(-1, 0f, 0, Source, Source));
        Assert.Throws<ArgumentOutOfRangeException>(() => scan.Observe(0, 0f, -1, Source, Source));
        Assert.Equal(0L, scan.PairCount);
        Assert.False(scan.HasWorst);
        foreach (var invalid in new[] { -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexDeviationScan(invalid));
        }
    }

    /// <summary>A distance exactly at the limit passes: the limit is the largest distance allowed.</summary>
    [Fact]
    public void ADistanceExactlyAtTheLimitPasses()
    {
        var scan = new SceneVertexDeviationScan(5);
        Assert.True(scan.Observe(0, 0f, 0, Source, Offset(1, new Vector3(3, 4, 0))));
        Assert.Equal(5d, scan.WorstDistance);
        Assert.False(scan.Failed);
        scan.ThrowIfFailed();
    }

    /// <summary>A scan that compared no vertex is no evidence, so it is refused like a failure.</summary>
    [Fact]
    public void AScanThatComparedNothingIsRefused()
    {
        var scan = new SceneVertexDeviationScan(1);
        Assert.False(scan.Failed);
        Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed());

        Assert.True(scan.Observe(0, 0f, 0, [], []));
        Assert.Equal(0L, scan.PairCount);
        Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed());
    }

    /// <summary>A refusal states millimetres through the scale: a quarter unit at two units a metre is 125.</summary>
    [Fact]
    public void ARefusalStatesMillimetresThroughTheScale()
    {
        var scan = new SceneVertexDeviationScan(0.25, unitsPerMetre: 2);
        Assert.False(scan.Observe(0, 0f, 0, Source, Offset(0, new Vector3(1, 0, 0))));
        var failure = Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed());
        Assert.Contains("exceeds 125 mm", failure.Message, StringComparison.Ordinal);
        Assert.Contains(": 500 mm", failure.Message, StringComparison.Ordinal);
        foreach (var invalid in new[] { 0d, -1d, double.NaN, double.PositiveInfinity })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneVertexDeviationScan(1, invalid));
        }
    }

    /// <summary>
    ///     A miss is a measurement: the unmeasured check passes it, and the message names the same place and
    ///     distance that the refusal would state.
    /// </summary>
    [Fact]
    public void AMissIsMeasuredAndDescribedWithoutBeingRefusedAsUnmeasured()
    {
        var scan = new SceneVertexDeviationScan(1);
        Assert.True(scan.Observe(0, 0f, 0, Source, Source));
        Assert.Throws<InvalidOperationException>(() => scan.ExceedanceMessage());

        Assert.False(scan.Observe(3, .5f, 2, Source, Offset(1, new Vector3(3, 4, 0))));
        Assert.True(scan.ExceedsLimit);
        Assert.False(scan.HasNonFinite);
        scan.ThrowIfUnmeasured();
        var message = scan.ExceedanceMessage(index => $"clip{index}");
        Assert.Equal("Saved file exceeds 1000 mm at instance 2, vertex 1, clip 3 'clip3', t = 0.5 s: 5000 mm", message);
        var failure = Assert.Throws<InvalidOperationException>(() => scan.ThrowIfFailed(index => $"clip{index}"));
        Assert.Equal(message, failure.Message);
    }

    /// <summary>
    ///     Not measuring is refused by the unmeasured check: a scan that compared nothing, and a non-finite position
    ///     on either side, even when a finite miss was also seen.
    /// </summary>
    /// <param name="inCandidate">Whether the non-finite position is in the candidate (otherwise the source).</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NotMeasuringIsRefusedByTheUnmeasuredCheck(bool inCandidate)
    {
        var empty = new SceneVertexDeviationScan(1);
        var nothing = Assert.Throws<InvalidOperationException>(() => empty.ThrowIfUnmeasured());
        Assert.Contains("No vertex of the saved file was compared", nothing.Message, StringComparison.Ordinal);

        var scan = new SceneVertexDeviationScan(1);
        Assert.False(scan.Observe(0, 0f, 0, Source, Offset(0, new Vector3(0, 2, 0))));
        var source = (Vector3[])Source.Clone();
        var candidate = (Vector3[])Source.Clone();
        (inCandidate ? candidate : source)[2] = new Vector3(float.NaN, 0, 0);
        Assert.False(scan.Observe(1, .25f, 0, source, candidate));
        Assert.True(scan.ExceedsLimit);
        var failure = Assert.Throws<InvalidOperationException>(() => scan.ThrowIfUnmeasured());
        Assert.StartsWith(inCandidate ? "The saved file has" : "The source has", failure.Message,
            StringComparison.Ordinal);
        Assert.Contains("vertex 2, clip 1, t = 0.25 s", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Copies the source positions and moves one vertex by an offset.</summary>
    private static Vector3[] Offset(int vertex, Vector3 offset)
    {
        var positions = (Vector3[])Source.Clone();
        positions[vertex] += offset;
        return positions;
    }
}
