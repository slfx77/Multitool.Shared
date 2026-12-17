// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>Finds every occurrence of a byte pattern in a byte source, on the thread pool, up to a cap.</summary>
/// <remarks>
///     <para>
///         A scan reads forward from its start in chunks of <see cref="ChunkBytes" />, each read following the one
///         before it, so a <see cref="ByteSourceAccess.ForwardReplay" /> source is read in one pass as long as nothing
///         else moves it meanwhile; a host pauses its other reads of the source during a scan or accepts a replay.
///         Memory stays bounded: one chunk, the pattern and at most <see cref="MaximumMatches" /> offsets.
///     </para>
///     <para>
///         An exact pattern is matched with Knuth-Morris-Pratt, whose state carries from one chunk to the next, and
///         skips ahead to the pattern's first byte while nothing is partly matched. A case-folded pattern is matched by
///         scanning for its first folded byte in either case and checking the whole pattern there; the last
///         pattern-length-minus-one bytes of each chunk are kept in RAM and searched again at the front of the next, so
///         chunks overlap without reading any byte twice. Overlapping matches are all found.
///     </para>
///     <para>
///         The scan stops after <see cref="MaximumMatches" /> matches. When another match could still fit after the
///         last one, the results are capped and <see cref="ResumeAsync" /> continues one byte after it.
///     </para>
/// </remarks>
public static class ByteSearch
{
    /// <summary>The most matches one scan collects.</summary>
    public const int MaximumMatches = 10_000;

    /// <summary>The bytes read per source call: 64 KiB, the reader's largest read.</summary>
    public const int ChunkBytes = AssetContentReader.MaximumReadBytes;

    /// <summary>How far a scan reads between progress reports: 1 MiB.</summary>
    public const int ProgressStepBytes = 1_048_576;

    /// <summary>Finds every match from the start of the source, up to the cap.</summary>
    /// <param name="source">The source to scan; it must stay readable until the task completes.</param>
    /// <param name="pattern">The pattern to find.</param>
    /// <param name="progress">
    ///     Optional. Receives the source offset read up to after every <see cref="ProgressStepBytes" /> read and once
    ///     more when a scan that read anything stops, never the same offset twice. It is called on the scan's thread.
    /// </param>
    /// <param name="cancellationToken">Cancels the scan between chunks and any read in flight.</param>
    /// <returns>The matches, numbered from one.</returns>
    /// <exception cref="ArgumentNullException">The source or the pattern is null.</exception>
    /// <exception cref="OperationCanceledException">The scan or the source was canceled.</exception>
    /// <exception cref="IOException">The source returned fewer bytes than its length promised.</exception>
    public static Task<ByteSearchResults> FindAllAsync(IByteSource source, BytePattern pattern,
        IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(pattern);
        return StartAsync(source, pattern, 0, 0, progress, cancellationToken);
    }

    /// <summary>Continues a capped scan one byte after its last match, numbering on from it.</summary>
    /// <param name="source">The same source the capped scan read.</param>
    /// <param name="capped">Results whose <see cref="ByteSearchResults.IsCapped" /> is true.</param>
    /// <param name="progress">Optional, as for <see cref="FindAllAsync" />.</param>
    /// <param name="cancellationToken">Cancels the scan between chunks and any read in flight.</param>
    /// <returns>The next batch of matches, whose numbers start after the capped batch's last.</returns>
    /// <exception cref="ArgumentNullException">The source or the results are null.</exception>
    /// <exception cref="ArgumentException">The results are not capped, or their resume offset is past the source.</exception>
    /// <exception cref="OperationCanceledException">The scan or the source was canceled.</exception>
    /// <exception cref="IOException">The source returned fewer bytes than its length promised.</exception>
    public static Task<ByteSearchResults> ResumeAsync(IByteSource source, ByteSearchResults capped,
        IProgress<long>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(capped);
        if (capped.ResumeOffset is not { } resume)
        {
            throw new ArgumentException("Only capped results can be resumed.", nameof(capped));
        }

        if (resume > source.Length)
        {
            throw new ArgumentException("The results resume past the end of this source.", nameof(capped));
        }

        return StartAsync(source, capped.Pattern, resume, capped.KnownTotal, progress, cancellationToken);
    }

    /// <summary>Runs a scan on the thread pool, so a caller on the UI thread never runs synchronous reads itself.</summary>
    private static Task<ByteSearchResults> StartAsync(IByteSource source, BytePattern pattern, long start,
        long matchNumberBase, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        return Task.Run(() => ScanAsync(source, pattern, start, matchNumberBase, progress, cancellationToken),
            cancellationToken);
    }

