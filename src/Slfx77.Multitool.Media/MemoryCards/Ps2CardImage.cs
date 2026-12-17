using System.Buffers.Binary;
using Microsoft.Win32.SafeHandles;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The pages, clusters and cluster chains of a PlayStation 2 card image.</summary>
internal sealed class Ps2CardImage : IDisposable
{
    private const int SuperblockBytes = 0x154;
    private const int SpareBytes = 16;
    private const int IndirectEntries = 32;
    private const uint InUse = 0x80000000;
    private const uint EndOfChain = 0xFFFFFFFF;
    private const long MaximumBytes = 256L * 1024 * 1024;

    private readonly uint[] _chains;
    private readonly uint _fileArea;
    private readonly SafeFileHandle _handle;
    private readonly bool _hasCodes;
    private readonly int _pageBytes;
    private readonly int _pagesPerCluster;

    private Ps2CardImage(SafeFileHandle handle, CancellationToken cancellationToken)
    {
        _handle = handle;
        var length = RandomAccess.GetLength(handle);
        Span<byte> superblock = stackalloc byte[SuperblockBytes];
        if (length is < SuperblockBytes or > MaximumBytes || RandomAccess.Read(handle, superblock, 0) != SuperblockBytes
                                                          || !superblock.StartsWith("Sony PS2 Memory Card Format "u8))
        {
            throw new InvalidDataException("The file is not a formatted PlayStation 2 memory card.");
        }

        _pageBytes = BinaryPrimitives.ReadUInt16LittleEndian(superblock[0x28..]);
        _pagesPerCluster = BinaryPrimitives.ReadUInt16LittleEndian(superblock[0x2A..]);
        var clusters = BinaryPrimitives.ReadUInt32LittleEndian(superblock[0x30..]);
        _fileArea = BinaryPrimitives.ReadUInt32LittleEndian(superblock[0x34..]);
        RootCluster = BinaryPrimitives.ReadUInt32LittleEndian(superblock[0x3C..]);
        var pages = (long)clusters * _pagesPerCluster;
        if (_pageBytes is not (512 or 1024) || _pagesPerCluster is < 1 or > 16 || _fileArea >= clusters)
        {
            throw new InvalidDataException("The PlayStation 2 memory card states impossible sizes.");
        }

        _hasCodes = length == pages * (_pageBytes + SpareBytes);
        if (!_hasCodes && length != pages * _pageBytes)
        {
            throw new InvalidDataException("The PlayStation 2 memory card image does not have the size the card states.");
        }

        Clusters = clusters;
        _chains = ReadChains(superblock.Slice(0x50, IndirectEntries * sizeof(uint)), cancellationToken);
    }

    /// <summary>Gets the first cluster of the root folder.</summary>
    internal uint RootCluster { get; }

    /// <summary>Gets how many bytes a cluster holds.</summary>
    internal int ClusterBytes => _pageBytes * _pagesPerCluster;

    /// <summary>Gets how many bytes a page holds.</summary>
    internal int PageBytes => _pageBytes;

    private uint Clusters { get; }

    public void Dispose() => _handle.Dispose();

    internal static Ps2CardImage Open(string path, CancellationToken cancellationToken)
    {
        var handle = File.OpenHandle(path);
        try
        {
            return new Ps2CardImage(handle, cancellationToken);
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Follows a chain for as many clusters as a length needs.</summary>
    /// <param name="first">The first cluster, counted from the start of the file area.</param>
    /// <param name="length">The length in bytes.</param>
    /// <returns>The clusters in order.</returns>
    /// <exception cref="InvalidDataException">The chain ends early, leaves the card, or uses a free cluster.</exception>
    internal uint[] Chain(uint first, long length)
    {
        var count = (length + ClusterBytes - 1) / ClusterBytes;
        if (count > _chains.Length)
        {
            throw new InvalidDataException("A file on the memory card is longer than the card.");
        }

        var clusters = new uint[count];
        var next = first;
        for (var index = 0; index < clusters.Length; index++)
        {
            if (next >= _chains.Length || (_chains[next] & InUse) == 0)
            {
                throw new InvalidDataException("A file on the memory card has a broken chain of clusters.");
            }

            clusters[index] = next;
            next = _chains[next] == EndOfChain ? EndOfChain : _chains[next] & ~InUse;
        }

        return clusters;
    }

    /// <summary>Reads the first bytes of a chain.</summary>
    /// <param name="clusters">The chain.</param>
    /// <param name="length">How many bytes to read.</param>
    /// <param name="damaged">Receives the page numbers within the chain whose code does not match, when not null.</param>
    internal byte[] Read(uint[] clusters, int length, List<int>? damaged = null)
    {
        var data = new byte[clusters.Length * ClusterBytes];
        for (var index = 0; index < clusters.Length; index++)
        {
            ReadCluster(_fileArea + clusters[index], data.AsSpan(index * ClusterBytes, ClusterBytes), index, damaged);
        }

        return data.Length == length ? data : data[..length];
    }

    private void ReadCluster(uint cluster, Span<byte> target, int index, List<int>? damaged)
    {
        if (cluster >= Clusters)
        {
            throw new InvalidDataException("A file on the memory card lies outside the card.");
        }

        Span<byte> spare = stackalloc byte[SpareBytes];
        var stride = _pageBytes + (_hasCodes ? SpareBytes : 0);
        for (var page = 0; page < _pagesPerCluster; page++)
        {
            var at = ((long)cluster * _pagesPerCluster + page) * stride;
            var data = target.Slice(page * _pageBytes, _pageBytes);
            ReadExactly(data, at);
            // A spare area holds four codes, enough for a 512-byte page; larger pages are not checked.
            if (damaged is null || !_hasCodes || _pageBytes != Ps2CardErrorCode.ChunkBytes * 4)
            {
                continue;
            }

            ReadExactly(spare, at + _pageBytes);
            if (!Ps2CardErrorCode.Matches(data, spare))
            {
                damaged.Add(index * _pagesPerCluster + page);
            }
        }
    }

    // The superblock lists clusters that list the clusters that hold the chains.
    private uint[] ReadChains(ReadOnlySpan<byte> indirect, CancellationToken cancellationToken)
    {
        var chains = new List<uint>();
        var needed = Clusters - _fileArea;
        var lists = new byte[ClusterBytes];
        var chain = new byte[ClusterBytes];
        for (var entry = 0; entry < IndirectEntries && chains.Count < needed; entry++)
        {
            var list = BinaryPrimitives.ReadUInt32LittleEndian(indirect[(entry * sizeof(uint))..]);
            if (list is 0 or EndOfChain)
            {
                break;
            }

            ReadCluster(list, lists, 0, null);
            for (var at = 0; at < ClusterBytes && chains.Count < needed; at += sizeof(uint))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var cluster = BinaryPrimitives.ReadUInt32LittleEndian(lists.AsSpan(at));
                if (cluster == EndOfChain)
                {
                    break;
                }

                ReadCluster(cluster, chain, 0, null);
                for (var word = 0; word < ClusterBytes && chains.Count < needed; word += sizeof(uint))
                {
                    chains.Add(BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(word)));
                }
            }
        }

        return [.. chains];
    }

    private void ReadExactly(Span<byte> target, long offset)
    {
        while (target.Length > 0)
        {
            var read = RandomAccess.Read(_handle, target, offset);
            if (read == 0)
            {
                throw new EndOfStreamException("The memory card image ended early.");
            }

            target = target[read..];
            offset += read;
        }
    }
}
