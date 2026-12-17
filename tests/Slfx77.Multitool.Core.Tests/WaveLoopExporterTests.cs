using System.Buffers.Binary;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source-PCM loop ordering, RIFF boundaries and borrowed bounded-stream ownership.</summary>
public sealed class WaveLoopExporterTests
{
    /// <summary>Preserves every 24-bit stereo sample byte, omits the tail and honors an embedded input origin.</summary>
    [Fact]
    public async Task Stereo24BitLoopsMatchIndependentHeaderAndFrameOrder()
    {
        var format = new PcmWaveFormat(2, 48000, 288000, 6, 24);
        var plan = new PcmWaveLoopPlan(format, 3, 24, 1, 3, 2);
        var payload = Convert.FromHexString("AABBCC" + "0000017FFFFF" + "FFFFFF000080" +
                                            "214365EFCDAB" + "999999666666" + "EE");
        var original = payload.ToArray();
        var expected = Convert.FromHexString(
            "524946464E00000057415645666D7420100000000100020080BB00000065040006001800646174612A000000" +
            "0000017FFFFF" + "FFFFFF000080" + "214365EFCDAB" +
            "FFFFFF000080" + "214365EFCDAB" + "FFFFFF000080" + "214365EFCDAB");

        Assert.Equal(format, plan.Format);
        Assert.Equal(3, plan.SourceDataOffset);
        Assert.Equal(24, plan.SourceDataLength);
        Assert.Equal(6, plan.LoopStartByteOffset);
        Assert.Equal(18, plan.LoopEndByteOffset);
        Assert.Equal(2, plan.Repeats);
        Assert.Equal(42, plan.AudioByteLength);
        Assert.Equal(86, plan.FileByteLength);
        Assert.Equal(expected, WaveExporter.RenderLoop(plan, payload));

        byte[] embedded = [0x13, 0x37, .. payload];
        using var source = new PcmSeekTestStream(embedded) { MaximumReadBytes = 1, Position = 2 };
        using var output = new WaveLoopOutputTestStream();
        await WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken);

