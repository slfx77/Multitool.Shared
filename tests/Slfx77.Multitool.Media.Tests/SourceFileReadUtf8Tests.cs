// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Media.IO;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks strict streaming text against original encoded provenance, input limits and borrowed ownership.</summary>
public sealed class SourceFileReadUtf8Tests
{
    /// <summary>Split multibyte characters and the original BOM survive decoding while the digest covers every original byte.</summary>
    /// <param name="fragment">The maximum number of bytes delivered by the sequential source.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(997)]
    [InlineData(65536)]
    public void FragmentedUtf8PreservesTextBomAndOriginalDigest(int fragment)
    {
        var text = "\uFEFF" + new string('a', 65531) + "é\U00010000\r\n";
        var payload = Encoding.UTF8.GetBytes(text);
        using var input = new SourceReadForwardTestStream(payload, fragment);

        var result = SourceFileRead.ReadToEndUtf8(input, payload.Length, TestContext.Current.CancellationToken);

        Assert.Equal(text, result.Text);
        Assert.Equal(payload.Length, result.ByteCount);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(payload)), result.Sha256);
        Assert.NotEqual(Convert.ToHexStringLower(SHA256.HashData(payload.AsSpan(3))), result.Sha256);
        Assert.Equal(payload.Length, input.BytesRead);
        Assert.InRange(input.MaximumRequest, 1, 64 * 1024);
        Assert.False(input.IsDisposed);
    }

    /// <summary>
    ///     Strict UTF-8 rejects malformed sequences and other encoding markers instead of replacing or auto-detecting
    ///     them.
    /// </summary>
    /// <param name="hex">Invalid UTF-8, including UTF-16/32 BOMs and an incomplete final character.</param>
    [Theory]
    [InlineData("FFFE4100")]
    [InlineData("FEFF0041")]
    [InlineData("FFFE000041000000")]
    [InlineData("0000FEFF00000041")]
    [InlineData("41C0AF")]
    [InlineData("41EDA080")]
    [InlineData("41F09F")]
    public void InvalidEncodingFailsWithoutClosingInput(string hex)
    {
        var payload = Convert.FromHexString(hex);
        using var input = new SourceReadForwardTestStream(payload, 1);

        Assert.Throws<DecoderFallbackException>(() =>
            SourceFileRead.ReadToEndUtf8(input, payload.Length, TestContext.Current.CancellationToken));

        Assert.False(input.IsDisposed);
    }

    /// <summary>The exact encoded limit succeeds; an unknown oversized input consumes only one byte beyond it.</summary>
    /// <param name="length">The actual encoded length.</param>
    /// <param name="budget">The permitted encoded extent, independent of decoded character count.</param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 5)]
    [InlineData(4, 4)]
    [InlineData(65536, 65536)]
    [InlineData(3, 0)]
    [InlineData(8, 4)]
    [InlineData(65538, 65536)]
    public void ForwardOnlyBudgetBoundsConsumption(int length, int budget)
    {
        var payload = new byte[length];
        Array.Fill(payload, (byte)'x');
        using var input = new SourceReadForwardTestStream(payload);
        if (length <= budget)
        {
            var result = SourceFileRead.ReadToEndUtf8(input, budget, TestContext.Current.CancellationToken);
            Assert.Equal(new string('x', length), result.Text);
            Assert.Equal(length, result.ByteCount);
            Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(payload)), result.Sha256);
        }
        else
        {
            Assert.Throws<NotSupportedException>(() =>
                SourceFileRead.ReadToEndUtf8(input, budget, TestContext.Current.CancellationToken));
        }

        Assert.Equal(Math.Min(length, budget + 1), input.BytesRead);
        Assert.InRange(input.MaximumRequest, 1, 64 * 1024);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A nonzero borrowed cursor excludes its prefix from decoding, extent admission and provenance.</summary>
    [Fact]
    public void SeekableReadUsesRemainingExtentAndLeavesSourceOpen()
    {
        byte[] payload = [9, 8, 0xef, 0xbb, 0xbf, 0x41, 0xc3, 0xa9];
        using var input = new SourceReadBoundedTestStream(payload, 1);
        input.Position = 2;

        var result = SourceFileRead.ReadToEndUtf8(input, payload.Length - 2, TestContext.Current.CancellationToken);

        Assert.Equal("\uFEFFAé", result.Text);
        Assert.Equal(payload.Length - 2, result.ByteCount);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(payload.AsSpan(2))), result.Sha256);
        Assert.Equal(payload.Length, input.Position);
        Assert.Equal(1, input.EofProbeCount);
        Assert.False(input.IsDisposed);
        input.Position = 0;
        Assert.Equal(9, input.ReadByte());
    }

    /// <summary>A seekable oversized extent is refused before any payload or EOF read, even for a large declared file.</summary>
    /// <param name="declaredLength">The claimed extent, without allocating such a payload.</param>
    /// <param name="budget">The maximum permitted encoded length.</param>
    [Theory]
    [InlineData(1L, 0)]
    [InlineData(4L, 3)]
    [InlineData((long)int.MaxValue + 1, 4)]
    public void OversizedSeekableExtentDoesNotRead(long declaredLength, int budget)
    {
        using var input = new SourceReadBoundedTestStream([0x41], declaredLength: declaredLength);

        Assert.Throws<NotSupportedException>(() =>
            SourceFileRead.ReadToEndUtf8(input, budget, TestContext.Current.CancellationToken));

        Assert.Empty(input.ReadRequests);
        Assert.Equal(0, input.EofProbeCount);
        Assert.False(input.IsDisposed);
    }

    /// <summary>
    ///     Captured extents reject early EOF, unreported extra bytes and changed length before publishing text
    ///     provenance.
    /// </summary>
    /// <param name="declaredLength">The length reported before reading.</param>
    /// <param name="laterLength">The length reported after the first read, if changed.</param>
    [Theory]
    [InlineData(5L, null)]
    [InlineData(3L, null)]
    [InlineData(4L, 5L)]
    [InlineData(4L, 3L)]
    [InlineData(0L, null)]
    public void SeekableExtentChangesRejectTheResult(long declaredLength, long? laterLength)
    {
        using var input = new SourceReadBoundedTestStream([0x41, 0x42, 0x43, 0x44], 1,
            declaredLength, laterLength);

        Assert.ThrowsAny<IOException>(() =>
            SourceFileRead.ReadToEndUtf8(input, 5, TestContext.Current.CancellationToken));

        Assert.False(input.IsDisposed);
    }

    /// <summary>Cancellation before admission, during a fragment or at EOF cannot publish text or dispose the caller's stream.</summary>
    /// <param name="cancelOnRead">Zero cancels before admission; otherwise the selected underlying read cancels.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void CancellationPreventsPublicationAndPreservesOwnership(int cancelOnRead)
    {
        using var cancellation = new CancellationTokenSource();
        if (cancelOnRead == 0)
        {
            cancellation.Cancel();
        }

        var reads = 0;
        using var input = new SourceReadForwardTestStream([0x41, 0xc3, 0xa9, 0x42], 2, () =>
        {
            if (++reads == cancelOnRead)
            {
                cancellation.Cancel();
            }
        });

        var failure =
            Assert.Throws<OperationCanceledException>(() => SourceFileRead.ReadToEndUtf8(input, 4, cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(cancelOnRead, reads);
        Assert.False(input.IsDisposed);
    }

    /// <summary>A partial read failure preserves its original exception and borrowed input owner.</summary>
    [Fact]
    public void ReadFailurePreservesOriginalException()
    {
        var failure = new IOException("strict text fixture failed");
        var reads = 0;
        using var input = new SourceReadForwardTestStream([0x41, 0x42], 1, () =>
        {
            if (++reads == 2)
            {
                throw failure;
            }
        });

        Assert.Same(failure, Assert.Throws<IOException>(() =>
            SourceFileRead.ReadToEndUtf8(input, 2, TestContext.Current.CancellationToken)));

        Assert.False(input.IsDisposed);
    }

    /// <summary>Invalid budgets do not consume input or acquire its ownership.</summary>
    [Fact]
    public void InvalidBudgetsFailBeforeReading()
    {
        using var input = new SourceReadForwardTestStream([0x41]);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadToEndUtf8(input, -1, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SourceFileRead.ReadToEndUtf8(input, int.MaxValue, TestContext.Current.CancellationToken));

        Assert.Equal(0, input.BytesRead);
        Assert.False(input.IsDisposed);
    }

    /// <summary>Multibyte text stays below the allocation needed for even one full encoded copy plus its returned string.</summary>
    /// <param name="seekable">Whether the original extent is available before decoding.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextAllocationDoesNotRetainACompleteEncodedCopy(bool seekable)
    {
        var token = TestContext.Current.CancellationToken;
        using (var warmup = new SourceReadForwardTestStream([0x41]))
        {
            SourceFileRead.ReadToEndUtf8(warmup, 1, token);
        }

        using (var warmup = new MemoryStream([0x41]))
        {
            SourceFileRead.ReadToEndUtf8(warmup, 1, token);
        }

        var expected = new string('\u754c', 2 * 1024 * 1024);
        var payload = Encoding.UTF8.GetBytes(expected);
        using Stream input = seekable ? new MemoryStream(payload, false) : new SourceReadForwardTestStream(payload);
        var before = GC.GetAllocatedBytesForCurrentThread();

        var result = SourceFileRead.ReadToEndUtf8(input, payload.Length, token);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(expected, result.Text);
        Assert.Equal(payload.Length, result.ByteCount);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(payload)), result.Sha256);
        // Six MiB of UTF-8 encodes four MiB of UTF-16. Nine MiB admits decoded accumulation,
        // the returned string and fixed buffers, but excludes an encoded copy plus that string (ten MiB).
        Assert.InRange(allocated, 0, 9L * 1024 * 1024);
    }
}
