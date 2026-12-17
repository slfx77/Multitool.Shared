// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Reads PNG/APNG framing in process and delegates only reconstructed static PNG pixels to the existing decoder.</summary>
/// <remarks>
///     Authored from W3C PNG Third Edition, sections 4.9, 5 and 11.3.6:
///     https://www.w3.org/TR/png-3/ . No raster, filter or compression decoder is implemented here.
///     Composition uses straight-alpha samples. Only an incompatible gray ICC-to-RGBA conversion changes their
///     working color space before quantization/composition, retaining the original profile as non-active provenance.
/// </remarks>
internal static class PngAnimationDecoder
{
    private const int CopyBlockSize = 65536;
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>Returns independently owned canvases and metadata, consuming exactly through IEND on success.</summary>
    /// <param name="source">Stable readable, seekable bytes borrowed at the PNG signature; trailing bytes are not read.</param>
    /// <param name="quantizeToRgba8">Quantizes each decoded patch before composition, matching generic RGBA8 decoding.</param>
    /// <param name="token">Cancels container reads, frame reconstruction, native decoding and canvas operations.</param>
    /// <returns>The default image and every animation frame with exact authored delay fractions.</returns>
    internal static PngImageSequence Read(Stream source, bool quantizeToRgba8, CancellationToken token)
    {
        return ReadCore(source, quantizeToRgba8, null, false, false, token);
    }

    /// <summary>Decodes a complete image or selected prefix as unchanged working RGBA8 samples, without profile transforms.</summary>
    /// <param name="source">The original borrowed PNG at its signature.</param>
    /// <param name="maximumFrames">The selected prefix length, or null for deliberate complete validation.</param>
    /// <param name="skipMetadata">Skips optional metadata payloads while retaining palette and transparency.</param>
    /// <param name="token">Cancels source reads, reconstruction and composition.</param>
    /// <param name="requireCompleteMetadata">Requires strict compressed metadata when a caller may republish it.</param>
    /// <returns>Independent sample canvases; an excluded default image retains index zero.</returns>
    /// <remarks>
    ///     Sample decoding retains a legacy iCCP whose unfinished zlib stream still produces its complete
    ///     self-declared ICC bytes. It never applies that profile. Callers that republish encoded metadata
    ///     require complete metadata; tolerated source metadata is not qualified for normalization/conversion.
    ///     Forbidden tRNS on inline-alpha types4/6 is ignored only in this raw-sample compatibility mode;
    ///     inline alpha remains authoritative and strict republishing routes still reject it.
    /// </remarks>
    internal static PngImageSequence ReadFrames(Stream source, int? maximumFrames, bool skipMetadata,
        CancellationToken token, bool requireCompleteMetadata = false)
    {
        return ReadCore(source, true, maximumFrames, true, skipMetadata, token,
            requireCompleteMetadata: requireCompleteMetadata);
    }

    /// <summary>Decodes one authored DDS texture without a compositing canvas or retained previous frame.</summary>
    /// <param name="source">The original borrowed PNG, with its complete default image at the current position.</param>
    /// <param name="width">The admitted root width.</param>
    /// <param name="height">The admitted root height.</param>
    /// <param name="pixelBytes">Four for RGBA8 or eight for exact little-endian RGBA16, including promoted eight-bit samples.</param>
    /// <param name="maximumWorkingBytes">The existing DDS allowance, including the destination level and native pixel buffers.</param>
    /// <param name="token">Cancels framing, native decoding and publication.</param>
    /// <returns>Owned root samples; two decoded physical images are refused as an animated mip.</returns>
    internal static ReadOnlyMemory<byte> ReadTexture(Stream source, int width, int height, int pixelBytes,
        long maximumWorkingBytes, CancellationToken token)
    {
        if (pixelBytes is not (4 or 8))
        {
            throw new ArgumentOutOfRangeException(nameof(pixelBytes));
        }

        var result = ReadCore(source, pixelBytes == 4, 2, true, true, token, pixelBytes,
            maximumWorkingBytes, width, height);
        return result.Frames[0].Pixels;
    }

    /// <summary>Validates every physical PNG frame and measures only the original default image with bounded row storage.</summary>
    /// <param name="source">Borrowed seekable PNG input; bytes after IEND are never staged.</param>
    /// <param name="token">Cancels framing, native decoding and row scans.</param>
    /// <returns>Root-only facts after complete image-data validation.</returns>
    internal static ImageAlphaFacts ReadAlpha(Stream source, CancellationToken token)
    {
        ImageAlphaFacts facts = default;
        _ = ReadCore(source, true, null, true, true, token, alphaConsumer: value => facts = value);
        return facts;
    }

