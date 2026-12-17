using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>Formats bounded raw bytes for native inspection without changing serialized source or export data.</summary>
public static class AssetContentFormatting
{
    /// <summary>The normal source-byte target; callers read four additional bytes to finish the last character.</summary>
    public const int DefaultTextPageBytes = 4096;

    /// <summary>The maximum number of characters returned by one display call.</summary>
    public const int MaximumOutputCharacters = 65_536;

    /// <summary>The maximum encoded byte pattern admitted for literal searching.</summary>
    public const int MaximumPatternBytes = 4096;

    private static readonly Encoding StrictUtf8 = new UTF8Encoding(false, true);
    private static readonly Encoding StrictUtf16LittleEndian = new UnicodeEncoding(false, false, true);
    private static readonly Encoding StrictUtf16BigEndian = new UnicodeEncoding(true, false, true);

    private static readonly Encoding StrictLatin1 = Encoding.GetEncoding(28591,
        EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    /// <summary>Moves a requested display start backward only enough to retain its containing encoded character.</summary>
    /// <param name="window">At most eight bytes, normally four before and four after the requested offset.</param>
    /// <param name="windowOffset">The original offset of the first byte in the alignment window.</param>
    /// <param name="requestedOffset">The desired source position, within the supplied window or at its ending boundary.</param>
    /// <param name="encoding">The explicit encoding used by the subsequent text page.</param>
    /// <returns>
    ///     The requested position or an earlier character start within the supplied window. Malformed UTF-8
    ///     remains unchanged; UTF-16 aligns code units and joins a provable surrogate pair. Latin-1 needs no adjustment.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The encoding, window range or requested position is invalid.</exception>
    public static long AlignTextOffset(ReadOnlySpan<byte> window, long windowOffset, long requestedOffset,
        AssetContentEncoding encoding)
    {
        ValidateOffset(windowOffset, window.Length);
        _ = StrictEncoding(encoding);
        if (window.Length > 8 || requestedOffset < windowOffset || requestedOffset > windowOffset + window.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(requestedOffset));
        }

        if (encoding == AssetContentEncoding.Latin1 || window.IsEmpty)
        {
            return requestedOffset;
        }

        var requestedIndex = (int)(requestedOffset - windowOffset);
        if (encoding == AssetContentEncoding.Utf8)
        {
            for (var index = Math.Max(0, requestedIndex - 3); index < requestedIndex; index++)
            {
                if (Rune.DecodeFromUtf8(window[index..], out _, out var width) == OperationStatus.Done &&
                    index + width > requestedIndex)
                {
                    return windowOffset + index;
                }
            }

            return requestedOffset;
        }

        var aligned = requestedOffset & ~1L;
        if (aligned < windowOffset)
        {
            return requestedOffset;
        }

        var current = (int)(aligned - windowOffset);
        if (current >= 2 && current + 2 <= window.Length)
        {
            var bigEndian = encoding == AssetContentEncoding.Utf16BigEndian;
            var codeUnit = bigEndian
                ? BinaryPrimitives.ReadUInt16BigEndian(window[current..])
                : BinaryPrimitives.ReadUInt16LittleEndian(window[current..]);
            var previous = bigEndian
                ? BinaryPrimitives.ReadUInt16BigEndian(window[(current - 2)..])
                : BinaryPrimitives.ReadUInt16LittleEndian(window[(current - 2)..]);
            if (char.IsLowSurrogate((char)codeUnit) && char.IsHighSurrogate((char)previous))
            {
                aligned -= 2;
            }
        }

        return aligned;
    }

    /// <summary>Formats 16-byte rows with invariant source offsets, hexadecimal values and printable ASCII.</summary>
    /// <param name="bytes">The bounded original page; controls and non-ASCII bytes appear as dots in the ASCII column.</param>
    /// <param name="sourceOffset">The nonnegative original offset of the first supplied byte.</param>
    /// <returns>LF-separated rows, each 86 characters including its trailing LF, or an empty string.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The offset overflows or the formatted page would exceed the display
    ///     limit.
    /// </exception>
    public static string FormatHex(ReadOnlySpan<byte> bytes, long sourceOffset)
    {
        ValidateOffset(sourceOffset, bytes.Length);
        var lines = ((long)bytes.Length + 15) / 16;
        var size = lines * 86;
        if (size > MaximumOutputCharacters)
        {
            throw new ArgumentOutOfRangeException(nameof(bytes), "The hexadecimal page exceeds the display limit.");
        }

        var result = new StringBuilder((int)size);
        for (var row = 0; row < bytes.Length; row += 16)
        {
            result.Append((sourceOffset + row).ToString("X16", CultureInfo.InvariantCulture)).Append("  ");
            var count = Math.Min(16, bytes.Length - row);
            for (var column = 0; column < 16; column++)
            {
                result.Append(column < count ? bytes[row + column].ToString("X2", CultureInfo.InvariantCulture) : "  ")
                    .Append(' ');
            }

            result.Append(" |");
            for (var column = 0; column < 16; column++)
            {
                var character = ' ';
                if (column < count)
                {
                    var value = bytes[row + column];
                    character = value is >= 0x20 and <= 0x7E ? (char)value : '.';
                }

                result.Append(character);
            }

            result.Append('|').Append('\n');
        }

        return result.ToString();
    }

