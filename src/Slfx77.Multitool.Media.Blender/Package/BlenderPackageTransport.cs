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
        CancellationToken token)
    {
        return new(JsonSerializer.SerializeAsync(destination, value, type, token));
    }

    /// <summary>Counts a remaining typed array exactly, without decoding or retaining its serialized rows.</summary>
    private static async Task<long> MeasureRowsAsync<T>(IReadOnlyList<T>? rows, JsonTypeInfo<T> type,
        CancellationToken token)
    {
        if (rows is null)
        {
            return 0; // Omitted optional member, distinct from an empty array.
        }

        long bytes = 2;
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            if (index > 0)
            {
                bytes++;
            }

            bytes += await MeasureAsync((stream, ct) => WriteJsonAsync(stream, row, type, ct),
                BlenderPackageSourceSnapshot.MaximumBytes - bytes, token).ConfigureAwait(false);
        }

        return bytes;
    }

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
        var rowLengths = new long[rows.Count];
        for (var index = 0; index < rows.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = rows[index];
            var bytes = await MeasureAsync((stream, ct) => WriteJsonAsync(stream, row, type, ct),
                BlenderPackageSourceSnapshot.MaximumJsonBytes - overhead, token).ConfigureAwait(false);
            rowLengths[index] = bytes;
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

        if (count > 0)
        {
            AddPage(first, count, length);
        }

        void AddPage(int start, int rowCount, long byteLength)
        {
            if (byteLength > BlenderPackageSourceSnapshot.MaximumJsonBytes)
            {
                throw new NotSupportedException("A Blender semantic row exceeds the unchanged 4 MiB JSON page limit.");
            }

            var path = "metadata/" + section + "-" + (pageIndex++).ToString("D4", CultureInfo.InvariantCulture) +
                       ".json";
            pages.Add(new Page(section, path, start, rowCount, byteLength, async (stream, ct) =>
            {
                // Serialize each original row directly through its exact measured allowance;
                // neither a row nor a whole page is first expanded into a JSON buffer.
                await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes("{\"" + section + "\":["), ct)
                    .ConfigureAwait(false);
                for (var ordinal = start; ordinal < start + rowCount; ordinal++)
                {
                    ct.ThrowIfCancellationRequested();
                    if (ordinal > start)
                    {
                        stream.WriteByte((byte)',');
                    }

                    using var measured = new BlenderPackageMeasuredWriteStream(stream, rowLengths[ordinal], ct);
                    await WriteJsonAsync(measured, rows[ordinal], type, ct).ConfigureAwait(false);
                    measured.VerifyComplete();
                }

                await stream.WriteAsync("]}"u8.ToArray(), ct).ConfigureAwait(false);
            }));
        }
    }

    /// <summary>Writes the small transport header while preserving the original semantic protocol.</summary>
    private static async ValueTask WriteManifestAsync(Stream stream, BlenderPackageManifest header,
        IReadOnlyList<Page> pages, CancellationToken token)
    {
        await stream.WriteAsync("{\"packageVersion\":19,\"transportVersion\":1,\"manifest\":"u8.ToArray(), token)
            .ConfigureAwait(false);
        await WriteJsonAsync(stream, header, BlenderPackageJsonContext.Default.BlenderPackageManifest, token)
            .ConfigureAwait(false);
        await stream.WriteAsync(",\"sections\":"u8.ToArray(), token).ConfigureAwait(false);
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        foreach (var section in new[]
                 {
                     "meshes", "fidelity", "materials", "images", "nativeStates", "scenes", "layerSets", "samplers",
                     "cameras"
                 })
        {
            if (section is not ("meshes" or "fidelity") && !pages.Any(page => page.Section == section))
            {
                continue;
            }

            writer.WriteStartArray(section);
            foreach (var page in pages)
            {
                if (page.Section != section)
                {
                    continue;
                }

                token.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteString("path", page.Path);
                writer.WriteNumber("first", page.First);
                writer.WriteNumber("count", page.Count);
                writer.WriteNumber("byteLength", page.ByteLength);
                writer.WriteEndObject();
                await writer.FlushAsync(token).ConfigureAwait(false);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
        await writer.FlushAsync(token).ConfigureAwait(false);
        await stream.WriteAsync(",\"streamRanges\":\"streams/ranges.json\"}"u8.ToArray(), token).ConfigureAwait(false);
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

    /// <summary>Uses the ordinary byte-identical layout whenever its original limits admit it.</summary>
    internal static async Task<Plan?> RequiredAsync(BlenderPackageLayout layout, CancellationToken token,
        IProgress<ModelWriteProgress>? progress)
    {
        var paths = new[] { BlenderPackageWriter.ManifestEntryName }
            .Concat(layout.Streams.Select(static entry => entry.Path))
            .Concat(layout.Images.Select(static entry => entry.Path)).ToArray();
        try
        {
            var budget = new BlenderPackageSourceSnapshot.Budget(paths, token);
            await MeasureAsync((stream, ct) => WriteJsonAsync(stream, layout.Manifest,
                    BlenderPackageJsonContext.Default.BlenderPackageManifest, ct),
                BlenderPackageSourceSnapshot.MaximumJsonBytes, token).ConfigureAwait(false);
            // For an aggregate admitted by the existing 128 MiB cap, ceil-per-entry chunk counts
            // are at most total/64KiB plus member count. Only the narrow uncertain index case
            // needs original payload counting before ordinary output; most small packages do not.
            var maximumChunks = Math.Min(16384L, BlenderPackageSourceSnapshot.MaximumBytes / ChunkBytes + paths.Length);
            var maximumIndex = 128L + paths.Sum(static path => path.Length * 6L + 182) + maximumChunks * 48;
            if (maximumIndex > BlenderPackageSourceSnapshot.MaximumJsonBytes)
            {
                using (var bounded = budget.Borrow(Stream.Null, token, BlenderPackageSourceSnapshot.MaximumJsonBytes))
                {
                    await WriteJsonAsync(bounded, layout.Manifest,
                        BlenderPackageJsonContext.Default.BlenderPackageManifest, token).ConfigureAwait(false);
                }

                foreach (var entry in layout.Streams.Concat(layout.Images))
                {
                    using var bounded = budget.Borrow(Stream.Null, token);
                    await entry.Write(bounded, token).ConfigureAwait(false);
                }
            }

            return null;
        }
        catch (NotSupportedException)
        {
            // Only a failed existing allowance selects transport. Its exact preflight still
            // has to prove every unchanged physical/JSON/aggregate allowance before writing.
            return await CreateAsync(layout, token, progress).ConfigureAwait(false);
        }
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
        var header = original with
        {
            Meshes = Array.Empty<BlenderPackageMeshManifest>(),
            Fidelity = Array.Empty<BlenderPackageFidelityManifest>()
        };
        Func<Stream, CancellationToken, ValueTask> manifestWrite = (stream, ct) =>
            WriteManifestAsync(stream, header, pages, ct);
        var inlineHeaderBytes = await MeasureAsync(manifestWrite, BlenderPackageSourceSnapshot.MaximumBytes, token)
            .ConfigureAwait(false);
        var manifestBytes = inlineHeaderBytes;
        if (manifestBytes > BlenderPackageSourceSnapshot.MaximumJsonBytes)
        {
            // Original L1 also has thousands of full material and image provenance rows.
            // Page those exact rows only when the mesh/fidelity header still exceeds its limit.
            await AddPagesAsync(pages, "materials", original.Materials,
                BlenderPackageJsonContext.Default.BlenderPackageMaterialManifest, token).ConfigureAwait(false);
            await AddPagesAsync(pages, "images", original.Images,
                BlenderPackageJsonContext.Default.BlenderPackageImageManifest, token).ConfigureAwait(false);
            header = header with
            {
                Materials = Array.Empty<BlenderPackageMaterialManifest>(),
                Images = Array.Empty<BlenderPackageImageManifest>()
            };
            manifestBytes = await MeasureAsync(manifestWrite, BlenderPackageSourceSnapshot.MaximumBytes, token)
                .ConfigureAwait(false);
        }

        if (manifestBytes > BlenderPackageSourceSnapshot.MaximumJsonBytes)
        {
            // Diagnose every remaining collection together. Native scene rows can be large even
            // for a static document; native animation's list/identity contracts remain unchanged.
            var context = BlenderPackageJsonContext.Default;
            var sizes = new (string Name, long Bytes)[]
            {
                ("nativeStates",
                    await MeasureRowsAsync(original.NativeStates, context.BlenderPackageNativeStateManifest, token)
                        .ConfigureAwait(false)),
                ("scenes",
                    await MeasureRowsAsync(original.Scenes, context.BlenderPackageSceneManifest, token)
                        .ConfigureAwait(false)),
                ("layerSets",
                    await MeasureRowsAsync(original.LayerSets, context.BlenderPackageLayerSetManifest, token)
                        .ConfigureAwait(false)),
                ("samplers",
                    await MeasureRowsAsync(original.Samplers, context.BlenderPackageSamplerManifest, token)
                        .ConfigureAwait(false)),
                ("cameras",
                    await MeasureRowsAsync(original.Cameras, context.BlenderPackageCameraManifest, token)
                        .ConfigureAwait(false)),
                ("nodes",
                    await MeasureRowsAsync(original.Nodes, context.BlenderPackageNodeManifest, token)
                        .ConfigureAwait(false)),
                ("skins",
                    await MeasureRowsAsync(original.Skins, context.BlenderPackageSkinManifest, token)
                        .ConfigureAwait(false)),
                ("animations",
                    await MeasureRowsAsync(original.Animations, context.BlenderPackageAnimationManifest, token)
                        .ConfigureAwait(false)),
                ("animationSources",
                    await MeasureRowsAsync(original.AnimationSources, context.BlenderPackageAnimationSourceManifest,
                        token).ConfigureAwait(false))
            };
            foreach (var size in sizes)
            {
                progress?.Report(new ModelWriteProgress("package/header/" + size.Name, "bytes", size.Bytes));
            }

            // Only these metadata arrays have existing iteration/index-only consumers. Select
            // their largest exact payloads first, and stop as soon as the original cap admits it.
            foreach (var size in sizes.Take(5).Where(static size => size.Bytes > 2)
                         .OrderByDescending(static size => size.Bytes))
            {
                switch (size.Name)
                {
                    case "nativeStates":
                        await AddPagesAsync(pages, size.Name, original.NativeStates,
                            context.BlenderPackageNativeStateManifest, token).ConfigureAwait(false);
                        header = header with { NativeStates = [] };
                        break;
                    case "scenes":
                        await AddPagesAsync(pages, size.Name, original.Scenes, context.BlenderPackageSceneManifest,
                            token).ConfigureAwait(false);
                        header = header with { Scenes = [] };
                        break;
                    case "layerSets":
                        await AddPagesAsync(pages, size.Name, original.LayerSets,
                            context.BlenderPackageLayerSetManifest, token).ConfigureAwait(false);
                        header = header with { LayerSets = [] };
                        break;
                    case "samplers":
                        await AddPagesAsync(pages, size.Name, original.Samplers, context.BlenderPackageSamplerManifest,
                            token).ConfigureAwait(false);
                        header = header with { Samplers = [] };
                        break;
                    case "cameras":
                        await AddPagesAsync(pages, size.Name, original.Cameras!, context.BlenderPackageCameraManifest,
                            token).ConfigureAwait(false);
                        header = header with { Cameras = [] };
                        break;
                }

                manifestBytes = await MeasureAsync(manifestWrite, BlenderPackageSourceSnapshot.MaximumBytes, token)
                    .ConfigureAwait(false);
                if (manifestBytes <= BlenderPackageSourceSnapshot.MaximumJsonBytes)
                {
                    break;
                }
            }

            if (manifestBytes > BlenderPackageSourceSnapshot.MaximumJsonBytes)
            {
                throw new NotSupportedException(
                    $"Blender transport remaining header requires {manifestBytes} bytes; the unchanged limit is {BlenderPackageSourceSnapshot.MaximumJsonBytes} bytes. " +
                    "Exact original collection bytes: " + string.Join(", ",
                        sizes.Select(static size =>
                            size.Name + "=" + size.Bytes.ToString(CultureInfo.InvariantCulture))) +
                    ". Nodes, skins, animation arrays and scalar document declarations remain inline; no metadata was dropped.");
            }
        }

        var ranges = new List<Range>();
        var geometry = new List<BlenderPackageEntry>();
        BlenderPackageEntry? snapshot = null;
        long snapshotBytes = 0, packedBytes = 0, logicalSnapshotBytes = 0;
        var identities = new HashSet<string>(StringComparer.Ordinal)
            { BlenderPackageWriter.ManifestEntryName, PackedPath, RangePath };
        foreach (var page in pages)
        {
            if (!identities.Add(page.Path))
            {
                throw new InvalidDataException("Duplicate Blender transport page identity.");
            }
        }

        // Metadata counts first, then each original entry: an over-budget source is refused while counting it.
        long total = manifestBytes + pages.Sum(static page => page.ByteLength);
        RequireTotal(total);
        foreach (var entry in layout.Streams)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Path.Length > 1024 || !identities.Add(entry.Path))
            {
                throw new InvalidDataException("Duplicate or reserved Blender stream identity.");
            }

            if (entry.Path == BlenderPackageSourceSnapshot.EntryName)
            {
                snapshot = entry;
                continue; // Count source last so its remaining physical allowance includes all other entries.
            }

            var length = await MeasureAsync(entry.Write, BlenderPackageSourceSnapshot.MaximumBytes - total, token)
                .ConfigureAwait(false);
            total += length;
            if (entry.Path.StartsWith("streams/", StringComparison.Ordinal))
            {
                ranges.Add(new Range(entry.Path, packedBytes, length));
                packedBytes += length;
                geometry.Add(entry);
            }
            else
            {
                throw new InvalidDataException("Unexpected Blender transport stream path.");
            }
        }

        if (snapshot is null)
        {
            throw new InvalidDataException("The original source snapshot is required by the bounded transport.");
        }

        Func<Stream, CancellationToken, ValueTask> rangesWrite = (stream, ct) =>
            WriteRangesAsync(stream, ranges, packedBytes, ct);
        var rangeBytes = await MeasureAsync(rangesWrite, BlenderPackageSourceSnapshot.MaximumJsonBytes, token)
            .ConfigureAwait(false);
        total += rangeBytes;
        RequireTotal(total);
        var imageLengths = new List<long>();
        foreach (var entry in layout.Images)
        {
            if (entry.Path.Length > 1024 || !identities.Add(entry.Path))
            {
                throw new InvalidDataException("Duplicate or reserved Blender image identity.");
            }

            var length = await MeasureAsync(entry.Write, BlenderPackageSourceSnapshot.MaximumBytes - total, token)
                .ConfigureAwait(false);
            imageLengths.Add(length);
            total += length;
        }

        if (total >= BlenderPackageSourceSnapshot.MaximumBytes)
        {
            throw new NotSupportedException(
                "Blender transport has no remaining allowance for its required source snapshot.");
        }

        BlenderPackageSourceSnapshotPlan? sourcePlan = null;
        try
        {
            snapshotBytes = await MeasureAsync(snapshot.Write,
                BlenderPackageSourceSnapshot.MaximumBytes - total, token).ConfigureAwait(false);
            logicalSnapshotBytes = snapshotBytes;
        }
        catch (NotSupportedException) when (snapshot.SourceDocument is not null)
        {
            sourcePlan = BlenderPackageSourceSnapshotPlan.Create(snapshot.SourceDocument,
                BlenderPackageSourceSnapshot.MaximumBytes - total, token);
            header = header with { SourceSnapshotSchemaVersion = 2 };
            var previousManifestBytes = manifestBytes;
            manifestBytes = await MeasureAsync(manifestWrite, BlenderPackageSourceSnapshot.MaximumJsonBytes, token)
                .ConfigureAwait(false);
            total += manifestBytes - previousManifestBytes;
            snapshotBytes = sourcePlan.PhysicalBytes;
            logicalSnapshotBytes = sourcePlan.LogicalBytes;
            foreach (var part in sourcePlan.Entries.Skip(1))
            {
                if (!identities.Add(part.Path))
                {
                    throw new InvalidDataException("Duplicate source snapshot part identity.");
                }
            }
        }

        total += snapshotBytes;
        RequireTotal(total);
        progress?.Report(new ModelWriteProgress("package/source/logical", "bytes", logicalSnapshotBytes));
        progress?.Report(new ModelWriteProgress("package/source/physical", "bytes", snapshotBytes));
        var entries = new List<BlenderPackageEntry>
        {
            new(BlenderPackageWriter.ManifestEntryName, manifestWrite, false),
            new(PackedPath, async (stream, ct) =>
            {
                var primitivesDone = layout.SnapshotPrimitiveCount;
                if (primitivesDone > 0)
                {
                    progress?.Report(new ModelWriteProgress("package", "primitives", primitivesDone,
                        layout.PrimitiveCount));
                }
                for (var index = 0; index < geometry.Count; index++)
                {
                    var entry = geometry[index];
                    ct.ThrowIfCancellationRequested();
                    using var measured = new BlenderPackageMeasuredWriteStream(stream, ranges[index].ByteLength, ct);
                    await entry.Write(measured, ct).ConfigureAwait(false);
                    measured.VerifyComplete();
                    if (entry.EndsPrimitive)
                    {
                        progress?.Report(new ModelWriteProgress("package", "primitives", ++primitivesDone,
                            layout.PrimitiveCount));
                    }
                }
            }, false),
            new(RangePath, rangesWrite, false)
        };
        var lengths = new List<long> { manifestBytes, packedBytes, rangeBytes };
        if (sourcePlan is null)
        {
            entries.Insert(1, snapshot);
            lengths.Insert(1, snapshotBytes);
        }
        else
        {
            entries.InsertRange(1, sourcePlan.Entries);
            lengths.InsertRange(1, sourcePlan.Lengths);
        }

        entries.AddRange(pages.Select(static page => new BlenderPackageEntry(page.Path, page.Write, false)));
        lengths.AddRange(pages.Select(static page => page.ByteLength));
        entries.AddRange(layout.Images);
        lengths.AddRange(imageLengths);
        // Keep the existing policy implementation authoritative, including its conservative name estimate.
        _ = new BlenderPackageSourceSnapshot.Budget(entries.Select(static entry => entry.Path), token);
        var chunks = lengths.Sum(static length => (length + ChunkBytes - 1) / ChunkBytes);
        var indexBound = 128L + entries.Sum(static entry => entry.Path.Length * 6L + 182) + chunks * 48;
        if (chunks > 16384 || indexBound > BlenderPackageSourceSnapshot.MaximumJsonBytes)
        {
            throw new NotSupportedException(
                "Blender transport preflight exceeds the unchanged carrier chunk/index allowance.");
        }

        var measurement = new BlenderPackageTransportMeasurement(original.PackageVersion, semanticBytes, manifestBytes,
            snapshotBytes, packedBytes, imageLengths.Sum(), rangeBytes,
            pages.Select(static page => page.ByteLength).ToArray(),
            ranges.Count, entries.Count, chunks, indexBound, total)
        {
            SourceSnapshotLogicalBytes = logicalSnapshotBytes,
            SourceSnapshotSchemaVersion = sourcePlan is null ? 1 : 2
        };
        return new Plan(measurement, entries.AsReadOnly(), lengths.AsReadOnly());
    }

    /// <summary>Refuses an aggregate that cannot be retained under the existing source policy.</summary>
    private static void RequireTotal(long bytes)
    {
        if (bytes > BlenderPackageSourceSnapshot.MaximumBytes)
        {
            throw new NotSupportedException("Blender transport preflight exceeds 128 MiB of original package bytes.");
        }
    }

    /// <summary>One exact logical stream range; the original six-field descriptor remains authoritative.</summary>
    private sealed record Range(string Path, long Offset, long ByteLength);

    /// <summary>One ordered section page, written from the original immutable typed rows.</summary>
    private sealed record Page(
        string Section,
        string Path,
        int First,
        int Count,
        long ByteLength,
        Func<Stream, CancellationToken, ValueTask> Write);

    /// <summary>The admitted physical write callbacks and their exact byte lengths.</summary>
    internal sealed record Plan(
        BlenderPackageTransportMeasurement Measurement,
        IReadOnlyList<BlenderPackageEntry> Entries,
        IReadOnlyList<long> EntryLengths);
}
