// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>Number display in a document. The core parser still owns range and dump base validation.</summary>
internal static class HexDocumentOffset
{
    public static string Normalize(string input, bool hexadecimal)
    {
        var value = input.Trim();
        return hexadecimal && value.Length != 0 && !value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? "0x" + value
            : value;
    }

    public static string Format(long offset, long offsetBase, bool hexadecimal)
    {
        if (!hexadecimal)
        {
            return HexOffsetInput.Format(offset, offsetBase);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(offsetBase);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(offsetBase, long.MaxValue - offset);
        return (offset + offsetBase).ToString("X8", CultureInfo.InvariantCulture);
    }
}
