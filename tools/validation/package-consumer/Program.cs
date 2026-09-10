using System.Text.Json;
using System.Text;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Settings;
using Slfx77.Multitool.Media.Models;

namespace Slfx77.Multitool.PackageConsumer;

/// <summary>Verifies browsing, selection, settings, and GLB behavior through exact package references.</summary>
internal static class Program
{
    /// <summary>Runs fourteen acceptance checks in a new output directory and writes a JSON receipt.</summary>
    /// <param name="args">One output directory for synthetic sources, settings, and GLB files.</param>
    /// <returns>A task completed when every check has passed and the receipt is written.</returns>
    /// <exception cref="InvalidOperationException">The argument count or an acceptance condition is invalid.</exception>
    /// <exception cref="IOException">An input or output cannot be read or written.</exception>
    private static async Task Main(string[] args)
    {
        var outputRoot = Path.GetFullPath(args.Single());
        Directory.CreateDirectory(outputRoot);
        var first = Directory.CreateDirectory(Path.Combine(outputRoot, "first")).FullName;
        var second = Directory.CreateDirectory(Path.Combine(outputRoot, "second")).FullName;
        await File.WriteAllTextAsync(Path.Combine(first, "asset.txt"), "retained source payload");
        await using var browser = new BrowserSession();
        await browser.ReplaceAsync(new FolderAssetSource(first));
        await using var retained = browser.AcquireCurrent()!;
        var original = retained.Snapshot;
        var entries = new List<AssetEntry>();
        await foreach (var entry in original.Source.EnumerateAsync()) entries.Add(entry);
        Require(entries.Count == 1, "Folder metadata enumeration");
        await browser.ReplaceAsync(new FolderAssetSource(second));
        Require(original.CancellationToken.IsCancellationRequested && !browser.IsCurrent(original), "Source retirement cancellation");
        await using (var stream = await original.Source.OpenReadAsync(entries[0].Reference))
        using (var reader = new StreamReader(stream))
            Require(await reader.ReadToEndAsync() == "retained source payload", "Leased original source remains readable");
        Require(AssetPath.Normalize("./textures//skin.dds") == "textures/skin.dds", "Relative path normalization");
        try { AssetPath.Normalize("./C:/outside"); throw new Exception("Rooted path unexpectedly succeeded"); }
        catch (ArgumentException) { }
        var selection = new AssetSelection("consumer", StringComparer.InvariantCulture);
        selection.SetSelected("tex\u00adtures/skin.dds", false);
        selection.SetSelected("textures", true);
        Require(selection.IsSelected("tex\u00adtures/skin.dds"), "Linguistically equivalent subtree replacement");
        selection.SetSelected("textures/skin.dds", false);
        selection.SetSelected("\u00ad", true);
        Require(selection.IsSelected("textures/skin.dds"), "Comparer-equivalent root replacement");
        using (var preferences = new PreferencesStore(Path.Combine(outputRoot, "preferences.json")))
        {
            await preferences.SaveAsync(new ApplicationPreferences(ThemeMode.Dark, "en-US"));
            Require(await preferences.LoadAsync() == new ApplicationPreferences(ThemeMode.Dark, "en-US"), "Preferences round trip");
        }
        var model = ModelRoot.ParseGLB(CreateGlb("""
            {"asset":{"version":"2.0"},"scene":0,"scenes":[{"nodes":[0]}],
             "nodes":[{"name":"root","children":[1],"extras":{"nativeValue":73}},
                      {"name":"child","translation":[1,2,3]}]}
            """));
        var document = new GltfDocument(model, "package-consumer", "synthetic hierarchy", GltfExportIntent.Viewer);
        var bytes = GltfExporter.Encode(document);
        using var encoded = new MemoryStream(bytes);
        var roundTrip = ModelRoot.ReadGLB(encoded);
        Require(roundTrip.LogicalNodes.Count == 2, "GLB hierarchy round trip");
        Require(roundTrip.LogicalNodes[0].Extras!["nativeValue"]!.GetValue<int>() == 73, "GLB native metadata round trip");
        Require(roundTrip.LogicalNodes[1].VisualParent == roundTrip.LogicalNodes[0], "GLB parent relationship");
        var destination = GltfExporter.Save(document, outputRoot, "document");
        Require(File.Exists(destination), "Atomic GLB save");
        try { GltfExporter.Save(document, outputRoot, "document"); throw new Exception("Overwrite unexpectedly succeeded"); }
        catch (IOException) { }
        try { GltfExporter.Encode(document, new CancellationToken(true)); throw new Exception("Canceled encoding unexpectedly succeeded"); }
        catch (OperationCanceledException) { }
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            Passed = true,
            CoreAssembly = typeof(BrowserSession).Assembly.GetName().Version?.ToString(),
            MediaAssembly = typeof(GltfExporter).Assembly.GetName().Version?.ToString(),
            SourceEntries = entries.Count,
            GltfNodes = roundTrip.LogicalNodes.Count,
            GlbBytes = bytes.Length,
            Checks = 14
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Stops package acceptance with the failed check's name when its condition is false.</summary>
    /// <param name="condition">The acceptance condition that must hold.</param>
    /// <param name="name">The check description included in the failure exception.</param>
    /// <exception cref="InvalidOperationException">The condition is false.</exception>
    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }

    /// <summary>Wraps UTF-8 JSON in a version-two GLB with a four-byte-aligned JSON chunk and no binary buffer.</summary>
    /// <param name="sourceJson">The glTF JSON document used by the package round-trip checks.</param>
    /// <returns>The complete GLB header, JSON chunk header, payload, and space padding.</returns>
    private static byte[] CreateGlb(string sourceJson)
    {
        var json = Encoding.UTF8.GetBytes(sourceJson);
        var padded = (json.Length + 3) & ~3;
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true);
        writer.Write(0x46546c67); writer.Write(2); writer.Write(20 + padded);
        writer.Write(padded); writer.Write(0x4e4f534a); writer.Write(json);
        for (var i = json.Length; i < padded; i++) writer.Write((byte)' ');
        writer.Flush();
        return buffer.ToArray();
    }
}
