using System.Security.Cryptography;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Package v2 bytes depend only on the document and options: identical writes, fixed entry order, no clock or
///     path leakage.
/// </summary>
public sealed class BlendPackageDeterminismTests
{
    private static readonly DateTimeOffset DosEpoch = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Two writes of one document are byte-identical, including the manifest.</summary>
    [Fact]
    public async Task TwoWritesOfOneDocumentAreByteIdentical()
    {
        using var tree = new BlendTestTree();
        using var first = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich(), name: "first.zip");
        using var second = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich(), name: "second.zip");
        Assert.Equal(Convert.ToHexString(SHA256.HashData(first.Bytes)),
            Convert.ToHexString(SHA256.HashData(second.Bytes)));
        Assert.Equal(first.ManifestText, second.ManifestText);
        Assert.NotEqual(first.Bytes,
            (await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Minimal(), name: "control.zip")).Bytes);
    }

    /// <summary>
    ///     The manifest and original source snapshot come first, streams follow grouped by primitive in ascending order,
    ///     images are
    ///     sorted by digest, and every entry is stored uncompressed at the DOS epoch.
    /// </summary>
    [Fact]
    public async Task EntriesAreOrderedStoredAndCarryNoTimestamps()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich());
        var names = package.Names;
        Assert.Equal("manifest.json", names[0]);
        Assert.Equal("source/model-document.json", names[1]);
        var streams = names.Where(name => name.StartsWith("streams/", StringComparison.Ordinal)).ToList();
        var images = names.Where(name => name.StartsWith("images/", StringComparison.Ordinal)).ToList();
        Assert.Equal(names.Skip(2).Take(streams.Count), streams);
        Assert.Equal(names.Skip(2 + streams.Count), images);
        var primitives = streams.Select(name => name[..name.IndexOf('.', StringComparison.Ordinal)]).ToList();
        Assert.Equal(primitives.OrderBy(name => name, StringComparer.Ordinal).ToList(), primitives);
        Assert.Equal(images.OrderBy(name => name, StringComparer.Ordinal).ToList(), images);
        Assert.All(package.Entries, entry =>
        {
            Assert.Equal(DosEpoch.DateTime, entry.LastWriteTime.DateTime);
            Assert.Equal(entry.Length, entry.CompressedLength);
        });
    }

    /// <summary>No absolute path, GUID or timestamp reaches the manifest.</summary>
    [Fact]
    public async Task ManifestCarriesNoPathsGuidsOrTimestamps()
    {
        using var tree = new BlendTestTree();
        using var package = await BlendTestPackage.WriteAsync(tree, BlendTestScenes.Rich());
        var text = package.ManifestText;
        Assert.DoesNotContain(tree.Root, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar), text,
            StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotMatch(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", text);
        Assert.DoesNotMatch(@"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}", text);
        Assert.DoesNotContain("\"blendPath\"", text, StringComparison.Ordinal);
    }

    /// <summary>A native payload with unusual key order survives byte for byte inside the manifest.</summary>
    [Fact]
    public async Task NativePayloadKeyOrderSurvivesByteForByte()
    {
        using var tree = new BlendTestTree();
        var document = BlendTestScenes.Rich();
        using var package = await BlendTestPackage.WriteAsync(tree, document);
        var states = package.Root.GetProperty("nativeStates").EnumerateArray().ToList();
        Assert.Equal(document.NativeStates.Count, states.Count);
        for (var index = 0; index < states.Count; index++)
        {
            var payload = states[index].GetProperty("payload").GetRawText();
            Assert.Equal(document.NativeStates[index].PayloadJson, payload);
            Assert.Equal("bmt.nif.block", states[index].GetProperty("kind").GetString());
            Assert.Equal(1, states[index].GetProperty("version").GetInt32());
        }

        Assert.Contains("{\"z\":1,\"a\":[1,2],\"m\":{\"y\":true,\"b\":null,\"s\":\"\\u00e9\"}}", package.ManifestText,
            StringComparison.Ordinal);
    }

    /// <summary>Writing into an existing path fails closed before any entry is emitted, leaving the prior bytes untouched.</summary>
    [Fact]
    public async Task PackageWriteNeverOverwritesAnExistingFile()
    {
        using var tree = new BlendTestTree();
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var plan = writer.Plan(BlendTestScenes.Minimal(), environment, BlendTestWriter.Options(),
            TestContext.Current.CancellationToken);
        var path = Path.Combine(tree.OutputDirectory, "existing.zip");
        await File.WriteAllTextAsync(path, "prior", TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() =>
            ModelBlendWriter.WritePackageAsync(plan, path, TestContext.Current.CancellationToken));
        Assert.Equal("prior", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }
}
