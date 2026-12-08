// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>One tab of a <see cref="DataTabHost" />: its key, caption, content, fill and placeholder.</summary>
/// <param name="Key">
///     The tab's invariant key: a standard key from <c>DataTabKeys</c> or one of the application's own, one or more
///     ASCII letters or digits. It names the tab's automation identity, <c>Data.Tab.&lt;Key&gt;</c>.
/// </param>
/// <param name="LabelKey">
///     The caption's resource key, looked up in the window's catalog, which falls back to Shared; a standard tab uses
///     <c>DataTabKeys.CaptionKey(Key)</c>.
/// </param>
/// <param name="Content">
///     Creates the tab's content the first time it is needed: when its fill starts, or when it is first shown for a tab
///     without a fill. The host keeps that content for its lifetime; a later spec for the same key changes the caption,
///     fill and placeholder text, never the content. It must not return null.
/// </param>
/// <param name="Populate">
///     Fills the content from the current source, on the UI thread, once per source on the tab's first selection. It
///     moves heavy work off the UI thread itself, stops writing to its view once the context's token is cancelled, and
///     may report a status, a progress or an empty result through the context. Null for a tab that needs no source,
///     which shows its content at once.
/// </param>
/// <param name="PlaceholderKey">
///     The resource key of the text shown while no source is ready, such as BMT's "Run analysis to view ESM records";
///     null for the Shared <c>Data.Placeholder.OpenSource</c>.
/// </param>
/// <param name="PlaceholderExtra">
///     Creates an element shown under the placeholder text, once, the first time the placeholder shows, such as BMT's
///     game data folder input on its Actors tab. The application owns its visibility and its behavior; it must not
///     return null. Null for none.
/// </param>
/// <param name="ShowContentWhileFilling">
///     True for content that shows its own progress while it fills, as BMT's World and Actors views do: the content
///     shows as soon as the fill starts. False to show the placeholder, with the fill's status and progress, until the
///     fill ends.
/// </param>
public sealed record DataTabSpec(
    string Key,
    string LabelKey,
    Func<UIElement> Content,
    Func<DataTabFillContext, Task>? Populate = null,
    string? PlaceholderKey = null,
    Func<UIElement>? PlaceholderExtra = null,
    bool ShowContentWhileFilling = false);
