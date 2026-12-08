// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     The Go to offset box's rules: a decimal offset or a 0x-prefixed hex offset, read as a long so offsets above
///     4 GiB work, from 0 through the source's length (the length itself shows the end).
/// </summary>
/// <remarks>
///     Surrounding white space is ignored. Signs, group separators, exponents, white space inside the number and any
///     other prefix are refused, as are values that do not fit in a long (a 16-digit hex value with its top bit set
///     reads as negative and is refused). Ported from AWE AssetContentView.GoToOffset. Every member is pure and may be
///     used from any thread.
/// </remarks>
public static class HexOffsetInput
{
    /// <summary>The message key for a refused offset; its one argument is the source's length.</summary>
    public const string InvalidOffsetKey = "AssetContent.InvalidOffset";

    /// <summary>The prefix that marks a hex offset, in either case.</summary>
    private const string HexPrefix = "0x";

    /// <summary>Reads an offset typed in the box.</summary>
    /// <param name="text">The box's text.</param>
    /// <param name="length">The source's exact length, the highest offset accepted.</param>
    /// <param name="offset">The source offset read, or zero when the text is refused.</param>
    /// <returns>True when the text is a decimal or 0x hex number from 0 through the length.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    public static bool TryParse(string? text, long length, out long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        offset = 0;
        if (text is null)
        {
            return false;
        }

        var value = text.AsSpan().Trim();
        var hex = value.StartsWith(HexPrefix, StringComparison.OrdinalIgnoreCase);
        var digits = hex ? value[HexPrefix.Length..] : value;
        var style = hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None;
        if (!long.TryParse(digits, style, CultureInfo.InvariantCulture, out var parsed) || parsed < 0 ||
            parsed > length)
        {
            return false;
        }

        offset = parsed;
        return true;
    }

    /// <summary>The box's text for an offset the view moved to: decimal, as AWE shows it, and read back by <see cref="TryParse" />.</summary>
    /// <param name="offset">A source offset, zero or more.</param>
    /// <returns>The offset in invariant decimal digits.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The offset is negative.</exception>
    public static string Format(long offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        return offset.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The status message for a refused offset.</summary>
    /// <param name="catalog">The window's string catalog.</param>
    /// <param name="length">The source's exact length.</param>
    /// <returns>For example "Enter a byte offset from 0 through 4096." in English.</returns>
    /// <exception cref="ArgumentNullException">The catalog is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is negative.</exception>
    public static string InvalidOffsetMessage(IStringCatalog catalog, long length)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return catalog.Format(InvalidOffsetKey, length);
    }
}
