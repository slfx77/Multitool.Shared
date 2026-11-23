using System.Buffers.Binary;
using System.Security.Cryptography;
using Slfx77.Multitool.Media.Images;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Images;

/// <summary>Independent DDS declarations, original HALF storage, exact extent and borrowed-source admission controls.</summary>
public sealed class DdsRgbaHalfSurfaceTests
{
    /// <summary>Either explicit storage identity returns slices of the exact caller buffer, without a decoded or copied image.</summary>
    /// <param name="legacy">Whether caller provenance explicitly establishes the D3D9 numeric FourCC dialect.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactOriginalViewPreservesWordsAndNoCopies(bool legacy)
    {
        var source = Fixture(legacy);
        var padded = new byte[source.Length + 6];
        padded.AsSpan().Fill(0xa5);
        source.CopyTo(padded, 3);
        var original = padded.ToArray();
        ReadOnlyMemory<byte> borrowed = padded.AsMemory(3, source.Length);
        var view = DdsRgbaHalfSurface.Read(borrowed, Storage(legacy), 64, TestContext.Current.CancellationToken);
        var offset = legacy ? 128 : 148;
        Assert.True(view.Original.Equals(borrowed));
        Assert.True(view.Header.Equals(borrowed[..offset]));
        Assert.True(view.Pixels.Equals(borrowed[offset..]));
        Assert.Equal((4, 2, 32, offset), (view.Width, view.Height, view.RowPitch, view.PayloadOffset));
        Assert.Equal(Storage(legacy), view.Storage);
        Assert.Equal(legacy ? null : 3u, view.Dx10ResourceDimension);
        Assert.Equal(legacy ? null : 1u, view.Dx10ArraySize);
        Assert.Equal(legacy ? null : 0u, view.Dx10MiscFlags);
        Assert.Equal(LiteralWords(), Words(view.Pixels.Span));
        Assert.Equal(legacy
                ? "4fe6d9dd8b302b52e5afc14a9418fd359c8bb617ec1e292b72c56b1d0a5285c2"
                : "796d659b6e70a2b472b72e520710a911cc62674be389cc386d17f388dc56cba9",
            Convert.ToHexStringLower(SHA256.HashData(source)));
        Assert.Equal(original, padded);
    }

