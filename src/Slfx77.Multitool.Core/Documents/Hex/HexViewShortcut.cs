// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>
///     One keyboard or wheel shortcut of the hex view, as an application's shortcut list shows it. Both texts are
///     string catalog keys (HexView.Shortcut.*); a host resolves them with <c>IStringCatalog.GetString</c>.
/// </summary>
/// <param name="KeysKey">The key of the chord as the user reads it, such as "Shift+F3".</param>
/// <param name="ActionKey">The key of what the chord does.</param>
public sealed record HexViewShortcut(string KeysKey, string ActionKey);
