using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Reads a written package v2 independently of the writer: raw zip entries, little-endian streams and the
///     manifest JSON.
/// </summary>
internal sealed class BlendTestPackage : IDisposable
{
    private readonly ZipArchive _archive;

    /// <summary>Opens a package from its bytes.</summary>
    /// <param name="path">The written zip.</param>
    internal BlendTestPackage(string path)
    {
        Path = path;
        Bytes = File.ReadAllBytes(path);
        _archive = new ZipArchive(new MemoryStream(Bytes, false), ZipArchiveMode.Read);
        Manifest = JsonDocument.Parse(Read("manifest.json"));
    }

    /// <summary>The zip path.</summary>
    internal string Path { get; }

    /// <summary>The exact zip bytes.</summary>
    internal byte[] Bytes { get; }

    /// <summary>The parsed manifest.</summary>
    internal JsonDocument Manifest { get; }

    /// <summary>The manifest root object.</summary>
    internal JsonElement Root => Manifest.RootElement;

    /// <summary>Entry names in central-directory order.</summary>
    internal IReadOnlyList<string> Names => _archive.Entries.Select(entry => entry.FullName).ToList();

    /// <summary>Entries in central-directory order.</summary>
    internal IReadOnlyList<ZipArchiveEntry> Entries => _archive.Entries;

    /// <summary>The manifest text as UTF-8.</summary>
    internal string ManifestText => Encoding.UTF8.GetString(Read("manifest.json"));

    /// <summary>Releases the archive and manifest.</summary>
    public void Dispose()
    {
        Manifest.Dispose();
        _archive.Dispose();
    }

    /// <summary>The conventional stream entry name (plan §1.10).</summary>
    internal static string Stream(int mesh, int primitive, string name)
    {
        return $"streams/mesh_{mesh:D4}_prim_{primitive:D4}.{name}.bin";
    }

    /// <summary>Whether an entry exists.</summary>
    internal bool Has(string name)
    {
        return _archive.GetEntry(name) is not null;
    }

    /// <summary>Reads one entry completely.</summary>
    internal byte[] Read(string name)
    {
        var entry = _archive.GetEntry(name);
        Assert.True(entry is not null, $"Missing package entry '{name}'. Entries: [{string.Join(", ", Names)}]");
        using var source = entry!.Open();
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>Reads a stream as little-endian singles.</summary>
    internal float[] Floats(string name)
    {
        var bytes = Read(name);
        Assert.Equal(0, bytes.Length % 4);
        var values = new float[bytes.Length / 4];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(index * 4));
        }

        return values;
    }

    /// <summary>Reads a stream as little-endian 32-bit integers.</summary>
    internal int[] Ints(string name)
    {
        var bytes = Read(name);
        Assert.Equal(0, bytes.Length % 4);
        var values = new int[bytes.Length / 4];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(index * 4));
        }

        return values;
    }

    /// <summary>Plans a document against the null-executable environment and writes its package.</summary>
    /// <param name="tree">The owning tree.</param>
    /// <param name="document">The synthetic document.</param>
    /// <param name="options">Optional conversion options.</param>
    /// <param name="name">The zip file name below the tree's output directory.</param>
    /// <returns>The readable package.</returns>
    internal static async Task<BlendTestPackage> WriteAsync(BlendTestTree tree, ModelDocument document,
        ModelConvertOptions? options = null, string name = "package.zip")
    {
        var writer = BlendTestWriter.Create(tree);
        var environment = await BlendTestWriter.NullEnvironmentAsync(writer);
        var plan = writer.Plan(document, environment, options ?? BlendTestWriter.Options(),
            TestContext.Current.CancellationToken);
        return await WriteAsync(plan, System.IO.Path.Combine(tree.OutputDirectory, name));
    }

    /// <summary>Writes an already admitted plan's package through the writer's static package entry point.</summary>
    /// <param name="plan">A plan produced by <see cref="ModelBlendWriter.Plan" />.</param>
    /// <param name="path">The fully qualified destination zip, which must not exist.</param>
    /// <returns>The readable package.</returns>
    internal static async Task<BlendTestPackage> WriteAsync(ModelWritePlan plan, string path)
    {
        await ModelBlendWriter.WritePackageAsync(plan, path, TestContext.Current.CancellationToken);
        return new BlendTestPackage(path);
    }
}
