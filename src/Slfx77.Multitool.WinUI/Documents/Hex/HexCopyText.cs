// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>The text a column's selection puts on the clipboard, as BMT Raw View copied it.</summary>
/// <remarks>
///     <para>
///         The hex column is copied as it is selected, row breaks included. The ASCII column is copied without its row
///         breaks (carriage returns and line feeds), so the characters of several rows paste as one run of text, as BMT
///         HexViewerControl.CopySelectedText did. The column never shows a CR or LF byte as itself (both are drawn as
///         dots), so only the row breaks are left out.
///     </para>
///     <para>
///         This file depends only on the base class library, so it is linked into the WinUI test project. Every member
///         is pure and may be used from any thread.
///     </para>
/// </remarks>
internal static class HexCopyText
{
    /// <summary>Bytes as pairs of hex digits with a space between them.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The digits, such as "44 44 53 20".</returns>
    public static string Digits(ReadOnlySpan<byte> bytes) => string.Create(Math.Max(0, (bytes.Length * 3) - 1), bytes, static (text, bytes) =>
    {
        for (int index = 0; index < bytes.Length; index++)
        {
            _ = bytes[index].TryFormat(text[(index * 3)..], out _, "X2", System.Globalization.CultureInfo.InvariantCulture);
            if ((index * 3) + 2 < text.Length)
            {
                text[(index * 3) + 2] = ' ';
            }
        }
    });

    /// <summary>The text to copy for a column's selection.</summary>
    /// <param name="selection">The column's selected text, or null.</param>
    /// <param name="ascii">True for the ASCII column, false for the hex column.</param>
    /// <returns>The text to copy, or null when nothing is selected or nothing is left to copy.</returns>
    public static string? For(string? selection, bool ascii)
    {
        if (string.IsNullOrEmpty(selection))
        {
            return null;
        }

        if (!ascii)
        {
            return selection;
        }

        var text = selection.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
        return text.Length == 0 ? null : text;
    }
}
