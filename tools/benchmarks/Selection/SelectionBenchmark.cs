using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Benchmarks.Selection;

/// <summary>Measures path normalization and checked-asset aggregation over identical synthetic catalogs.</summary>
internal static class SelectionBenchmark
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Writes measurements, allocation totals and result checksums as JSON.</summary>
    /// <param name="args">Optional positive asset count and iteration count, or table followed by row and iteration counts.</param>
    /// <returns>Zero when every case returns its expected result; invalid arguments or behavior throw.</returns>
    private static int Main(string[] args)
    {
        if (args.Length > 0 && string.Equals(args[0], "table", StringComparison.Ordinal))
        {
            return TableProjectionBenchmark.Run(args[1..]);
        }

        var count = args.Length > 0 ? int.Parse(args[0], System.Globalization.CultureInfo.InvariantCulture) : 50000;
        var iterations = args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 7;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iterations);
        var paths = Enumerable.Range(0, count)
            .Select(index => $"textures/group{index % 10}/actors/humans/faces/details/diffuse/{index:D8}.dds").ToArray();
        var entries = paths.Select((path, index) => new AssetEntry(new AssetReference("fixture", path), index)).ToArray();
        var overlapping = entries.Concat(entries.Take(count / 5)).ToArray();
        var selected = new AssetSelection("fixture", StringComparer.OrdinalIgnoreCase);
        selected.SetSelected("textures", true);
        var sparse = new AssetSelection("fixture", StringComparer.OrdinalIgnoreCase);
        sparse.SetSelected("textures", true);
        sparse.SetSelected("textures/group0", false);
        sparse.SetSelected(paths[0], true);
        var expectedLength = paths.Sum(path => (long)path.Length);
        var expectedSelected = count - ((count + 9L) / 10) + 1;
        var samples = new[]
        {
            Measure("normalize-canonical", () => Normalize(paths), expectedLength, iterations),
            Measure("select-single-folder", () => Select(paths, selected), count, iterations),
            Measure("select-exclusions", () => Select(paths, sparse), expectedSelected, iterations),
            Measure("resolve-overlap", () => Resolve(overlapping, sparse), expectedSelected, iterations)
        };
        var assembly = typeof(AssetPath).Assembly.Location;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            SchemaVersion = 1, AssetCount = count, CatalogCount = overlapping.Length, Iterations = iterations,
            Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            OperatingSystem = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
            CoreAssemblySha256 = Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(assembly))),
            Samples = samples
        }, JsonOptions));
        return 0;
    }

    /// <summary>Normalizes canonical paths and verifies their exact contents while retaining only a length checksum.</summary>
    /// <param name="paths">The immutable synthetic path array.</param>
    /// <returns>The sum of normalized lengths.</returns>
    private static long Normalize(string[] paths)
    {
        long total = 0;
        foreach (var path in paths)
        {
            var normalized = AssetPath.Normalize(path);
            if (!StringComparer.Ordinal.Equals(path, normalized)) throw new InvalidOperationException("Normalization changed a canonical path.");
            total += normalized.Length;
        }
        return total;
    }

    /// <summary>Counts selected paths without materializing selected entries.</summary>
    /// <param name="paths">The immutable synthetic path array.</param>
    /// <param name="selection">The fixed rule set for this case.</param>
    /// <returns>The number of selected paths.</returns>
    private static long Select(string[] paths, AssetSelection selection)
    {
        long total = 0;
        foreach (var path in paths)
            if (selection.IsSelected(path)) total++;
        return total;
    }

    /// <summary>Resolves overlapping catalog entries and verifies stable path order and deduplication.</summary>
    /// <param name="catalog">The fixed catalog, including repeated references.</param>
    /// <param name="selection">The fixed rule set for this case.</param>
    /// <returns>The number of selected unique entries.</returns>
    private static long Resolve(AssetEntry[] catalog, AssetSelection selection)
    {
        var result = selection.Resolve(catalog);
        for (var index = 1; index < result.Count; index++)
            if (StringComparer.OrdinalIgnoreCase.Compare(result[index - 1].Reference.Path, result[index].Reference.Path) >= 0)
                throw new InvalidOperationException("Selection order or deduplication changed.");
        return result.Count;
    }

    /// <summary>Warms one case, then records elapsed milliseconds and calling-thread allocated bytes.</summary>
    /// <param name="name">Invariant measurement identifier.</param>
    /// <param name="operation">Synchronous work including its behavior checks.</param>
    /// <param name="expected">Independent count or length checksum that every run must produce.</param>
    /// <param name="iterations">Positive measured sample count.</param>
    /// <returns>All measurements; no timing threshold is used as a correctness assertion.</returns>
    private static SelectionSample Measure(string name, Func<long> operation, long expected, int iterations)
    {
        for (var warmup = 0; warmup < 3; warmup++)
            if (operation() != expected) throw new InvalidOperationException($"Incorrect warmup result for {name}.");
        var milliseconds = new double[iterations];
        var allocatedBytes = new long[iterations];
        for (var index = 0; index < iterations; index++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var before = GC.GetAllocatedBytesForCurrentThread();
            var started = Stopwatch.GetTimestamp();
            var result = operation();
            milliseconds[index] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            allocatedBytes[index] = GC.GetAllocatedBytesForCurrentThread() - before;
            if (result != expected) throw new InvalidOperationException($"Incorrect measured result for {name}.");
        }
        return new SelectionSample(name, expected, milliseconds, allocatedBytes);
    }
}
