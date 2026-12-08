// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     The status line's keys, AWE Contents' AssetContent.* statuses, the rule that marks a Text-mode page whose
///     bytes did not all decode, and the wording of an offset the box refused.
/// </summary>
/// <remarks>
///     The view keeps one settled status, the last thing that happened (ready, a match, no match, a refused pattern or
///     offset, a cancel or a failure), and shows <see cref="Loading" /> over it only while a read waits for the source.
///     This file depends only on the base class library and Core's HexRowLayout and HexOffsetInput, so it is linked
///     into the WinUI test project. Every member is pure and may be used from any thread.
/// </remarks>
internal static class HexViewStatus
{
    /// <summary>Nothing runs and nothing went wrong.</summary>
    public const string Ready = "AssetContent.Ready";

    /// <summary>The position line before a source is shown.</summary>
    public const string Empty = "AssetContent.Empty";

    /// <summary>A read waits for the source.</summary>
    public const string Loading = "AssetContent.Loading";

    /// <summary>A read or a search was canceled.</summary>
    public const string Canceled = "AssetContent.Canceled";

    /// <summary>A read or a search failed; its one argument is the message.</summary>
    public const string Failed = "AssetContent.Failed";

    /// <summary>A search scan runs.</summary>
    public const string Searching = "AssetContent.Searching";

    /// <summary>
    ///     A match was shown; its one argument is the match's offset as the offset column shows it (the source offset
    ///     plus the layout's offset base).
    /// </summary>
    public const string Found = "AssetContent.Found";

    /// <summary>
    ///     A match was shown on a Text-mode page with undecodable bytes; its one argument is the offset
    ///     <see cref="Found" /> carries.
    /// </summary>
    public const string FoundInvalidText = "AssetContent.FoundInvalidText";

    /// <summary>The query matches nothing.</summary>
    public const string NotFound = "AssetContent.NotFound";

    /// <summary>The query is not a pattern; its one argument is the reason.</summary>
    public const string InvalidPattern = "AssetContent.InvalidPattern";

    /// <summary>The Text-mode page has bytes that do not decode in the selected encoding.</summary>
    public const string InvalidText = "AssetContent.InvalidText";

    /// <summary>
    ///     The settled status after a Text-mode page was decoded, keeping a match's status and its offset.
    /// </summary>
    /// <param name="settledKey">The settled status before the page.</param>
    /// <param name="hadInvalidBytes">Whether the page had undecodable bytes.</param>
    /// <returns>
    ///     <see cref="InvalidText" /> or <see cref="FoundInvalidText" /> for a page with undecodable bytes over
    ///     <see cref="Ready" /> or <see cref="Found" />; <see cref="Ready" /> or <see cref="Found" /> for a clean page
    ///     over the invalid forms; otherwise the settled status unchanged.
    /// </returns>
    /// <exception cref="ArgumentNullException">The key is null.</exception>
    public static string ForTextPage(string settledKey, bool hadInvalidBytes)
    {
        ArgumentNullException.ThrowIfNull(settledKey);
        return settledKey switch
        {
            Ready when hadInvalidBytes => InvalidText,
            Found when hadInvalidBytes => FoundInvalidText,
            InvalidText when !hadInvalidBytes => Ready,
            FoundInvalidText when !hadInvalidBytes => Found,
            _ => settledKey
        };
    }

    /// <summary>
    ///     The status for an offset the box refused, worded as Core's
    ///     <see cref="HexOffsetInput.InvalidOffsetMessage" /> words it: from 0 through the length, or, when the offset
    ///     column adds an offset base, from the base through the base plus the length. HexViewStatusTests compares
    ///     the two, so they cannot drift apart unnoticed.
    /// </summary>
    /// <param name="layout">The source's row layout, which knows its length and offset base.</param>
    /// <returns>
    ///     <see cref="HexOffsetInput.InvalidOffsetKey" /> with the length for a layout without a base, otherwise
    ///     <see cref="HexOffsetInput.InvalidOffsetRangeKey" /> with the base and the base plus the length.
    /// </returns>
    /// <exception cref="ArgumentNullException">The layout is null.</exception>
    public static (string Key, object?[] Arguments) RefusedOffset(HexRowLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.OffsetBase == 0)
        {
            return (HexOffsetInput.InvalidOffsetKey, [layout.Length]);
        }

        return (HexOffsetInput.InvalidOffsetRangeKey, [layout.OffsetBase, layout.OffsetBase + layout.Length]);
    }
}
