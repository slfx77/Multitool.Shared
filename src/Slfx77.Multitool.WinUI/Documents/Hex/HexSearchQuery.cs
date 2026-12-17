// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>What one search step looks for, read from the search bar and the view when the step starts.</summary>
/// <param name="Text">The typed query.</param>
/// <param name="Hex">Whether the hex mode is selected.</param>
/// <param name="Encoding">The text encoding.</param>
/// <param name="MatchCase">Whether case must match.</param>
internal sealed record HexSearchQuery(string Text, bool Hex, AssetContentEncoding Encoding, bool MatchCase);
