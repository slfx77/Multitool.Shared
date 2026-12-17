using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks authored-chain memory admission and malformed payload rejection before Windows decoding.</summary>
public sealed class SceneAuthoredMipAdmissionTests
{
    /// <summary>A non-square authored chain counts each lower RGBA image once and retains the exact encoded bytes.</summary>
    [Fact]
    public void RetainsAuthoredOddTailUnderExactBudgets()
    {
        var image = Image();
        var levels = Prepare(image, EncodedBytes(image), 12);
        Assert.Equal(2, levels.Count);
        Assert.Equal((2u, 1u, 8L), (levels[0].Width, levels[0].Height, levels[0].PixelBytes));
        Assert.Equal((1u, 1u, 4L), (levels[1].Width, levels[1].Height, levels[1].PixelBytes));
        Assert.Equal(image.MipLevels[0].CopyContent(), levels[0].Encoded);
        Assert.Equal(image.MipLevels[1].CopyContent(), levels[1].Encoded);
    }

    /// <summary>Encoded and decoded allowances apply to the complete image chain, not each lower level independently.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsAggregateBudgetOverrun(bool encoded)
    {
        var image = Image();
        Assert.Throws<InvalidDataException>(() =>
            Prepare(image, EncodedBytes(image) - (encoded ? 1 : 0), encoded ? 12 : 11));
    }

    /// <summary>A corrupt tail fails even though the top PNG and earlier lower level are valid.</summary>
    [Fact]
    public void RejectsCorruptLowerPngBeforeNativeDecoding()
    {
        var tail = Png(1, 1);
        tail[^1] ^= 1;
        var image = new SceneImage("bad-tail", Png(5, 3),
            mipLevels: [new SceneImageMipLevel(2, 1, Png(2, 1)), new SceneImageMipLevel(1, 1, tail)]);
        Assert.Throws<InvalidDataException>(() => Prepare(image, 4096, 12));
    }

    /// <summary>Header dimensions are checked even when a producer supplies plausible declared dimensions.</summary>
    [Fact]
    public void RejectsEncodedDimensionMismatch()
    {
        var image = new SceneImage("wrong-size", Png(5, 3), mipLevels: [new SceneImageMipLevel(2, 1, Png(1, 1))]);
        Assert.Throws<InvalidDataException>(() => Prepare(image, 4096, 12));
    }

    /// <summary>Source replacement cancellation prevents even a completely valid chain from publishing.</summary>
    [Fact]
    public void HonorsCancellationBeforeCopyingMipPayloads()
    {
        Assert.Throws<OperationCanceledException>(() => SceneAuthoredMipAdmission.Prepare(Image(), 5, 3,
            4096, 12, new CancellationToken(true)));
    }

    /// <summary>Builds the exact odd-sized chain used by the budget checks.</summary>
    private static SceneImage Image()
    {
        return new SceneImage("odd", Png(5, 3),
            mipLevels: [new SceneImageMipLevel(2, 1, Png(2, 1)), new SceneImageMipLevel(1, 1, Png(1, 1))]);
    }

    /// <summary>Counts the complete retained PNG domain, including level zero.</summary>
    private static int EncodedBytes(SceneImage image)
    {
        return image.ByteLength + image.MipLevels.Sum(static mip => mip.ByteLength);
    }

    /// <summary>Uses the production admission path with the test's explicit remaining lower-level budget.</summary>
    private static IReadOnlyList<SceneEncodedMipLevel> Prepare(SceneImage image, int encodedBytes, long pixelBytes)
    {
        return SceneAuthoredMipAdmission.Prepare(image, 5, 3, encodedBytes, pixelBytes,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Produces a complete transparent PNG; its contents are admitted rather than merely checking a signature.</summary>
    private static byte[] Png(int width, int height)
    {
        return PngExporter.WritePngToMemory(width, height, new byte[width * height * 4]);
    }
}
