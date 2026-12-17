using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Tests.Discs;

/// <summary>Authors small FAT12 inputs directly, without using any production reader or allocation helper.</summary>
internal sealed class Fat12TestImage
{
    /// <summary>The fixed logical sector size used by these fixtures.</summary>
    internal const int SectorSize = 512;

    /// <summary>Creates a volume with two FAT copies, a two-sector root, and the requested data clusters.</summary>
    /// <param name="clusterCount">Number of physical data clusters.</param>
    /// <param name="sectorsPerCluster">Number of sectors per data cluster.</param>
    /// <param name="fatSectors">An optional deliberately undersized allocation table for refusal cases.</param>
    internal Fat12TestImage(int clusterCount = 24, byte sectorsPerCluster = 1, int? fatSectors = null)
    {
        FatSectors = fatSectors ?? ((clusterCount + 2) * 12 + 8 * SectorSize - 1) / (8 * SectorSize);
        ClusterBytes = SectorSize * sectorsPerCluster;
        RootOffset = (1 + 2 * FatSectors) * SectorSize;
        DataOffset = RootOffset + 2 * SectorSize;
        Bytes = new byte[DataOffset + clusterCount * ClusterBytes];
        Bytes[0] = 0xEB;
        Bytes[1] = 0x3C;
        Bytes[2] = 0x90;
        Encoding.ASCII.GetBytes("OWNED   ").CopyTo(Bytes, 3);
        Write16(11, SectorSize);
        Bytes[13] = sectorsPerCluster;
        Write16(14, 1);
        Bytes[16] = 2;
        Write16(17, 32);
        Write16(19, Bytes.Length / SectorSize);
        Bytes[21] = 0xF0;
        Write16(22, FatSectors);
        Write16(24, 18);
        Write16(26, 2);
        Bytes[510] = 0x55;
        Bytes[511] = 0xAA;
        SetFat(0, 0xFF0);
        SetFat(1, 0xFFF);
    }

    /// <summary>Gets the mutable original bytes, used to author precise corruptions before opening.</summary>
    internal byte[] Bytes { get; }

    /// <summary>Gets the physical size of each FAT copy in sectors.</summary>
    internal int FatSectors { get; }

    /// <summary>Gets the first root-directory byte.</summary>
    internal int RootOffset { get; }

    /// <summary>Gets the first data-region byte.</summary>
    internal int DataOffset { get; }

    /// <summary>Gets the physical byte count of one data cluster.</summary>
    internal int ClusterBytes { get; }

    /// <summary>Writes a little-endian two-byte header or directory field.</summary>
    internal void Write16(int offset, int value)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(Bytes.AsSpan(offset), checked((ushort)value));
    }

    /// <summary>Authors one FAT value bit by bit, independently of a reader's packed odd/even-word implementation.</summary>
    /// <param name="cluster">The entry index.</param>
    /// <param name="value">The twelve-bit allocation value.</param>
    /// <param name="copy">A single copy to corrupt, or null to write both copies.</param>
    internal void SetFat(int cluster, int value, int? copy = null)
    {
        for (var table = 0; table < 2; table++)
        {
            if (copy.HasValue && copy.Value != table)
            {
                continue;
            }

            for (var bit = 0; bit < 12; bit++)
            {
                var position = cluster * 12 + bit;
                var offset = (1 + table * FatSectors) * SectorSize + position / 8;
                var mask = 1 << (position % 8);
                Bytes[offset] = (byte)((Bytes[offset] & ~mask) | (((value >> bit) & 1) * mask));
            }
        }
    }

    /// <summary>Authors one root record and returns its byte offset for field-specific mutations.</summary>
    internal int Root(int slot, string name, int cluster, int length, byte attributes = 0x20)
    {
        return Entry(RootOffset + slot * 32, name, cluster, length, attributes);
    }

    /// <summary>Authors one record within a subdirectory cluster.</summary>
    internal int Directory(int directoryCluster, int slot, string name, int cluster, int length,
        byte attributes = 0x20)
    {
        return Entry(ClusterOffset(directoryCluster) + slot * 32, name, cluster, length, attributes);
    }

    /// <summary>Returns a cluster's physical offset using the independently authored layout.</summary>
    internal int ClusterOffset(int cluster)
    {
        return DataOffset + (cluster - 2) * ClusterBytes;
    }

    /// <summary>Copies exact test payload bytes at the start of one cluster.</summary>
    internal void Payload(int cluster, ReadOnlySpan<byte> payload)
    {
        payload.CopyTo(Bytes.AsSpan(ClusterOffset(cluster)));
    }

    /// <summary>Authors a unique allocated directory per level and one actual byte at the leaf.</summary>
    internal static Fat12TestImage NestedDirectories(int depth)
    {
        var fixture = new Fat12TestImage(depth + 1);
        fixture.Root(0, "D", 2, 0, 0x10);
        for (var level = 0; level < depth; level++)
        {
            var cluster = level + 2;
            fixture.SetFat(cluster, 0xFFF);
            fixture.Directory(cluster, 0, level + 1 == depth ? "LEAF.BIN" : "D", cluster + 1,
                level + 1 == depth ? 1 : 0, level + 1 == depth ? (byte)0x20 : (byte)0x10);
        }

        fixture.SetFat(depth + 2, 0xFFF);
        fixture.Payload(depth + 2, [73]);
        return fixture;
    }

    /// <summary>Writes an ordinary short entry; timestamps are deliberately zero and are not part of extraction.</summary>
    private int Entry(int offset, string name, int cluster, int length, byte attributes)
    {
        Bytes.AsSpan(offset, 11).Fill(0x20);
        var dot = name is "." or ".." ? -1 : name.IndexOf('.', StringComparison.Ordinal);
        var stem = dot < 0 ? name : name[..dot];
        var extension = dot < 0 ? "" : name[(dot + 1)..];
        Encoding.ASCII.GetBytes(stem).CopyTo(Bytes, offset);
        Encoding.ASCII.GetBytes(extension).CopyTo(Bytes, offset + 8);
        Bytes[offset + 11] = attributes;
        Write16(offset + 26, cluster);
        BinaryPrimitives.WriteUInt32LittleEndian(Bytes.AsSpan(offset + 28), checked((uint)length));
        return offset;
    }
}
