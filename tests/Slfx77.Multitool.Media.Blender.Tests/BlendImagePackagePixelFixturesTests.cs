// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Opt-in package producer for the independent saved-file pixel probe; never launches Blender.</summary>
public sealed class BlendImagePackagePixelFixturesTests
{
    private static readonly string[] ExpectedIds =
        ["dxgi10", "legacy113", "dxgi10-stale-fallback", "bc5snorm", "rgba8snorm"];

    /// <summary>Retains literal DDS/EXR source data through current admission and original-document package writing.</summary>
    [Fact(Explicit = true)]
    public async Task ProduceLiteralPixelPackages()
    {
        var inputPath = Environment.GetEnvironmentVariable("MULTITOOL_PIXEL_INPUTS");
        var outputPath = Environment.GetEnvironmentVariable("MULTITOOL_PIXEL_PACKAGES");
        Assert.SkipWhen(string.IsNullOrWhiteSpace(inputPath) || string.IsNullOrWhiteSpace(outputPath),
            "Set MULTITOOL_PIXEL_INPUTS and a new MULTITOOL_PIXEL_PACKAGES directory.");
        Assert.NotNull(inputPath);
        Assert.NotNull(outputPath);
        Assert.True(Path.IsPathFullyQualified(inputPath) && Path.IsPathFullyQualified(outputPath));
        Assert.False(Directory.Exists(outputPath) || File.Exists(outputPath), "Preserve historical receipts.");
        Assert.InRange(new FileInfo(inputPath).Length, 1, 1024 * 1024);
        var token = TestContext.Current.CancellationToken;
        var inputBytes = await File.ReadAllBytesAsync(inputPath, token);
        using var inputs = JsonDocument.Parse(inputBytes);
        Assert.Equal("bmt.texture-package-inputs/1", inputs.RootElement.GetProperty("schema").GetString());
        var rows = inputs.RootElement.GetProperty("rows").EnumerateArray().ToArray();
        Assert.Equal(ExpectedIds,
            rows.Select(static row => row.GetProperty("id").GetString()));
        Directory.CreateDirectory(outputPath);
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment =
            ModelBlendWriter.PreflightPackage(new Dictionary<string, string>(StringComparer.Ordinal), token);
        var receipts =
            new List<(string Id, string PackagePath, string PackageHash, string OriginalPath, string OriginalHash, int
                ImageCount)>();
        string[] headerControls = [];
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            var id = row.GetProperty("id").GetString()!;
            var half = id is "dxgi10" or "legacy113" or "dxgi10-stale-fallback";
            var sourceSpace = id == "legacy113" ? "FourCC" : "DXGI";
            var sourceCode = id switch
            {
                "legacy113" => "113", "dxgi10" or "dxgi10-stale-fallback" => "10", "bc5snorm" => "84", _ => "31"
            };
            var width = id == "bc5snorm" ? 8 : 4;
            var height = id == "bc5snorm" ? 4 : 2;
            Assert.Equal(sourceSpace, row.GetProperty("formatNamespace").GetString());
            Assert.Equal(sourceCode, row.GetProperty("formatCode").GetString());
            Assert.Equal(width, row.GetProperty("width").GetInt32());
            Assert.Equal(height, row.GetProperty("height").GetInt32());
            var imageRows = row.GetProperty("images").EnumerateArray().ToArray();
            Assert.Equal(half ? 2 : 1, imageRows.Length);
            var images = new List<SceneImage>();
            for (var index = 0; index < imageRows.Length; index++)
            {
                var imageRow = imageRows[index];
                Assert.Equal(index, imageRow.GetProperty("index").GetInt32());
                var original = await ReadPayloadAsync(imageRow.GetProperty("original"), inputPath, token);
                Assert.Equal(0x20534444u, BinaryPrimitives.ReadUInt32LittleEndian(original));
                var offset = id == "legacy113" ? 128 : 148;
                Assert.Equal(uint.Parse(sourceCode, CultureInfo.InvariantCulture),
                    BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(id == "legacy113" ? 84 : 128)));
                if (half)
                {
                    AssertHalfBits(original.AsSpan(offset), index, id == "dxgi10-stale-fallback");
                }

                var bitsPerPixel = id switch { "bc5snorm" => 8, "rgba8snorm" => 32, _ => 64 };
                var descriptor = Descriptor(width, height, sourceSpace, sourceCode,
                    id == "bc5snorm" ? SceneTextureChannels.Rg : SceneTextureChannels.Rgba,
                    bitsPerPixel);
                SceneStandardImagePayload? standard = null;
                if (half)
                {
                    var alternate = await ReadPayloadAsync(imageRow.GetProperty("alternative"), inputPath, token);
                    Assert.Equal(20000630u, BinaryPrimitives.ReadUInt32LittleEndian(alternate));
                    standard = new SceneStandardImagePayload(new SceneImagePayload("exr", alternate),
                        Descriptor(width, height, "OpenEXR", "HALF", SceneTextureChannels.Rgba, 64),
                        "literal HALF storage recontainerization",
                        "T4 independent HALF_BITS/HALF_VALUES; no decoder oracle");
                }
                else
                {
                    Assert.Equal(JsonValueKind.Null, imageRow.GetProperty("alternative").ValueKind);
                }

                var source = new SceneImageSource("dds", descriptor, new SceneImagePayload("dds", original),
                    new SceneSourceLocation("synthetic:t4/" + id, "image/" + index, 0, original.Length),
                    standard);
                images.Add(new SceneImage(id + "/" + index, source));
            }

