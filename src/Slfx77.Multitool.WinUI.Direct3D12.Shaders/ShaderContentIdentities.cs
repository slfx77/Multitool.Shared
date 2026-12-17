// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Gives each distinct byte sequence one number, so a key can name shader bytecode or a root blob exactly.</summary>
/// <remarks>
///     Sequences compare byte for byte; the first occurrence is copied and kept. Empty input is always 0 and every other
///     sequence gets a positive number. Hashing reads only the length and the first and last bytes, which differ between
///     compiled programs because the bytecode container starts with a checksum of its contents; equality always compares
///     every byte. Not thread-safe: the owning library serializes access; only <see cref="RetainedBytes" /> may be read
///     from another thread.
/// </remarks>
internal sealed class ShaderContentIdentities
{
    /// <summary>The bytes read from each end of a sequence for its hash.</summary>
    private const int HashedEdgeBytes = 256;

    private readonly Dictionary<ReadOnlyMemory<byte>, long> _identities = new(ContentComparer.Instance);
    private long _retainedBytes;

    /// <summary>Gets the number of distinct nonempty sequences seen.</summary>
    internal int Count => _identities.Count;

    /// <summary>Gets the bytes of the kept copies; safe to read from any thread.</summary>
    internal long RetainedBytes => Interlocked.Read(ref _retainedBytes);

    /// <summary>Returns the number of an equal earlier sequence, or keeps a copy and gives it the next number.</summary>
    /// <param name="content">Borrowed bytes, read only during this call.</param>
    /// <returns>0 for empty input; otherwise the same positive number for every equal sequence.</returns>
    internal long GetOrAdd(ReadOnlyMemory<byte> content)
    {
        if (content.IsEmpty)
        {
            return 0;
        }

        if (_identities.TryGetValue(content, out var identity))
        {
            return identity;
        }

        identity = _identities.Count + 1L;
        _identities.Add(content.ToArray(), identity);
        Interlocked.Add(ref _retainedBytes, content.Length);
        return identity;
    }

    /// <summary>Forgets every sequence when the owning library retires.</summary>
    internal void Clear()
    {
        _identities.Clear();
        Interlocked.Exchange(ref _retainedBytes, 0);
    }

    /// <summary>Compares sequences by content and hashes their length and edges.</summary>
    private sealed class ContentComparer : IEqualityComparer<ReadOnlyMemory<byte>>
    {
        /// <summary>The single stateless comparer.</summary>
        internal static readonly ContentComparer Instance = new();

        /// <summary>Compares every byte of two sequences.</summary>
        /// <param name="x">The first sequence.</param>
        /// <param name="y">The second sequence.</param>
        /// <returns>True when both have the same length and bytes.</returns>
        public bool Equals(ReadOnlyMemory<byte> x, ReadOnlyMemory<byte> y)
        {
            return x.Span.SequenceEqual(y.Span);
        }

        /// <summary>Hashes the length and up to 256 bytes from each end.</summary>
        /// <param name="obj">The sequence.</param>
        /// <returns>A hash that equal sequences share.</returns>
        public int GetHashCode(ReadOnlyMemory<byte> obj)
        {
            var span = obj.Span;
            var hash = new HashCode();
            hash.Add(span.Length);
            hash.AddBytes(span[..Math.Min(span.Length, HashedEdgeBytes)]);
            hash.AddBytes(span[Math.Max(0, span.Length - HashedEdgeBytes)..]);
            return hash.ToHashCode();
        }
    }
}
