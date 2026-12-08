// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The matches one scan found, in rising order, with the index arithmetic the search panel needs: Next and Previous
///     with wrap-around, the first match at or after an offset, and the values for "N of M".
/// </summary>
/// <remarks>
///     A scan stops at <see cref="ByteSearch.MaximumMatches" />. When more matches may follow, <see cref="IsCapped" />
///     is true and <see cref="ByteSearch.ResumeAsync" /> continues from <see cref="ResumeOffset" /> with a new batch
///     whose numbers carry on from this one (<see cref="MatchNumberBase" />). A batch holds only its own matches, so
///     wrap-around stays inside it; a host that wants the source's first match after a resumed batch starts a new scan.
///     Indexes are positions in <see cref="Matches" />; -1 means no current match. The results are immutable and may be
///     read from any thread; the view keeps the current index itself.
/// </remarks>
public sealed class ByteSearchResults
{
    private readonly long[] _matches;

    /// <summary>Checks and copies the matches of one scan.</summary>
    /// <param name="pattern">The pattern searched for; its length is the highlight length.</param>
    /// <param name="scanStart">The first offset the scan examined.</param>
    /// <param name="matches">The match offsets, rising strictly, none before <paramref name="scanStart" />.</param>
    /// <param name="isCapped">Whether the scan stopped at its cap while more matches could follow.</param>
    /// <param name="matchNumberBase">How many matches earlier batches of the same search numbered; zero for a new search.</param>
    /// <exception cref="ArgumentNullException">The pattern or the matches are null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The scan start or number base is negative, or a match lies before the scan start.
    /// </exception>
    /// <exception cref="ArgumentException">The matches do not rise strictly, or a capped scan has no match.</exception>
    public ByteSearchResults(BytePattern pattern, long scanStart, IEnumerable<long> matches, bool isCapped,
        long matchNumberBase = 0)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentOutOfRangeException.ThrowIfNegative(scanStart);
        ArgumentOutOfRangeException.ThrowIfNegative(matchNumberBase);
        var copy = matches.ToArray();
        for (var index = 0; index < copy.Length; index++)
        {
            if (copy[index] < scanStart)
            {
                throw new ArgumentOutOfRangeException(nameof(matches), copy[index],
                    "A match lies before the scan's start.");
            }

            if (index > 0 && copy[index] <= copy[index - 1])
            {
                throw new ArgumentException("Match offsets must rise strictly.", nameof(matches));
            }
        }

        if (isCapped && copy.Length == 0)
        {
            throw new ArgumentException("A capped scan stopped at a match, so it has at least one.", nameof(isCapped));
        }

        _matches = copy;
        Pattern = pattern;
        ScanStart = scanStart;
        Matches = Array.AsReadOnly(copy);
        IsCapped = isCapped;
        MatchNumberBase = matchNumberBase;
    }

    /// <summary>The pattern searched for.</summary>
    public BytePattern Pattern { get; }

    /// <summary>The first offset the scan examined: zero for a new search, the resume offset for a continuation.</summary>
    public long ScanStart { get; }

    /// <summary>The match offsets, rising strictly.</summary>
    public IReadOnlyList<long> Matches { get; }

    /// <summary>How many matches this batch holds.</summary>
    public int Count => _matches.Length;

    /// <summary>Whether this batch holds no match.</summary>
    public bool IsEmpty => _matches.Length == 0;

    /// <summary>Whether the scan stopped at its cap while another match could still follow.</summary>
    public bool IsCapped { get; }

    /// <summary>How many matches earlier batches of the same search numbered.</summary>
    public long MatchNumberBase { get; }

    /// <summary>The M of "N of M": every match numbered so far, shown with a plus when <see cref="IsCapped" />.</summary>
    public long KnownTotal => MatchNumberBase + _matches.Length;

    /// <summary>Where a continuation scan starts, one byte after the last match; null unless <see cref="IsCapped" />.</summary>
    public long? ResumeOffset => IsCapped ? _matches[^1] + 1 : null;

    /// <summary>The first match at or after an offset, as a fresh query's first Next uses from the top of the view.</summary>
    /// <param name="offset">Any source offset.</param>
    /// <returns>Its index; the first match when every match lies before the offset; -1 when there is none.</returns>
    public int IndexAtOrAfter(long offset)
    {
        if (_matches.Length == 0)
        {
            return -1;
        }

        var found = Array.BinarySearch(_matches, offset);
        var index = found >= 0 ? found : ~found;
        return index < _matches.Length ? index : 0;
    }

    /// <summary>The match after the current one, wrapping from the last to the first.</summary>
    /// <param name="index">The current index, or -1 for none.</param>
    /// <returns>The next index (the first when <paramref name="index" /> is -1), or -1 when there is no match.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is below -1 or not below <see cref="Count" />.</exception>
    /// <remarks>
    ///     Check <see cref="NeedsResume" /> first: past the last match of a capped batch the search continues with
    ///     <see cref="ByteSearch.ResumeAsync" /> instead of wrapping.
    /// </remarks>
    public int Next(int index)
    {
        RequireIndex(index);
        if (_matches.Length == 0)
        {
            return -1;
        }

        return index == _matches.Length - 1 ? 0 : index + 1;
    }

    /// <summary>The match before the current one, wrapping from the first to the last.</summary>
    /// <param name="index">The current index, or -1 for none.</param>
    /// <returns>The previous index (the last when <paramref name="index" /> is -1), or -1 when there is no match.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is below -1 or not below <see cref="Count" />.</exception>
    public int Previous(int index)
    {
        RequireIndex(index);
        if (_matches.Length == 0)
        {
            return -1;
        }

        return index <= 0 ? _matches.Length - 1 : index - 1;
    }

    /// <summary>Whether Next from this index continues the scan rather than wrapping.</summary>
    /// <param name="index">The current index, or -1 for none.</param>
    /// <returns>True only at the last match of a capped batch.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is below -1 or not below <see cref="Count" />.</exception>
    public bool NeedsResume(int index)
    {
        RequireIndex(index);
        return IsCapped && index == _matches.Length - 1;
    }

    /// <summary>The N of "N of M" for a match, counting the matches of earlier batches.</summary>
    /// <param name="index">The match's index.</param>
    /// <returns><see cref="MatchNumberBase" /> + index + 1.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative or not below <see cref="Count" />.</exception>
    public long MatchNumber(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _matches.Length);
        return MatchNumberBase + index + 1;
    }

    /// <summary>Rejects an index that is neither -1 nor a match position.</summary>
    private void RequireIndex(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, -1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _matches.Length);
    }
}
