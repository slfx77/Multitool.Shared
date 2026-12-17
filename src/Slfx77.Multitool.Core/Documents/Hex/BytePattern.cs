// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     A search pattern of 1 through 4096 bytes, parsed from hexadecimal or encoded from text, that can ignore the case
///     of ASCII letters.
/// </summary>
/// <remarks>
///     <para>
///         Hexadecimal input is whole byte pairs. Spaces and dashes may separate whole bytes, and each group may start
///         with a 0x prefix: "4D5A", "4d 5a", "0x4D5A", "0x4D 0x5A" and "4D-5A" are the same two bytes. A digit left
///         without its pair, a separator inside a byte, or any other character is rejected.
///     </para>
///     <para>
///         Text is encoded strictly in the selected encoding, with no byte order mark and no fallback characters. When
///         case is ignored, each code unit that is an ASCII letter also matches its other case: a code unit is one byte
///         in UTF-8 and Latin-1 and two bytes in UTF-16, where only a unit whose high byte is zero is a letter. Every
///         other byte, including non-ASCII letters, matches exactly. Hexadecimal patterns always match exactly.
///     </para>
///     <para>A pattern is immutable and may be used from any thread.</para>
/// </remarks>
public sealed class BytePattern
{
    /// <summary>The longest pattern, in bytes.</summary>
    public const int MaximumBytes = AssetContentReader.MaximumPatternBytes;

    private readonly byte[]? _alternates;
    private readonly byte[] _bytes;

    /// <summary>Keeps checked bytes and, for a case-ignoring pattern, the other accepted value of each byte.</summary>
    /// <param name="bytes">The pattern bytes, owned by this pattern.</param>
    /// <param name="alternates">The other accepted byte at each position, or null when every byte matches exactly.</param>
    private BytePattern(byte[] bytes, byte[]? alternates)
    {
        _bytes = bytes;
        _alternates = alternates;
        FoldAnchor = alternates is null ? -1 : bytes.AsSpan().CommonPrefixLength(alternates);
    }

    /// <summary>The pattern's length in bytes, from 1 through <see cref="MaximumBytes" />.</summary>
    public int Length => _bytes.Length;

    /// <summary>The bytes as parsed or encoded; where case is ignored, a letter keeps the case it was typed in.</summary>
    public ReadOnlyMemory<byte> Bytes => _bytes;

    /// <summary>Whether at least one byte also accepts the other case of an ASCII letter.</summary>
    public bool IsCaseFolded => _alternates is not null;

    /// <summary>The other accepted byte at each position; equal to <see cref="Bytes" /> where a byte matches exactly.</summary>
    internal ReadOnlySpan<byte> Alternates => _alternates ?? _bytes;

    /// <summary>The first position whose byte has another accepted value, or -1 for an exact pattern.</summary>
    internal int FoldAnchor { get; }

    /// <summary>Builds a pattern from what a user typed in the search box.</summary>
    /// <param name="query">The typed text. In text mode a query that starts with 0x is read as hexadecimal.</param>
    /// <param name="hex">Whether the hexadecimal mode is selected.</param>
    /// <param name="encoding">The encoding for a text query.</param>
    /// <param name="matchCase">Whether a text query matches ASCII letters only in the case typed; ignored for hex.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="ArgumentNullException">The query is null.</exception>
    /// <exception cref="FormatException">A hexadecimal query is not whole hexadecimal bytes.</exception>
    /// <exception cref="ArgumentException">
    ///     A text query is empty, cannot be encoded strictly, or the pattern is longer than 4096 bytes.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not defined.</exception>
    public static BytePattern Create(string query, bool hex, AssetContentEncoding encoding, bool matchCase)
    {
        ArgumentNullException.ThrowIfNull(query);
        return hex || query.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? ParseHex(query)
            : FromText(query, encoding, matchCase);
    }

