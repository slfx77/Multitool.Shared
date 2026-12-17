// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text;

namespace Slfx77.Multitool.ControlGallery;

// Sample adapter for the columns exposed by Bethesda's DiagnosticsTab.CopySnapshot_Click.
// Null denotes a measurement the Gallery does not provide. Desktop snapshot counters default to zero.
internal sealed record DiagnosticResource(string Name, string Category, long? Bytes = null, long? Entries = null,
    long? Hits = null, long? Misses = null, long? Evictions = null, long? QueueDepth = null, long? InFlight = null,
    long? Processed = null, long? Failures = null)
{
    internal const string Header = "Name\tCategory\tBytes\tEntries\tHits\tMisses\tEvictions\tQueueDepth\tInFlight\tProcessed\tFailures";
    internal static readonly string[] Columns =
        ["Resource", "Size", "Entries", "Hit rate", "Evictions", "Queued / active", "Processed", "Failures", "Hits", "Misses"];

    internal string Group => Category switch
    {
        "CpuCache" => "CPU cache",
        "GpuResident" => "GPU",
        "GpuAttributed" => "GPU (attributed)",
        "GpuMeta" => "GPU meta",
        "DiskCache" => "Disk cache",
        "MappedFile" => "Mapped file",
        "SessionScope" => "Session",
        _ => Category
    };

    private static string Count(long? n) => n?.ToString("N0", CultureInfo.InvariantCulture) ?? "—";

    internal static string Size(long? bytes) => bytes switch
    {
        null => "—",
        >= 1073741824 => FormattableString.Invariant($"{bytes / 1073741824d:F2} GB"),
        >= 1048576 => FormattableString.Invariant($"{bytes / 1048576d:F1} MB"),
        >= 1024 => FormattableString.Invariant($"{bytes / 1024d:F1} KB"),
        _ => Count(bytes) + " B"
    };

    internal string[] Display()
    {
        bool queue = Category == "Queue";
        var lookups = (double?)Hits + Misses;
        var rate = lookups > 0 ? FormattableString.Invariant($"{Hits * 100d / lookups:F1} %") : "—";
        return [Name, queue ? "—" : Size(Bytes), queue ? "—" : Count(Entries), rate,
            queue ? "—" : Count(Evictions), queue ? $"{Count(QueueDepth)} / {Count(InFlight)}" : "—",
            Count(Processed), Count(Failures), Count(Hits), Count(Misses)];
    }

    internal static long CpuBytes(IEnumerable<DiagnosticResource> rows) =>
        rows.Where(row => row.Category == "CpuCache").Sum(row => row.Bytes ?? 0);

    internal static string Tsv(IEnumerable<DiagnosticResource> rows, bool registry)
    {
        var report = new StringBuilder().AppendLine(Header);
        foreach (var row in rows)
        {
            report.Append(row.Name).Append('\t').Append(row.Category);
            foreach (var n in new long?[] { row.Bytes, row.Entries, row.Hits, row.Misses, row.Evictions,
                         row.QueueDepth, row.InFlight, row.Processed, row.Failures })
                report.Append('\t').Append(n?.ToString(CultureInfo.InvariantCulture) ?? (registry ? "0" : ""));
            report.AppendLine();
        }
        return report.ToString();
    }
}