    /// <summary>Decodes through the whole character crossing a nominal page boundary, preserving exact byte advancement.</summary>
    /// <param name="bytes">The nominal page plus up to four lookahead bytes, or all remaining bytes at EOF.</param>
    /// <param name="sourceOffset">The original start; BOM removal occurs only at zero, and UTF-16 alignment uses this offset.</param>
    /// <param name="encoding">The explicit source encoding, never inferred from arbitrary binary bytes.</param>
    /// <param name="nominalByteCount">
    ///     The desired byte boundary, from zero through 65,532; a final complete character may
    ///     exceed it.
    /// </param>
    /// <returns>Safe text, exact consumed bytes including a matching initial BOM, and an explicit malformed-byte flag.</returns>
    /// <remarks>
    ///     Sequential callers advance by the returned byte count. Arbitrary offsets inside a character produce
    ///     replacement and set the flag; an odd UTF-16 offset consumes one partial byte before realigning. Valid controls
    ///     other than CR, LF and tab are replaced for display without marking the original encoding malformed.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The encoding, offset or nominal page limit is invalid.</exception>
    public static AssetContentTextPage FormatText(ReadOnlySpan<byte> bytes, long sourceOffset,
        AssetContentEncoding encoding, int nominalByteCount = DefaultTextPageBytes)
    {
        ValidateOffset(sourceOffset, bytes.Length);
        _ = StrictEncoding(encoding);
        if (nominalByteCount is < 0 or > MaximumOutputCharacters - 4)
        {
            throw new ArgumentOutOfRangeException(nameof(nominalByteCount));
        }

        if (nominalByteCount == 0 || bytes.IsEmpty)
        {
            return new AssetContentTextPage("", 0, false);
        }

        bytes = bytes[..Math.Min(bytes.Length, nominalByteCount + 4)];
        var boundary = Math.Min(nominalByteCount, bytes.Length);
        var consumed = sourceOffset == 0 ? InitialBomLength(bytes, encoding) : 0;
        var invalid = false;
        var result = new StringBuilder(boundary);
        while (consumed < boundary)
        {
            var remaining = bytes[consumed..];
            Rune value;
            int width;
            if (encoding == AssetContentEncoding.Latin1)
            {
                value = new Rune(remaining[0]);
                width = 1;
            }
            else if (encoding == AssetContentEncoding.Utf8)
            {
                var status = Rune.DecodeFromUtf8(remaining, out value, out width);
                if (status != OperationStatus.Done)
                {
                    value = Rune.ReplacementChar;
                    width = status == OperationStatus.NeedMoreData ? remaining.Length : Math.Max(width, 1);
                    invalid = true;
                }
            }
            else
            {
                value = DecodeUtf16(remaining, sourceOffset + consumed,
                    encoding == AssetContentEncoding.Utf16BigEndian, out width, out var malformed);
                invalid |= malformed;
            }

            AppendSafe(result, value);
            consumed += width;
        }

        return new AssetContentTextPage(result.ToString(), consumed, invalid);
    }

    /// <summary>Encodes an exact literal search pattern without a BOM, rejecting unmappable or malformed user text.</summary>
    /// <param name="text">A nonempty literal pattern whose encoded form fits the search budget.</param>
    /// <param name="encoding">The explicit encoding to search for, independent of display replacement.</param>
    /// <returns>At most 4096 encoded bytes with no silent fallback or preamble insertion.</returns>
    /// <exception cref="ArgumentException">The text is empty, too large, unmappable, or contains an unpaired surrogate.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is unknown.</exception>
    public static byte[] EncodeSearchPattern(string text, AssetContentEncoding encoding)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        var encoder = StrictEncoding(encoding);
        var count = encoder.GetByteCount(text);
        if (count > MaximumPatternBytes)
        {
            throw new ArgumentException("The encoded search pattern exceeds the 4096-byte limit.", nameof(text));
        }