    /// <summary>Copies exact bytes into a pattern.</summary>
    /// <param name="bytes">One through 4096 bytes.</param>
    /// <returns>An exact pattern that does not share the caller's memory.</returns>
    /// <exception cref="ArgumentException">The bytes are empty or longer than 4096.</exception>
    public static BytePattern FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty || bytes.Length > MaximumBytes)
        {
            throw new ArgumentException("A pattern holds 1 through 4096 bytes.", nameof(bytes));
        }

        return new BytePattern(bytes.ToArray(), null);
    }

    /// <summary>Parses hexadecimal byte pairs with optional 0x prefixes and space or dash separators.</summary>
    /// <param name="text">The hexadecimal text.</param>
    /// <returns>An exact pattern.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    /// <exception cref="FormatException">
    ///     The text holds no byte, a digit without its pair, a separator inside a byte, a 0x prefix without digits after
    ///     it, or a character that is not a hexadecimal digit.
    /// </exception>
    /// <exception cref="ArgumentException">The pattern is longer than 4096 bytes.</exception>
    public static BytePattern ParseHex(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = new List<byte>(Math.Min(text.Length / 2, MaximumBytes));
        var high = -1;
        var groupStart = true;
        var index = 0;
        while (index < text.Length)
        {
            var character = text[index];
            if (char.IsWhiteSpace(character) || character == '-')
            {
                if (high >= 0)
                {
                    throw new FormatException("Spaces and dashes may only separate whole bytes.");
                }

                groupStart = true;
                index++;
                continue;
            }

            if (groupStart && character == '0' && index + 1 < text.Length && (text[index + 1] is 'x' or 'X'))
            {
                index += 2;
                groupStart = false;
                if (index >= text.Length || HexValue(text[index]) < 0)
                {
                    throw new FormatException("A 0x prefix must be followed by hexadecimal digits.");
                }

                continue;
            }

            groupStart = false;
            var value = HexValue(character);
            if (value < 0)
            {
                throw new FormatException("The pattern contains a character that is not a hexadecimal digit.");
            }

            if (high < 0)
            {
                high = value;
            }
            else
            {
                if (bytes.Count == MaximumBytes)
                {
                    throw new ArgumentException("The hexadecimal pattern is longer than 4096 bytes.", nameof(text));
                }

                bytes.Add((byte)((high << 4) | value));
                high = -1;
            }

            index++;
        }

        if (high >= 0)
        {
            throw new FormatException("A hexadecimal byte is missing its second digit.");
        }

        if (bytes.Count == 0)
        {
            throw new FormatException("The pattern holds no hexadecimal byte.");
        }

        return new BytePattern([.. bytes], null);
    }

    /// <summary>Encodes text strictly in an encoding, optionally accepting either case of each ASCII letter.</summary>
    /// <param name="text">Nonempty text.</param>
    /// <param name="encoding">The encoding to search in.</param>
    /// <param name="matchCase">Whether ASCII letters match only in the case typed.</param>
    /// <returns>The encoded pattern, case-folded per code unit when <paramref name="matchCase" /> is false.</returns>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    /// <exception cref="ArgumentException">
    ///     The text is empty, holds a character the encoding cannot represent or an unpaired surrogate, or encodes to
    ///     more than 4096 bytes.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not defined.</exception>
    public static BytePattern FromText(string text, AssetContentEncoding encoding, bool matchCase)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        var bytes = AssetContentFormatting.EncodeSearchPattern(text, encoding);
        return new BytePattern(bytes, matchCase ? null : Fold(bytes, encoding));
    }

    /// <summary>Whether data begins with bytes this pattern accepts.</summary>
    /// <param name="data">The candidate bytes; any bytes past <see cref="Length" /> are ignored.</param>
    /// <returns>False when the data is shorter than the pattern.</returns>
    public bool IsMatch(ReadOnlySpan<byte> data)
    {
        if (data.Length < _bytes.Length)
        {
            return false;
        }

        var alternates = Alternates;
        for (var index = 0; index < _bytes.Length; index++)
        {
            var value = data[index];
            if (value != _bytes[index] && value != alternates[index])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     The other case of every ASCII-letter code unit, or null when no unit is one. A UTF-16 unit is a letter only
    ///     when its high byte is zero, so a letter-valued high byte of another character never folds.
    /// </summary>
    private static byte[]? Fold(byte[] bytes, AssetContentEncoding encoding)
    {
        var unit = encoding is AssetContentEncoding.Utf16LittleEndian or AssetContentEncoding.Utf16BigEndian ? 2 : 1;
        var low = encoding == AssetContentEncoding.Utf16BigEndian ? 1 : 0;
        byte[]? alternates = null;
        for (var start = 0; start + unit <= bytes.Length; start += unit)
        {
            if (unit == 2 && bytes[start + 1 - low] != 0)
            {
                continue;
            }

            var value = bytes[start + low];
            if (!char.IsAsciiLetter((char)value))
            {
                continue;
            }

            alternates ??= (byte[])bytes.Clone();
            alternates[start + low] = (byte)(value ^ 0x20);
        }

        return alternates;
    }

    /// <summary>The value of a hexadecimal digit, or -1 for any other character.</summary>
    private static int HexValue(char character)
    {
        return character switch
        {
            >= '0' and <= '9' => character - '0',
            >= 'a' and <= 'f' => character - 'a' + 10,
            >= 'A' and <= 'F' => character - 'A' + 10,
            _ => -1
        };
    }
}
