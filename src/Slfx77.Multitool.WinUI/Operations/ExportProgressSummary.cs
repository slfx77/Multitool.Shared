// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Snapshots export counts before native progress updates are coalesced.</summary>
/// <param name="PlannedCount">The number of captured input occurrences.</param>
/// <param name="ConfirmedCount">The number of normally returned adapter results.</param>
/// <param name="WrittenCount">The number of reported results classified as written outputs.</param>
/// <remarks>Confirmed results include known skipped or failed items. This value retains no inputs or result payloads.</remarks>
public sealed record ExportProgressSummary(int PlannedCount, int ConfirmedCount, int WrittenCount);