        return encoder.GetBytes(text);
    }

    /// <summary>Parses byte pairs as continuous hexadecimal or whitespace-separated even-length groups.</summary>
    /// <param name="text">
    ///     Hexadecimal digits with optional whitespace between whole bytes; prefixes and punctuation are
    ///     invalid.
    /// </param>
    /// <returns>A nonempty pattern of at most 4096 bytes.</returns>
    /// <exception cref="FormatException">A digit is invalid, a group contains a partial byte, or the input is empty.</exception>
    /// <exception cref="ArgumentException">The pattern exceeds the byte limit.</exception>
    public static byte[] ParseHexPattern(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = new List<byte>(Math.Min(text.Length / 2, MaximumPatternBytes));
        var high = -1;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                if (high >= 0)
                {
                    throw new FormatException("Hexadecimal whitespace must separate complete bytes.");
                }

                continue;
            }

            var value = character switch
            {
                >= '0' and <= '9' => character - '0',
                >= 'a' and <= 'f' => character - 'a' + 10,
                >= 'A' and <= 'F' => character - 'A' + 10,
                _ => throw new FormatException("The search pattern contains a non-hexadecimal character.")
            };
            if (high < 0)
            {
                high = value;
            }
            else
            {
                if (bytes.Count == MaximumPatternBytes)
                {
                    throw new ArgumentException("The hexadecimal search pattern exceeds the 4096-byte limit.",
                        nameof(text));
                }

                bytes.Add((byte)((high << 4) | value));
                high = -1;
            }
        }

        if (high >= 0 || bytes.Count == 0)
        {
            throw new FormatException("The search pattern requires complete hexadecimal bytes.");
        }

        return bytes.ToArray();
    }

    /// <summary>Decodes one UTF-16 scalar while retaining the original source alignment and malformed-byte evidence.</summary>
    /// <param name="bytes">The remaining bounded page and its lookahead.</param>
    /// <param name="offset">The absolute first-byte offset, used to identify a partial code unit.</param>
    /// <param name="bigEndian">Whether the original code units use big-endian byte order.</param>
    /// <param name="width">Receives the number of original bytes represented by the returned scalar.</param>
    /// <param name="malformed">Receives whether partial or invalid source bytes required replacement.</param>
    /// <returns>The decoded scalar, or an explicit replacement for incomplete or malformed bytes.</returns>
    private static Rune DecodeUtf16(ReadOnlySpan<byte> bytes, long offset, bool bigEndian, out int width,
        out bool malformed)
    {
        malformed = true;
        width = 1;
        if ((offset & 1) != 0 || bytes.Length < 2)
        {
            return Rune.ReplacementChar;
        }

        var first = (char)(bigEndian
            ? BinaryPrimitives.ReadUInt16BigEndian(bytes)
            : BinaryPrimitives.ReadUInt16LittleEndian(bytes));
        width = 2;
        if (!char.IsSurrogate(first))
        {
            malformed = false;
            return new Rune(first);
        }

        if (!char.IsHighSurrogate(first) || bytes.Length < 4)
        {
            return Rune.ReplacementChar;
        }

        var second = (char)(bigEndian
            ? BinaryPrimitives.ReadUInt16BigEndian(bytes[2..])
            : BinaryPrimitives.ReadUInt16LittleEndian(bytes[2..]));
        if (!Rune.TryCreate(first, second, out var value))
        {
            return Rune.ReplacementChar;
        }

        width = 4;
        malformed = false;
        return value;
    }

    /// <summary>Removes only the matching encoding's complete BOM at the original beginning of a source.</summary>
    /// <param name="bytes">The first bounded page of the source.</param>
    /// <param name="encoding">The selected interpretation; other encodings' preambles are not removed.</param>
    /// <returns>The matching preamble length, or zero.</returns>
    private static int InitialBomLength(ReadOnlySpan<byte> bytes, AssetContentEncoding encoding)
    {
        return encoding switch
        {
            AssetContentEncoding.Utf8 when bytes.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) => 3,
            AssetContentEncoding.Utf16LittleEndian when bytes.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xFE]) => 2,
            AssetContentEncoding.Utf16BigEndian when bytes.StartsWith((ReadOnlySpan<byte>)[0xFE, 0xFF]) => 2,
            _ => 0
        };
    }

    /// <summary>Appends one scalar while neutralizing invisible control and bidirectional formatting characters.</summary>
    /// <param name="target">The bounded display text under construction.</param>
    /// <param name="value">The decoded scalar; CR, LF and tab remain usable for text layout.</param>
    private static void AppendSafe(StringBuilder target, Rune value)
    {
        var category = Rune.GetUnicodeCategory(value);
        if (category is UnicodeCategory.Control or UnicodeCategory.Format && value.Value is not ('\r' or '\n' or '\t'))
        {
            value = Rune.ReplacementChar;
        }

        Span<char> characters = stackalloc char[2];
        var count = value.EncodeToUtf16(characters);
        target.Append(characters[..count]);
    }

    /// <summary>Returns a strict encoder whose fallback cannot silently change a requested search value.</summary>
    /// <param name="encoding">The explicit user-selected byte encoding.</param>
    /// <returns>A reusable strict encoder with no emitted preamble.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The encoding value is unknown.</exception>
    private static Encoding StrictEncoding(AssetContentEncoding encoding)
    {
        return encoding switch
        {
            AssetContentEncoding.Utf8 => StrictUtf8,
            AssetContentEncoding.Utf16LittleEndian => StrictUtf16LittleEndian,
            AssetContentEncoding.Utf16BigEndian => StrictUtf16BigEndian,
            AssetContentEncoding.Latin1 => StrictLatin1,
            _ => throw new ArgumentOutOfRangeException(nameof(encoding))
        };
    }

    /// <summary>Rejects negative source positions and byte ranges whose ending offset cannot be represented.</summary>
    /// <param name="offset">The original byte range's start.</param>
    /// <param name="count">The nonnegative span length.</param>
    /// <exception cref="ArgumentOutOfRangeException">The start is negative or the ending position overflows.</exception>
    private static void ValidateOffset(long offset, int count)
    {
        if (offset < 0 || offset > long.MaxValue - count)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }
    }
}
