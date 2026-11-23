using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Discs;

/// <summary>Enumerates ISO9660 records using one sector buffer per active directory and bounded recursion.</summary>
internal static class Iso9660DirectoryReader
{
    /// <summary>The number of filesystem bytes in each logical sector.</summary>
    private const int UserDataSize = 2048;

    /// <summary>The maximum number of directory levels below the root.</summary>
    private const int MaxDirectoryDepth = 32;

    /// <summary>Builds an immutable file catalog in authored directory order without reading file payloads.</summary>
    internal static IReadOnlyList<Iso9660Entry> Read(DiscSectorReader reader, long extent, long length,
        CancellationToken cancellationToken)
    {
        var entries = new List<Iso9660Entry>();
        Walk(reader, extent, length, "", entries, 0, cancellationToken);
        return entries.AsReadOnly();
    }

    /// <summary>Visits bounded records, rejecting truncated names and records that cross a sector boundary.</summary>
    private static void Walk(DiscSectorReader reader, long extent, long length, string path,
        List<Iso9660Entry> entries, int depth, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (depth > MaxDirectoryDepth)
        {
            throw new InvalidDataException(
                $"ISO9660 directory tree exceeds {MaxDirectoryDepth} levels at '{path}'; refusing to recurse further.");
        }

        var sectorCount = ValidateExtent(reader, extent, length, path);
        var data = new byte[UserDataSize];
        for (long sector = 0; sector < sectorCount; sector++)
        {
            reader.Read(extent + sector, data, cancellationToken);
            var available = (int)Math.Min(UserDataSize, length - sector * UserDataSize);
            var position = 0;
            while (position < available)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int recordLength = data[position];
                if (recordLength == 0)
                {
                    break; // Padding to the next sector.
                }

                if (recordLength < 34 || recordLength > available - position)
                {
                    throw new InvalidDataException($"ISO9660 directory '{path}' contains a truncated record.");
                }

                var record = data.AsSpan(position, recordLength);
                int nameLength = record[32];
                if (nameLength == 0 || nameLength > recordLength - 33)
                {
                    throw new InvalidDataException($"ISO9660 directory '{path}' contains an invalid name length.");
                }

                if (nameLength != 1 || record[33] is not (0 or 1))
                {
                    var childExtent = BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(2, 4));
                    var childLength = BinaryPrimitives.ReadUInt32LittleEndian(record.Slice(10, 4));
                    var name = Encoding.ASCII.GetString(record.Slice(33, nameLength)).Split(';')[0].TrimEnd('.');
                    var full = string.IsNullOrEmpty(path) ? name : $"{path}/{name}";
                    if ((record[25] & 0x02) != 0)
                    {
                        Walk(reader, childExtent, childLength, full, entries, depth + 1, cancellationToken);
                    }
                    else
                    {
                        entries.Add(new Iso9660Entry(name, path, childLength, childExtent));
                    }
                }

                position += recordLength;
            }
        }
    }

    /// <summary>Checks a complete declared extent using overflow-safe arithmetic and returns its sector count.</summary>
    private static long ValidateExtent(DiscSectorReader reader, long extent, long length, string path)
    {
        if (length < 0)
        {
            throw new InvalidDataException($"ISO9660 entry '{path}' has a negative length.");
        }

        var sectorCount = length / UserDataSize + (length % UserDataSize == 0 ? 0 : 1);
        if (extent < 0 || extent > reader.SectorCount || sectorCount > reader.SectorCount - extent)
        {
            throw new InvalidDataException($"ISO9660 entry '{path}' lies outside the image.");
        }

        return sectorCount;
    }
}
