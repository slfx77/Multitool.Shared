using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>A PlayStation memory card stored as a raw 128 KB image.</summary>
public sealed class Ps1MemoryCard : IMemoryCard
{
    private const int BlockBytes = 8192;
    private const int Blocks = 16;
    private const int FrameBytes = 128;
    private const int CardBytes = Blocks * BlockBytes;
    private const int NameOffset = 10;
    private const int NameBytes = 21;
    private const uint FirstBlock = 0x51;
    private const uint MiddleBlock = 0x52;
    private const uint LastBlock = 0x53;
    private const int NoNextBlock = 0xFFFF;

    private Ps1MemoryCard(IReadOnlyList<MemoryCardSave> saves) => Saves = saves;

    /// <inheritdoc />
    public IReadOnlyList<MemoryCardSave> Saves { get; }

    /// <inheritdoc />
    /// <remarks>The card is read whole when it is opened, so nothing is kept open.</remarks>
    public void Dispose()
    {
        // Nothing is held.
    }

    /// <summary>Opens a card image.</summary>
    /// <param name="path">The image.</param>
    /// <param name="cancellationToken">Cancels before the card is read.</param>
    /// <returns>The card.</returns>
    /// <remarks>
    ///     Deleted saves are left out. A save whose chain of blocks is broken stays in the list, marked as damaged. The card
    ///     keeps no dates.
    /// </remarks>
    /// <exception cref="InvalidDataException">The file is not a formatted card.</exception>
    /// <exception cref="IOException">The image cannot be read.</exception>
    public static Ps1MemoryCard Open(string path, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsCard(path))
        {
            throw new InvalidDataException("The file is not a formatted PlayStation memory card.");
        }

        var card = File.ReadAllBytes(path);
        var saves = new List<MemoryCardSave>();
        for (var block = 1; block < Blocks; block++)
        {
            if (State(card, block) == FirstBlock)
            {
                saves.Add(ReadSave(card, block));
            }
        }

        return new Ps1MemoryCard(saves);
    }

    internal static bool IsCard(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> start = stackalloc byte[2];
        return stream.Length == CardBytes && stream.ReadAtLeast(start, start.Length, false) == start.Length
                                          && start.SequenceEqual("MC"u8);
    }

    private static MemoryCardSave ReadSave(byte[] card, int first)
    {
        var frame = Frame(card, first);
        var name = MemoryCardText.Name(frame.Slice(NameOffset, NameBytes));
        var blocks = new List<int> { first };
        int next = BinaryPrimitives.ReadUInt16LittleEndian(frame[8..]);
        while (next != NoNextBlock)
        {
            // The links count from zero, where the first save block is.
            var block = next + 1;
            if (block >= Blocks || blocks.Contains(block) || State(card, block) is not (MiddleBlock or LastBlock))
            {
                return new MemoryCardSave(name, [], null, null, true);
            }

            blocks.Add(block);
            next = BinaryPrimitives.ReadUInt16LittleEndian(Frame(card, block)[8..]);
        }

        var data = blocks.SelectMany(block => card.AsSpan(block * BlockBytes, BlockBytes).ToArray()).ToArray();
        return new MemoryCardSave(name, [new BlockFile(name, data)], null, null);
    }

    private static uint State(byte[] card, int block) => BinaryPrimitives.ReadUInt32LittleEndian(Frame(card, block));

    private static ReadOnlySpan<byte> Frame(byte[] card, int block) => card.AsSpan(block * FrameBytes, FrameBytes);

    private sealed class BlockFile(string name, byte[] data) : MemoryCardFile(name, data.Length, null, null)
    {
        private protected override byte[] ReadAll() => data;
    }
}
