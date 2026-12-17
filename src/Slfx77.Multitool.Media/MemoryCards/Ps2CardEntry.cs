using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>One 512-byte record of a PlayStation 2 card's directories.</summary>
/// <param name="Mode">The record's flags.</param>
/// <param name="Length">A file's length in bytes, or the number of records in a folder.</param>
/// <param name="Cluster">The first cluster, counted from the start of the card's file area.</param>
/// <param name="Name">The name.</param>
/// <param name="Created">When it was made, or null.</param>
/// <param name="Modified">When it last changed, or null.</param>
internal readonly record struct Ps2CardEntry(int Mode, uint Length, uint Cluster, string Name, DateTimeOffset? Created,
    DateTimeOffset? Modified)
{
    internal const int Bytes = 512;
    private const int FileFlag = 0x0010;
    private const int FolderFlag = 0x0020;
    private const int ExistsFlag = 0x8000;
    private const int NameBytes = 32;

    internal bool IsFile => (Mode & (ExistsFlag | FileFlag)) == (ExistsFlag | FileFlag);

    internal bool IsFolder => (Mode & (ExistsFlag | FolderFlag)) == (ExistsFlag | FolderFlag) && Name is not ("." or "..");

    internal static Ps2CardEntry Read(ReadOnlySpan<byte> record) => new(BinaryPrimitives.ReadUInt16LittleEndian(record),
        BinaryPrimitives.ReadUInt32LittleEndian(record[4..]), BinaryPrimitives.ReadUInt32LittleEndian(record[0x10..]),
        MemoryCardText.Name(record.Slice(0x40, NameBytes)), Time(record[0x08..]), Time(record[0x18..]));

    // The console keeps Japanese time whatever zone its owner chose.
    private static DateTimeOffset? Time(ReadOnlySpan<byte> field)
    {
        int year = BinaryPrimitives.ReadUInt16LittleEndian(field[6..]);
        return year is >= 1 and <= 9999 && field[5] is >= 1 and <= 12 && field[4] >= 1
               && field[4] <= DateTime.DaysInMonth(year, field[5]) && field[3] < 24 && field[2] < 60 && field[1] < 60
            ? new DateTimeOffset(year, field[5], field[4], field[3], field[2], field[1], TimeSpan.FromHours(9))
            : null;
    }
}
