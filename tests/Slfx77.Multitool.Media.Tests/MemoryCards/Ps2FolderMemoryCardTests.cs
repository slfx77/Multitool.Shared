using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>PCSX2 folder cards, built by the tests in a temporary folder.</summary>
public sealed class Ps2FolderMemoryCardTests : IDisposable
{
    private readonly DirectoryInfo _card = Directory.CreateTempSubdirectory("slfx77-folder-card-");

    /// <inheritdoc />
    public void Dispose() => _card.Delete(true);

    /// <summary>Both styles of the emulator's index give the dates and the files' order; the index itself is not a file.</summary>
    /// <param name="index">The index.</param>
    [Theory]
    [InlineData("$ROOT: {timeCreated: 100,timeModified: 200},second: {order: 1,timeCreated: 300,timeModified: 400},first one: {order: 2,timeCreated: 500,timeModified: 600}")]
    [InlineData("{$ROOT: {timeCreated: 100,timeModified: 200},second: {order: 1,timeCreated: 300,timeModified: 400},first one: {order: 2,timeCreated: 500,timeModified: 600}}")]
    [InlineData("$ROOT:\n  timeCreated: 100\n  timeModified: 200\nsecond:\n  order: 1\n  timeCreated: 300\n  timeModified: 400\nfirst one:\n  order: 2\n  timeCreated: 500\n  timeModified: 600\n")]
    [InlineData("\"$ROOT\":\r\n  timeCreated: 100\r\n  timeModified: 200\r\n\"second\":\r\n  order: 1\r\n  timeCreated: 300\r\n  timeModified: 400\r\nfirst one:\r\n  order: 2\r\n  timeCreated: 500\r\n  timeModified: 600")]
    public void TheIndexGivesDatesAndOrder(string index)
    {
        Format();
        Write("BASLUS-00000TEST", "first one", [1, 2, 3]);
        Write("BASLUS-00000TEST", "second", [4]);
        Write("BASLUS-00000TEST", "added later", []);
        Write("BASLUS-00000TEST", "_pcsx2_index", System.Text.Encoding.UTF8.GetBytes(index));

        using var card = MemoryCard.Open(_card.FullName, TestContext.Current.CancellationToken);

        var save = Assert.Single(card.Saves);
        Assert.Equal((100L, 200L), (save.Created!.Value.ToUnixTimeSeconds(), save.Modified!.Value.ToUnixTimeSeconds()));
        Assert.Equal(["second", "first one", "added later"], save.Files.Select(static file => file.Name));
        Assert.Equal([300L, 500L, null], save.Files.Select(static file => file.Created?.ToUnixTimeSeconds()));
        Assert.Equal([400L, 600L, null], save.Files.Select(static file => file.Modified?.ToUnixTimeSeconds()));
        using var stream = save.Files[1].OpenRead();
        Assert.Equal(3, stream.Length);
        Assert.Equal(1, stream.ReadByte());
    }

    /// <summary>Saves are listed by name, and a save without an index has no dates.</summary>
    [Fact]
    public void ASaveWithoutAnIndexIsListed()
    {
        Format();
        Write("BASLUS-00002", "b", [1]);
        Write("BASLUS-00001", "a", [1]);

        using var card = Ps2FolderMemoryCard.Open(_card.FullName, TestContext.Current.CancellationToken);

        Assert.Equal(["BASLUS-00001", "BASLUS-00002"], card.Saves.Select(static save => save.Name));
        Assert.All(card.Saves, static save => Assert.Null(save.Created));
    }

    /// <summary>An ordinary folder is not a card.</summary>
    [Fact]
    public void AnOrdinaryFolderIsRefused()
    {
        Assert.Throws<InvalidDataException>(() => MemoryCard.Open(_card.FullName, TestContext.Current.CancellationToken));
    }

    private void Format() => File.WriteAllBytes(Path.Combine(_card.FullName, "_pcsx2_superblock"), new byte[8192]);

    private void Write(string save, string file, byte[] data)
    {
        var folder = _card.CreateSubdirectory(save);
        File.WriteAllBytes(Path.Combine(folder.FullName, file), data);
    }
}
