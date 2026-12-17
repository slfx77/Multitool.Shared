using System.Buffers.Binary;
using System.Text;

namespace Slfx77.Multitool.Media.Discs;

/// <summary>Validates FAT12 geometry and live allocation chains before publishing a file catalog.</summary>
internal sealed class Fat12Catalog
{
    /// <summary>The maximum number of subdirectory levels below the fixed root directory.</summary>
    private const int MaxDirectoryDepth = 32;

    /// <summary>Tracks all live allocations, preventing crosslinks and repeated directory expansion.</summary>
    private readonly HashSet<int> _claimedClusters = [];

    /// <summary>The first allocation table, restricted to addressable packed entries.</summary>
    private readonly byte[] _fat;

    /// <summary>The maximum data cluster number derived from the BPB, not its filesystem label.</summary>
    private readonly int _maxCluster;

    /// <summary>The logical sector size, also the bounded metadata buffer size.</summary>
    private readonly int _sectorSize;

    /// <summary>Creates the validated geometry before scanning directory records.</summary>
    private Fat12Catalog(byte[] fat, int clusterCount, int sectorSize, int sectorsPerCluster,
        long dataOffset, long volumeLength)
    {
        _fat = fat;
        _maxCluster = clusterCount + 1;
        _sectorSize = sectorSize;
        ClusterSize = sectorSize * sectorsPerCluster;
        DataOffset = dataOffset;
        VolumeLength = volumeLength;
    }

    /// <summary>Gets bytes per allocation cluster.</summary>
    internal int ClusterSize { get; }

    /// <summary>Gets the byte offset of data cluster two.</summary>
    internal long DataOffset { get; }

    /// <summary>Gets the BPB-declared volume size, excluding any trailing image bytes.</summary>
    internal long VolumeLength { get; }

    /// <summary>Gets the completed read-only catalog.</summary>
    internal IReadOnlyList<Fat12Entry> Entries { get; private set; } = [];