            var shape = BlendTestDocuments.Single();
            if (id == "dxgi10")
            {
                headerControls = AssertHeaderControls(images[0].Source!, token);
            }

            var document = new ModelDocument("synthetic-dds", id, shape.Scenes, shape.Nodes, shape.Meshes,
                images: images, sourceIdentity: "bmt-cut2-pixels:" + id,
                units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
            var directory = Path.Combine(outputPath, id);
            Directory.CreateDirectory(directory);
            var originalPath = Path.Combine(directory, "original.json");
            using (var originalStream = new FileStream(originalPath, FileMode.CreateNew))
            {
                ModelDocumentJsonWriter.Write(originalStream, document, token);
            }

            var originalDump = await File.ReadAllBytesAsync(originalPath, token);
            var plan = writer.Plan(document, environment, BlendTestWriter.Options(), token);
            Assert.All(plan.Fidelity.Rows.Where(static value => value.FeatureId == "nativePixels"), value =>
            {
                Assert.Equal(half ? BlendReasonCodes.ImagePixelsUnqualified : BlendReasonCodes.ImageFormatUnsupported,
                    value.ReasonCode);
                Assert.Equal(ModelFidelityOutcome.Degraded, value.Outcome);
                Assert.Null(value.Bounds);
            });
            Assert.Equal(images.Count, plan.Fidelity.Rows.Count(static value => value.FeatureId == "nativePixels"));
            var packagePath = Path.Combine(directory, "package.zip");
            await ModelBlendWriter.WritePackageAsync(plan, packagePath, token);
            using var package = new BlendTestPackage(packagePath);
            Assert.Equal(originalDump, package.Read("source/model-document.json"));
            Assert.Empty(package.Root.GetProperty("materials").EnumerateArray());
            for (var index = 0; index < images.Count; index++)
            {
                var entry = package.Root.GetProperty("images")[index];
                Assert.Equal(half ? "StandardPayload" : "Original", entry.GetProperty("packing").GetString());
                var source = images[index].Source!;
                var selected = half ? source.StandardPayload!.Payload : source.Original!;
                Assert.Equal(selected.CopyContent(), package.Read(entry.GetProperty("path").GetString()!));
                Assert.Equal(source.Original!.CopyContent(),
                    await ReadPayloadAsync(imageRows[index].GetProperty("original"), inputPath, token));
            }

            // Re-dump the same source after admission/packaging: input mutation cannot hide in a retained snapshot.
            using var unchanged = new MemoryStream();
            ModelDocumentJsonWriter.Write(unchanged, document, token);
            Assert.Equal(originalDump, unchanged.ToArray());
            receipts.Add((id, packagePath, await HashAsync(packagePath, token), originalPath,
                await HashAsync(originalPath, token), images.Count));
        }