    /// <summary>Shares framing and composition while separating complete normalization from bounded sample selection.</summary>
    /// <param name="source">The stable borrowed PNG cursor.</param>
    /// <param name="quantizeToRgba8">Whether patches are quantized before composition.</param>
    /// <param name="maximumFrames">An optional retained prefix count.</param>
    /// <param name="samplesOnly">Preserves numeric samples without applying a gray profile.</param>
    /// <param name="skipMetadata">Omits optional metadata parsing in the sample-only route.</param>
    /// <param name="token">Cancels all source and managed work.</param>
    /// <param name="texturePixelBytes">Optional DDS sample width; zero preserves ordinary frame composition.</param>
    /// <param name="textureWorkingBytes">The admitted DDS workspace, used only by texture preparation.</param>
    /// <param name="textureWidth">The already admitted DDS level width.</param>
    /// <param name="textureHeight">The already admitted DDS level height.</param>
    /// <param name="alphaConsumer">Optional root-row projection; no managed compositing canvas is then admitted or retained.</param>
    /// <param name="requireCompleteMetadata">Keeps compressed metadata strict for sample-only republishing callers.</param>
    /// <returns>Decoded independent canvases and any requested metadata.</returns>
    private static PngImageSequence ReadCore(Stream source, bool quantizeToRgba8, int? maximumFrames,
        bool samplesOnly, bool skipMetadata, CancellationToken token, int texturePixelBytes = 0,
        long textureWorkingBytes = 0, int textureWidth = 0, int textureHeight = 0,
        Action<ImageAlphaFacts>? alphaConsumer = null, bool requireCompleteMetadata = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        if (!source.CanRead || !source.CanSeek)
        {
            throw new NotSupportedException("PNG animation decoding requires readable, seekable input.");
        }

        var alphaOnly = alphaConsumer is not null;
        var compactChunks = texturePixelBytes != 0 || alphaOnly;
        var origin = source.Position;
        Span<byte> signature = stackalloc byte[8];
        ReadExactly(source, signature, token);
        if (!signature.SequenceEqual(Signature))
        {
            throw Invalid("Invalid PNG signature.");
        }

        var header = ReadChunk(source, PngColorProfile.MaximumProfileBytes, false, token, compactChunks);
        if (header.Type != "IHDR" || header.Data.Length != 13)
        {
            throw Invalid("PNG must begin with IHDR.");
        }

        ValidateHeader(header.Data);
        var width = checked((int)BinaryPrimitives.ReadUInt32BigEndian(header.Data));
        var height = checked((int)BinaryPrimitives.ReadUInt32BigEndian(header.Data.AsSpan(4)));
        if (texturePixelBytes != 0 && (width != textureWidth || height != textureHeight))
        {
            throw Invalid("Decoded PNG dimensions differ from the admitted image header.");
        }

        var bits = texturePixelBytes == 8 || (!quantizeToRgba8 && header.Data[8] == 16) ? 16 : 8;
        if (!alphaOnly)
        {
            _ = CanvasByteCount(width, height, bits / 2);
        }

        var frames = new List<EncodedFrame>();
        var root = new EncodedFrame(width, height);
        frames.Add(root);
        var current = root;
        var metadata = new List<(string Type, byte[] Data)>();
        var metadataAfterData = new HashSet<int>();
        var retainedMetadataBytes = 0;
        long expandedMetadataBytes = 0;
        var seenData = false;
        var endedIdat = false;
        var hasAnimation = false;
        var animateRoot = false;
        var hasPalette = false;
        var hasTransparency = false;
        var paletteEntries = 0;
        uint expectedFrames = 0;
        uint controls = 0;
        uint repeatCount = 0;
        ulong nextSequence = 0;
        Span<byte> nextHeader = stackalloc byte[8];
        while (true)
        {
            var prefixComplete = false;
            if (maximumFrames == frames.Count && current.CompressedBytes > 0)
            {
                // Only inspect the next type. An unselected frame's control/payload is never consumed or validated.
                var next = source.Position;
                ReadExactly(source, nextHeader, token);
                source.Position = next;
                var type = nextHeader[4..];
                // Ancillary chunks may separate a frame's fdAT chunks; they do not complete that frame.
                prefixComplete = ReferenceEquals(current, root)
                    ? !type.SequenceEqual("IDAT"u8)
                    : type.SequenceEqual("fcTL"u8) || type.SequenceEqual("IEND"u8);
            }

            // Only alpha analysis retains the original decoder's tolerance for an absent terminal chunk.
            // The same IEND branch still requires complete default/current payloads and every declared control.
            var missingEnd = alphaOnly && source.Position == source.Length;
            var chunk = prefixComplete || missingEnd
                ? new Chunk("IEND", [], source.Position, 0, 0)
                : ReadChunk(source, PngColorProfile.MaximumProfileBytes - retainedMetadataBytes, skipMetadata, token,
                    compactChunks);
            if (seenData && chunk.Type != "IDAT")
            {
                endedIdat = true;
            }

            switch (chunk.Type)
            {
                case "IHDR":
                    throw Invalid("PNG has more than one IHDR.");
                case "acTL":
                    if (hasAnimation || seenData || chunk.Data.Length != 8)
                    {
                        throw Invalid("Invalid or misplaced PNG animation control.");
                    }

                    expectedFrames = ReadPngUInt(chunk.Data);
                    repeatCount = BinaryPrimitives.ReadUInt32BigEndian(chunk.Data.AsSpan(4));
                    if (expectedFrames == 0)
                    {
                        throw Invalid("PNG animation has no frames.");
                    }

                    if (texturePixelBytes == 0 && !alphaOnly)
                    {
                        NativePngTransform.AdmitCanvases(width, height,
                            maximumFrames is { } limit
                                ? (int)Math.Min(expectedFrames, (uint)limit)
                                : checked((int)expectedFrames), bits);
                    }

                    hasAnimation = true;
                    break;
                case "fcTL":
                    if (!hasAnimation || chunk.Data.Length != 26)
                    {
                        throw Invalid("PNG frame control has no valid animation declaration.");
                    }

                    ValidateSequence(BinaryPrimitives.ReadUInt32BigEndian(chunk.Data), ref nextSequence);
                    if (controls > 0 && current.CompressedBytes == 0)
                    {
                        throw Invalid("PNG frame control replaces a frame without image data.");
                    }

                    controls = checked(controls + 1);
                    if (controls > expectedFrames)
                    {
                        throw Invalid("PNG has more frames than declared.");
                    }

                    var frame = ReadControl(chunk.Data, width, height);
                    if (controls == 1)
                    {
                        // A default image excluded from animation consumes an additional retained canvas.
                        var count = expectedFrames + (seenData ? 1 : 0);
                        if (texturePixelBytes == 0 && !alphaOnly)
                        {
                            NativePngTransform.AdmitCanvases(width, height,
                                checked((int)(maximumFrames is { } requested ? Math.Min(count, requested) : count)),
                                bits);
                        }
                    }

                    if (!seenData)
                    {
                        if (animateRoot || frame.X != 0 || frame.Y != 0 || frame.Width != width ||
                            frame.Height != height)
                        {
                            throw Invalid("The PNG default frame must cover the complete canvas.");
                        }

                        animateRoot = true;
                        root = frame;
                        frames[0] = root;
                    }
                    else
                    {
                        if (current.CompressedBytes == 0)
                        {
                            throw Invalid("PNG frame has no image data.");
                        }

                        frames.Add(frame);
                    }

                    current = frame;
                    break;
                case "IDAT":
                    if (endedIdat || !ReferenceEquals(current, root))
                    {
                        throw Invalid("PNG IDAT chunks are not consecutive.");
                    }

                    if (header.Data[9] == 3 && !hasPalette)
                    {
                        throw Invalid("Indexed PNG has no palette.");
                    }

                    seenData = true;
                    root.AddData(chunk.PayloadOffset, chunk.Length, !compactChunks);
                    break;
                case "fdAT":
                    if (!hasAnimation || !seenData || ReferenceEquals(current, root) || chunk.Length < 4)
                    {
                        throw Invalid("PNG frame data has no preceding frame control.");
                    }

                    ValidateSequence(chunk.Sequence, ref nextSequence);
                    current.AddData(checked(chunk.PayloadOffset + 4), chunk.Length - 4,
                        !compactChunks, true);
                    break;
                case "IEND":
                    if (chunk.Length != 0 || !seenData || root.CompressedBytes == 0 || current.CompressedBytes == 0)
                    {
                        throw Invalid("PNG has no complete image-data layout.");
                    }

                    if (!prefixComplete && hasAnimation && controls != expectedFrames)
                    {
                        throw Invalid("PNG animation frame count differs from acTL.");
                    }

                    if (texturePixelBytes == 0 && !alphaOnly)
                    {
                        NativePngTransform.AdmitCanvases(width, height, frames.Count, bits);
                    }

                    var end = source.Position;
                    var result = new PngImageSequence
                    {
                        Width = width,
                        Height = height,
                        BitsPerSample = bits,
                        SourceBitDepth = header.Data[8],
                        SourceColorType = header.Data[9],
                        HasAnimation = hasAnimation,
                        AnimateRootFrame = animateRoot,
                        RepeatCount = repeatCount
                    };
                    result.Metadata.AddRange(metadata);
                    result.MetadataAfterImageData.UnionWith(metadataAfterData);
                    var profile = !samplesOnly && quantizeToRgba8 && result.SourceColorType is 0 or 4 &&
                                  result.Metadata.Any(chunk => chunk.Type == "iCCP")
                        ? PngColorProfile.ReadPngProfile(result, token)
                        : null;
                    if (alphaConsumer is not null)
                    {
                        alphaConsumer(DecodeAlphaFrames(source, origin, end, missingEnd, header.Data, frames, result,
                            token));
                    }
                    else if (texturePixelBytes == 0)
                    {
                        DecodeFrames(source, header.Data, frames, result, profile, token);
                    }
                    else
                    {
                        DecodeTextureFrames(source, header.Data, frames, result, textureWorkingBytes, token);
                    }

                    if (profile is not null)
                    {
                        PngColorProfile.ReplaceWithSrgb(result, profile, token);
                    }

                    token.ThrowIfCancellationRequested();
                    source.Position = end;
                    token.ThrowIfCancellationRequested();
                    return result;
                default:
                    if (skipMetadata && chunk.Type is not ("PLTE" or "tRNS") && (chunk.Type[0] & 32) != 0)
                    {
                        break;
                    }

                    if (chunk.Type == "PLTE")
                    {
                        if (hasPalette || hasTransparency || seenData || (!alphaOnly && header.Data[9] is 0 or 4) ||
                            chunk.Length is 0 or > 768 || chunk.Length % 3 != 0)
                        {
                            throw Invalid("Invalid PNG palette.");
                        }

                        paletteEntries = chunk.Length / 3;
                        if (header.Data[9] == 3 && paletteEntries > 1 << header.Data[8])
                        {
                            throw Invalid("PNG palette exceeds its index depth.");
                        }

                        hasPalette = true;
                    }
                    else if (chunk.Type == "tRNS")
                    {
                        if (hasTransparency || seenData)
                        {
                            throw Invalid("Invalid PNG transparency metadata.");
                        }

                        if (samplesOnly && !requireCompleteMetadata && header.Data[9] is 4 or 6)
                        {
                            // Legacy sample decoders ignore forbidden tRNS when alpha is already inline.
                            // Keep framing/CRC, duplicate/order and aggregate work limits, but never forward
                            // this redundant payload into native decoding or republished metadata.
                            hasTransparency = true;
                            retainedMetadataBytes = checked(retainedMetadataBytes + chunk.Data.Length + 12);
                            break;
                        }

                        if (!ValidTransparency(header.Data[9], chunk.Length, paletteEntries))
                        {
                            throw Invalid("Invalid PNG transparency metadata.");
                        }

                        hasTransparency = true;
                    }
                    else if ((chunk.Type[0] & 32) == 0)
                    {
                        throw Invalid("Unknown critical PNG chunk: " + chunk.Type);
                    }

                    ValidateMetadata(chunk.Type, chunk.Data, header.Data, metadata, hasPalette, seenData);
                    ValidateCompressedMetadata(chunk.Type, chunk.Data, ref expandedMetadataBytes,
                        samplesOnly && !requireCompleteMetadata, token);
                    retainedMetadataBytes = checked(retainedMetadataBytes + chunk.Data.Length + 12);
                    if (seenData)
                    {
                        metadataAfterData.Add(metadata.Count);
                    }

                    metadata.Add((chunk.Type, chunk.Data));
                    break;
            }
        }
    }

