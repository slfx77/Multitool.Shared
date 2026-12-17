// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;
using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The hex view's search state: the last query's identity, its matches and the current match, and the step from one
///     match to the next or previous, scanning when the query is new or a capped batch runs out.
/// </summary>
/// <remarks>
///     <para>
///         From BMT Raw View (HexViewerControl search, SearchResult): a new query finds every match up to the cap and
///         starts at the first match at or after the top of the view; F3 and Shift+F3 step through the matches and wrap
///         around. From AWE Contents: the query's identity is the text, the hex mode, the case rule and the encoding,
///         so changing any of them starts a new scan. Past the last match of a capped batch, Next scans on from it
///         (<see cref="ByteSearch.ResumeAsync" />); when nothing follows, it scans again from the start, so Next wraps
///         around a capped search too. Previous wraps inside the batch it holds: one batch is kept, so memory stays at
///         most <see cref="ByteSearch.MaximumMatches" /> offsets.
///     </para>
///     <para>
///         The state changes only when a scan completes, so a canceled or failed scan keeps the earlier matches. Use on
///         the view's UI thread; the scans run on the thread pool.
///     </para>
/// </remarks>
internal sealed class HexSearchController
{
    private string? _identity;
    private int _index = -1;
    private ByteSearchResults? _results;

    /// <summary>Whether a current match exists.</summary>
    public bool HasMatch => _results is not null && _index >= 0;

    /// <summary>The current match's source offset.</summary>
    /// <exception cref="InvalidOperationException">There is no current match.</exception>
    public long MatchOffset => Current.Matches[_index];

    /// <summary>The current match's length in bytes: the pattern's length.</summary>
    /// <exception cref="InvalidOperationException">There is no current match.</exception>
    public int MatchLength => Current.Pattern.Length;

    /// <summary>The N of "N of M", counting the matches of earlier batches.</summary>
    /// <exception cref="InvalidOperationException">There is no current match.</exception>
    public long MatchNumber => Current.MatchNumber(_index);

    /// <summary>The M of "N of M": every match known so far.</summary>
    /// <exception cref="InvalidOperationException">There is no current match.</exception>
    public long KnownTotal => Current.KnownTotal;

    /// <summary>Whether more matches may follow the known ones ("N of M+").</summary>
    /// <exception cref="InvalidOperationException">There is no current match.</exception>
    public bool IsCapped => Current.IsCapped;

    /// <summary>The results that hold the current match.</summary>
    private ByteSearchResults Current =>
        HasMatch ? _results! : throw new InvalidOperationException("There is no current match.");

    /// <summary>The identity of a query: what must stay the same for F3 to step instead of scanning again.</summary>
    /// <param name="query">The typed text.</param>
    /// <param name="hex">Whether the hex mode is selected.</param>
    /// <param name="encoding">The text encoding.</param>
    /// <param name="matchCase">Whether case must match.</param>
    /// <returns>An invariant string of the four values.</returns>
    /// <exception cref="ArgumentNullException">The query is null.</exception>
    public static string Identity(string query, bool hex, AssetContentEncoding encoding, bool matchCase)
    {
        ArgumentNullException.ThrowIfNull(query);
        return string.Create(CultureInfo.InvariantCulture, $"{hex}:{matchCase}:{encoding}:{query}");
    }

    /// <summary>Moves to the next or previous match of a query, scanning first when the query is new.</summary>
    /// <param name="source">
    ///     The source to scan: the session's source, whose reads may overlap the view's page reads.
    /// </param>
    /// <param name="query">The typed text, not empty.</param>
    /// <param name="hex">Whether the hex mode is selected.</param>
    /// <param name="encoding">The text encoding.</param>
    /// <param name="matchCase">Whether case must match.</param>
    /// <param name="backward">Whether to move to the previous match.</param>
    /// <param name="fromOffset">Where a new query starts: the view's current offset.</param>
    /// <param name="progress">Receives the offset a scan read up to, on the scan's thread.</param>
    /// <param name="cancellationToken">Cancels a scan.</param>
    /// <returns>
    ///     True when a current match exists afterwards (<see cref="HasMatch" />); false when nothing matches.
    /// </returns>
    /// <exception cref="FormatException">A hexadecimal query is not whole hexadecimal bytes.</exception>
    /// <exception cref="ArgumentException">A text query cannot be encoded strictly or is too long.</exception>
    /// <exception cref="OperationCanceledException">
    ///     The scan or the source was canceled; the state did not change.
    /// </exception>
    /// <exception cref="IOException">The source returned fewer bytes than its length promised.</exception>
    public async Task<bool> FindAsync(IByteSource source, string query, bool hex, AssetContentEncoding encoding,
        bool matchCase, bool backward, long fromOffset, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var identity = Identity(query, hex, encoding, matchCase);
        if (_results is not { } results || !string.Equals(identity, _identity, StringComparison.Ordinal))
        {
            var pattern = BytePattern.Create(query, hex, encoding, matchCase);
            var found = await ByteSearch.FindAllAsync(source, pattern, progress, cancellationToken)
                .ConfigureAwait(true);
            var first = found.IndexAtOrAfter(fromOffset);
            Accept(identity, found, backward && first >= 0 ? found.Previous(first) : first);
            return HasMatch;
        }

        if (backward)
        {
            _index = results.Previous(_index);
            return HasMatch;
        }

        if (_index < 0 || !results.NeedsResume(_index))
        {
            _index = results.Next(_index);
            return HasMatch;
        }

        var next = await ByteSearch.ResumeAsync(source, results, progress, cancellationToken).ConfigureAwait(true);
        if (next.IsEmpty)
        {
            next = await ByteSearch.FindAllAsync(source, results.Pattern, progress, cancellationToken)
                .ConfigureAwait(true);
        }

        Accept(identity, next, next.IsEmpty ? -1 : 0);
        return HasMatch;
    }

    /// <summary>Takes a completed scan's results and current index.</summary>
    private void Accept(string identity, ByteSearchResults results, int index)
    {
        _identity = identity;
        _results = results;
        _index = index;
    }
}