        var assemblies = new List<(string Path, string Hash)>();
        foreach (var assembly in new[]
                 {
                     typeof(ModelBlendWriter).Assembly, typeof(ModelDocument).Assembly,
                     typeof(BlendImagePackagePixelFixturesTests).Assembly
                 })
        {
            assemblies.Add((assembly.Location, await HashAsync(assembly.Location, token)));
        }

        await WriteReceiptAsync(Path.Combine(outputPath, "producer.json"), inputPath,
            Convert.ToHexStringLower(SHA256.HashData(inputBytes)), assemblies, receipts, headerControls, token);
    }

    /// <summary>Writes the fixed evidence schema directly without reflection serialization or mutable runtime settings.</summary>
    private static async Task WriteReceiptAsync(string path, string inputPath, string inputHash,
        IReadOnlyList<(string Path, string Hash)> assemblies,
        IReadOnlyList<(string Id, string PackagePath, string PackageHash, string OriginalPath, string OriginalHash, int
            ImageCount)> rows,
        IReadOnlyList<string> headerControls, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096,
            FileOptions.Asynchronous);
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("schema", "bmt.texture-package-producer/1");
        json.WriteString("inputPath", inputPath);
        json.WriteString("inputSha256", inputHash);
        json.WriteStartArray("assemblies");
        foreach (var assembly in assemblies)
        {
            token.ThrowIfCancellationRequested();
            json.WriteStartObject();
            json.WriteString("path", assembly.Path);
            json.WriteString("sha256", assembly.Hash);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("rows");
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            json.WriteStartObject();
            json.WriteString("id", row.Id);
            json.WriteString("packagePath", row.PackagePath);
            json.WriteString("packageSha256", row.PackageHash);
            json.WriteString("originalPath", row.OriginalPath);
            json.WriteString("originalSha256", row.OriginalHash);
            json.WriteBoolean("sourceImmutable", true);
            json.WriteNumber("imageCount", row.ImageCount);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteStartArray("headerControls");
        foreach (var control in headerControls)
        {
            json.WriteStringValue(control);
        }

        json.WriteEndArray();
        json.WriteBoolean("blenderExecuted", false);
        json.WriteEndObject();
        await json.FlushAsync(token);
    }

    /// <summary>Declares the exact stored numerical lanes and alpha interpretation, independent of material sampling.</summary>
    private static SceneTextureDescriptor Descriptor(int width, int height, string space, string code,
        SceneTextureChannels channels, double bits)
    {
        return new SceneTextureDescriptor(width, height,
            pixelFormatNamespace: space, pixelFormatCode: code, channels: channels, bitsPerPixel: bits,
            colorSpace: SceneColorSpace.Linear, colorSpaceProvenance: SceneValueProvenance.Authored,
            colorSpaceEvidence: "literal synthetic stored lanes", alphaMeaning: SceneAlphaMeaning.Straight);
    }

    /// <summary>Reads one pinned tiny fixture asynchronously while retaining its directory, length and hash boundary.</summary>
    private static async Task<byte[]> ReadPayloadAsync(JsonElement entry, string inputPath, CancellationToken token)
    {
        var path = Path.GetFullPath(entry.GetProperty("path").GetString()!);
        var root = Path.GetDirectoryName(Path.GetFullPath(inputPath))! + Path.DirectorySeparatorChar;
        Assert.StartsWith(root, path, StringComparison.OrdinalIgnoreCase);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        Assert.InRange(stream.Length, 1, 65536);
        var bytes = new byte[checked((int)stream.Length)];
        await stream.ReadExactlyAsync(bytes, token);
        Assert.Equal(stream.Position, stream.Length);
        Assert.Equal(entry.GetProperty("sha256").GetString(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        Assert.Equal(entry.GetProperty("byteLength").GetInt32(), bytes.Length);
        return bytes;
    }

    /// <summary>Hashes source or assembly files without copying the complete payload into the managed heap.</summary>
    private static async Task<string> HashAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, token));
    }

    /// <summary>Exercises exact header/descriptor contradictions without generating output or inferring pixels.</summary>
    private static string[] AssertHeaderControls(SceneImageSource source, CancellationToken token)
    {
        string[] cases =
        [
            "short-row-pitch", "padded-row-pitch", "reserved-alpha-flags", "source-alpha-mismatch",
            "selected-alpha-mismatch", "selected-alpha-omitted"
        ];
        var original = source.Original!.CopyContent();
        var alternate = source.StandardPayload!;
        foreach (var name in cases)
        {
            var bytes = (byte[])original.Clone();
            var alpha = SceneAlphaMeaning.Straight;
            switch (name)
            {
                case "short-row-pitch": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 24); break;
                case "padded-row-pitch": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20), 40); break;
                case "reserved-alpha-flags": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(144), 9); break;
                case "source-alpha-mismatch": BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(144), 2); break;
                case "selected-alpha-mismatch": alpha = SceneAlphaMeaning.Premultiplied; break;
                case "selected-alpha-omitted": alpha = SceneAlphaMeaning.Unknown; break;
            }

            var selected = new SceneTextureDescriptor(4, 2, pixelFormatNamespace: "OpenEXR",
                pixelFormatCode: "HALF", channels: SceneTextureChannels.Rgba, bitsPerPixel: 64,
                colorSpace: SceneColorSpace.Linear, colorSpaceProvenance: SceneValueProvenance.Authored,
                alphaMeaning: alpha);
            var changed = new SceneImageSource("dds", source.Descriptor, new SceneImagePayload("dds", bytes),
                standardPayload: new SceneStandardImagePayload(alternate.Payload, selected, alternate.Note,
                    alternate.Evidence));
            var decision = BlendImageFormatAdmission.Select(changed, token)!.Value;
            Assert.Equal(BlenderPackageImagePacking.Original, decision.Packing);
            Assert.NotEmpty(decision.Detail);
            Assert.Equal(bytes, changed.Original!.CopyContent());
        }

        Assert.Equal(original, source.Original.CopyContent());
        return cases;
    }

    /// <summary>Checks original HALF storage against literal source words including the independent -3 mutation.</summary>
    private static void AssertHalfBits(ReadOnlySpan<byte> source, int image, bool mutated)
    {
        // Independent source-storage literals, not decoded values or the selected EXR payload.
        ushort[] literal =
        [
            0xc000, 0x0000, 0x3800, 0x3c00, 0x3c01, 0x4400, 0x7bff, 0x3400,
            0x0001, 0x0400, 0x8000, 0x0000, 0xb800, 0x4c00, 0x4000, 0x3a00,
            0x3c00, 0x3800, 0x3400, 0x3000, 0x4200, 0xbc00, 0x4400, 0x3c00,
            0x0000, 0x8001, 0x0401, 0x3800, 0x3555, 0x3c00, 0xc400, 0x0000
        ];
        if (mutated && image == 0)
        {
            literal[0] = 0xc200;
        }

        Assert.Equal(64, source.Length);
        for (var index = 0; index < literal.Length; index++)
        {
            var lane = index % 4;
            var laneOffset = lane == 0 ? 1 : -1;
            var expectedIndex = image == 1 && lane < 2 ? index + laneOffset : index;
            Assert.Equal(literal[expectedIndex], BinaryPrimitives.ReadUInt16LittleEndian(source[(index * 2)..]));
        }
    }
}
