// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Qualifies exact bounded transport counts and row/stream identity before any original-file export.</summary>
public sealed class BlendPackageTransportTests
{
    /// <summary>Large exact reports are paged without grouping, reordering or changing numeric spellings.</summary>
    [Fact]
    public async Task LargeExactRowsRoundTripInOriginalOrderUnderUnchangedCaps()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        var rows = Enumerable.Range(0, 18000).Select(index => new BlenderPackageFidelityManifest(
            new BlenderPackageTargetManifest("Primitive", 0, 0, null), "source/" + index, false,
            "Exact", "source-retained", new string('x', 128), "position", "m", 0.0005,
            index % 2 == 0 ? -0.0 : 1.2345678901234567e-12)).ToArray();
        layout = layout with { Manifest = layout.Manifest with { Fidelity = rows } };
        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        Assert.True(transport.Measurement.SemanticManifestBytes > BlenderPackageSourceSnapshot.MaximumJsonBytes);
        Assert.InRange(transport.Measurement.ManifestBytes, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes);
        Assert.All(transport.Measurement.MetadataPageBytes,
            bytes => Assert.InRange(bytes, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes));

        var observed = 0;
        for (var index = 0; index < transport.Entries.Count; index++)
        {
            var entry = transport.Entries[index];
            using var bytes = new MemoryStream();
            await entry.Write(bytes, token);
            Assert.Equal(transport.EntryLengths[index], bytes.Length);
            if (!entry.Path.StartsWith("metadata/fidelity-", StringComparison.Ordinal)) continue;
            using var page = JsonDocument.Parse(bytes.ToArray());
            foreach (var row in page.RootElement.GetProperty("fidelity").EnumerateArray())
            {
                Assert.Equal(JsonSerializer.Serialize(rows[observed],
                    BlenderPackageJsonContext.Default.BlenderPackageFidelityManifest), row.GetRawText());
                observed++;
            }
        }
        Assert.Equal(rows.Length, observed);
        Assert.Equal(transport.EntryLengths.Sum(), transport.Measurement.TotalOriginalBytes);
    }

    /// <summary>Packing removes per-stream carrier overhead without changing any original stream or source byte.</summary>
    [Fact]
    public async Task ThousandsOfLogicalStreamsRetainTheirBytesAndOrderedRanges()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        var entries = new List<BlenderPackageEntry> { layout.Streams[0] };
        for (var index = 0; index < 17000; index++)
        {
            var value = index;
            entries.Add(new BlenderPackageEntry($"streams/source_{index:D5}.bin", (stream, ct) =>
                stream.WriteAsync(new byte[] { (byte)value, (byte)(value >> 8) }, ct), false));
        }
        layout = layout with { Streams = entries };
        Assert.Throws<NotSupportedException>(() =>
            new BlenderPackageSourceSnapshot.Budget(entries.Select(static entry => entry.Path), token));
        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        Assert.Equal(17000, transport.Measurement.LogicalStreamCount);
        Assert.True(transport.Measurement.PhysicalMemberCount < 100);
        using var packed = new MemoryStream();
        await transport.Entries.Single(entry => entry.Path == BlenderPackageTransport.PackedPath).Write(packed, token);
        using var ranges = new MemoryStream();
        await transport.Entries.Single(entry => entry.Path == BlenderPackageTransport.RangePath).Write(ranges, token);
        using var table = JsonDocument.Parse(ranges.ToArray());
        var payload = packed.ToArray();
        var observed = 0;
        foreach (var range in table.RootElement.GetProperty("ranges").EnumerateArray())
        {
            Assert.Equal($"streams/source_{observed:D5}.bin", range[0].GetString());
            Assert.Equal(observed * 2, range[1].GetInt64());
            Assert.Equal(2, range[2].GetInt64());
            Assert.Equal((byte)observed, payload[observed * 2]);
            Assert.Equal((byte)(observed >> 8), payload[observed * 2 + 1]);
            observed++;
        }
        Assert.Equal(17000, observed);
        using var original = new MemoryStream();
        await layout.Streams[0].Write(original, token);
        using var retained = new MemoryStream();
        await transport.Entries.Single(entry => entry.Path == BlenderPackageSourceSnapshot.EntryName).Write(retained, token);
        Assert.Equal(original.ToArray(), retained.ToArray());
    }

    /// <summary>One oversized semantic row still fails; pagination never raises the independent JSON cap.</summary>
    [Fact]
    public async Task OversizedSingleRowFailsBeforeAnyPhysicalWrite()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        layout = layout with { Manifest = layout.Manifest with { Fidelity = [new BlenderPackageFidelityManifest(
            new BlenderPackageTargetManifest("Document", null, null, null), "source", false, "Exact", "retained",
            new string('x', BlenderPackageSourceSnapshot.MaximumJsonBytes), null, null, null, null)] } };
        await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageTransport.CreateAsync(layout, token));
    }

    /// <summary>The public prepared-plan count path creates no package and remains cancellable.</summary>
    [Fact]
    public async Task PreparedMeasurementCreatesNoOutputAndHonorsCancellation()
    {
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        Directory.CreateDirectory(tree.Root);
        var before = Directory.GetFiles(tree.Root, "*", SearchOption.AllDirectories);
        var measured = await ModelBlendWriter.MeasurePackageAsync(plan, TestContext.Current.CancellationToken);
        Assert.True(measured.SourceSnapshotBytes > 0);
        Assert.Equal(before, Directory.GetFiles(tree.Root, "*", SearchOption.AllDirectories));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ModelBlendWriter.MeasurePackageAsync(plan, cancellation.Token));
    }
}