    /// <summary>Gets immutable-after-scan cluster maps keyed by catalog object identity.</summary>
    internal Dictionary<Fat12Entry, int[]> Clusters { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>Validates geometry, compares all FAT copies and scans live directories in authored order.</summary>
    internal static Fat12Catalog Read(FileStream stream, Encoding encoding, CancellationToken token)
    {
        Span<byte> boot = stackalloc byte[512];
        Fat12Image.ReadExactly(stream, 0, boot, stream.Length, token);
        var sectorSize = BinaryPrimitives.ReadUInt16LittleEndian(boot[11..]);
        int sectorsPerCluster = boot[13];
        var reserved = BinaryPrimitives.ReadUInt16LittleEndian(boot[14..]);
        int fatCount = boot[16];
        var rootCount = BinaryPrimitives.ReadUInt16LittleEndian(boot[17..]);
        var smallTotal = BinaryPrimitives.ReadUInt16LittleEndian(boot[19..]);
        var fatSectors = BinaryPrimitives.ReadUInt16LittleEndian(boot[22..]);
        var hidden = BinaryPrimitives.ReadUInt32LittleEndian(boot[28..]);
        var largeTotal = BinaryPrimitives.ReadUInt32LittleEndian(boot[32..]);
        long total = smallTotal != 0 ? smallTotal : largeTotal;
        if (boot[510] != 0x55 || boot[511] != 0xAA ||
            sectorSize is not (512 or 1024 or 2048 or 4096) ||
            sectorsPerCluster == 0 || (sectorsPerCluster & (sectorsPerCluster - 1)) != 0 ||
            sectorSize * sectorsPerCluster > 32 * 1024 ||
            reserved == 0 || fatCount == 0 || rootCount == 0 || fatSectors == 0 || total == 0 || hidden != 0 ||
            (smallTotal != 0 && largeTotal != 0) || (boot[21] != 0xF0 && boot[21] < 0xF8))
        {
            throw new InvalidDataException("The image has no supported unpartitioned FAT12 BPB.");
        }

        var rootSectors = ((long)rootCount * 32 + sectorSize - 1) / sectorSize;
        var rootSector = reserved + (long)fatCount * fatSectors;
        var dataSector = rootSector + rootSectors;
        var clusterCount = (total - dataSector) / sectorsPerCluster;
        var volumeLength = total * sectorSize;
        if (dataSector >= total || clusterCount is < 1 or >= 4085 || volumeLength > stream.Length)
        {
            throw new InvalidDataException("The BPB does not describe a complete FAT12 volume within this image.");
        }

        var fatBytes = (int)(((clusterCount + 2) * 3 + 1) / 2);
        if (fatBytes > (long)fatSectors * sectorSize)
        {
            throw new InvalidDataException("The FAT cannot address every data cluster declared by the BPB.");
        }

        var fat = new byte[fatBytes];
        Fat12Image.ReadExactly(stream, (long)reserved * sectorSize, fat, volumeLength, token);
        var catalog = new Fat12Catalog(fat, (int)clusterCount, sectorSize, sectorsPerCluster,
            dataSector * sectorSize, volumeLength);
        if (catalog.GetNextCluster(0) != (0xF00 | boot[21]) || catalog.GetNextCluster(1) < 0xFF8)
        {
            throw new InvalidDataException("The FAT12 reserved entries do not match the BPB media descriptor.");
        }

        if (fatCount > 1)
        {
            var mirror = new byte[fatBytes];
            for (var copy = 1; copy < fatCount; copy++)
            {
                Fat12Image.ReadExactly(stream, (reserved + (long)copy * fatSectors) * sectorSize,
                    mirror, volumeLength, token);
                for (var cluster = 0; cluster <= catalog._maxCluster; cluster++)
                {
                    token.ThrowIfCancellationRequested();
                    if (ReadFatEntry(mirror, cluster) != catalog.GetNextCluster(cluster))
                    {
                        throw new InvalidDataException("The FAT12 allocation table copies disagree.");
                    }
                }
            }
        }

        var entries = new List<Fat12Entry>();
        catalog.Walk(stream, encoding, "", [], rootSector * sectorSize, (long)rootCount * 32,
            entries, 0, token);
        token.ThrowIfCancellationRequested();
        catalog.Entries = entries.AsReadOnly();
        return catalog;
    }

    /// <summary>Walks one fixed root or cluster-backed directory using one sector buffer per active level.</summary>
    private void Walk(FileStream stream, Encoding encoding, string path, int[] clusters, long rootOffset,
        long length, List<Fat12Entry> entries, int depth, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (depth > MaxDirectoryDepth)
        {
            throw new InvalidDataException($"The FAT12 directory tree exceeds {MaxDirectoryDepth} levels.");
        }

        var sector = new byte[_sectorSize];
        for (long position = 0; position < length; position += _sectorSize)
        {
            var offset = clusters.Length == 0
                ? rootOffset + position
                : DataOffset + (long)(clusters[(int)(position / ClusterSize)] - 2) * ClusterSize +
                  position % ClusterSize;
            var count = (int)Math.Min(_sectorSize, length - position);
            Fat12Image.ReadExactly(stream, offset, sector.AsSpan(0, count), VolumeLength, token);
            for (var recordOffset = 0; recordOffset < count; recordOffset += 32)
            {
                token.ThrowIfCancellationRequested();
                var record = sector.AsSpan(recordOffset, 32);
                if (record[0] == 0)
                {
                    return;
                }

                if (record[0] == 0xE5 || (record[11] & 0x0F) == 0x0F || (record[11] & 0x08) != 0)
                {
                    continue;
                }

                if ((record[11] & 0x10) != 0 &&
                    (record[..11].SequenceEqual(".          "u8) || record[..11].SequenceEqual("..         "u8)))
                {
                    continue;
                }

                if (BinaryPrimitives.ReadUInt16LittleEndian(record[20..]) != 0)
                {
                    throw new InvalidDataException("A FAT12 directory record has nonzero high cluster bits.");
                }

                var name = DecodeName(record[..11], encoding);
                var firstCluster = BinaryPrimitives.ReadUInt16LittleEndian(record[26..]);
                var fileLength = BinaryPrimitives.ReadUInt32LittleEndian(record[28..]);
                var directory = (record[11] & 0x10) != 0;
                if (directory && fileLength != 0)
                {
                    throw new InvalidDataException("A FAT12 directory has a nonzero file-size field.");
                }

                var childClusters = ReadChain(firstCluster, directory, fileLength, token);
                if (directory)
                {
                    var childPath = string.IsNullOrEmpty(path) ? name : $"{path}/{name}";
                    Walk(stream, encoding, childPath, childClusters, 0, (long)childClusters.Length * ClusterSize,
                        entries, depth + 1, token);
                }
                else
                {
                    var entry = new Fat12Entry(name, path, fileLength, firstCluster);
                    entries.Add(entry);
                    Clusters.Add(entry, childClusters);
                }
            }
        }
    }

    /// <summary>Validates the complete chain, including allocation beyond the declared payload.</summary>
    private int[] ReadChain(int firstCluster, bool directory, long length, CancellationToken token)
    {
        if (!directory && length == 0)
        {
            if (firstCluster != 0)
            {
                throw new InvalidDataException("An empty FAT12 file has a nonzero first cluster.");
            }

            return [];
        }

        var chain = new List<int>();
        var cluster = firstCluster;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (cluster < 2 || cluster > _maxCluster || cluster >= 0xFF7)
            {
                throw new InvalidDataException("A FAT12 chain contains a free, reserved, bad or out-of-range cluster.");
            }

            if (!_claimedClusters.Add(cluster))
            {
                throw new InvalidDataException("The FAT12 live allocation chains contain a cycle or crosslink.");
            }

            chain.Add(cluster);
            var next = GetNextCluster(cluster);
            if (next >= 0xFF8)
            {
                break;
            }

            cluster = next;
        }

        if (length > (long)chain.Count * ClusterSize)
        {
            throw new InvalidDataException("The FAT12 chain ends before the declared file length.");
        }

        return chain.ToArray();
    }

