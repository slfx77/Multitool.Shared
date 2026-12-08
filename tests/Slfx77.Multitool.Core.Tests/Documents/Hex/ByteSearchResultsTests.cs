// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Documents.Hex;

/// <summary>
///     The search panel's index arithmetic over one batch of matches: Next and Previous wrapping, the first match at or
///     after an offset, "N of M" numbers across resumed batches, empty results and checked input. The matches are
///     written out by hand, so every expected index is known.
/// </summary>
public sealed class ByteSearchResultsTests
{
    private static readonly BytePattern Pattern = BytePattern.FromBytes([0xAB, 0xCD]);

    /// <summary>Next wraps from the last match to the first, Previous from the first to the last; -1 means none yet.</summary>
    [Fact]
    public void NextAndPreviousWrapAround()
    {
        var results = new ByteSearchResults(Pattern, 0, [10, 20, 30], false);

        Assert.Equal(1, results.Next(0));
        Assert.Equal(2, results.Next(1));
        Assert.Equal(0, results.Next(2));
        Assert.Equal(2, results.Previous(0));
        Assert.Equal(0, results.Previous(1));
        Assert.Equal(0, results.Next(-1));
        Assert.Equal(2, results.Previous(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => results.Next(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => results.Previous(-2));
        Assert.Same(Pattern, results.Pattern);
    }

    /// <summary>The first match at or after an offset; past the last match it wraps to the first.</summary>
    [Fact]
    public void TheFirstMatchAtOrAfterAnOffsetWrapsPastTheLast()
    {
        var results = new ByteSearchResults(Pattern, 0, [10, 20, 30], false);

        Assert.Equal(0, results.IndexAtOrAfter(0));
        Assert.Equal(0, results.IndexAtOrAfter(10));
        Assert.Equal(1, results.IndexAtOrAfter(11));
        Assert.Equal(1, results.IndexAtOrAfter(20));
        Assert.Equal(2, results.IndexAtOrAfter(30));
        Assert.Equal(0, results.IndexAtOrAfter(31));
    }

    /// <summary>
    ///     A capped batch of two matches resumes at 7 and asks to resume only from its last match; the next batch numbers
    ///     its matches 3 to 5 of 5 and, not capped, never asks to resume.
    /// </summary>
    [Fact]
    public void MatchNumbersCountEarlierBatches()
    {
        var first = new ByteSearchResults(Pattern, 0, [5, 6], true);
        var later = new ByteSearchResults(Pattern, 7, [9, 12, 40], false, 2);

        Assert.Equal(1, first.MatchNumber(0));
        Assert.Equal(2, first.KnownTotal);
        Assert.Equal((long?)7, first.ResumeOffset);
        Assert.False(first.NeedsResume(0));
        Assert.True(first.NeedsResume(1));
        Assert.Equal(3, later.MatchNumber(0));
        Assert.Equal(5, later.MatchNumber(2));
        Assert.Equal(5, later.KnownTotal);
        Assert.Null(later.ResumeOffset);
        Assert.False(later.NeedsResume(2));
        Assert.Equal(7, later.ScanStart);
        Assert.Throws<ArgumentOutOfRangeException>(() => later.MatchNumber(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => later.MatchNumber(-1));
    }

    /// <summary>Empty results have no current match: every step gives -1 and the total is zero.</summary>
    [Fact]
    public void EmptyResultsHaveNoCurrentMatch()
    {
        var none = new ByteSearchResults(Pattern, 0, [], false);

        Assert.True(none.IsEmpty);
        Assert.Equal(-1, none.IndexAtOrAfter(0));
        Assert.Equal(-1, none.Next(-1));
        Assert.Equal(-1, none.Previous(-1));
        Assert.False(none.NeedsResume(-1));
        Assert.Equal(0, none.KnownTotal);
        Assert.Null(none.ResumeOffset);
        Assert.Throws<ArgumentOutOfRangeException>(() => none.Next(0));
    }

    /// <summary>
    ///     The matches are copied, so changing the caller's list leaves them alone; unsorted, repeated or early matches,
    ///     a capped batch without a match and negative starts are rejected.
    /// </summary>
    [Fact]
    public void MatchesAreCopiedAndChecked()
    {
        var given = new List<long> { 1, 2 };
        var results = new ByteSearchResults(Pattern, 0, given, false);
        given[0] = 50;

        Assert.Equal(new long[] { 1, 2 }, results.Matches);
        Assert.Throws<ArgumentException>(() => new ByteSearchResults(Pattern, 0, [2, 1], false));
        Assert.Throws<ArgumentException>(() => new ByteSearchResults(Pattern, 0, [1, 1], false));
        Assert.Throws<ArgumentException>(() => new ByteSearchResults(Pattern, 0, [], true));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSearchResults(Pattern, 5, [4], false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSearchResults(Pattern, -1, [], false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ByteSearchResults(Pattern, 0, [], false, -1));
        Assert.Throws<ArgumentNullException>(() => new ByteSearchResults(null!, 0, [], false));
        Assert.Throws<ArgumentNullException>(() => new ByteSearchResults(Pattern, 0, null!, false));
    }
}
