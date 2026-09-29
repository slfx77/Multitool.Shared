// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Inspection;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded metadata paging, source occurrence identity and explicit unfinished writer evidence.</summary>
public sealed class ModelInfoPresentationTests
{
    private static readonly IStringCatalog English = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

    /// <summary>Identical image labels and missing mip levels preserve their original indices across page boundaries.</summary>
    [Fact]
    public void TexturePagesPreserveDuplicateNamesAndMipGaps()
    {
        var descriptor = new SceneTextureDescriptor(16, 16, mipLevels:
        [
            new SceneTextureMip(0, SceneTextureMipPresence.Authored, 16, 16),
            new SceneTextureMip(3, SceneTextureMipPresence.Missing, 2, 2)
        ]);
        var document = Document([Image("same.dds", descriptor), Image("same.dds", new SceneTextureDescriptor())]);
        var presentation = new ModelInfoPresentation(Result(document), Domain(), TestContext.Current.CancellationToken);

        var first = presentation.CreatePage(1, pageSize: 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(4, first.TotalItems);
        Assert.Equal(4, first.PageCount);
        Assert.Equal("0", Value(Assert.Single(first.Document.Sections).Properties, "Original image index"));
        var missing = presentation.CreatePage(1, 2, 1, TestContext.Current.CancellationToken);
        var mip = Assert.Single(missing.Document.Sections);
        Assert.Equal("3", Value(mip.Properties, "Original mip level"));
        Assert.Equal("Missing", Value(mip.Properties, "Declared presence"));
        Assert.DoesNotContain(mip.Properties, row => row.Name.Resolve(English) == "Compression");
        var last = presentation.CreatePage(1, 3, 1, TestContext.Current.CancellationToken);
        Assert.Equal(3, last.FirstItemIndex);
        Assert.Equal("1", Value(Assert.Single(last.Document.Sections).Properties, "Original image index"));
        Assert.Equal("same.dds", Value(last.Document.Sections[0].Properties, "Source name"));
        Assert.Equal("Unknown / not supplied", Value(last.Document.Sections[0].Properties, "Width"));
    }

    /// <summary>Membership larger than a structured document remains fully pageable, including repeated node references.</summary>
    [Fact]
    public void LargeLayerMembershipIsNotJoinedOrTruncated()
    {
        var members = Enumerable.Repeat(0, StructuredDocument.MaximumRows + 1);
        var layer = new SceneLayerSet("layer:original", "same", members, true, "source.group");
        var domain = Domain();
        var presentation = new ModelInfoPresentation(Result(Document(layers: [layer])), domain,
            TestContext.Current.CancellationToken);

        var first = presentation.CreatePage(4, pageSize: 128, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(StructuredDocument.MaximumRows + 2, first.TotalItems);
        Assert.Equal(128, first.ItemCount);
        Assert.Equal(128, first.Document.Sections.Count);
        Assert.Same(domain, first.Document.Domain);
        var last = presentation.CreatePage(4, first.PageCount - 1, 128, TestContext.Current.CancellationToken);
        Assert.Equal(2, last.ItemCount);
        Assert.Equal("65536", Value(last.Document.Sections[^1].Properties, "Member occurrence ordinal"));
        Assert.Equal("0", Value(last.Document.Sections[^1].Properties, "Original node index"));
        Assert.Equal("layer:original", Value(last.Document.Sections[^1].Properties, "Original identity"));
    }

    /// <summary>The independent census order and original occurrence survive reader classification reordering.</summary>
    [Fact]
    public void CoverageRetainsCensusOrderAndExactOccurrence()
    {
        var input = Input();
        var coverage = new ModelSourceCoverage(input.Source.Reference, "header block table",
            [new ModelSourceElement("block:9", "same"), new ModelSourceElement("block:2", "same")],
            [
                new ModelSourceClassification("block:2", ModelSourceCoverageKind.Dropped, "unsupported\nsource state"),
                new ModelSourceClassification("block:9", ModelSourceCoverageKind.NativeOnly, "native only")
            ]);
        var presentation = new ModelInfoPresentation(Result(Document(), input, coverage), Domain(),
            TestContext.Current.CancellationToken);

        var summary = presentation.CreatePage(2, pageSize: 1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(3, summary.TotalItems);
        Assert.Equal("entry#2", Value(summary.Document.Sections[0].Properties, "Source occurrence"));
        var first = presentation.CreatePage(2, 1, 1, TestContext.Current.CancellationToken);
        Assert.Equal("block:9", Value(first.Document.Sections[0].Properties, "Original identity"));
        Assert.Equal("Native only", Value(first.Document.Sections[0].Properties, "Reader disposition"));
        var last = presentation.CreatePage(2, 2, 1, TestContext.Current.CancellationToken);
        Assert.Equal("block:2", Value(last.Document.Sections[0].Properties, "Original identity"));
        Assert.Equal("unsupported\nsource state", Value(last.Document.Sections[0].Properties, "Reason"));
    }

    /// <summary>Repeated writer requests remain independent, and a located executable never becomes execution evidence.</summary>
    [Fact]
    public void WriterPagesSeparatePendingAndResolvedEvidence()
    {
        var fidelity = new ModelFidelityReport(
        [
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 0), "alpha", null, "decode.pending",
                "Needs source pixels"),
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, 1), "alpha",
                ModelFidelityOutcome.Approximated, "alpha.bound", "Measured",
                new ModelFidelityBounds("alpha", "absolute", 0.1, 0.05))
        ]);
        var environment = new ModelWriterContractTestEnvironment("blend", requiresExecutable: true,
            executablePath: Path.Combine(Path.GetTempPath(), "fixture-blender.exe"));
        ModelInfoWriterResult[] writers =
            [new("blend", fidelity, environment, null), new("blend", null, null, "unavailable\nrevision")];
        var presentation = new ModelInfoPresentation(Result(Document(), writers: writers), Domain(),
            TestContext.Current.CancellationToken);
        writers[0] = writers[1];

