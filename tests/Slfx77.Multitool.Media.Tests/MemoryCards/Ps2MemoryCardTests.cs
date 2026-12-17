using System.Text;
using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>PlayStation 2 card images, built by the tests.</summary>
public sealed class Ps2MemoryCardTests
{
    private const int Folder = 0x8427;
    private const int File = 0x8497;
    private const int DeletedFile = 0x0497;

    /// <summary>A file whose clusters are out of order is put together, and dates, titles and deleted records are handled.</summary>
    /// <param name="codes">Whether the image carries error codes.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SavesAndTheirFilesAreRead(bool codes)
    {
        var card = Sample();
        using var file = new SourceReadTestFile(codes ? card.WithCodes() : card.Plain());
        using var opened = MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);

        var save = Assert.Single(opened.Saves);
        Assert.Equal("BASLUS-00000TEST", save.Name);
        Assert.False(save.IsDamaged);
        Assert.Equal(new DateTimeOffset(2003, 1, 2, 3, 4, 5, TimeSpan.FromHours(9)), save.Created);
        Assert.Null(save.Modified);
        Assert.Equal(["Test Game", "Save 1"], save.ReadTitle());
        Assert.Equal(["icon.sys", "data"], save.Files.Select(static item => item.Name));

        var data = save.Files[1];
        Assert.Equal(1500, data.Length);
        Assert.Empty(data.FindDamagedPages());
        using var stream = data.OpenRead();
        var bytes = new byte[1500];
        stream.ReadExactly(bytes);
        Assert.Equal(-1, stream.ReadByte());
        Assert.False(stream.CanWrite);
        Assert.All(bytes[..1024], static value => Assert.Equal(0x21, value));
        Assert.All(bytes[1024..], static value => Assert.Equal(0x43, value));
    }

    /// <summary>The model shown for a save is the file its settings name.</summary>
    [Fact]
    public void TheIconIsFoundThroughTheSettings()
    {
        var card = Sample();
        "data"u8.CopyTo(card.Cluster(4)[(0xC0 + 68)..]);
        "data"u8.CopyTo(card.Cluster(4)[(0xC0 + 68 + 64)..]);
        Ps2IconModelTests.Icon(1, 3, 7, []).CopyTo(card.Cluster(7));
        using var file = new SourceReadTestFile(card.Plain());
        using var unnamed = new SourceReadTestFile(Sample().Plain());
        using var opened = MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);
        using var other = MemoryCard.Open(unnamed.Path, TestContext.Current.CancellationToken);

        Assert.Equal(3, opened.Saves[0].ReadIconModel()?.Normals.Count);
        Assert.Empty(opened.Saves[0].ReadIconPictures());
        Assert.Null(other.Saves[0].ReadIconModel());
        var icon = opened.Saves[0].ReadIcon();
        Assert.NotNull(icon);
        var model = Assert.Single(icon.Models);
        Assert.Equal(("data", Ps2IconUses.List | Ps2IconUses.Copy), (model.Name, model.Uses));
        Assert.NotNull(icon.Scene);
        Assert.Empty(icon.Pictures);
        Assert.Null(other.Saves[0].ReadIcon());
    }

    /// <summary>A page that does not match its code is named and the file still reads; damage behind the file's end is not its own.</summary>
    [Fact]
    public void ADamagedPageIsReportedAndStillRead()
    {
        var image = Sample().WithCodes();
        image[Ps2TestCard.PageWithCodes(7, 1) + 100] ^= 0x08;
        image[Ps2TestCard.PageWithCodes(5, 1) + 100] ^= 0x08;
        using var file = new SourceReadTestFile(image);
        using var card = Ps2MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);
        var data = card.Saves[0].Files[1];

        Assert.Equal([1], data.FindDamagedPages());
        using var stream = data.OpenRead();
        stream.Position = 512 + 100;
        Assert.Equal(0x29, stream.ReadByte());
    }

    /// <summary>A save whose folder is broken is listed as damaged; a file with a broken chain fails only when it is read.</summary>
    [Fact]
    public void BrokenChainsStayWithTheirOwnSaveOrFile()
    {
        var card = Sample();
        card.Entry(1, 0, Folder, 40, 60, "BASLUS-00001LOST");
        card.Entry(3, 1, File, 1500, 20, "data");
        using var file = new SourceReadTestFile(card.Plain());
        using var opened = Ps2MemoryCard.Open(file.Path, TestContext.Current.CancellationToken);

        Assert.Equal(["BASLUS-00001LOST", "BASLUS-00000TEST"], opened.Saves.Select(static save => save.Name).Order().Reverse());
        var lost = Assert.Single(opened.Saves, static save => save.IsDamaged);
        Assert.Equal("BASLUS-00001LOST", lost.Name);
        Assert.Empty(lost.Files);
        Assert.Empty(lost.ReadTitle());
        var broken = opened.Saves.Single(static save => !save.IsDamaged).Files.Single(static item => item.Name == "data");
        Assert.Throws<InvalidDataException>(broken.OpenRead);
    }

    /// <summary>An unformatted card, an image of the wrong size and impossible sizes are refused.</summary>
    [Fact]
    public void WhatIsNotAFormattedCardIsRefused()
    {
        var blank = new byte[8192];
        blank.AsSpan().Fill(0xFF);
        Refused(blank);
        Refused([]);
        Refused(Sample().Plain()[..^512]);
        var card = Sample();
        card.Word(0x34, 64);
        Refused(card.Plain());

        static void Refused(byte[] image)
        {
            using var file = new SourceReadTestFile(image);
            Assert.Throws<InvalidDataException>(() => MemoryCard.Open(file.Path, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>The code of known chunks: even parity everywhere leaves the inverted zeros, one set bit names its place.</summary>
    [Fact]
    public void ErrorCodesMatchKnownChunks()
    {
        var chunk = new byte[128];
        Assert.Equal([0x77, 0x7F, 0x7F], Code(chunk));
        chunk.AsSpan().Fill(0xFF);
        Assert.Equal([0x77, 0x7F, 0x7F], Code(chunk));
        chunk.AsSpan().Clear();
        // Bit 0 of byte 5: columns 0, 1 and 2 flip, and the two halves hold the place and its inverse.
        chunk[5] = 1;
        Assert.Equal([0x70, 0x05, 0x7A], Code(chunk));

        static byte[] Code(byte[] data)
        {
            var code = new byte[3];
            Ps2CardErrorCode.Compute(data, code);
            return code;
        }
    }

    // Root folder in clusters 0 and 1, the save's folder in 2 and 3, icon.sys in 4, the data file in 7 then 5.
    private static Ps2TestCard Sample()
    {
        var card = new Ps2TestCard();
        card.Join(0, 1);
        card.Join(2, 3);
        card.Join(4);
        card.Join(7, 5);
        card.Entry(0, 0, Folder, 4, 0, ".");
        card.Entry(0, 1, Folder, 0, 0, "..");
        card.Entry(1, 1, Folder, 5, 2, "BASLUS-00000TEST");
        card.Join(2, 3, 8);
        card.Entry(2, 0, Folder, 0, 0, ".");
        card.Entry(2, 1, Folder, 0, 0, "..");
        card.Entry(3, 0, File, 964, 4, "icon.sys");
        card.Entry(3, 1, File, 1500, 7, "data");
        card.Entry(8, 0, DeletedFile, 10, 9, "gone");
        Icon().CopyTo(card.Cluster(4));
        card.Cluster(7).Fill(0x21);
        card.Cluster(5).Fill(0x43);
        return card;
    }

    // "Test Game" in full-width letters, with the second line from byte 18.
    private static byte[] Icon()
    {
        var icon = new byte[964];
        "PS2D"u8.CopyTo(icon);
        icon[6] = 18;
        var shiftJis = CodePagesEncodingProvider.Instance.GetEncoding(932)!;
        shiftJis.GetBytes("\uFF34\uFF45\uFF53\uFF54\u3000\uFF27\uFF41\uFF4D\uFF45Save 1").CopyTo(icon, 0xC0);
        return icon;
    }
}
