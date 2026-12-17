using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Media.Images;
using Xunit;
using static Slfx77.Multitool.Media.Tests.Images.OpenExrHalfTestOracle;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Independent finite HALF storage, fixed-layout, cancellation, bounds and ownership controls.</summary>
public sealed class OpenExrHalfEncoderTests
{
    /// <summary>Independent original words and the retained golden file constrain output layout and values.</summary>
    /// <param name="width">Literal surface width.</param>
    /// <param name="height">Literal surface height.</param>
    /// <param name="length">Independently counted complete EXR size.</param>
    [Theory]
    [InlineData(1, 1, 355)]
    [InlineData(4, 2, 427)]
    [InlineData(3, 2, 411)]
    public void LiteralSurfacesPreserveLayoutAndHalfWords(int width, int height, int length)
    {
        var words = LiteralWords()[..(width * height * 4)];
        var pixels = Pixels(words);
        var original = pixels.ToArray();
        var encoded =
            OpenExrHalfEncoder.EncodeRgbaHalf(width, height, pixels, length, TestContext.Current.CancellationToken);
        Assert.Equal(length, encoded.Length);
        Require(encoded, width, height, words);
        Assert.Equal(original, pixels);
        if (width == 4)
        {
            Assert.Equal(Golden(), encoded);
            Assert.Equal("53832299fb90e24811cd4df701049e66b9ffe68cf7548e22813434881cdcb317",
                Convert.ToHexStringLower(SHA256.HashData(encoded)));
        }
    }

    /// <summary>Every finite binary16 word survives in all four lanes without a float round trip masking bit differences.</summary>
    [Fact]
    public void EveryFiniteHalfPatternSurvives()
    {
        var words = new ushort[63488 * 4];
        var at = 0;
        for (var word = 0; word <= ushort.MaxValue; word++)
        {
            if ((word & 0x7c00) == 0x7c00)
            {
                continue;
            }

            for (var channel = 0; channel < 4; channel++)
            {
                words[at++] = (ushort)word;
            }
        }

        Assert.Equal(words.Length, at);
        var pixels = Pixels(words);
        var original = pixels.ToArray();
        var encoded =
            OpenExrHalfEncoder.EncodeRgbaHalf(256, 248, pixels, 520000, TestContext.Current.CancellationToken);
        Require(encoded, 256, 248, words);
        Assert.Equal(original, pixels);
    }