        Assert.Equal(expected, output.ToArray());
        Assert.Equal(2, source.Position);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
        Assert.Equal(original, payload);
        Assert.Equal(original, embedded.AsSpan(2).ToArray());
    }

    /// <summary>Allows a one-frame loop and pads an odd unsigned PCM payload without counting padding as audio.</summary>
    [Fact]
    public async Task OneFrame8BitLoopWritesOneZeroPadByte()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 0, 4, 1, 2, 1);
        byte[] payload = [0x00, 0x80, 0xFF, 0x77];
        var expected = Convert.FromHexString(
            "524946462800000057415645666D74201000000001000100401F0000401F000001000800646174610300000000808000");
        Assert.Equal(3, plan.AudioByteLength);
        Assert.Equal(48, plan.FileByteLength);
        Assert.Equal(expected, WaveExporter.RenderLoop(plan, payload));

        using var source = new MemoryStream(payload, false);
        using var output = new WaveLoopOutputTestStream();
        await WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken);
        Assert.Equal(expected, output.ToArray());
        Assert.Equal(0, source.Position);
    }

    /// <summary>Retains literal format fields and padded source frames instead of inferring or rewriting their layout.</summary>
    [Fact]
    public void ZeroRepeatsPreservesLiteralFormatAndCompleteFrames()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(3, 123, 999, 2, 8), 1, 7, 1, 2, 0);
        byte[] payload = [0xEE, 0x10, 0xA1, 0x20, 0xA2, 0x30, 0xA3, 0xFF];
        var expected = Convert.FromHexString(
            "524946462800000057415645666D742010000000010003007B000000E703000002000800646174610400000010A120A2");
        Assert.Equal(expected, WaveExporter.RenderLoop(plan, payload));
    }

    /// <summary>Reads only the selected prefix and loop from a virtual multi-gigabyte input using bounded requests.</summary>
    [Fact]
    public async Task LargeUnusedTailDoesNotIncreaseReadsOrOutput()
    {
        const int prefixLength = 70003;
        const int loopStart = 70000;
        const long dataLength = 3L * 1024 * 1024 * 1024;
        var payload = new byte[prefixLength + 12];
        for (var index = 0; index < prefixLength; index++)
        {
            payload[12 + index] = (byte)(index % 251);
        }

        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 7, dataLength,
            loopStart, prefixLength, 2);
        using var source = new WaveLoopSourceTestStream(payload)
        {
            DeclaredLength = dataLength + 12,
            MaximumReadBytes = 997,
            Position = 5
        };
        using var output = new WaveLoopOutputTestStream();
        await WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken);

        var bytes = output.ToArray();
        Assert.Equal(prefixLength + 6, plan.AudioByteLength);
        Assert.Equal(plan.AudioByteLength, source.BytesRead);
        Assert.InRange(source.MaximumRequestedBytes, 1, 64 * 1024);
        Assert.Equal(plan.FileByteLength, bytes.Length);
        Assert.Equal(70009u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(40)));
        Assert.Equal(payload.AsSpan(12, prefixLength).ToArray(), bytes.AsSpan(44, prefixLength).ToArray());
        byte[] repeated = [222, 223, 224, 222, 223, 224];
        Assert.Equal(repeated, bytes.AsSpan(44 + prefixLength, 6).ToArray());
        Assert.Equal(0, bytes[^1]);
        Assert.Equal(5, source.Position);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>Rejects a captured tail beyond actual input before touching output, even when the loop itself fits.</summary>
    [Fact]
    public async Task TruncatedDeclaredExtentFailsBeforeOutput()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 1, 5, 0, 1, 0);
        byte[] payload = [1, 2, 3, 4, 5];
        Assert.Throws<EndOfStreamException>(() => WaveExporter.RenderLoop(plan, payload));
        using var source = new WaveLoopSourceTestStream(payload) { Position = 1 };
        using var output = new WaveLoopOutputTestStream();

        await Assert.ThrowsAsync<EndOfStreamException>(() =>
            WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken));

        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(0, output.WriteCalls);
        Assert.Equal(1, source.Position);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>Restores the source after mid-copy EOF or I/O failure while retaining caller-owned partial output.</summary>
    /// <param name="readFailure">Whether the second read throws instead of reporting premature EOF.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SourceFailureRestoresPosition(bool readFailure)
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 1, 4, 0, 4, 0);
        using var source = new WaveLoopSourceTestStream([0xEE, 0xDD, 0x10, 0x20])
        {
            DeclaredLength = 6,
            MaximumReadBytes = 2,
            FailOnRead = readFailure ? 2 : null,
            Position = 1
        };
        using var output = new WaveLoopOutputTestStream();
        var operation = WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken);
        if (readFailure)
        {
            await Assert.ThrowsAsync<IOException>(() => operation);
        }
        else
        {
            await Assert.ThrowsAsync<EndOfStreamException>(() => operation);
        }

        Assert.Equal(1, source.Position);
        Assert.Equal(2, source.BytesRead);
        Assert.Equal(46, output.ToArray().Length);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>Restores the source when a sequential destination fails after sample bytes have been read.</summary>
    [Fact]
    public async Task DestinationFailureRestoresPosition()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 0, 2, 0, 2, 0);
        using var source = new WaveLoopSourceTestStream([0xEE, 0x10, 0x20]) { Position = 1 };
        using var output = new WaveLoopOutputTestStream { FailOnWrite = 2 };
        await Assert.ThrowsAsync<IOException>(() =>
            WaveExporter.WriteLoopAsync(plan, source, output, TestContext.Current.CancellationToken));

        Assert.Equal(2, source.BytesRead);
        Assert.Equal(1, source.Position);
        Assert.Equal(44, output.ToArray().Length);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>Cancels a pending read after partial progress and restores the cursor without owning either stream.</summary>
    [Fact]
    public async Task CancellationDuringReadRestoresPosition()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 1, 3, 0, 3, 1);
        using var source = new PcmSeekTestStream([0xEE, 0xDD, 0x10, 0x20, 0x30])
        {
            Position = 1,
            MaximumReadBytes = 1,
            BlockOnRead = 2
        };
        using var output = new WaveLoopOutputTestStream();
        var operation = WaveExporter.WriteLoopAsync(plan, source, output, cancellation.Token);
        var reached = await Task.WhenAny(source.ReadBlocked.Task, operation)
            .WaitAsync(TestContext.Current.CancellationToken);
        if (ReferenceEquals(reached, operation))
        {
            await operation;
        }

        Assert.Same(source.ReadBlocked.Task, reached);
        Assert.Equal(3, source.Position);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => operation);

        Assert.Equal(1, source.Position);
        Assert.Equal(45, output.ToArray().Length);
        Assert.True(source.CanRead);
        Assert.True(output.CanWrite);
    }

    /// <summary>Observes a canceled token before output or source reads and retains the incoming position.</summary>
    [Fact]
    public async Task CancellationBeforeAdmissionTouchesNeitherStream()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 0, 1, 0, 1, 0);
        using var source = new WaveLoopSourceTestStream([0xEE, 0x10]) { Position = 1 };
        using var output = new WaveLoopOutputTestStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            WaveExporter.WriteLoopAsync(plan, source, output, new CancellationToken(true)));
        Assert.Equal(0, source.ReadCalls);
        Assert.Equal(0, output.WriteCalls);
        Assert.Equal(1, source.Position);
    }

    /// <summary>Rejects aliased or incapable streams before writing a header or changing the source cursor.</summary>
    [Fact]
    public async Task RejectsAliasAndInsufficientCapabilities()
    {
        var plan = new PcmWaveLoopPlan(new PcmWaveFormat(1, 8000, 8000, 1, 8), 0, 1, 0, 1, 0);
        byte[] bytes = [0x12, 0x34];
        using var alias = new MemoryStream(bytes) { Position = 1 };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            WaveExporter.WriteLoopAsync(plan, alias, alias, TestContext.Current.CancellationToken));
        Assert.Equal(1, alias.Position);
        byte[] unchanged = [0x12, 0x34];
        Assert.Equal(unchanged, bytes);

        using var sequentialInput = new PcmTestStream(bytes);
        using var unreadableInput = new WaveLoopSourceTestStream(bytes) { SupportsRead = false };
        using var output = new WaveLoopOutputTestStream();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            WaveExporter.WriteLoopAsync(plan, sequentialInput, output, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            WaveExporter.WriteLoopAsync(plan, unreadableInput, output, TestContext.Current.CancellationToken));
        using var readOnlyOutput = new MemoryStream(bytes, false);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            WaveExporter.WriteLoopAsync(plan, alias, readOnlyOutput, TestContext.Current.CancellationToken));
        Assert.Equal(0, sequentialInput.ReadCalls);
        Assert.Equal(0, unreadableInput.ReadCalls);
        Assert.Equal(0, output.WriteCalls);
        Assert.Equal(1, alias.Position);
    }

    /// <summary>Rejects invalid ranges before an exporter can allocate sample-sized storage.</summary>
    /// <param name="alignment">Declared bytes per frame.</param>
    /// <param name="offset">Source data offset.</param>
    /// <param name="length">Source data length.</param>
    /// <param name="start">First loop frame.</param>
    /// <param name="end">Exclusive final loop frame.</param>
    /// <param name="repeats">Additional loop passes.</param>
    [Theory]
    [InlineData(0, 0, 2, 0, 1, 0)]
    [InlineData(1, -1, 2, 0, 1, 0)]
    [InlineData(1, 0, -1, 0, 1, 0)]
    [InlineData(1, 0, 2, -1, 1, 0)]
    [InlineData(1, 0, 2, 1, 1, 0)]
    [InlineData(2, 0, 3, 0, 2, 0)]
    [InlineData(1, 0, 2, 0, 1, -1)]
    public void InvalidPlanBoundsFail(ushort alignment, long offset, long length, long start, long end, int repeats)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PcmWaveLoopPlan(
            new PcmWaveFormat(1, 8000, 8000, alignment, 8), offset, length, start, end, repeats));
    }

    /// <summary>Includes pad bytes in RIFF admission and rejects checked source/output overflow without allocating data.</summary>
    [Fact]
    public void RiffLimitIncludesPaddingAndCheckedArithmetic()
    {
        var format = new PcmWaveFormat(1, 8000, 8000, 1, 8);
        const long maximumEvenAudio = uint.MaxValue - 37L;
        var even = new PcmWaveLoopPlan(format, 0, maximumEvenAudio, 0, maximumEvenAudio, 0);
        var odd = new PcmWaveLoopPlan(format, 0, maximumEvenAudio - 1, 0, maximumEvenAudio - 1, 0);
        Assert.Equal(uint.MaxValue - 1L, even.FileByteLength - 8);
        Assert.Equal(even.FileByteLength, odd.FileByteLength);
        Assert.Throws<InvalidDataException>(() =>
            new PcmWaveLoopPlan(format, 0, maximumEvenAudio + 1, 0, maximumEvenAudio + 1, 0));
        Assert.Throws<OverflowException>(() => new PcmWaveLoopPlan(format, long.MaxValue, 1, 0, 1, 0));
        Assert.Throws<OverflowException>(() => new PcmWaveLoopPlan(format, 0, long.MaxValue, 0, long.MaxValue, 1));
    }
}