    /// <summary>Reads one packed 12-bit entry, including entries that straddle a logical sector.</summary>
    private int GetNextCluster(int cluster)
    {
        return ReadFatEntry(_fat, cluster);
    }

    /// <summary>Decodes either half of a packed FAT12 entry pair without assuming aligned storage.</summary>
    private static int ReadFatEntry(ReadOnlySpan<byte> fat, int cluster)
    {
        var offset = cluster + cluster / 2;
        var pair = BinaryPrimitives.ReadUInt16LittleEndian(fat[offset..]);
        return (cluster & 1) == 0 ? pair & 0xFFF : pair >> 4;
    }

    /// <summary>Decodes the authored short alias, never substituting an unchecked long-name record.</summary>
    private static string DecodeName(ReadOnlySpan<byte> name, Encoding encoding)
    {
        Span<byte> alias = stackalloc byte[11];
        name.CopyTo(alias);
        if (alias[0] == 0x05)
        {
            alias[0] = 0xE5;
        }

        if (alias[0] == 0x20)
        {
            throw new InvalidDataException("A FAT12 short alias starts with a space.");
        }

        try
        {
            var stem = encoding.GetString(alias[..8].TrimEnd((byte)0x20));
            var extension = encoding.GetString(alias[8..].TrimEnd((byte)0x20));
            var result = extension.Length == 0 ? stem : $"{stem}.{extension}";
            if (stem.Length == 0 || stem.Any(IsInvalidNameCharacter) || extension.Any(IsInvalidNameCharacter))
            {
                throw new InvalidDataException("A FAT12 short alias contains an invalid path component.");
            }

            return result;
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("A FAT12 short alias is invalid for the selected OEM encoding.", exception);
        }
    }

    /// <summary>Rejects forbidden decoded short-name characters without misreading DBCS trail bytes.</summary>
    private static bool IsInvalidNameCharacter(char character)
    {
        return char.IsControl(character) || character is '"' or '*' or '+' or ',' or '.' or '/' or ':' or ';'
            or '<' or '=' or '>' or '?' or '[' or '\\' or ']' or '|';
    }
}