    /// <summary>Rejects malformed known ancillary layouts instead of emitting an invalid normalized PNG.</summary>
    private static void ValidateMetadata(string type, byte[] data, byte[] header,
        List<(string Type, byte[] Data)> previous, bool palette, bool imageData)
    {
        if (type is "cHRM" or "gAMA" or "iCCP" or "sRGB" or "sBIT" or "cICP" or "mDCV" or "cLLI")
        {
            if (palette || imageData || previous.Any(chunk => chunk.Type == type))
            {
                throw Invalid("PNG color metadata is duplicated or misplaced.");
            }
        }

        if (type is "pHYs" or "bKGD" or "hIST")
        {
            if (imageData || previous.Any(chunk => chunk.Type == type))
            {
                throw Invalid("PNG sample metadata is duplicated or misplaced.");
            }
        }

        var valid = type switch
        {
            "cHRM" => data.Length == 32,
            "gAMA" => data.Length == 4 && BinaryPrimitives.ReadUInt32BigEndian(data) != 0,
            "sRGB" => data.Length == 1 && data[0] <= 3,
            "cICP" => data.Length == 4,
            "mDCV" => data.Length == 24,
            "cLLI" => data.Length == 8,
            "pHYs" => data.Length == 9 && data[8] <= 1,
            "bKGD" => data.Length == header[9] switch { 3 => 1, 0 or 4 => 2, _ => 6 } && (header[9] != 3 || palette),
            "hIST" => palette && data.Length == previous.First(chunk => chunk.Type == "PLTE").Data.Length / 3 * 2,
            "sBIT" => data.Length == header[9] switch { 0 => 1, 2 or 3 => 3, 4 => 2, _ => 4 } &&
                      data.All(bits => bits > 0 && bits <= (header[9] == 3 ? 8 : header[8])),
            _ => true
        };
        if (!valid)
        {
            throw Invalid("Invalid PNG metadata payload: " + type);
        }

        if (type == "bKGD")
        {
            if (header[9] == 3)
            {
                if (data[0] >= previous.First(chunk => chunk.Type == "PLTE").Data.Length / 3)
                {
                    throw Invalid("PNG background palette index is outside PLTE.");
                }
            }
            else
            {
                var maximum = (1u << header[8]) - 1;
                for (var offset = 0; offset < data.Length; offset += 2)
                {
                    if (BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(offset)) > maximum)
                    {
                        throw Invalid("PNG background sample exceeds its source precision.");
                    }
                }
            }
        }
    }

    /// <summary>Checks the original raster layout before native decoding or canvas allocation.</summary>
    private static void ValidateHeader(byte[] header)
    {
        if (ReadPngUInt(header) == 0 || ReadPngUInt(header.AsSpan(4)) == 0)
        {
            throw Invalid("PNG dimensions must be positive.");
        }

        var validDepth = header[9] switch
        {
            0 => header[8] is 1 or 2 or 4 or 8 or 16,
            2 or 4 or 6 => header[8] is 8 or 16,
            3 => header[8] is 1 or 2 or 4 or 8,
            _ => false
        };
        if (!validDepth || header[10] != 0 || header[11] != 0 || header[12] > 1)
        {
            throw Invalid("Unsupported PNG raster layout.");
        }
    }

    /// <summary>Checks the transparency shape required by the original color type.</summary>
    private static bool ValidTransparency(byte colorType, int length, int paletteEntries)
    {
        return colorType switch
        {
            0 => length == 2,
            2 => length == 6,
            3 => paletteEntries > 0 && length > 0 && length <= paletteEntries,
            _ => false
        };
    }

    /// <summary>Reads the restricted four-byte integer used by PNG dimensions and animation controls.</summary>
    private static uint ReadPngUInt(ReadOnlySpan<byte> bytes)
    {
        var value = BinaryPrimitives.ReadUInt32BigEndian(bytes);
        if (value > int.MaxValue)
        {
            throw Invalid("PNG integer exceeds its specified range.");
        }

        return value;
    }

    /// <summary>Checks the shared fcTL/fdAT sequence without permitting wraparound.</summary>
    private static void ValidateSequence(uint value, ref ulong expected)
    {
        if (value > int.MaxValue || value != expected)
        {
            throw Invalid("PNG animation sequence is discontinuous.");
        }

        expected++;
    }

    /// <summary>Retains unrounded timing and validates a frame rectangle and operation codes.</summary>
    private static EncodedFrame ReadControl(byte[] data, int canvasWidth, int canvasHeight)
    {
        var width = (int)ReadPngUInt(data.AsSpan(4));
        var height = (int)ReadPngUInt(data.AsSpan(8));
        var x = (int)ReadPngUInt(data.AsSpan(12));
        var y = (int)ReadPngUInt(data.AsSpan(16));
        if (width == 0 || height == 0 || (long)x + width > canvasWidth || (long)y + height > canvasHeight ||
            data[24] > 2 || data[25] > 1)
        {
            throw Invalid("Invalid PNG animation frame rectangle or operation.");
        }

        return new EncodedFrame(width, height)
        {
            X = x,
            Y = y,
            DelayNumerator = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(20)),
            DelayDenominator = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(22)),
            DisposalMethod = data[24],
            BlendMethod = data[25]
        };
    }

    /// <summary>Reads and validates a complete chunk while retaining compressed image data only as source ranges.</summary>
    private static Chunk ReadChunk(Stream source, int remainingMetadataBytes, bool skipMetadata,
        CancellationToken token, bool criticalCrcOnly = false)
    {
        Span<byte> header = stackalloc byte[8];
        ReadExactly(source, header, token);
        var length = checked((int)ReadPngUInt(header));
        foreach (var character in header[4..])
        {
            if (character is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z'))
            {
                throw Invalid("Invalid PNG chunk type.");
            }
        }

        var type = Encoding.ASCII.GetString(header[4..]);
        if ((type == "IHDR" && length != 13) || (type == "acTL" && length != 8) ||
            (type == "fcTL" && length != 26) || (type == "IEND" && length != 0) ||
            (type == "PLTE" && length > 768) || (type == "tRNS" && length > 256))
        {
            throw Invalid("PNG control chunk has an invalid length.");
        }

        var offset = source.Position;
        if (offset < 0 || length > source.Length - offset - 4)
        {
            throw Invalid("Truncated PNG chunk.");
        }

        var retained = type is not ("IDAT" or "fdAT");
        var metadata = type is not ("IHDR" or "acTL" or "fcTL" or "IEND" or "IDAT" or "fdAT");
        if (skipMetadata && metadata && type is not ("PLTE" or "tRNS") && (type[0] & 32) != 0)
        {
            token.ThrowIfCancellationRequested();
            source.Seek((long)length + 4, SeekOrigin.Current);
            token.ThrowIfCancellationRequested();
            return new Chunk(type, [], offset, length, 0);
        }

        if (metadata && (long)length + 12 > remainingMetadataBytes)
        {
            throw new NotSupportedException("PNG metadata exceeds the aggregate sixteen-MiB allowance.");
        }

        if (retained && length > Array.MaxLength)
        {
            throw new NotSupportedException("PNG metadata exceeds the managed array limit.");
        }

        var data = retained ? new byte[length] : [];
        Span<byte> buffer = stackalloc byte[4096];
        var crc = UpdateCrc(uint.MaxValue, header[4..]);
        uint sequence = 0;
        for (var done = 0; done < length;)
        {
            var count = Math.Min(buffer.Length, length - done);
            var target = retained ? data.AsSpan(done, count) : buffer[..count];
            ReadExactly(source, target, token);
            if (type == "fdAT" && done == 0 && count >= 4)
            {
                sequence = BinaryPrimitives.ReadUInt32BigEndian(target);
            }

            crc = UpdateCrc(crc, target);
            done += count;
        }

        ReadExactly(source, header[..4], token);
        if ((!criticalCrcOnly || type is "IHDR" or "PLTE" or "IDAT") &&
            BinaryPrimitives.ReadUInt32BigEndian(header) != ~crc)
        {
            throw Invalid("PNG chunk CRC does not match its payload.");
        }

        return new Chunk(type, data, offset, length, sequence);
    }

    /// <summary>Checks compressed metadata without retaining its potentially much larger decompressed payload.</summary>
    private static void ValidateCompressedMetadata(string type, byte[] data, ref long expandedBytes,
        bool samplesOnly, CancellationToken token)
    {
        if (type is not ("iCCP" or "zTXt" or "iTXt"))
        {
            return;
        }

        var keywordEnd = data.AsSpan().IndexOf((byte)0);
        if (keywordEnd is < 1 or > 79 || keywordEnd + 2 > data.Length)
        {
            throw Invalid("PNG metadata has an invalid keyword or compression header.");
        }

        var offset = keywordEnd + 2;
        var compressed = true;
        if (type == "iTXt")
        {
            if (offset >= data.Length || data[keywordEnd + 1] > 1 || data[offset] != 0)
            {
                throw Invalid("PNG international text has an invalid compression header.");
            }

            compressed = data[keywordEnd + 1] != 0;
            offset++;
            for (var field = 0; field < 2; field++)
            {
                var end = data.AsSpan(offset).IndexOf((byte)0);
                if (end < 0)
                {
                    throw Invalid("PNG international text has an unterminated language or keyword.");
                }

                offset = checked(offset + end + 1);
            }
        }
        else if (data[keywordEnd + 1] != 0)
        {
            throw Invalid("PNG metadata uses an unsupported compression method.");
        }

        if (!compressed)
        {
            return;
        }

        if (data.Length - offset < 6 || (data[offset] & 15) != 8 || data[offset] >> 4 > 7 ||
            ((data[offset] << 8) | data[offset + 1]) % 31 != 0 || (data[offset + 1] & 32) != 0)
        {
            throw Invalid("PNG compressed metadata has no valid zlib header and trailer.");
        }

        try
        {
            using var input = new MemoryStream(data, offset, data.Length - offset, false);
            using var inflate = new ZLibStream(input, CompressionMode.Decompress);
            Span<byte> buffer = stackalloc byte[4096];
            // Only samples-only ICC compatibility may accept absent compression termination. Keep the
            // complete declared profile requirement without retaining the expanded profile itself.
            Span<byte> profileHeader = stackalloc byte[40];
            var profileHeaderBytes = 0;
            long profileBytes = 0;
            uint checksumLow = 1;
            uint checksumHigh = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var read = inflate.Read(buffer);
                token.ThrowIfCancellationRequested();
                if (read == 0)
                {
                    break;
                }

                var headerBytes = Math.Min(read, profileHeader.Length - profileHeaderBytes);
                buffer[..headerBytes].CopyTo(profileHeader[profileHeaderBytes..]);
                profileHeaderBytes += headerBytes;
                profileBytes = checked(profileBytes + read);
                expandedBytes = checked(expandedBytes + read);
                if (expandedBytes > PngColorProfile.MaximumProfileBytes)
                {
                    throw new NotSupportedException(
                        "Expanded PNG metadata exceeds the aggregate sixteen-MiB allowance.");
                }

                foreach (var value in buffer[..read])
                {
                    checksumLow = (checksumLow + value) % 65521;
                    checksumHigh = (checksumHigh + checksumLow) % 65521;
                }
            }

            if (((checksumHigh << 16) | checksumLow) !=
                BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(data.Length - 4)))
            {
                // ZLibStream already rejects a present bad checksum or invalid deflate. Its EOF tolerance
                // matches the historical decoder for incomplete compression around a complete ICC profile.
                // Text chunks and normalization remain strict; incomplete/invalid ICC bytes do not qualify.
                if (samplesOnly && type == "iCCP" && profileBytes >= 128 && profileHeaderBytes == 40 &&
                    BinaryPrimitives.ReadUInt32BigEndian(profileHeader) == profileBytes &&
                    profileHeader[36..40].SequenceEqual("acsp"u8))
                {
                    return;
                }

                throw Invalid("PNG compressed metadata has an invalid Adler checksum.");
            }
        }
        catch (InvalidDataException error)
        {
            // This input is owned metadata, so an original caller I/O error cannot be mistaken for format damage.
            throw new InvalidDataException("Invalid compressed PNG metadata.", error);
        }
    }

    /// <summary>Retains native complete-metadata validation while validating animation patches without compositing canvases.</summary>
    private static ImageAlphaFacts DecodeAlphaFrames(Stream source, long origin, long end, bool missingEnd,
        byte[] header, List<EncodedFrame> frames, PngImageSequence result, CancellationToken token)
    {
        // Native PNG selects the default image. The original container retains optional metadata for validation;
        // the framing reader already checked the critical CRCs which the historical decoder enforced.
        using var original = new ImageFramePrefixStream(source, origin, end - origin, missingEnd, token);
        var facts = NativeImageFrames.AnalyzeAlpha(original, "PNG", token, true);
        foreach (var frame in frames.Skip(1))
        {
            token.ThrowIfCancellationRequested();
            using var encoded = OpenPatch(source, header, frame, result, token, true);
            _ = NativeImageFrames.AnalyzeAlpha(encoded, "PNG", token);
        }

        token.ThrowIfCancellationRequested();
        return facts;
    }

    /// <summary>Validates at most two raw patches sequentially; only a single default image can become a DDS mip.</summary>
    private static void DecodeTextureFrames(Stream source, byte[] header, List<EncodedFrame> frames,
        PngImageSequence result, long maximumWorkingBytes, CancellationToken token)
    {
        // The DDS destination is already alive. Unlike playback, texture admission needs neither a canvas nor
        // a retained predecessor. Multiple frames are decoded sequentially only to retain malformed-frame refusal.
        var available = checked(maximumWorkingBytes -
                                (long)result.Width * result.Height * (result.BitsPerSample / 2));
        if (frames.Count != 1)
        {
            foreach (var frame in frames)
            {
                token.ThrowIfCancellationRequested();
                _ = DecodePatch(source, header, frame, result, null, token, available, true);
            }

            token.ThrowIfCancellationRequested();
            throw new NotSupportedException("Animated PNGs cannot represent one authored DDS mip level.");
        }

        result.Frames.Add(new PngImageFrame
        {
            Pixels = DecodePatch(source, header, frames[0], result, null, token, available, true)
        });
    }

    /// <summary>Constructs complete canvases while retaining only one reconstructed encoded frame at a time.</summary>
    private static void DecodeFrames(Stream source, byte[] header, List<EncodedFrame> frames,
        PngImageSequence result, byte[]? profile, CancellationToken token)
    {
        var pixelBytes = result.BitsPerSample / 2;
        var canvas = new byte[CanvasByteCount(result.Width, result.Height, pixelBytes)];
        var animationIndex = 0;
        foreach (var frame in frames)
        {
            token.ThrowIfCancellationRequested();
            var patch = DecodePatch(source, header, frame, result, profile, token);
            var isDefaultOnly = result.Frames.Count == 0 && (!result.HasAnimation || !result.AnimateRootFrame);
            byte[] pixels;
            if (isDefaultOnly)
            {
                pixels = patch;
            }
            else
            {
                var previous = frame.DisposalMethod == 2 && animationIndex > 0 ? CopyPixels(canvas, token) : null;
                // The first animation frame's two blend modes are equivalent on the cleared canvas.
                // Copying also retains hidden RGB in the default image for a subsequent alpha-only edit.
                Draw(canvas, patch, result.Width, frame, pixelBytes, animationIndex == 0, token);
                pixels = CopyPixels(canvas, token);
                if (frame.DisposalMethod == 1 || (frame.DisposalMethod == 2 && animationIndex == 0))
                {
                    ClearRectangle(canvas, result.Width, frame, pixelBytes, token);
                }
                else if (previous is not null)
                {
                    canvas = previous;
                }

                animationIndex++;
            }

            result.Frames.Add(new PngImageFrame
            {
                Pixels = pixels,
                DelayNumerator = frame.DelayNumerator,
                DelayDenominator = frame.DelayDenominator,
                DisposalMethod = frame.DisposalMethod,
                BlendMethod = frame.BlendMethod
            });
        }
    }

    /// <summary>Presents the current compressed frame through borrowed ranges and small required PNG envelopes.</summary>
    private static byte[] DecodePatch(Stream source, byte[] header, EncodedFrame frame,
        PngImageSequence result, byte[]? profile, CancellationToken token, long maximumWorkingBytes = long.MaxValue,
        bool compactChunks = false)
    {
        _ = CanvasByteCount(frame.Width, frame.Height, result.BitsPerSample / 2);
        using var encoded = OpenPatch(source, header, frame, result, token, compactChunks);
        if (profile is not null)
        {
            return NativePngTransform.DecodeProfiledPngPatch(encoded, frame.Width, frame.Height, profile, token);
        }

        return result.BitsPerSample == 16
            ? CopyPixels(
                StaticImagePixels.DecodeRgba16(encoded, frame.Width, frame.Height, maximumWorkingBytes, token).Pixels
                    .Span,
                token)
            : CopyPixels(
                StaticImagePixels.Decode(encoded, "PNG", frame.Width, frame.Height, maximumWorkingBytes, token).Pixels
                    .Span,
                token);
    }

    /// <summary>Builds the existing borrowed static-frame view without allocating a decoded canvas.</summary>
    private static PngFrameReadStream OpenPatch(Stream source, byte[] header, EncodedFrame frame,
        PngImageSequence result, CancellationToken token, bool compactChunks)
    {
        using var prefix = new MemoryStream();
        prefix.Write(Signature);
        var frameHeader = (byte[])header.Clone();
        BinaryPrimitives.WriteInt32BigEndian(frameHeader, frame.Width);
        BinaryPrimitives.WriteInt32BigEndian(frameHeader.AsSpan(4), frame.Height);
        WriteChunk(prefix, "IHDR", frameHeader, token);
        foreach (var (type, data) in result.Metadata)
        {
            if (type is "PLTE" or "tRNS")
            {
                WriteChunk(prefix, type, data, token);
            }
        }

        return compactChunks
            ? new PngFrameReadStream(source, prefix.ToArray(), frame.DataStart, frame.DataEnd,
                frame.CompressedBytes, frame.IsFrameData, token)
            : new PngFrameReadStream(source, prefix.ToArray(), frame.Ranges, token);
    }

    /// <summary>Uses the common PNG chunk writer without duplicating a raster encoder.</summary>
    private static void WriteChunk(Stream output, string type, ReadOnlyMemory<byte> data, CancellationToken token)
    {
        RawPngEncoder.WriteChunkAsync(output, Encoding.ASCII.GetBytes(type), data, token).AsTask().GetAwaiter()
            .GetResult();
    }

    /// <summary>Applies SOURCE or exact-integer straight-alpha OVER at the sequence's chosen sample precision.</summary>
    private static void Draw(byte[] canvas, byte[] patch, int canvasWidth, EncodedFrame frame,
        int pixelBytes, bool firstFrame, CancellationToken token)
    {
        var word = pixelBytes == 8;
        var channelBytes = word ? 2 : 1;
        var maximum = word ? 65535UL : 255UL;
        for (var y = 0; y < frame.Height; y++)
        {
            var destination = checked(((frame.Y + y) * canvasWidth + frame.X) * pixelBytes);
            var input = checked(y * frame.Width * pixelBytes);
            for (var x = 0; x < frame.Width; x++)
            {
                if ((x & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var from = patch.AsSpan(input + x * pixelBytes, pixelBytes);
                var to = canvas.AsSpan(destination + x * pixelBytes, pixelBytes);
                var alpha = Sample(from[(3 * channelBytes)..], word);
                if (firstFrame || frame.BlendMethod == 0 || alpha == maximum)
                {
                    from.CopyTo(to);
                    continue;
                }

                if (alpha == 0)
                {
                    continue;
                }

                var backgroundAlpha = Sample(to[(3 * channelBytes)..], word);
                var denominator = alpha * maximum + backgroundAlpha * (maximum - alpha);
                for (var channel = 0; channel < 3; channel++)
                {
                    var start = channel * channelBytes;
                    var numerator = Sample(from[start..], word) * alpha * maximum +
                                    Sample(to[start..], word) * backgroundAlpha * (maximum - alpha);
                    PutSample(to[start..], (numerator + denominator / 2) / denominator, word);
                }

                PutSample(to[(3 * channelBytes)..], (denominator + maximum / 2) / maximum, word);
            }
        }
    }

    /// <summary>Reads one owned RGBA channel without changing precision.</summary>
    private static ulong Sample(ReadOnlySpan<byte> data, bool word)
    {
        return word ? BinaryPrimitives.ReadUInt16LittleEndian(data) : data[0];
    }

    /// <summary>Stores one rounded channel in the owned output layout.</summary>
    private static void PutSample(Span<byte> data, ulong value, bool word)
    {
        if (word)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(data, checked((ushort)value));
        }
        else
        {
            data[0] = checked((byte)value);
        }
    }

    /// <summary>Clears only the disposed frame's rectangle, leaving the rest of the canvas intact.</summary>
    private static void ClearRectangle(byte[] canvas, int width, EncodedFrame frame, int pixelBytes,
        CancellationToken token)
    {
        for (var y = 0; y < frame.Height; y++)
        {
            var row = canvas.AsSpan(checked(((y + frame.Y) * width + frame.X) * pixelBytes),
                checked(frame.Width * pixelBytes));
            for (var position = 0; position < row.Length;)
            {
                token.ThrowIfCancellationRequested();
                var count = Math.Min(CopyBlockSize, row.Length - position);
                row.Slice(position, count).Clear();
                position += count;
            }
        }
    }

    /// <summary>Copies output ownership and PREVIOUS state with bounded cancellation intervals.</summary>
    private static byte[] CopyPixels(ReadOnlySpan<byte> pixels, CancellationToken token)
    {
        var copy = new byte[pixels.Length];
        for (var offset = 0; offset < copy.Length;)
        {
            token.ThrowIfCancellationRequested();
            var count = Math.Min(CopyBlockSize, copy.Length - offset);
            pixels.Slice(offset, count).CopyTo(copy.AsSpan(offset));
            offset += count;
        }

        return copy;
    }

    /// <summary>Rejects an unrepresentable canvas without changing the caller's admission policy.</summary>
    private static int CanvasByteCount(int width, int height, int pixelBytes)
    {
        var pixels = (long)width * height;
        if (pixels > Array.MaxLength / pixelBytes)
        {
            throw new NotSupportedException("PNG canvas exceeds the managed array limit.");
        }

        return checked((int)(pixels * pixelBytes));
    }

    /// <summary>Observes cancellation around each bounded physical read, including short reads.</summary>
    private static void ReadExactly(Stream source, Span<byte> target, CancellationToken token)
    {
        while (!target.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            var read = source.Read(target[..Math.Min(target.Length, CopyBlockSize)]);
            token.ThrowIfCancellationRequested();
            if (read == 0)
            {
                throw Invalid("Truncated PNG datastream.");
            }

            target = target[read..];
        }
    }

    /// <summary>Updates the PNG CRC with the reflected IEEE polynomial, independently of native code.</summary>
    internal static uint UpdateCrc(uint crc, ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            crc = CrcTable[(crc ^ value) & 255] ^ (crc >> 8);
        }

        return crc;
    }

    /// <summary>Builds the byte recurrence for the PNG CRC polynomial.</summary>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++)
        {
            var crc = value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320U : 0);
            }

            table[value] = crc;
        }

        return table;
    }

    /// <summary>Creates a framing failure distinct from a native pixel decoder failure.</summary>
    private static InvalidDataException Invalid(string message)
    {
        return new InvalidDataException(message);
    }

    /// <summary>Retains one source chunk's ownership or compressed byte range.</summary>
    private sealed record Chunk(string Type, byte[] Data, long PayloadOffset, int Length, uint Sequence);

    /// <summary>Retains one compressed frame's controls and source ranges without staging its encoded payload.</summary>
    private sealed class EncodedFrame(int width, int height)
    {
        internal int Width { get; } = width;
        internal int Height { get; } = height;
        internal int X { get; init; }
        internal int Y { get; init; }
        internal ushort DelayNumerator { get; init; }
        internal ushort DelayDenominator { get; init; }
        internal byte DisposalMethod { get; init; }
        internal byte BlendMethod { get; init; }
        internal long CompressedBytes { get; private set; }
        internal long DataStart { get; private set; } = -1;
        internal long DataEnd { get; private set; }
        internal bool IsFrameData { get; private set; }
        internal List<(long Offset, int Length)> Ranges { get; } = [];

        /// <summary>Records one compressed range, preserving checked aggregate extent.</summary>
        internal void AddData(long offset, int length, bool retainRange = true, bool frameData = false)
        {
            if (DataStart < 0)
            {
                DataStart = checked(offset - (frameData ? 12 : 8));
                IsFrameData = frameData;
            }

            DataEnd = checked(offset + length + 4);
            CompressedBytes = checked(CompressedBytes + length);
            if (retainRange)
            {
                Ranges.Add((offset, length));
            }
        }
    }
}