    /// <summary>DX10 alpha codes retain their distinct declaration, without inspecting or replacing source alpha samples.</summary>
    /// <param name="code">A defined original DX10 alpha code.</param>
    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(2u)]
    [InlineData(3u)]
    [InlineData(4u)]
    public void Dx10AlphaCodesRemainDistinct(uint code)
    {
        var source = Fixture(alpha: code);
        var view = DdsRgbaHalfSurface.Read(source, Storage(false),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(code, view.Dx10AlphaModeCode);
        Assert.Equal(code, BinaryPrimitives.ReadUInt32LittleEndian(view.Header.Span[144..]));
        Assert.Equal((ushort)0x3400, Words(view.Pixels.Span)[7]);
        Assert.Equal(LiteralWords(), Words(view.Pixels.Span));
    }

    /// <summary>Absent legacy alpha metadata is not silently converted to DX10 Unknown or Straight.</summary>
    [Fact]
    public void LegacyAlphaIsAbsent()
    {
        var legacy = DdsRgbaHalfSurface.Read(Fixture(true), Storage(true),
            cancellationToken: TestContext.Current.CancellationToken);
        var unknown = DdsRgbaHalfSurface.Read(Fixture(alpha: 0), Storage(false),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Null(legacy.Dx10AlphaModeCode);
        Assert.Equal(0u, unknown.Dx10AlphaModeCode);
        Assert.Equal(128, legacy.Header.Length);
        Assert.Equal(148, unknown.Header.Length);
    }

    /// <summary>Historical omitted flags and an inactive pitch word are retained instead of fabricated or interpreted.</summary>
    /// <param name="flags">Width/height remain declared while optional historic flags and pitch are absent.</param>
    [Theory]
    [InlineData(0x6u)]
    [InlineData(0x1006u)]
    [InlineData(0x7u)]
    [InlineData(0x1007u)]
    public void OmittedHistoricalFlagsStayAbsent(uint flags)
    {
        var source = Fixture();
        Put(source, 8, flags);
        Put(source, 20, uint.MaxValue);
        Put(source, 108, 0);
        var view = DdsRgbaHalfSurface.Read(source, Storage(false),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(flags, view.HeaderFlags);
        Assert.Equal(0u, view.Caps);
        Assert.False(view.HasDeclaredPitch);
        Assert.Equal(uint.MaxValue, view.DeclaredPitchOrLinearSize);
        Assert.Equal(32, view.RowPitch);
        Assert.Equal(LiteralWords(), Words(view.Pixels.Span));
    }

    /// <summary>Unspecified versus authored single-level mip declarations remain distinct.</summary>
    /// <param name="count">The original source mip count.</param>
    /// <param name="flag">Whether the count-validity flag was actually present.</param>
    [Theory]
    [InlineData(0u, false)]
    [InlineData(1u, false)]
    [InlineData(1u, true)]
    public void MipDeclarationIsRetained(uint count, bool flag)
    {
        var source = Fixture();
        Put(source, 8, flag ? 0x2100fu : 0x100fu);
        Put(source, 28, count);
        var view = DdsRgbaHalfSurface.Read(source, Storage(false),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(count, view.DeclaredMipCount);
        Assert.Equal(flag, view.HasMipCountFlag);
        Assert.Equal(0u, view.DeclaredDepth);
        Assert.Equal(0u, view.Caps2);
        Assert.True(view.HasDeclaredPitch);
        Assert.Equal(32u, view.DeclaredPitchOrLinearSize);
    }

    /// <summary>Malformed, contradictory and truncated declarations cannot return a plausible source view.</summary>
    /// <param name="change">One independently located source corruption.</param>
    [Theory]
    [InlineData("header-short")]
    [InlineData("magic")]
    [InlineData("header-size")]
    [InlineData("pixel-size")]
    [InlineData("dx10-short")]
    [InlineData("width-zero")]
    [InlineData("height-zero")]
    [InlineData("width-overflow")]
    [InlineData("height-overflow")]
    [InlineData("dimension-product")]
    [InlineData("linear-size")]
    [InlineData("mip-zero")]
    [InlineData("too-many-mips")]
    [InlineData("short-pitch")]
    [InlineData("payload-short")]
    [InlineData("payload-tail")]
    [InlineData("face-without-cube")]
    [InlineData("array-zero")]
    [InlineData("dimension-zero")]
    [InlineData("dimension-buffer")]
    [InlineData("1d-height")]
    [InlineData("2d-depth")]
    [InlineData("3d-array")]
    [InlineData("3d-no-depth")]
    [InlineData("cube-partial-faces")]
    [InlineData("cube-volume")]
    public void MalformedDeclarationsAreInvalidData(string change)
    {
        var source = Fixture();
        switch (change)
        {
            case "header-short": source = source[..127]; break;
            case "magic": source[0] = 0; break;
            case "header-size": Put(source, 4, 123); break;
            case "pixel-size": Put(source, 76, 31); break;
            case "dx10-short": source = source[..147]; break;
            case "width-zero": Put(source, 16, 0); break;
            case "height-zero": Put(source, 12, 0); break;
            case "width-overflow": Put(source, 16, uint.MaxValue); break;
            case "height-overflow": Put(source, 12, uint.MaxValue); break;
            case "dimension-product":
                Put(source, 16, int.MaxValue);
                Put(source, 12, int.MaxValue);
                break;
            case "linear-size": Put(source, 8, 0x81007); break;
            case "mip-zero":
                Put(source, 8, 0x2100f);
                Put(source, 28, 0);
                break;
            case "too-many-mips": Put(source, 28, 4); break;
            case "short-pitch": Put(source, 20, 31); break;
            case "payload-short": source = source[..^1]; break;
            case "payload-tail": source = [.. source, 0]; break;
            case "face-without-cube": Put(source, 112, 0x400); break;
            case "array-zero": Put(source, 140, 0); break;
            case "dimension-zero": Put(source, 132, 0); break;
            case "dimension-buffer": Put(source, 132, 1); break;
            case "1d-height": Put(source, 132, 2); break;
            case "2d-depth":
                Put(source, 8, 0x80100f);
                Put(source, 24, 2);
                break;
            case "3d-array":
                Put(source, 132, 4);
                Put(source, 140, 2);
                break;
            case "3d-no-depth": Put(source, 132, 4); break;
            case "cube-partial-faces":
                Put(source, 136, 4);
                Put(source, 112, 0x600);
                break;
            case "cube-volume": Put(source, 112, 0x200600); break;
            default: Assert.Fail("Unknown malformed declaration control."); break;
        }

        var original = source.ToArray();
        Assert.Throws<InvalidDataException>(() =>
            DdsRgbaHalfSurface.Read(source, Storage(false), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(original, source);
    }

    /// <summary>Unknown interpretations stay unsupported rather than being invented or mislabeled as decoded HALF.</summary>
    /// <param name="change">One explicit unsupported declaration.</param>
    [Theory]
    [InlineData("unorm")]
    [InlineData("snorm")]
    [InlineData("numeric-dxgi113")]
    [InlineData("legacy-number10")]
    [InlineData("pixel-flags")]
    [InlineData("width-flag")]
    [InlineData("header-flags")]
    [InlineData("caps")]
    [InlineData("caps2")]
    [InlineData("misc")]
    [InlineData("alpha-five")]
    [InlineData("alpha-seven")]
    [InlineData("alpha-reserved")]
    [InlineData("ambiguous-mip-caps")]
    public void UnsupportedDeclarationsDoNotInventMeaning(string change)
    {
        var source = Fixture();
        switch (change)
        {
            case "unorm": Put(source, 128, 11); break;
            case "snorm": Put(source, 128, 31); break;
            case "numeric-dxgi113": Put(source, 128, 113); break;
            case "legacy-number10": Put(source, 84, 10); break;
            case "pixel-flags": Put(source, 80, 0x44); break;
            case "width-flag": Put(source, 8, 0x100b); break;
            case "header-flags": Put(source, 8, 0x101f); break;
            case "caps": Put(source, 108, 0x1001); break;
            case "caps2": Put(source, 112, 1); break;
            case "misc": Put(source, 136, 1); break;
            case "alpha-five": Put(source, 144, 5); break;
            case "alpha-seven": Put(source, 144, 7); break;
            case "alpha-reserved": Put(source, 144, 8); break;
            case "ambiguous-mip-caps":
                Put(source, 108, 0x401008);
                Put(source, 28, 0);
                break;
            default: Assert.Fail("Unknown unsupported declaration control."); break;
        }

        var original = source.ToArray();
        Assert.Throws<NotSupportedException>(() =>
            DdsRgbaHalfSurface.Read(source, Storage(false), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(original, source);
    }

    /// <summary>Complete synthetic alternate layouts are refused without discarding authored surfaces or padded bytes.</summary>
    /// <param name="layout">A valid layout outside the tight single-2D-surface contract.</param>
    [Theory]
    [InlineData("1d")]
    [InlineData("mips")]
    [InlineData("array")]
    [InlineData("cube")]
    [InlineData("volume")]
    [InlineData("padded")]
    [InlineData("legacy-partial-cube")]
    public void CompleteUnsupportedLayoutsRemainUnsupported(string layout)
    {
        var source = Fixture();
        var legacy = false;
        switch (layout)
        {
            case "1d":
                source = Fixture(height: 1);
                Put(source, 132, 2);
                break;
            case "mips":
                source = ResizePayload(source, 148, 80);
                Put(source, 28, 2);
                Put(source, 8, 0x2100f);
                Put(source, 108, 0x401008);
                break;
            case "array":
                source = ResizePayload(source, 148, 128);
                Put(source, 140, 2);
                Put(source, 108, 0x1008);
                break;
            case "cube":
                source = ResizePayload(Fixture(width: 2), 148, 192);
                Put(source, 136, 4);
                Put(source, 112, 0xfe00);
                Put(source, 108, 0x1008);
                break;
            case "volume":
                source = ResizePayload(source, 148, 128);
                Put(source, 132, 4);
                Put(source, 24, 2);
                Put(source, 8, 0x80100f);
                Put(source, 112, 0x200000);
                Put(source, 108, 0x1008);
                break;
            case "padded":
                var original = source;
                source = new byte[148 + 80];
                original.AsSpan(0, 148).CopyTo(source);
                original.AsSpan(148, 32).CopyTo(source.AsSpan(148));
                original.AsSpan(180, 32).CopyTo(source.AsSpan(188));
                Put(source, 20, 40);
                break;
            case "legacy-partial-cube":
                legacy = true;
                source = ResizePayload(Fixture(true, 2), 128, 64);
                Put(source, 112, 0xe00);
                Put(source, 108, 0x1008);
                break;
            default: Assert.Fail("Unknown complete layout control."); break;
        }

        var unchanged = source.ToArray();
        Assert.Throws<NotSupportedException>(() =>
            DdsRgbaHalfSurface.Read(source, Storage(legacy), cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(unchanged, source);
    }

    /// <summary>A declared padded layout with missing bytes is malformed before its unsupported compaction is considered.</summary>
    [Fact]
    public void TruncatedPaddedRowsAreMalformed()
    {
        var source = Fixture();
        Put(source, 20, 40);
        Assert.Throws<InvalidDataException>(() =>
            DdsRgbaHalfSurface.Read(source, Storage(false), cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Caller interpretation and source FourCC namespace cannot be substituted for each other.</summary>
    /// <param name="legacy">Actual source dialect; the caller requests the other one.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StorageInterpretationMustMatchSource(bool legacy)
    {
        Assert.Throws<NotSupportedException>(() => DdsRgbaHalfSurface.Read(Fixture(legacy), Storage(!legacy),
            cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Source admission retains every HALF storage word without a float round trip or finite-encoder policy.</summary>
    /// <param name="word">A discriminating signed-zero, subnormal or nonfinite storage pattern.</param>
    [Theory]
    [InlineData(0x8000)]
    [InlineData(0x8001)]
    [InlineData(0x7c00)]
    [InlineData(0xfe11)]
    [InlineData(0x7c01)]
    public void SourceHalfWordsAreNeverDecodedOrSanitized(int word)
    {
        var source = Fixture();
        BinaryPrimitives.WriteUInt16LittleEndian(source.AsSpan(source.Length - 2), (ushort)word);
        var view = DdsRgbaHalfSurface.Read(source, Storage(false),
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(word, BinaryPrimitives.ReadUInt16LittleEndian(view.Pixels.Span[^2..]));
        Assert.True(view.Pixels.Equals(source.AsMemory(148)));
    }

    /// <summary>Exact source-byte budget succeeds; one byte less fails without creating or changing a view.</summary>
    /// <param name="legacy">Both retained header lengths use the same source pixel budget.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceBudgetIsExact(bool legacy)
    {
        var source = Fixture(legacy);
        Assert.Equal(64,
            DdsRgbaHalfSurface.Read(source, Storage(legacy), 64, TestContext.Current.CancellationToken).Pixels.Length);
        Assert.Throws<InvalidDataException>(() =>
            DdsRgbaHalfSurface.Read(source, Storage(legacy), 63, TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid arguments, a known oversize and pre-cancellation cannot acquire or release the borrowed memory.</summary>
    [Fact]
    public void ScalarRejectionsAndPreCancellationDoNotReadSource()
    {
        using var owner = new RgbaMipChainTestMemory(Fixture());
        var memory = owner.Memory;
        var reads = owner.ReadCount;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsRgbaHalfSurface.Read(memory, 0, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsRgbaHalfSurface.Read(memory, Storage(false), 0, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DdsRgbaHalfSurface.Read(memory, Storage(false), -1, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            DdsRgbaHalfSurface.Read(memory, Storage(false), 63, TestContext.Current.CancellationToken));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            DdsRgbaHalfSurface.Read(memory, Storage(false), cancellationToken: cancel.Token));
        Assert.Equal(reads, owner.ReadCount);
        Assert.False(owner.IsDisposed);
    }

    /// <summary>A caller memory-access cancellation/failure propagates before publishing a view or disposing its owner.</summary>
    /// <param name="cancelAccess">Whether memory access cancels or throws.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceAccessFailureCannotPublish(bool cancelAccess)
    {
        var source = Fixture();
        var original = source.ToArray();
        using var owner = new RgbaMipChainTestMemory(source);
        var memory = owner.Memory;
        using var cancel = new CancellationTokenSource();
        var failure = new IOException("Independent borrowed DDS failure.");
        owner.WhenRead = () =>
        {
            if (cancelAccess)
            {
                cancel.Cancel();
            }
            else
            {
                throw failure;
            }
        };
        DdsRgbaHalfSurface? published = null;
        if (cancelAccess)
        {
            Assert.ThrowsAny<OperationCanceledException>(() =>
                published = DdsRgbaHalfSurface.Read(memory, Storage(false), cancellationToken: cancel.Token));
        }
        else
        {
            Assert.Same(failure,
                Assert.Throws<IOException>(() =>
                    published = DdsRgbaHalfSurface.Read(memory, Storage(false), cancellationToken: cancel.Token)));
        }

        Assert.Null(published);
        Assert.False(owner.IsDisposed);
        Assert.Equal(original, source);
    }

    /// <summary>Returns caller-established storage identity, independent of header parsing.</summary>
    private static DdsRgbaHalfStorage Storage(bool legacy)
    {
        return legacy
            ? DdsRgbaHalfStorage.LegacyD3D9A16B16G16R16F
            : DdsRgbaHalfStorage.DxgiR16G16B16A16Float;
    }

    /// <summary>Original source words from the independently authored retained 4x2 HALF fixture.</summary>
    private static ushort[] LiteralWords()
    {
        return
        [
            0xc000, 0x0000, 0x3800, 0x3c00, 0x3c01, 0x4400, 0x7bff, 0x3400,
            0x0001, 0x0400, 0x8000, 0x0000, 0xb800, 0x4c00, 0x4000, 0x3a00,
            0x3c00, 0x3800, 0x3400, 0x3000, 0x4200, 0xbc00, 0x4400, 0x3c00,
            0x0000, 0x8001, 0x0401, 0x3800, 0x3555, 0x3c00, 0xc400, 0x0000
        ];
    }

    /// <summary>Builds small literal DDS declarations from the public wire offsets, without calling a production helper.</summary>
    private static byte[] Fixture(bool legacy = false, int width = 4, int height = 2, uint alpha = 1)
    {
        var offset = legacy ? 128 : 148;
        var bytes = new byte[offset + width * height * 8];
        "DDS "u8.CopyTo(bytes);
        Put(bytes, 4, 124);
        Put(bytes, 8, 0x100f);
        Put(bytes, 12, (uint)height);
        Put(bytes, 16, (uint)width);
        Put(bytes, 20, (uint)width * 8);
        Put(bytes, 28, 1);
        Put(bytes, 76, 32);
        Put(bytes, 80, 4);
        Put(bytes, 108, 0x1000);
        if (legacy)
        {
            Put(bytes, 84, 113);
        }
        else
        {
            "DX10"u8.CopyTo(bytes.AsSpan(84));
            Put(bytes, 128, 10);
            Put(bytes, 132, 3);
            Put(bytes, 140, 1);
            Put(bytes, 144, alpha);
        }

        var words = LiteralWords();
        for (var index = 0; index < width * height * 4; index++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset + index * 2), words[index % words.Length]);
        }

        return bytes;
    }

    /// <summary>Constructs complete alternate-layout payload extents with stable literal HALF words.</summary>
    private static byte[] ResizePayload(byte[] original, int headerLength, int payloadLength)
    {
        var bytes = new byte[headerLength + payloadLength];
        original.AsSpan(0, headerLength).CopyTo(bytes);
        for (var index = 0; index < payloadLength; index++)
        {
            bytes[headerLength + index] = original[headerLength + index % (original.Length - headerLength)];
        }

        return bytes;
    }

    /// <summary>Independently reads admitted source bytes as original little-endian storage words, never floating values.</summary>
    private static ushort[] Words(ReadOnlySpan<byte> bytes)
    {
        var result = new ushort[bytes.Length / 2];
        for (var index = 0; index < result.Length; index++)
        {
            result[index] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(index * 2)..]);
        }

        return result;
    }

    /// <summary>Writes one explicitly supplied fixture header word at an independently declared wire offset.</summary>
    private static void Put(Span<byte> bytes, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[offset..], value);
    }
}