    /// <summary>Invalid dimensions and widened arithmetic failure precede any borrowed pixel access.</summary>
    /// <param name="width">Invalid width or a positive partner dimension.</param>
    /// <param name="height">Invalid height or a positive partner dimension.</param>
    /// <param name="overflow">Whether checked arithmetic, rather than positivity, must reject the input.</param>
    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(-1, 1, false)]
    [InlineData(1, -1, false)]
    [InlineData(int.MaxValue, int.MaxValue, true)]
    public void InvalidDimensionsDoNotReadPixels(int width, int height, bool overflow)
    {
        using var owner = new RgbaMipChainTestMemory(new byte[8]);
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        if (overflow)
        {
            Assert.Throws<OverflowException>(() => OpenExrHalfEncoder.GetEncodedLength(width, height));
            Assert.Throws<OverflowException>(() => OpenExrHalfEncoder.EncodeRgbaHalf(width, height, memory,
                cancellationToken: TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenExrHalfEncoder.GetEncodedLength(width, height));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                OpenExrHalfEncoder.EncodeRgbaHalf(width, height, memory,
                    cancellationToken: TestContext.Current.CancellationToken));
        }

        Assert.Equal(reads, owner.ReadCount);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>Empty, odd, short and trailing samples cannot be silently trimmed or padded.</summary>
    /// <param name="length">A byte count other than one exact RGBA HALF pixel.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(9)]
    public void InputExtentMustBeExact(int length)
    {
        using var owner = new RgbaMipChainTestMemory(new byte[length]);
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        Assert.Throws<ArgumentException>(() =>
            OpenExrHalfEncoder.EncodeRgbaHalf(1, 1, memory, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(reads, owner.ReadCount);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>Invalid and one-byte-short output allowances fail before source reads.</summary>
    /// <param name="budget">Nonpositive allowance or one byte below the independently counted 355 bytes.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(354)]
    public void OutputBudgetRefusesBeforeReading(long budget)
    {
        using var owner = new RgbaMipChainTestMemory(new byte[8]);
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        if (budget <= 0)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                OpenExrHalfEncoder.EncodeRgbaHalf(1, 1, memory, budget, TestContext.Current.CancellationToken));
        }
        else
        {
            Assert.Throws<InvalidDataException>(() =>
                OpenExrHalfEncoder.EncodeRgbaHalf(1, 1, memory, budget, TestContext.Current.CancellationToken));
        }

        Assert.Equal(reads, owner.ReadCount);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>Either infinity and quiet/signaling NaN payloads in the final lane must be refused, never sanitized.</summary>
    /// <param name="word">Original exponent-31 HALF storage pattern.</param>
    [Theory]
    [InlineData(0x7c00)]
    [InlineData(0xfc00)]
    [InlineData(0x7c01)]
    [InlineData(0xfc01)]
    [InlineData(0x7e00)]
    [InlineData(0xfe00)]
    [InlineData(0x7fff)]
    [InlineData(0xffff)]
    public void NonfiniteWordsRemainUnsupported(int word)
    {
        var words = LiteralWords();
        words[^1] = (ushort)word;
        var pixels = Pixels(words);
        var original = pixels.ToArray();
        byte[]? published = null;
        Assert.Throws<NotSupportedException>(() =>
            published = OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, pixels,
                cancellationToken: TestContext.Current.CancellationToken));
        Assert.Null(published);
        Assert.Equal(original, pixels);
        Assert.Equal(word, BinaryPrimitives.ReadUInt16LittleEndian(pixels.AsSpan(pixels.Length - 2)));
    }

    /// <summary>Pre-cancellation cannot acquire source memory or dispose its owner.</summary>
    [Fact]
    public void PreCancellationDoesNotReadOrReleaseSource()
    {
        using var owner = new RgbaMipChainTestMemory(new byte[8]);
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            OpenExrHalfEncoder.EncodeRgbaHalf(1, 1, memory, cancellationToken: cancel.Token));
        Assert.Equal(reads, owner.ReadCount);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>A borrowed-memory failure after finite preflight cannot publish output or steal source ownership.</summary>
    /// <param name="cancelAccess">Whether source access cancels or throws its own exception.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAndSourceFailureCannotPublish(bool cancelAccess)
    {
        var pixels = Pixels(LiteralWords());
        var original = pixels.ToArray();
        using var owner = new RgbaMipChainTestMemory(pixels);
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        using var cancel = new CancellationTokenSource();
        var failure = new IOException("Independent borrowed-memory failure.");
        owner.WhenRead = () =>
        {
            if (owner.ReadCount <= reads + 2)
            {
                return;
            }

            if (cancelAccess)
            {
                cancel.Cancel();
            }
            else
            {
                throw failure;
            }
        };
        byte[]? published = null;
        if (cancelAccess)
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                published = OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, memory, cancellationToken: cancel.Token));
        }
        else
        {
            Assert.Same(failure,
                Assert.Throws<IOException>(() =>
                    published = OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, memory, cancellationToken: cancel.Token)));
        }

        Assert.Null(published);
        Assert.Equal(reads + 3, owner.ReadCount);
        Assert.False(owner.IsDisposed);
        Assert.Equal(original, pixels);
    }

    /// <summary>Only the requested borrowed slice is encoded; hidden RGB and source/output ownership remain independent.</summary>
    [Fact]
    public void BorrowedSlicesAndOutputOwnershipStayIndependent()
    {
        var words = LiteralWords();
        var pixels = Pixels(words);
        var source = new byte[pixels.Length + 6];
        source.AsSpan().Fill(0x5a);
        pixels.CopyTo(source, 3);
        var original = source.ToArray();
        using var owner = new RgbaMipChainTestMemory(source);
        var encoded = OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, owner.Memory.Slice(3, pixels.Length), 427,
            TestContext.Current.CancellationToken);
        Require(encoded, 4, 2, words);
        Assert.False(owner.IsDisposed);
        Assert.Equal(original, source);
        encoded[^1] ^= 0xff;
        Assert.Equal(original, source);
        Assert.Equal((ushort)0x3555, words[^4]);
        Assert.Equal((ushort)0, words[^1]);
    }

    /// <summary>
    ///     The independent reader passes the retained pristine fixture and detects each same-count or structural
    ///     corruption.
    /// </summary>
    /// <param name="mutation">One independently located fault in the retained 4x2 EXR.</param>
    [Theory]
    [InlineData("rg-swap")]
    [InlineData("byte-swap")]
    [InlineData("signed-zero")]
    [InlineData("rows")]
    [InlineData("row-size")]
    [InlineData("offset")]
    [InlineData("trailing")]
    [InlineData("channel-type")]
    public void IndependentReaderRejectsSameCountCorruptions(string mutation)
    {
        var pristine = Golden();
        var words = LiteralWords();
        Require(pristine, 4, 2, words);
        var changed = pristine.ToArray();
        switch (mutation)
        {
            case "rg-swap":
                for (var index = 0; index < 8; index++)
                {
                    (changed[371 + index], changed[379 + index]) = (changed[379 + index], changed[371 + index]);
                }

                break;
            case "byte-swap": (changed[379], changed[380]) = (changed[380], changed[379]); break;
            case "signed-zero":
                Assert.Equal((byte)0x80, changed[368]);
                changed[368] = 0;
                break;
            case "rows":
                for (var index = 0; index < 32; index++)
                {
                    (changed[355 + index], changed[395 + index]) = (changed[395 + index], changed[355 + index]);
                }

                break;
            case "row-size": BinaryPrimitives.WriteInt32LittleEndian(changed.AsSpan(351), 24); break;
            case "offset": BinaryPrimitives.WriteUInt64LittleEndian(changed.AsSpan(339), 347); break;
            case "trailing": changed = [.. changed, 0]; break;
            case "channel-type": changed[30] = 2; break;
            default: Assert.Fail("Unknown mutation."); break;
        }

        Assert.Throws<InvalidDataException>(() => Require(changed, 4, 2, words));
        Assert.Equal(Golden(), pristine);
    }

    /// <summary>Repeated output and the no-pixel length prepass agree without retaining mutable per-call state.</summary>
    [Fact]
    public void RepeatedEncodingAndLengthPrepassAgree()
    {
        var pixels = Pixels(LiteralWords());
        var first = OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, pixels,
            cancellationToken: TestContext.Current.CancellationToken);
        var second =
            OpenExrHalfEncoder.EncodeRgbaHalf(4, 2, pixels, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(427, OpenExrHalfEncoder.GetEncodedLength(4, 2));
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
        first[0] = 0;
        Assert.Equal(Golden(), second);
        Assert.Equal(Pixels(LiteralWords()), pixels);
    }
}
