// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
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
            if (!entry.Path.StartsWith("metadata/fidelity-", StringComparison.Ordinal))
            {
                continue;
            }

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
                stream.WriteAsync(new[] { (byte)value, (byte)(value >> 8) }, ct), false));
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
        await transport.Entries.Single(entry => entry.Path == BlenderPackageSourceSnapshot.EntryName)
            .Write(retained, token);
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
        layout = layout with
        {
            Manifest = layout.Manifest with
            {
                Fidelity =
                [
                    new BlenderPackageFidelityManifest(
                        new BlenderPackageTargetManifest("Document", null, null, null), "source", false, "Exact",
                        "retained",
                        new string('x', BlenderPackageSourceSnapshot.MaximumJsonBytes), null, null, null, null)
                ]
            }
        };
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
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ModelBlendWriter.MeasurePackageAsync(plan, cancellation.Token));
    }

    /// <summary>A callback cannot shift its measured logical range into its neighbour during the actual packed write.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task ChangedLogicalStreamLengthRefusesBeforeFollowingRange(int actualBytes)
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        var writes = 0;
        var followingWrites = 0;
        var changing = new BlenderPackageEntry("streams/changing.bin", (stream, ct) =>
            stream.WriteAsync(new byte[++writes == 1 ? 2 : actualBytes], ct), false);
        var following = new BlenderPackageEntry("streams/following.bin", (stream, ct) =>
        {
            followingWrites++;
            return stream.WriteAsync(new byte[] { 91 }, ct);
        }, false);
        layout = layout with { Streams = [layout.Streams[0], changing, following] };
        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        using var packed = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() => transport.Entries
            .Single(entry => entry.Path == BlenderPackageTransport.PackedPath).Write(packed, token).AsTask());
        Assert.Equal(1, followingWrites); // Counting only; no following bytes were published.
        Assert.Equal(actualBytes < 2 ? actualBytes : 0, packed.Length);
    }

    /// <summary>Physical entries enforce exact lengths without owning or closing the borrowed destination.</summary>
    [Fact]
    public async Task PhysicalMeasuredWriteRefusesShortAndExcessBytes()
    {
        var token = TestContext.Current.CancellationToken;
        using var destination = new MemoryStream();
        using (var measured = new BlenderPackageMeasuredWriteStream(destination, 2, token))
        {
            measured.WriteByte(7);
            Assert.Throws<InvalidDataException>(measured.VerifyComplete);
            await measured.WriteAsync(new byte[] { 8 }, token);
            measured.VerifyComplete();
            Assert.Throws<InvalidDataException>(() => measured.WriteByte(9));
        }

        Assert.Equal(new byte[] { 7, 8 }, destination.ToArray());
        Assert.True(destination.CanWrite);
    }

    /// <summary>Small admitted packages keep the existing manifest version and ordinary archive layout.</summary>
    [Fact]
    public async Task OrdinaryAdmittedLayoutDoesNotSelectTransport()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        Assert.Null(await BlenderPackageTransport.RequiredAsync(layout, token, null));
        Assert.InRange(layout.Manifest.PackageVersion, 2, 18);
    }

    /// <summary>Original-sized material/image provenance cannot overflow the remaining header after other rows are paged.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LargeMaterialAndImageHeadersRetainExactOrderedRows(bool largeMaterials, bool largeImages)
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.WithMaterial(new SceneMaterial("material", Vector4.One));
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        var layout = BlenderPackageManifestBuilder.Build(
            BlenderPackageRequest.FromPlan(plan, [BlenderPackageImagePacking.Original]), token);
        var provenance = new string('x', 1200);
        var materials = Enumerable.Range(0, largeMaterials ? 3428 : 1).Select(index => layout.Manifest.Materials[0] with
        {
            Name = "material-" + index,
            Extras = "{\"source\":\"" + provenance + "\",\"ordinal\":" + index.ToString(CultureInfo.InvariantCulture) +
                     "}"
        }).ToArray();
        var images = Enumerable.Range(0, largeImages ? 4600 : 1).Select(index => layout.Manifest.Images[0] with
        {
            Name = "image-" + index,
            Extras = "{\"source\":\"" + provenance + "\",\"ordinal\":" + index.ToString(CultureInfo.InvariantCulture) +
                     "}"
        }).ToArray();
        layout = layout with { Manifest = layout.Manifest with { Materials = materials, Images = images } };
        var oldHeader = layout.Manifest with { Meshes = [], Fidelity = [] };
        using (var bounded = new BlenderPackageCountingStream(BlenderPackageSourceSnapshot.MaximumJsonBytes, token))
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => JsonSerializer.SerializeAsync(bounded, oldHeader,
                BlenderPackageJsonContext.Default.BlenderPackageManifest, token));
        }

        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        Assert.InRange(transport.Measurement.ManifestBytes, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes);
        var materialIndex = 0;
        var imageIndex = 0;
        foreach (var entry in transport.Entries)
        {
            var materialPage = entry.Path.StartsWith("metadata/materials-", StringComparison.Ordinal);
            var imagePage = entry.Path.StartsWith("metadata/images-", StringComparison.Ordinal);
            if (!materialPage && !imagePage)
            {
                continue;
            }

            using var bytes = new MemoryStream();
            await entry.Write(bytes, token);
            Assert.InRange(bytes.Length, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes);
            using var page = JsonDocument.Parse(bytes.ToArray());
            foreach (var row in page.RootElement.GetProperty(materialPage ? "materials" : "images").EnumerateArray())
            {
                var expected = materialPage
                    ? JsonSerializer.Serialize(materials[materialIndex++],
                        BlenderPackageJsonContext.Default.BlenderPackageMaterialManifest)
                    : JsonSerializer.Serialize(images[imageIndex++],
                        BlenderPackageJsonContext.Default.BlenderPackageImageManifest);
                Assert.Equal(expected, row.GetRawText());
            }
        }

        Assert.Equal(materials.Length, materialIndex);
        Assert.Equal(images.Length, imageIndex);
    }

    /// <summary>Remaining scene metadata uses the same ordered bounded pages, including a two-collection overflow.</summary>
    [Theory]
    [InlineData("nativeStates")]
    [InlineData("scenes")]
    [InlineData("layerSets")]
    [InlineData("samplers")]
    [InlineData("cameras")]
    [InlineData("nativeStates+scenes")]
    public async Task LargeRemainingMetadataArraysRetainExactRowsAndInlineNativeGraph(string section)
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        var text = new string('x', 1200);
        var payload = "{\"source\":\"" + text + "\",\"negative\":-0.0,\"small\":1.2345678901234567e-12}";
        var context = BlenderPackageJsonContext.Default;
        var expected = new Dictionary<string, (int Count, Func<int, string> Row)>();
        if (section.Contains("nativeStates", StringComparison.Ordinal))
        {
            var rows = Enumerable.Range(0, 3600).Select(index => new BlenderPackageNativeStateManifest(
                new BlenderPackageTargetManifest("Document", null, null, null), "original-" + index,
                1, payload, null, false, 0)).ToArray();
            layout = layout with { Manifest = layout.Manifest with { NativeStates = rows } };
            expected.Add("nativeStates",
                (rows.Length,
                    index => JsonSerializer.Serialize(rows[index], context.BlenderPackageNativeStateManifest)));
        }

        if (section.Contains("scenes", StringComparison.Ordinal))
        {
            var rows = Enumerable.Range(0, 3600)
                .Select(index => new BlenderPackageSceneManifest("scene-" + index, [0], payload)).ToArray();
            layout = layout with { Manifest = layout.Manifest with { Scenes = rows } };
            expected.Add("scenes",
                (rows.Length, index => JsonSerializer.Serialize(rows[index], context.BlenderPackageSceneManifest)));
        }

        if (section == "layerSets")
        {
            var rows = Enumerable.Range(0, 3600).Select(index =>
                new BlenderPackageLayerSetManifest("layer-" + index, text, [0, 0], true, null, "original")).ToArray();
            layout = layout with { Manifest = layout.Manifest with { LayerSets = rows } };
            expected.Add(section,
                (rows.Length, index => JsonSerializer.Serialize(rows[index], context.BlenderPackageLayerSetManifest)));
        }

        if (section == "samplers")
        {
            var rows = Enumerable.Range(0, 50000).Select(index => new BlenderPackageSamplerManifest(
                index % 2 == 0 ? "Repeat" : "Clamp", "Repeat", "Linear", "Linear", false)).ToArray();
            layout = layout with { Manifest = layout.Manifest with { Samplers = rows } };
            expected.Add(section,
                (rows.Length, index => JsonSerializer.Serialize(rows[index], context.BlenderPackageSamplerManifest)));
        }

        if (section == "cameras")
        {
            var rows = Enumerable.Range(0, 3600).Select(index => new BlenderPackageCameraManifest("camera-" + index,
                    new BlenderPackagePerspectiveCameraManifest(0.9, 0.01, null, null, null), null, null, payload))
                .ToArray();
            layout = layout with { Manifest = layout.Manifest with { Cameras = rows } };
            expected.Add(section,
                (rows.Length, index => JsonSerializer.Serialize(rows[index], context.BlenderPackageCameraManifest)));
        }

        var transport = await BlenderPackageTransport.CreateAsync(layout, token);
        Assert.True(transport.Measurement.SemanticManifestBytes > BlenderPackageSourceSnapshot.MaximumJsonBytes);
        Assert.InRange(transport.Measurement.ManifestBytes, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes);
        var ordinals = expected.Keys.ToDictionary(static key => key, static _ => 0);
        foreach (var entry in transport.Entries.Where(static entry =>
                     entry.Path.StartsWith("metadata/", StringComparison.Ordinal)))
        {
            using var bytes = new MemoryStream();
            await entry.Write(bytes, token);
            Assert.InRange(bytes.Length, 1, BlenderPackageSourceSnapshot.MaximumJsonBytes);
            using var page = JsonDocument.Parse(bytes.ToArray());
            var member = page.RootElement.EnumerateObject().Single();
            if (!expected.TryGetValue(member.Name, out var source))
            {
                continue;
            }

            foreach (var row in member.Value.EnumerateArray())
            {
                Assert.Equal(source.Row(ordinals[member.Name]++), row.GetRawText());
            }
        }

        foreach (var (name, source) in expected)
        {
            Assert.Equal(source.Count, ordinals[name]);
        }

        using var headerBytes = new MemoryStream();
        await transport.Entries[0].Write(headerBytes, token);
        using var wrapper = JsonDocument.Parse(headerBytes.ToArray());
        var header = wrapper.RootElement.GetProperty("manifest");
        Assert.Equal(layout.Manifest.Nodes.Count, header.GetProperty("nodes").GetArrayLength());
        Assert.False(wrapper.RootElement.GetProperty("sections").TryGetProperty("nodes", out _));
        Assert.False(wrapper.RootElement.GetProperty("sections").TryGetProperty("animations", out _));
        Assert.Equal(transport.EntryLengths.Sum(), transport.Measurement.TotalOriginalBytes);
    }

    /// <summary>Unpaged source metadata still refuses under the same cap before any payload callback runs.</summary>
    [Fact]
    public async Task OversizedRemainingHeaderReportsExactRefusalBeforePayloadReads()
    {
        var token = TestContext.Current.CancellationToken;
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, BlendTestScenes.Minimal());
        var layout = BlenderPackageManifestBuilder.Build(BlenderPackageRequest.FromPlan(plan, []), token);
        var payloadReads = 0;
        layout = layout with
        {
            Manifest = layout.Manifest with
            {
                Extras = "{\"retained\":\"" + new string('x', BlenderPackageSourceSnapshot.MaximumJsonBytes) + "\"}"
            },
            Streams = layout.Streams.Select(entry => entry with
            {
                Write = (stream, ct) =>
                {
                    payloadReads++;
                    return entry.Write(stream, ct);
                }
            }).ToArray()
        };
        var failure =
            await Assert.ThrowsAsync<NotSupportedException>(() => BlenderPackageTransport.CreateAsync(layout, token));
        Assert.Contains("remaining header requires", failure.Message, StringComparison.Ordinal);
        Assert.Contains("unchanged limit is 4194304", failure.Message, StringComparison.Ordinal);
        Assert.Contains("Exact original collection bytes:", failure.Message, StringComparison.Ordinal);
        Assert.Contains("nodes=", failure.Message, StringComparison.Ordinal);
        Assert.Contains("animationSources=0", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, payloadReads);
    }
}
