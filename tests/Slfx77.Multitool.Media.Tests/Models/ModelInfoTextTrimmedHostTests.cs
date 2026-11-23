using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>
///     Checks inspection text output in a host with reflection-based JSON disabled, as in a trimmed application. This
///     project sets <c>JsonSerializerIsReflectionEnabledByDefault</c> to false, so any reflection-based serializer call on
///     the formatting path throws here although it passes in the Core test host.
/// </summary>
public sealed class ModelInfoTextTrimmedHostTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("model-info-trimmed-").FullName;

    /// <summary>Removes the fixture directory.</summary>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, true);
        }
        catch (IOException)
        {
            // A leftover temporary directory does not change the result.
        }
    }

    /// <summary>A backslash-separated texture path is quoted as one field, escaped as JSON writes a string.</summary>
    [Fact]
    public async Task BackslashTextureNameIsQuotedWithoutReflection()
    {
        var file = Path.Combine(_directory, "model.mdl");
        await File.WriteAllBytesAsync(file, "MDL1"u8.ToArray(), TestContext.Current.CancellationToken);
        await using var folder = new FolderAssetSource(_directory);
        var item = ModelInputItem.File(new ModelSourceItem(folder,
            new AssetEntry(new AssetReference(folder.Id, "model.mdl"), 4, Provenance: file)), file);
        var operation = new ModelInfoOperation(new ModelSourceRegistry([new TextureNameReader()]),
            new ModelWriterRegistry([]), new ModelMemoryGate(() => new ModelMemorySample(8L * 1024 * 1024 * 1024)));
        var request = new ModelInfoRequest(item, _ => new EmptyCache(), _ => new ModelMemoryEstimate(4, 0, "fixture"));

        var result = await operation.ExecuteAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(ModelInfoStatus.Completed, result.Status);
        using var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        ModelInfoTextFormatter.Write(writer, result, false, TestContext.Current.CancellationToken);

        var row = Assert.Single(writer.ToString().Split('\n'), line => line.StartsWith("  ", StringComparison.Ordinal));
        Assert.Equal("  \"textures\\\\clutter\\\\junk\\\\tincan01.dds\" 4x4 8bpp RG BC5", row);
    }

    /// <summary>Reads the fixture signature and returns one image whose label is a Windows-style source path.</summary>
    private sealed class TextureNameReader : IModelSourceReader
    {
        /// <summary>Gets the stable texture-name fixture reader identifier used in its returned document.</summary>
        public string FormatId => "fixture.texture-name";

        /// <summary>Advertises metadata-only inspection so the text-formatting test does not require image decoding.</summary>
        public bool SupportsInspectionWithoutPixelDecoding => true;

        /// <summary>Recognizes the literal MDL1 prefix in the supplied candidate bytes without opening another source.</summary>
        /// <param name="candidate">The borrowed candidate content inspected for the four-byte signature.</param>
        /// <returns>Confirmed support with exact signature evidence, or NotAModel for any other prefix.</returns>
        public ModelProbeResult Probe(ModelSourceCandidate candidate)
        {
            return candidate.Content.StartsWith("MDL1"u8)
                ? new ModelProbeResult(ModelProbeKind.Supported, ModelProbeConfidence.Confirmed,
                    new ModelProbeEvidence(0, 4, "MDL1 content signature"))
                : ModelProbeResult.NotAModel;
        }

        /// <summary>
        ///     Consumes four input bytes and creates a metadata fixture with a Windows texture path, BC5 descriptor and one
        ///     typed coverage row.
        /// </summary>
        /// <param name="item">The source occurrence supplying document identity and coverage provenance.</param>
        /// <param name="context">The borrowed read context; its input is consumed without closing it.</param>
        /// <param name="cancellationToken">Passed to coverage construction; the preceding synchronous ReadExactly has no token.</param>
        /// <returns>A source-identified document and coverage result without decoding its declared image payload.</returns>
        public ModelReadResult Read(ModelSourceItem item, ModelReadContext context, CancellationToken cancellationToken)
        {
            Span<byte> signature = stackalloc byte[4];
            context.Input.ReadExactly(signature);
            var image = new SceneImage(@"textures\clutter\junk\tincan01.dds", new SceneImageSource("DDS",
                new SceneTextureDescriptor(4, 4, bitsPerPixel: 8, channels: SceneTextureChannels.Rg,
                    compression: "BC5"),
                new SceneImagePayload("DDS", "encoded"u8)));
            var document = new ModelDocument(FormatId, "fixture", [new SceneDefinition("scene", [0])],
                [new SceneNode("root", Matrix4x4.Identity)], [], images: [image],
                sourceIdentity: item.Reference.OccurrenceId);
            var coverage = new ModelSourceCoverage(item.Reference, "One declared block.",
                [new ModelSourceElement("block:0", "Node")],
                [new ModelSourceClassification("block:0", ModelSourceCoverageKind.Typed)], cancellationToken);
            return new ModelReadResult(document, coverage);
        }
    }

    /// <summary>A cache scope holding nothing.</summary>
    private sealed class EmptyCache : IModelReadCacheScope
    {
        /// <summary>Completes immediately because this cache fixture retains no resources to retire.</summary>
        /// <returns>An already completed cleanup operation.</returns>
        public ValueTask DisposeAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}
