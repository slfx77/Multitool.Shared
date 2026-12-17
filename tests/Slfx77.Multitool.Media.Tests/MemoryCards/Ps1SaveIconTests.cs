using System.Buffers.Binary;
using Slfx77.Multitool.Media.MemoryCards;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.MemoryCards;

/// <summary>PlayStation save icons, built by the tests.</summary>
public sealed class Ps1SaveIconTests
{
    /// <summary>Each picture uses the save's sixteen colors, the left pixel in the low half of a byte, and all-zero is clear.</summary>
    [Fact]
    public void ThePicturesAreRead()
    {
        var save = Save(2);
        BinaryPrimitives.WriteUInt16LittleEndian(save.AsSpan(0x60 + 2), 0x001F);
        BinaryPrimitives.WriteUInt16LittleEndian(save.AsSpan(0x60 + 4), 0x8000);
        save[128] = 0x21;
        save[128 + 128 + 127] = 0x10;
        var pictures = Ps1SaveIcon.Read(save);

        Assert.Equal(2, pictures.Count);
        Assert.All(pictures, static picture => Assert.Equal((16, 16), (picture.Width, picture.Height)));
        Assert.Equal([255, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 0], pictures[0].Pixels[..12].ToArray());
        Assert.Equal([0, 0, 0, 0, 255, 0, 0, 255], pictures[1].Pixels[^8..].ToArray());
    }

    /// <summary>A save that ends inside its pictures and a file that is no save have no icon.</summary>
    [Fact]
    public void WithoutAWholeIconThereIsNone()
    {
        Assert.Empty(Ps1SaveIcon.Read(Save(3).AsSpan(0, 128 + 3 * 128 - 1)));
        Assert.Empty(Ps1SaveIcon.Read(new byte[512]));
    }

    private static byte[] Save(int frames)
    {
        var save = new byte[8192];
        "SC"u8.CopyTo(save);
        save[2] = (byte)(0x10 + frames);
        save[3] = 1;
        return save;
    }
}
