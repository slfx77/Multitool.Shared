// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The toolbar's two selectors as AWE Contents listed them: the view modes and the text encodings, each with the
///     shared key of its caption, in display order.
/// </summary>
/// <remarks>
///     Ported from Shared AssetContentView.Initialize, which added Hex then Text, and UTF-8, UTF-16 LE, UTF-16 BE then
///     Latin-1, captioned by the AssetContent.* keys. <see cref="HexToolbar" /> builds its items from these lists and
///     finds an item's position through <see cref="ModeIndex" /> and <see cref="EncodingIndex" />, so a value Core adds
///     later is refused until it is listed here, which HexToolbarChoicesTests catch. This file depends only on the base
///     class library and Core's two enums, so it is linked into the WinUI test project. Every member is pure and may be
///     used from any thread.
/// </remarks>
internal static class HexToolbarChoices
{
    /// <summary>The view modes and their caption keys, in display order.</summary>
    public static IReadOnlyList<(HexViewMode Mode, string Key)> Modes { get; } =
    [
        (HexViewMode.Hex, "AssetContent.Hex"),
        (HexViewMode.Text, "AssetContent.Text")
    ];

    /// <summary>The text encodings and their caption keys, in display order.</summary>
    public static IReadOnlyList<(AssetContentEncoding Encoding, string Key)> Encodings { get; } =
    [
        (AssetContentEncoding.Utf8, "AssetContent.Utf8"),
        (AssetContentEncoding.Utf16LittleEndian, "AssetContent.Utf16Le"),
        (AssetContentEncoding.Utf16BigEndian, "AssetContent.Utf16Be"),
        (AssetContentEncoding.Latin1, "AssetContent.Latin1")
    ];

    /// <summary>A mode's position in <see cref="Modes" />.</summary>
    /// <param name="mode">A view mode.</param>
    /// <returns>Its index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is not listed.</exception>
    public static int ModeIndex(HexViewMode mode)
    {
        for (var index = 0; index < Modes.Count; index++)
        {
            if (Modes[index].Mode == mode)
            {
                return index;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown hex view mode.");
    }

    /// <summary>An encoding's position in <see cref="Encodings" />.</summary>
    /// <param name="encoding">A text encoding.</param>
    /// <returns>Its index.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not listed.</exception>
    public static int EncodingIndex(AssetContentEncoding encoding)
    {
        for (var index = 0; index < Encodings.Count; index++)
        {
            if (Encodings[index].Encoding == encoding)
            {
                return index;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Unknown text encoding.");
    }
}
