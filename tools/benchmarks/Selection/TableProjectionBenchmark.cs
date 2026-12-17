using System.Collections.Specialized;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Benchmarks.Selection;

/// <summary>Measures selected table reconciliation with bounded indexed notification checks and untimed final validation.</summary>
internal static class TableProjectionBenchmark
{
    private const int SparseInterval = 97;

    /// <summary>Writes runtime-bound timings and allocations for reverse sorting and sparse filtering with reordering.</summary>
    /// <param name="args">Optional positive row count followed by a positive measured iteration count.</param>
    /// <returns>Zero after every warmup and measured result passes deterministic validation.</returns>
    internal static int Run(string[] args)
    {
        var count = args.Length > 0 ? int.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 10000;
        var iterations = args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 3;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);
        var samples = new[]
        {
            Measure("selected-reverse-sort", count, iterations, false),
            Measure("selected-sparse-filter-reorder", count, iterations, true)
        };
        var assembly = typeof(SortedTableView).Assembly.Location;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            SchemaVersion = 1, Benchmark = "table", RowCount = count, Iterations = iterations, WarmupIterations = 3,
            Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            OperatingSystem = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            CoreAssemblySha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(assembly))),
            TimingScope = "Rebuild and bounded indexed notification validation; setup and final identity validation excluded",
            Samples = samples
        }));
        return 0;
    }

    /// <summary>Prepares independent views outside timing and retains every measured duration and allocation total.</summary>
    /// <param name="name">The stable scenario identifier.</param>
    /// <param name="count">The source row count.</param>
    /// <param name="iterations">The number of measured samples after three warmups.</param>
    /// <param name="sparse">Whether to remove and reorder sparse rows instead of reversing the complete table.</param>
    /// <returns>A JSON-serializable sample with independently expected row and notification counts.</returns>
    private static object Measure(string name, int count, int iterations, bool sparse)
    {
        var milliseconds = new double[iterations];
        var allocatedBytes = new long[iterations];
        var removedCount = sparse ? count / SparseInterval : 0;
        var movedCount = sparse ? (count + SparseInterval - 2) / SparseInterval : count - 1;
        for (var iteration = -3; iteration < iterations; iteration++)
        {
            var rows = Enumerable.Range(0, count).Select(index => new TableProjectionBenchmarkRow(index)).ToArray();
            using var view = new SortedTableView(rows, static _ => false, () => rows[0]);
            view.SetSort(nameof(TableProjectionBenchmarkRow.SortValue), true, false);
            if (sparse)
            {
                foreach (var row in rows)
                {
                    if (row.Index % SparseInterval == 1) row.SortValue -= count;
                }
            }

            var expected = sparse
                ? rows.Where(row => row.Index % SparseInterval != SparseInterval - 1).OrderBy(row => row.SortValue).ToArray()
                : rows.Reverse().ToArray();
            var removals = 0;
            var moves = 0;
            var publications = 0;
            view.CollectionChanged += (_, change) =>
            {
                if (!view.IsUpdating) throw new InvalidOperationException("Notification escaped the publication interval.");
                if (change.Action == NotifyCollectionChangedAction.Remove && sparse && moves == 0)
                {
                    var oldIndex = (removedCount - removals) * SparseInterval - 1;
                    if (removals >= removedCount || change.OldStartingIndex != oldIndex ||
                        change.OldItems?.Count != 1 || !ReferenceEquals(change.OldItems[0], rows[oldIndex]))
                        throw new InvalidOperationException("Incorrect sparse removal notification.");
                    removals++;
                }
                else if (change.Action == NotifyCollectionChangedAction.Move && removals == removedCount)
                {
                    var rowIndex = sparse ? moves * SparseInterval + 1 : count - moves - 1;
                    var oldIndex = sparse ? rowIndex - ((rowIndex + 1) / SparseInterval) : count - 1;
                    if (moves >= movedCount || change.NewStartingIndex != moves || change.OldStartingIndex != oldIndex ||
                        change.NewItems?.Count != 1 || !ReferenceEquals(change.NewItems[0], rows[rowIndex]) ||
                        !ReferenceEquals(view[moves], rows[rowIndex]))
                        throw new InvalidOperationException("Incorrect selected-row move notification.");
                    moves++;
                }
                else
                {
                    throw new InvalidOperationException("Unexpected notification action or order.");
                }

                if (view.Count != count - removals || !ReferenceEquals(view[moves], rows[0]))
                    throw new InvalidOperationException("The selected identity or intermediate row count changed.");
            };
            view.ProjectionChanged += (_, _) =>
            {
                if (view.IsUpdating) throw new InvalidOperationException("Projection completion was published while updating.");
                publications++;
            };

            var before = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            if (sparse)
                view.SetRowFilter(static item => ((TableProjectionBenchmarkRow)item!).Index % SparseInterval != SparseInterval - 1);
            else
                view.SetSort(nameof(TableProjectionBenchmarkRow.SortValue), false);
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Validate(view, rows, expected, removals == removedCount && moves == movedCount && publications == 1);
            if (iteration >= 0)
            {
                milliseconds[iteration] = elapsed;
                allocatedBytes[iteration] = allocated;
            }
        }

        return new
        {
            Name = name, ExpectedRowCount = count - removedCount, ExpectedMoveNotifications = movedCount,
            ExpectedRemoveNotifications = removedCount, ExpectedResetNotifications = 0, ExpectedProjectionNotifications = 1,
            Milliseconds = milliseconds, AllocatedBytes = allocatedBytes
        };
    }

    /// <summary>Checks the complete identity order, borrowed source order and notification totals outside timing.</summary>
    /// <param name="view">The completed projection.</param>
    /// <param name="source">The original source references.</param>
    /// <param name="expected">The independent desired sequence.</param>
    /// <param name="notificationsValid">Whether every expected notification was delivered exactly once.</param>
    private static void Validate(SortedTableView view, TableProjectionBenchmarkRow[] source,
        TableProjectionBenchmarkRow[] expected, bool notificationsValid)
    {
        if (!notificationsValid || view.IsUpdating || view.Count != expected.Length)
            throw new InvalidOperationException("Incorrect final publication state or notification count.");
        for (var index = 0; index < expected.Length; index++)
        {
            if (!ReferenceEquals(view[index], expected[index]))
                throw new InvalidOperationException("Incorrect final row identity order.");
        }
        for (var index = 0; index < source.Length; index++)
        {
            if (source[index].Index != index) throw new InvalidOperationException("The borrowed source order changed.");
        }
    }
}