    /// <summary>Reads the source forward from a start in 64 KiB chunks and collects matches up to the cap.</summary>
    private static async Task<ByteSearchResults> ScanAsync(IByteSource source, BytePattern pattern, long start,
        long matchNumberBase, IProgress<long>? progress, CancellationToken cancellationToken)
    {
        var length = source.Length;
        var size = pattern.Length;
        var matches = new List<long>();
        if (size > length - start)
        {
            return new ByteSearchResults(pattern, start, matches, false, matchNumberBase);
        }

        var exact = !pattern.IsCaseFolded;
        var prefix = exact ? BuildPrefix(pattern.Bytes.Span) : Array.Empty<int>();
        var buffer = new byte[exact ? ChunkBytes : ChunkBytes + size - 1];
        var position = start;
        var reported = start;
        var kept = 0;
        var matched = 0;
        while (position < length && matches.Count < MaximumMatches)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = (int)Math.Min(ChunkBytes, length - position);
            var read = await source.ReadAsync(position, buffer.AsMemory(kept, count), cancellationToken)
                .ConfigureAwait(false);
            if (read != count)
            {
                throw new IOException("The byte source returned fewer bytes than its length promised.");
            }

            var windowOffset = position - kept;
            position += count;
            if (exact)
            {
                matched = ScanExact(buffer.AsSpan(0, count), windowOffset, pattern.Bytes.Span, prefix, matched,
                    matches);
            }
            else
            {
                kept = ScanFolded(buffer, kept + count, windowOffset, pattern, matches);
            }

            if (progress is not null && position - reported >= ProgressStepBytes)
            {
                reported = position;
                progress.Report(position);
            }
        }

        if (progress is not null && reported != position)
        {
            progress.Report(position);
        }

        var capped = matches.Count == MaximumMatches && matches[^1] + 1 <= length - size;
        return new ByteSearchResults(pattern, start, matches, capped, matchNumberBase);
    }

    /// <summary>
    ///     Runs Knuth-Morris-Pratt over one chunk from a carried partial-match length and returns the length to carry
    ///     into the next chunk. While nothing is partly matched it skips to the next copy of the pattern's first byte.
    /// </summary>
    private static int ScanExact(ReadOnlySpan<byte> chunk, long chunkOffset, ReadOnlySpan<byte> needle, int[] prefix,
        int matched, List<long> matches)
    {
        var index = 0;
        while (index < chunk.Length)
        {
            if (matched == 0)
            {
                var skip = chunk[index..].IndexOf(needle[0]);
                if (skip < 0)
                {
                    return 0;
                }

                index += skip;
            }

            var value = chunk[index];
            while (matched > 0 && value != needle[matched])
            {
                matched = prefix[matched - 1];
            }

            if (value == needle[matched])
            {
                matched++;
            }

            if (matched == needle.Length)
            {
                matches.Add(chunkOffset + index + 1 - needle.Length);
                if (matches.Count == MaximumMatches)
                {
                    return 0;
                }

                matched = prefix[matched - 1];
            }

            index++;
        }

        return matched;
    }

    /// <summary>
    ///     Checks every start in the window where the whole pattern fits, finding candidates by the first folded byte in
    ///     either case, then moves the bytes that could still begin a match to the front of the buffer and returns their
    ///     count.
    /// </summary>
    private static int ScanFolded(byte[] buffer, int filled, long windowOffset, BytePattern pattern,
        List<long> matches)
    {
        var window = buffer.AsSpan(0, filled);
        var size = pattern.Length;
        var anchor = pattern.FoldAnchor;
        var value = pattern.Bytes.Span[anchor];
        var other = pattern.Alternates[anchor];
        var last = filled - size;
        var start = 0;
        while (start <= last)
        {
            var found = window.Slice(start + anchor, last - start + 1).IndexOfAny(value, other);
            if (found < 0)
            {
                break;
            }

            start += found;
            if (pattern.IsMatch(window[start..]))
            {
                matches.Add(windowOffset + start);
                if (matches.Count == MaximumMatches)
                {
                    return 0;
                }
            }

            start++;
        }

        var kept = Math.Min(size - 1, filled);
        window[(filled - kept)..].CopyTo(buffer);
        return kept;
    }

    /// <summary>Builds the Knuth-Morris-Pratt failure table: for each prefix, its longest proper border.</summary>
    private static int[] BuildPrefix(ReadOnlySpan<byte> pattern)
    {
        var prefix = new int[pattern.Length];
        var matched = 0;
        for (var index = 1; index < pattern.Length; index++)
        {
            while (matched > 0 && pattern[index] != pattern[matched])
            {
                matched = prefix[matched - 1];
            }

            if (pattern[index] == pattern[matched])
            {
                matched++;
            }

            prefix[index] = matched;
        }

        return prefix;
    }
}
