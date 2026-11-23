// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Describes the visited prefix without treating incomplete branches as complete geometry.</summary>
/// <param name="AtomicSectionCount">The number of bounded atomic payloads delivered to the visitor.</param>
/// <param name="IgnoredChildCount">Unknown chunks consumed within the first two child slots.</param>
/// <param name="IncompleteBranchCount">Planes with an invalid STRUCT or fewer than two complete child chunks.</param>
public readonly record struct RenderWareWorldTreeReadResult(
    int AtomicSectionCount,
    int IgnoredChildCount,
    int IncompleteBranchCount);
