// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Pins exact mono arithmetic, asymmetric stereo word order, malformed admission and bounded output.</summary>
public sealed class XboxImaAdpcmTests
{
    /// <summary>Step index zero remains zero for nibble one, whose retained multiply-form delta is two.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void LiteralRampsPreserveMonoAndDistinctStereoLanes(int channels)
    {
        var bytes = XboxImaAdpcmFixtures.Block(channels);
        var original = bytes.ToArray();
        var output = new short[64 * channels];

        Assert.Equal(output.Length, XboxImaAdpcm.DecodeBlocks(bytes, channels, output,
            cancellationToken: TestContext.Current.CancellationToken));

        for (var frame = 0; frame < 64; frame++)
        {
            Assert.Equal((short)(1000 + frame * 2), output[frame * channels]);
            if (channels == 2)
            {
                Assert.Equal((short)(-1000 - frame * 2), output[frame * 2 + 1]);
            }
        }

        Assert.Equal(original, bytes);
    }

    /// <summary>Each lane drops only its final high nibble; hostile incomplete tails and excess output are untouched.</summary>
    [Fact]
    public void PaddingAndPartialTailNeverBecomeSamples()
    {
        var block = XboxImaAdpcmFixtures.Block();
        var expected = new short[128];
        XboxImaAdpcm.DecodeBlocks(block, 2, expected, cancellationToken: TestContext.Current.CancellationToken);
        block[67] = 0xF1;
        block[71] = 0x79;
        var bytes = new byte[block.Length + 7];
        block.CopyTo(bytes, 0);
        bytes.AsSpan(block.Length).Fill(255);
        var actual = Enumerable.Repeat((short)123, 129).ToArray();

        Assert.Equal(128, XboxImaAdpcm.DecodeBlocks(bytes, 2, actual,
            cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(expected, actual[..128]);
        Assert.Equal((short)123, actual[128]);
    }

    /// <summary>Header validation reads channel one at byte four, independently of the encoded payload.</summary>
    [Theory]
    [InlineData(89, 0, "invalid initial step index 89 (expected 0..88)")]
    [InlineData(0, 1, "nonzero reserved byte 0x01")]
    public void HeaderDiagnosticsRetainAbsoluteBlockAndChannel(int index, int reserved, string message)
    {
        var bytes = XboxImaAdpcmFixtures.Block();
        bytes[6] = (byte)index;
        bytes[7] = (byte)reserved;
        var output = Enumerable.Repeat((short)123, 128).ToArray();

        var failure = Assert.Throws<InvalidDataException>(() => XboxImaAdpcm.DecodeBlocks(bytes, 2, output, 37,
            TestContext.Current.CancellationToken));

        Assert.Equal($"Xbox ADPCM block 37, channel 1 has {message}", failure.Message);
        Assert.All(output, sample => Assert.Equal((short)123, sample));
    }

    /// <summary>All complete headers validate before a too-small destination can receive samples.</summary>
    [Fact]
    public void ShortDestinationFailsWithoutWriting()
    {
        var bytes = XboxImaAdpcmFixtures.Block();
        var output = new short[] { 123 };
        Assert.Throws<ArgumentException>(() => XboxImaAdpcm.DecodeBlocks(bytes, 2, output,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal((short)123, output[0]);
    }

    /// <summary>Cancellation retains its exact token and does not invent a decoded block.</summary>
    [Fact]
    public void CanceledDecodePreservesTokenAndOutput()
    {
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        canceled.Cancel();
        var bytes = XboxImaAdpcmFixtures.Block();
        var output = Enumerable.Repeat((short)123, 128).ToArray();
        var failure = Assert.Throws<OperationCanceledException>(() =>
            XboxImaAdpcm.DecodeBlocks(bytes, 2, output, cancellationToken: canceled.Token));
        Assert.Equal(canceled.Token, failure.CancellationToken);
        Assert.All(output, sample => Assert.Equal((short)123, sample));
    }
}
