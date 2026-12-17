using System.Buffers.Binary;
using System.Text;
using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>Raw PlayStation card images, built by the tests.</summary>
public sealed class Ps1MemoryCardTests
{
    /// <summary>A save in two blocks that are not neighbours is put together, and a deleted one is left out.</summary>
    [Fact]
    public void SavesAreReadAlongTheirBlocks()
    {
        var card = Card();
        Frame(card, 3, 0x51, 6, "BASLUS-00000TEST");
        Frame(card, 7, 0x53, 0xFFFF, "");
        Frame(card, 4, 0xA1, 0xFFFF, "BASLUS-00002GONE");
        "SC"u8.CopyTo(card.AsSpan(3 * 8192));
        card[3 * 8192 + 2] = 0x12;
        card[3 * 8192 + 3] = 2;
        Encoding.ASCII.GetBytes("PARK 1").CopyTo(card, 3 * 8192 + 4);
        card.AsSpan(7 * 8192, 8192).Fill(0x5A);
        using var file = new SourceReadTestFile(card);
        using var opened = MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);

        var save = Assert.Single(opened.Saves);
        Assert.Equal("BASLUS-00000TEST", save.Name);
        Assert.Equal(["PARK 1"], save.ReadTitle());
        Assert.Equal(2, save.ReadIconPictures().Count);
        Assert.Null(save.ReadIconModel());
        Assert.Equal((0, 2), (save.ReadIcon()?.Models.Count, save.ReadIcon()?.Pictures.Count));
        Assert.Null(save.Created);
        var data = Assert.Single(save.Files);
        Assert.Equal(2 * 8192, data.Length);
        Assert.Empty(data.FindDamagedPages());
        using var stream = data.OpenRead();
        var bytes = new byte[2 * 8192];
        stream.ReadExactly(bytes);
        Assert.Equal(new Ps1SaveHeader("PARK 1", 2, 2), Ps1SaveHeader.TryRead(bytes));
        Assert.All(bytes[8192..], static value => Assert.Equal(0x5A, value));
    }

    /// <summary>A chain that leaves the card, returns to itself or enters a free block marks its save as damaged.</summary>
    /// <param name="next">The link of the save's first block.</param>
    [Theory]
    [InlineData(15)]
    [InlineData(2)]
    [InlineData(8)]
    public void ABrokenChainMarksTheSave(int next)
    {
        var card = Card();
        Frame(card, 3, 0x51, next, "BASLUS-00000TEST");
        using var file = new SourceReadTestFile(card);
        using var opened = Ps1MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);

        Assert.True(Assert.Single(opened.Saves).IsDamaged);
    }

    /// <summary>A file of another size or without the card's mark is refused.</summary>
    [Fact]
    public void WhatIsNotACardIsRefused()
    {
        using var small = new SourceReadTestFile(Card()[..^1]);
        using var unmarked = new SourceReadTestFile(new byte[131072]);

        Assert.Throws<InvalidDataException>(() => Ps1MemoryCard.Open(small.Path, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => Ps1MemoryCard.Open(unmarked.Path, TestContext.Current.CancellationToken));
    }

    private static byte[] Card()
    {
        var card = new byte[131072];
        "MC"u8.CopyTo(card);
        for (var block = 1; block < 16; block++)
        {
            Frame(card, block, 0xA0, 0xFFFF, "");
        }

        return card;
    }

    private static void Frame(byte[] card, int block, uint state, int next, string name)
    {
        var frame = card.AsSpan(block * 128, 128);
        BinaryPrimitives.WriteUInt32LittleEndian(frame, state);
        BinaryPrimitives.WriteUInt16LittleEndian(frame[8..], (ushort)next);
        Encoding.ASCII.GetBytes(name).CopyTo(frame[10..]);
    }
}
