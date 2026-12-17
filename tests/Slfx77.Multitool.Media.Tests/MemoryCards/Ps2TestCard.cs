using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Media.MemoryCards;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>Builds a small PlayStation 2 card: 64 clusters of two 512-byte pages, the file area from cluster 10.</summary>
/// <remarks>Its layout is written out here from the format's description, apart from the error codes, which a test checks on their own.</remarks>
internal sealed class Ps2TestCard
{
    internal const int ClusterBytes = 1024;
    private const int PageBytes = 512;
    private const int Clusters = 64;
    private const int FileArea = 10;

    private readonly byte[] _data = new byte[Clusters * ClusterBytes];

    internal Ps2TestCard()
    {
        Encoding.ASCII.GetBytes("Sony PS2 Memory Card Format 1.2.0.0").CopyTo(_data, 0);
        Half(0x28, PageBytes);
        Half(0x2A, 2);
        Half(0x2C, 16);
        Word(0x30, Clusters);
        Word(0x34, FileArea);
        Word(0x3C, 0);
        Word(0x50, 8);
        _data.AsSpan(8 * ClusterBytes, ClusterBytes).Fill(0xFF);
        Word(8 * ClusterBytes, 9);
        for (var cluster = 0; cluster < Clusters - FileArea; cluster++)
        {
            Chain(cluster, 0x7FFFFFFF);
        }
    }

    /// <summary>Gets a file-area cluster's bytes.</summary>
    internal Span<byte> Cluster(int cluster) => _data.AsSpan((FileArea + cluster) * ClusterBytes, ClusterBytes);

    /// <summary>Joins clusters into one chain.</summary>
    internal void Join(params int[] clusters)
    {
        for (var index = 0; index < clusters.Length; index++)
        {
            Chain(clusters[index], index + 1 < clusters.Length ? 0x80000000u | (uint)clusters[index + 1] : 0xFFFFFFFF);
        }
    }

    /// <summary>Writes one directory record. Records lie two to a cluster.</summary>
    internal void Entry(int cluster, int slot, int mode, int length, int first, string name)
    {
        var record = Cluster(cluster).Slice(slot * 512, 512);
        BinaryPrimitives.WriteUInt16LittleEndian(record, (ushort)mode);
        BinaryPrimitives.WriteInt32LittleEndian(record[4..], length);
        new byte[] { 0, 5, 4, 3, 2, 1, 0xD3, 0x07 }.CopyTo(record[0x08..]);
        BinaryPrimitives.WriteInt32LittleEndian(record[0x10..], first);
        new byte[] { 0, 0, 0, 0, 0, 0, 0, 0 }.CopyTo(record[0x18..]);
        Encoding.Latin1.GetBytes(name).CopyTo(record[0x40..]);
    }

    /// <summary>The image without error codes.</summary>
    internal byte[] Plain() => (byte[])_data.Clone();

    /// <summary>The image with 16 spare bytes behind each page, the first 12 its error codes.</summary>
    internal byte[] WithCodes()
    {
        var pages = _data.Length / PageBytes;
        var image = new byte[pages * (PageBytes + 16)];
        for (var page = 0; page < pages; page++)
        {
            var data = _data.AsSpan(page * PageBytes, PageBytes);
            var target = image.AsSpan(page * (PageBytes + 16));
            data.CopyTo(target);
            for (var chunk = 0; chunk < 4; chunk++)
            {
                Ps2CardErrorCode.Compute(data.Slice(chunk * 128, 128), target.Slice(PageBytes + chunk * 3, 3));
            }
        }

        return image;
    }

    /// <summary>Where a file-area cluster's page starts in the image with error codes.</summary>
    internal static int PageWithCodes(int cluster, int page) => ((FileArea + cluster) * 2 + page) * (PageBytes + 16);

    /// <summary>Changes a superblock or other raw word.</summary>
    internal void Word(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(_data.AsSpan(offset), value);

    private void Half(int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(_data.AsSpan(offset), value);

    private void Chain(int cluster, uint value) => Word(9 * ClusterBytes + cluster * 4, value);
}
