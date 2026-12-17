using System.Text;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Video;

/// <summary>Validates one bounded PAM response using independent headers and pixel bytes.</summary>
public sealed class PamVideoPosterDecoderTests
{
    private const string Header = "P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n";

    /// <summary>Retains the emitted nonsquare dimensions and straight-alpha RGBA bytes in independently owned memory.</summary>
    /// <param name="crlf">Whether header lines use the accepted CRLF spelling.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PixelsAndSelfDescribedDimensionsSurviveInputMutation(bool crlf)
    {
        byte[] pixels = [255, 0, 127, 32, 0, 255, 17, 0];
        var payload = Frame(crlf ? Header.Replace("\n", "\r\n", StringComparison.Ordinal) : Header, pixels);
        var result = PamVideoPosterDecoder.Read(payload, 2, 2);
        Assert.Equal(2, result.Width);
        Assert.Equal(1, result.Height);
        Array.Fill(payload, (byte)0);
        Assert.Equal(pixels, result.Pixels.ToArray());
    }

    /// <summary>Rejects a missing byte, a trailing byte and concatenated images instead of accepting a partial response.</summary>
    /// <param name="kind">The independent payload defect.</param>
    [Theory]
    [InlineData("missing")]
    [InlineData("trailing")]
    [InlineData("second-image")]
    public void PayloadMustContainExactlyOneCompleteImage(string kind)
    {
        var complete = Frame(Header, new byte[8]);
        var payload = kind switch
        {
            "missing" => complete[..^1],
            "trailing" => complete.Concat(new byte[] { 0 }).ToArray(),
            _ => complete.Concat(complete).ToArray()
        };
        Assert.Throws<InvalidDataException>(() => PamVideoPosterDecoder.Read(payload, 2, 1));
    }

    /// <summary>Rejects malformed or incompatible PAM headers before accepting any pixels.</summary>
    /// <param name="header">The independent malformed header.</param>
    [Theory]
    [InlineData("P6\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 3\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 65535\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB\nENDHDR\n")]
    [InlineData("P7\nWIDTH -2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH  2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ÁLPHA\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nEXTRA 1\nENDHDR\n")]
    [InlineData("P7\nWIDTH 2\nHEIGHT 1\nDEPTH 4\nMAXVAL 255\nTUPLTYPE RGB_ALPHA\nENDHDR")]
    public void InvalidProfileIsRejected(string header)
    {
        Assert.Throws<InvalidDataException>(() => PamVideoPosterDecoder.Read(Frame(header, new byte[8]), 2, 1));
    }

    /// <summary>Enforces each caller dimension and the shared axis ceiling even when no claimed pixel allocation exists.</summary>
    [Fact]
    public void DimensionAdmissionPrecedesClaimedPixelStorage()
    {
        Assert.Throws<InvalidDataException>(() => PamVideoPosterDecoder.Read(Frame(Header, new byte[8]), 1, 1));
        var tooTall = Header.Replace("HEIGHT 1", "HEIGHT 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            PamVideoPosterDecoder.Read(Frame(tooTall, Array.Empty<byte>()), 2, 1));
        var excessive = Header.Replace("WIDTH 2", "WIDTH 2049", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            PamVideoPosterDecoder.Read(Frame(excessive, Array.Empty<byte>()), int.MaxValue, 1));
        var enormous = Header.Replace("WIDTH 2", "WIDTH 2147483647", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() =>
            PamVideoPosterDecoder.Read(Frame(enormous, Array.Empty<byte>()), int.MaxValue, 1));
    }

    /// <summary>Uses the complete 1024-byte ASCII budget but rejects even one further required header byte.</summary>
    [Fact]
    public void HeaderByteLimitIsInclusive()
    {
        var padding = new string('0', 1024 - Encoding.ASCII.GetByteCount(Header));
        var exact = Header.Replace("WIDTH 2", "WIDTH " + padding + "2", StringComparison.Ordinal);
        Assert.Equal(1024, Encoding.ASCII.GetByteCount(exact));
        Assert.Equal(2, PamVideoPosterDecoder.Read(Frame(exact, new byte[8]), 2, 1).Width);
        var overflow = exact.Replace("WIDTH ", "WIDTH 0", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => PamVideoPosterDecoder.Read(Frame(overflow, new byte[8]), 2, 1));
    }

    /// <summary>Preserves the caller token both before validation and after access to borrowed response memory.</summary>
    [Fact]
    public void CancellationPreventsPublishingPixels()
    {
        using var before = new CancellationTokenSource();
        before.Cancel();
        var early = Assert.ThrowsAny<OperationCanceledException>(() =>
            PamVideoPosterDecoder.Read(ReadOnlyMemory<byte>.Empty, 0, 0, before.Token));
        Assert.Equal(before.Token, early.CancellationToken);

        using var during = new CancellationTokenSource();
        var bytes = Frame(Header, new byte[8]);
        using var memory = new VideoPosterTestMemory(bytes.Length, bytes, during.Cancel);
        var afterAccess = Assert.ThrowsAny<OperationCanceledException>(() =>
            PamVideoPosterDecoder.Read(memory.Pixels, 2, 1, during.Token));
        Assert.Equal(during.Token, afterAccess.CancellationToken);
        Assert.Equal(1, memory.AccessCount);
    }

    /// <summary>Combines independently authored header text and exact caller-owned pixel bytes.</summary>
    /// <param name="header">Header text encoded as UTF-8 so non-ASCII defects retain their original bytes.</param>
    /// <param name="pixels">Raw synthetic payload, which may deliberately have an invalid size.</param>
    /// <returns>One newly allocated complete fixture response.</returns>
    private static byte[] Frame(string header, byte[] pixels)
    {
        var prefix = Encoding.UTF8.GetBytes(header);
        var bytes = new byte[prefix.Length + pixels.Length];
        prefix.CopyTo(bytes, 0);
        pixels.CopyTo(bytes, prefix.Length);
        return bytes;
    }
}
