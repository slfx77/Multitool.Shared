// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>One keyboard or wheel shortcut of the hex view, as an application's shortcut list shows it.</summary>
/// <param name="Keys">The chord as the user reads it, such as "Shift+F3".</param>
/// <param name="Action">What the chord does, in English, as the applications' shortcut lists are written.</param>
public sealed record HexViewShortcut(string Keys, string Action);
