// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>A pending continuation within one bounded plane payload.</summary>
/// <param name="Offset">The next child header's absolute offset.</param>
/// <param name="EndOffset">The exclusive plane boundary.</param>
/// <param name="RemainingChildren">The remaining slots among this plane's first two physical children.</param>
internal readonly record struct RenderWareWorldTreeBranch(int Offset, int EndOffset, int RemainingChildren);
