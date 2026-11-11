// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Pages exact semantic rows and packs existing streams without changing the source carrier's limits.</summary>
internal static class BlenderPackageTransport
{
    internal const int PackageVersion = 19;
    internal const string PackedPath = "streams/packed.bin";
    internal const string RangePath = "streams/ranges.json";
    private const int PageTargetBytes = 1024 * 1024;
    private const int ChunkBytes = 65536;

    /// <summary>One exact logical stream range; the original six-field descriptor remains authoritative.</summary>
    private sealed record Range(string Path, long Offset, long ByteLength);

    /// <summary>One ordered section page, written from the original immutable typed rows.</summary>
    private sealed record Page(string Section, string Path, int First, int Count, long ByteLength,
        Func<Stream, CancellationToken, ValueTask> Write);

    /// <summary>The admitted physical write callbacks and their exact byte lengths.</summary>
    internal sealed record Plan(BlenderPackageTransportMeasurement Measurement,
        IReadOnlyList<BlenderPackageEntry> Entries, IReadOnlyList<long> EntryLengths);

    /// <summary>Counts one existing deferred writer under its unchanged independent byte allowance.</summary>
    private static async ValueTask<long> MeasureAsync(Func<Stream, CancellationToken, ValueTask> write,
        long maximum, CancellationToken token)
    {
        using var counter = new BlenderPackageCountingStream(maximum, token);
        await write(counter, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return counter.Length;
    }

    /// <summary>Uses the existing generated serializer, including exact raw JSON and numeric converters.</summary>
    private static ValueTask WriteJsonAsync<T>(Stream destination, T value, JsonTypeInfo<T> type,
        CancellationToken token) => new(JsonSerializer.SerializeAsync(destination, value, type, token));

    /// <summary>Builds bounded page descriptions without retaining serialized row buffers.</summary>
    private static async Task AddPagesAsync<T>(List<Page> pages, string section, IReadOnlyList<T> rows,
        JsonTypeInfo<T> type, CancellationToken token)
    {
        // {"section":[]} contributes section.Length + 7 ASCII bytes.
        var overhead = section.Length + 7;
        var first = 0;
        long length = overhead;
        var count = 0;
        var pageIndex = 0;
        for (var index = 0; index < rows.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = rows[index];
            var bytes = await MeasureAsync((stream, ct) => WriteJsonAsync(stream, row, type, ct),
                BlenderPackageSourceSnapshot.MaximumJsonBytes - overhead, token).ConfigureAwait(false);
            if (count > 0 && length + 1 + bytes > PageTargetBytes)
            {
                AddPage(first, count, length);
                first = index;
                count = 0;
                length = overhead;
            }
            length += (count > 0 ? 1 : 0) + bytes;
            count++;
        }
        if (count > 0) AddPage(first, count, length);

        void AddPage(int start, int rowCount, long byteLength)
        {
            if (byteLength > BlenderPackageSourceSnapshot.MaximumJsonBytes)
                throw new NotSupportedException("A Blender semantic row exceeds the unchanged 4 MiB JSON page limit.");
            var path = "metadata/" + section + "-" + (pageIndex++).ToString("D4", CultureInfo.InvariantCulture) + ".json";
            pages.Add(new Page(section, path, start, rowCount, byteLength, async (stream, ct) =>
            {
                using var writer = new Utf8JsonWriter(stream);
                writer.WriteStartObject();
                writer.WriteStartArray(section);
                for (var ordinal = start; ordinal < start + rowCount; ordinal++)
                {
                    ct.ThrowIfCancellationRequested();
                    JsonSerializer.Serialize(writer, rows[ordinal], type);
                    // Flush each row so Utf8JsonWriter never buffers a whole page or section.
                    await writer.FlushAsync(ct).ConfigureAwait(false);
                }
                writer.WriteEndArray();
                writer.WriteEndObject();
                await writer.FlushAsync(ct).ConfigureAwait(false);
            }));
        }
    }

    /// <summary>Writes the small transport header while preserving the original semantic protocol.</summary>
    private static async ValueTask WriteManifestAsync(Stream stream, BlenderPackageManifest header,
        IReadOnlyList<Page> pages, CancellationToken token)
    {
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("packageVersion", PackageVersion);
        writer.WriteNumber("transportVersion", 1);
        writer.WritePropertyName("manifest");
        JsonSerializer.Serialize(writer, header, BlenderPackageJsonContext.Default.BlenderPackageManifest);
        await writer.FlushAsync(token).ConfigureAwait(false);
        writer.WriteStartObject("sections");
        foreach (var section in new[] { "meshes", "fidelity" })
        {
            writer.WriteStartArray(section);
            foreach (var page in pages)
            {
                if (page.Section != section) continue;
                token.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteString("path", page.Path);
                writer.WriteNumber("first", page.First);
                writer.WriteNumber("count", page.Count);
                writer.WriteNumber("byteLength", page.ByteLength);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
        }
        writer.WriteEndObject();
        writer.WriteString("streamRanges", RangePath);
        writer.WriteEndObject();
        await writer.FlushAsync(token).ConfigureAwait(false);
    }

    /// <summary>Writes exact ordered aliases; offsets refer only to the one original-byte packed member.</summary>
    private static async ValueTask WriteRangesAsync(Stream stream, IReadOnlyList<Range> ranges,
        long packedBytes, CancellationToken token)
    {
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", 1);
        writer.WriteString("path", PackedPath);
        writer.WriteNumber("byteLength", packedBytes);
        writer.WriteStartArray("ranges");
        foreach (var range in ranges)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartArray();
            writer.WriteStringValue(range.Path);
            writer.WriteNumberValue(range.Offset);
            writer.WriteNumberValue(range.ByteLength);
            writer.WriteEndArray();
            await writer.FlushAsync(token).ConfigureAwait(false);
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(token).ConfigureAwait(false);
    }

    /// <summary>Runs exact callback measurements before any package output exists; never launches Blender.</summary>
    internal static async Task<Plan> CreateAsync(BlenderPackageLayout layout, CancellationToken token,
        IProgress<ModelWriteProgress>? progress = null)
    {
        token.ThrowIfCancellationRequested();
        var original = layout.Manifest;
        var semanticBytes = await MeasureAsync((stream, ct) => WriteJsonAsync(stream, original,
            BlenderPackageJsonContext.Default.BlenderPackageManifest, ct),
            BlenderPackageSourceSnapshot.MaximumBytes, token).ConfigureAwait(false);
        var pages = new List<Page>();
        await AddPagesAsync(pages, "meshes", original.Meshes,
            BlenderPackageJsonContext.Default.BlenderPackageMeshManifest, token).ConfigureAwait(false);
        await AddPagesAsync(pages, "fidelity", original.Fidelity,
            BlenderPackageJsonContext.Default.BlenderPackageFidelityManifest, token).ConfigureAwait(false);
        var header = original with { Meshes = Array.Empty<BlenderPackageMeshManifest>(), Fidelity = Array.Empty<BlenderPackageFidelityManifest>() };
        Func<Stream, CancellationToken, ValueTask> manifestWrite = (stream, ct) => WriteManifestAsync(stream, header, pages, ct);
        var manifestBytes = await MeasureAsync(manifestWrite, BlenderPackageSourceSnapshot.MaximumJsonBytes, token).ConfigureAwait(false);

        var ranges = new List<Range>();
        var geometry = new List<BlenderPackageEntry>();
        BlenderPackageEntry? snapshot = null;
        long snapshotBytes = 0, packedBytes = 0;
        var identities = new HashSet<string>(StringComparer.Ordinal) { BlenderPackageWriter.ManifestEntryName, PackedPath, RangePath };
        foreach (var page in pages)
            if (!identities.Add(page.Path)) throw new InvalidDataException("Duplicate Blender transport page identity.");
        // Metadata counts first, then each original entry: an over-budget source is refused while counting it.
        long total = manifestBytes + pages.Sum(static page => page.ByteLength);
        RequireTotal(total);
        foreach (var entry in layout.Streams)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Path.Length > 1024 || !identities.Add(entry.Path))
                throw new InvalidDataException("Duplicate or reserved Blender stream identity.");
            var length = await MeasureAsync(entry.Write, BlenderPackageSourceSnapshot.MaximumBytes - total, token).ConfigureAwait(false);
            total += length;
            if (entry.Path == BlenderPackageSourceSnapshot.EntryName)
            {
                snapshot = entry;
                snapshotBytes = length;
            }
            else if (entry.Path.StartsWith("streams/", StringComparison.Ordinal))
            {
                ranges.Add(new Range(entry.Path, packedBytes, length));
                packedBytes += length;
                geometry.Add(entry);
            }
            else throw new InvalidDataException("Unexpected Blender transport stream path.");
        }
        if (snapshot is null) throw new InvalidDataException("The original source snapshot is required by the bounded transport.");
        Func<Stream, CancellationToken, ValueTask> rangesWrite = (stream, ct) => WriteRangesAsync(stream, ranges, packedBytes, ct);
        var rangeBytes = await MeasureAsync(rangesWrite, BlenderPackageSourceSnapshot.MaximumJsonBytes, token).ConfigureAwait(false);
        total += rangeBytes;
        RequireTotal(total);
        var imageLengths = new List<long>();
        foreach (var entry in layout.Images)
        {
            if (entry.Path.Length > 1024 || !identities.Add(entry.Path))
                throw new InvalidDataException("Duplicate or reserved Blender image identity.");
            var length = await MeasureAsync(entry.Write, BlenderPackageSourceSnapshot.MaximumBytes - total, token).ConfigureAwait(false);
            imageLengths.Add(length);
            total += length;
        }

        var entries = new List<BlenderPackageEntry>
        {
            new(BlenderPackageWriter.ManifestEntryName, manifestWrite, false), snapshot,
            new(PackedPath, async (stream, ct) =>
            {
                var primitivesDone = 0;
                foreach (var entry in geometry)
                {
                    ct.ThrowIfCancellationRequested();
                    await entry.Write(stream, ct).ConfigureAwait(false);
                    if (entry.EndsPrimitive)
                        progress?.Report(new ModelWriteProgress("package", "primitives", ++primitivesDone, layout.PrimitiveCount));
                }
            }, false),
            new(RangePath, rangesWrite, false)
        };
        var lengths = new List<long> { manifestBytes, snapshotBytes, packedBytes, rangeBytes };
        entries.AddRange(pages.Select(static page => new BlenderPackageEntry(page.Path, page.Write, false)));
        lengths.AddRange(pages.Select(static page => page.ByteLength));
        entries.AddRange(layout.Images);
        lengths.AddRange(imageLengths);
        // Keep the existing policy implementation authoritative, including its conservative name estimate.
        _ = new BlenderPackageSourceSnapshot.Budget(entries.Select(static entry => entry.Path), token);
        var chunks = lengths.Sum(static length => (length + ChunkBytes - 1) / ChunkBytes);
        var indexBound = 128L + entries.Sum(static entry => entry.Path.Length * 6L + 182) + chunks * 48;
        if (chunks > 16384 || indexBound > BlenderPackageSourceSnapshot.MaximumJsonBytes)
            throw new NotSupportedException("Blender transport preflight exceeds the unchanged carrier chunk/index allowance.");
        var measurement = new BlenderPackageTransportMeasurement(original.PackageVersion, semanticBytes, manifestBytes,
            snapshotBytes, packedBytes, imageLengths.Sum(), rangeBytes, pages.Select(static page => page.ByteLength).ToArray(),
            ranges.Count, entries.Count, chunks, indexBound, total);
        return new Plan(measurement, entries.AsReadOnly(), lengths.AsReadOnly());
    }

    /// <summary>Refuses an aggregate that cannot be retained under the existing source policy.</summary>
    private static void RequireTotal(long bytes)
    {
        if (bytes > BlenderPackageSourceSnapshot.MaximumBytes)
            throw new NotSupportedException("Blender transport preflight exceeds 128 MiB of original package bytes.");
    }
}
