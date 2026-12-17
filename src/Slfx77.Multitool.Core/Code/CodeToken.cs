// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Code;

/// <summary>One piece of a code text.</summary>
/// <param name="Start">Its first character.</param>
/// <param name="Length">Its length.</param>
/// <param name="Kind">What it is.</param>
public readonly record struct CodeToken(int Start, int Length, CodeTokenKind Kind);