        Assert.Equal(0, presentation.Sections[5].WriterIndex);
        Assert.Equal(1, presentation.Sections[6].WriterIndex);
        var summary = presentation.CreatePage(5, pageSize: 1, cancellationToken: TestContext.Current.CancellationToken);
        var rows = summary.Document.Sections[0].Properties;
        Assert.Equal("Yes", Value(rows, "Executable path located"));
        Assert.Equal("Not executed or runtime-verified by source checks", Value(rows, "Execution evidence"));
        Assert.Equal("1", Value(rows, "Pending"));
        Assert.Equal("1", Value(rows, "Resolved"));
        var pending = presentation.CreatePage(5, 1, 1, TestContext.Current.CancellationToken).Document.Sections[0];
        Assert.Equal("Pending", Value(pending.Properties, "Fidelity outcome"));
        Assert.Equal("decode.pending", Value(pending.Properties, "Invariant reason code"));
        var resolved = presentation.CreatePage(5, 2, 1, TestContext.Current.CancellationToken).Document.Sections[0];
        Assert.Equal("Approximated", Value(resolved.Properties, "Fidelity outcome"));
        Assert.Equal("0.05", Value(resolved.Properties, "Established error"));
        Assert.Equal("Yes", Value(resolved.Properties, "Established error within limit"));
        var failed = presentation.CreatePage(6, cancellationToken: TestContext.Current.CancellationToken).Document
            .Sections[0];
        Assert.Equal("Unknown / not supplied", Value(failed.Properties, "Executable path located"));
        Assert.Equal("unavailable\nrevision", Value(failed.Properties, "Planning failure"));
    }

    /// <summary>Labels change language without changing source text, retirement diagnostics, or the existing domain.</summary>
    [Fact]
    public void SummaryAndPreparationRetainRawEvidenceWithoutOpeningInputs()
    {
        var source = new ModelOutputTestSource();
        var item = source.Add("same.ase", occurrence: "original#7");
        var input = ModelInputItem.ContainerEntry(item, Path.Combine(Path.GetTempPath(), "source.omt"));
        var material = SceneMaterial.FromSource("same", new SceneMaterialSource(Vector4.One, true,
            SceneLightingModel.Lambert,
            requiredPreparation: new SceneMaterialPreparationRequirement("reader.alpha",
                "Interpret {source}\nwithout guessed alpha")));
        var document = Document(materials: [material]);
        using var stream = new MemoryStream();
        var result = new ModelInfoResult(input, ModelInfoStatus.Completed, "reader\nreason",
            new ModelInfoDocument(document, TestContext.Current.CancellationToken), cleanupFailure: "retry {input}",
            unretiredInput: stream);
        var domain = Domain();
        var presentation = new ModelInfoPresentation(result, domain, TestContext.Current.CancellationToken);
        stream.Dispose();
        var summary = presentation
            .CreatePage(0, pageSize: 128, cancellationToken: TestContext.Current.CancellationToken).Document;
        var pseudo = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"), true);

        Assert.Same(domain, summary.Domain);
        Assert.Equal("original#7", Value(summary.Properties, "Source occurrence"));
        Assert.Equal("retry {input}", Value(summary.Properties, "Resource retirement failure"));
        Assert.Equal("Yes", Value(summary.Properties, "Input returned for retirement retry"));
        Assert.Equal("Unknown", Value(summary.Properties, "Unit provenance"));
        Assert.Equal("Unknown / not supplied", Value(summary.Properties, "Meters per source unit"));
        var occurrence = summary.Properties.Single(row => row.Name.Resolve(English) == "Source occurrence");
        Assert.NotEqual(occurrence.Name.Resolve(English), occurrence.Name.Resolve(pseudo));
        Assert.Equal(occurrence.Value.Resolve(English), occurrence.Value.Resolve(pseudo));
        var preparation = presentation.CreatePage(3, cancellationToken: TestContext.Current.CancellationToken).Document
            .Sections[0];
        Assert.Equal("reader.alpha", Value(preparation.Properties, "Invariant reason code"));
        Assert.Equal("Interpret {source}\nwithout guessed alpha", Value(preparation.Properties, "Reason"));
        Assert.Empty(source.Opened);
        Assert.Equal(0, source.SourceDisposals);
    }

    /// <summary>Empty pages remain explicit; invalid navigation and canceled work cannot return partial documents.</summary>
    [Fact]
    public void EmptyBoundedAndCanceledPagesHaveExplicitResults()
    {
        var result = Result(Document());
        var presentation = new ModelInfoPresentation(result, Domain(), TestContext.Current.CancellationToken);
        var empty = presentation.CreatePage(1, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(0, empty.TotalItems);
        Assert.Equal(0, empty.ItemCount);
        Assert.Equal(1, empty.PageCount);
        Assert.Empty(empty.Document.Sections);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            presentation.CreatePage(1, 1, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            presentation.CreatePage(0, pageSize: 0, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            presentation.CreatePage(0, pageSize: 129, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            presentation.CreatePage(int.MaxValue, cancellationToken: TestContext.Current.CancellationToken));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => presentation.CreatePage(0, cancellationToken: canceled.Token));
        Assert.Throws<OperationCanceledException>(() => new ModelInfoPresentation(result, Domain(), canceled.Token));
    }

    /// <summary>Supplies an existing zero-target inspection binding without owning its source markers.</summary>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 42, new object(), new object(), new object(), 0);
    }

    /// <summary>Creates minimal typed metadata, leaving encoded content and geometry outside the resulting presentation.</summary>
    private static ModelDocument Document(IEnumerable<SceneImage>? images = null,
        IEnumerable<SceneLayerSet>? layers = null,
        IEnumerable<SceneMaterial>? materials = null)
    {
        return new ModelDocument("fixture", "same", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", Matrix4x4.Identity)], [], materials, images, units: SceneUnits.Unknown,
            layerSets: layers);
    }

    /// <summary>Creates an original source image with declared metadata and no pixel payload.</summary>
    private static SceneImage Image(string name, SceneTextureDescriptor descriptor)
    {
        return new SceneImage(name,
            new SceneImageSource("DDS", descriptor, null, missingReason: "fixture metadata only"));
    }

    /// <summary>Creates an exact archive occurrence without touching the filesystem or opening the source.</summary>
    private static ModelInputItem Input()
    {
        return ModelInputItem.ContainerEntry(
            new ModelOutputTestSource().Add("models/same.ase", occurrence: "entry#2"),
            Path.Combine(Path.GetTempPath(), "source.omt"));
    }

    /// <summary>Freezes model metadata while borrowing optional independently prepared coverage and writer results.</summary>
    private static ModelInfoResult Result(ModelDocument document, ModelInputItem? input = null,
        ModelSourceCoverage? coverage = null, IReadOnlyList<ModelInfoWriterResult>? writers = null)
    {
        return new ModelInfoResult(input ?? Input(),
            ModelInfoStatus.Completed, document: new ModelInfoDocument(document, TestContext.Current.CancellationToken),
            coverage: coverage, writers: writers);
    }

    /// <summary>Resolves one uniquely labeled field for assertions without changing invariant source content.</summary>
    private static string Value(IReadOnlyList<DocumentProperty> rows, string label)
    {
        return rows.Single(row => row.Name.Resolve(English) == label).Value.Resolve(English);
    }
}
