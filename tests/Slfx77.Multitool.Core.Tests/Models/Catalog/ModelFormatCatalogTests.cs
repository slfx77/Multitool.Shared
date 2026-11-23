// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Catalog;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks static catalog correspondence, truthful optional metadata and bounded snapshots without processing
///     models.
/// </summary>
public sealed class ModelFormatCatalogTests
{
    /// <summary>
    ///     Entries retain registry order and independent capabilities even when implementations do not supply catalog
    ///     metadata.
    /// </summary>
    [Fact]
    public void CapturesRegistrationOrderAndCapabilitiesWithoutProcessing()
    {
        var described = new ModelCatalogTestReader("fixture.second");
        var other = new ModelCatalogTestReader("fixture.first") { SupportsInspectionWithoutPixelDecoding = false };
        var undescribed = new ModelConversionTestReader { SupportsInspectionWithoutPixelDecoding = true };
        var opaque = new ModelOutputTestReader("fixture.opaque");
        var describedWriter = new ModelCatalogTestWriter("blend");
        var plainWriter = new ModelWriterContractTestWriter("obj");
        var resolvingWriter = new ModelFidelityResolverTestWriter();
        var readers = new List<IModelSourceReader> { described, other, undescribed, opaque };
        var writers = new List<IModelWriter> { describedWriter, plainWriter, resolvingWriter };
        var catalog = ModelFormatCatalog.Capture(
            new ModelSourceRegistry(readers, TestContext.Current.CancellationToken),
            new ModelWriterRegistry(writers), TestContext.Current.CancellationToken);

        readers.Clear();
        writers.Clear();
        described.FormatId = "fixture.changed";
        described.SupportsInspectionWithoutPixelDecoding = false;
        described.Metadata = new ModelSourceFormatMetadata("Changed metadata", ["revision 2"], SceneUnits.Unknown,
            "Changed policy.", []);
        describedWriter.Inner.Format = "changed";

        Assert.Equal(["fixture.second", "fixture.first", "fixture.model", "fixture.opaque"],
            catalog.Readers.Select(entry => entry.FormatId));
        Assert.Equal([true, false, true, false],
            catalog.Readers.Select(entry => entry.SupportsInspectionWithoutPixelDecoding));
        Assert.Equal([true, true, false, false], catalog.Readers.Select(entry => entry.MetadataAvailable));
        Assert.Equal("Fixture model", catalog.Readers[0].Metadata!.DisplayName);
        Assert.Null(catalog.Readers[2].Metadata);
        Assert.Null(catalog.Readers[3].Metadata);
        Assert.Equal(["blend", "obj", "glb"], catalog.Writers.Select(entry => entry.Format));
        Assert.Equal([true, false, true], catalog.Writers.Select(entry => entry.SupportsResolvedFidelity));
        Assert.Equal([true, false, false], catalog.Writers.Select(entry => entry.MetadataAvailable));
        Assert.Null(catalog.Writers[1].Metadata);
        Assert.Null(catalog.Writers[2].Metadata);
        Assert.Equal(0, described.ProbeCalls);
        Assert.Equal(0, described.ReadCalls);
        Assert.Equal(0, other.ProbeCalls);
        Assert.Equal(0, other.ReadCalls);
        Assert.Empty(undescribed.Reads);
        Assert.Equal(0, opaque.ProbeCalls);
        Assert.Equal(0, opaque.ReadCalls);
        Assert.All(new[] { describedWriter.Inner, plainWriter, resolvingWriter.Inner }, writer =>
        {
            Assert.Equal(0, writer.PreflightCalls);
            Assert.Equal(0, writer.PlanCalls);
            Assert.Equal(0, writer.WriteCalls);
        });
        Assert.Equal(0, describedWriter.ResolveCalls);
        Assert.Equal(0, resolvingWriter.ResolveCalls);
    }

    /// <summary>A changed live reader or writer identity cannot claim correspondence with its original registry entry.</summary>
    /// <param name="readerMutation">Whether the reader rather than the writer changes its identity.</param>
    /// <param name="duringMetadata">Whether the change occurs inside the metadata getter after initial admission.</param>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void RejectsIdentityChangesBeforeOrDuringCapture(bool readerMutation, bool duringMetadata)
    {
        var reader = new ModelCatalogTestReader();
        var writer = new ModelCatalogTestWriter();
        var readers = new ModelSourceRegistry([reader], TestContext.Current.CancellationToken);
        var writers = new ModelWriterRegistry([writer]);
        if (readerMutation)
        {
            if (duringMetadata)
            {
                reader.OnMetadata = () =>
                {
                    reader.FormatId = "fixture.changed";
                    return reader.Metadata;
                };
            }
            else
            {
                reader.FormatId = "fixture.changed";
            }
        }
        else
        {
            if (duringMetadata)
            {
                writer.OnMetadata = () =>
                {
                    writer.Inner.Format = "changed";
                    return writer.Metadata;
                };
            }
            else
            {
                writer.Inner.Format = "changed";
            }
        }

        Assert.Throws<InvalidDataException>(() =>
            ModelFormatCatalog.Capture(readers, writers, TestContext.Current.CancellationToken));
        Assert.Equal(0, reader.ProbeCalls);
        Assert.Equal(0, reader.ReadCalls);
        Assert.Equal(0, writer.Inner.PreflightCalls);
        Assert.Equal(0, writer.Inner.PlanCalls);
        Assert.Equal(0, writer.Inner.WriteCalls);
    }

    /// <summary>
    ///     Implementing a provider but returning no metadata is an invalid adapter response, not an absent optional
    ///     capability.
    /// </summary>
    /// <param name="readerMissing">Whether the source or output provider returns null.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RejectsMissingProviderResult(bool readerMissing)
    {
        var reader = new ModelCatalogTestReader();
        var writer = new ModelCatalogTestWriter();
        if (readerMissing)
        {
            reader.OnMetadata = () => null!;
        }
        else
        {
            writer.OnMetadata = () => null!;
        }

        Assert.Throws<InvalidDataException>(() => ModelFormatCatalog.Capture(
            new ModelSourceRegistry([reader], TestContext.Current.CancellationToken), new ModelWriterRegistry([writer]),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation is observed before work and after either provider, without invoking processing methods.</summary>
    /// <param name="stage">The point where the caller requests cancellation.</param>
    [Theory]
    [InlineData("before")]
    [InlineData("reader")]
    [InlineData("writer")]
    public void CancellationStopsMetadataCapture(string stage)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var reader = new ModelCatalogTestReader();
        var writer = new ModelCatalogTestWriter();
        var readers = new ModelSourceRegistry([reader], TestContext.Current.CancellationToken);
        var writers = new ModelWriterRegistry([writer]);
        if (stage == "reader")
        {
            reader.OnMetadata = () =>
            {
                cancellation.Cancel();
                return reader.Metadata;
            };
        }
        else if (stage == "writer")
        {
            writer.OnMetadata = () =>
            {
                cancellation.Cancel();
                return writer.Metadata;
            };
        }
        else
        {
            cancellation.Cancel();
        }

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelFormatCatalog.Capture(readers, writers, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        if (stage == "before")
        {
            Assert.Equal(0, reader.MetadataCalls);
        }

        if (stage != "writer")
        {
            Assert.Equal(0, writer.MetadataCalls);
        }

        Assert.Equal(0, reader.ProbeCalls);
        Assert.Equal(0, reader.ReadCalls);
        Assert.Equal(0, writer.Inner.PreflightCalls);
        Assert.Equal(0, writer.ResolveCalls);
    }

    /// <summary>Individually legal repeated metadata cannot exceed the combined eight-MiB retained-text budget.</summary>
    [Fact]
    public void BoundsAggregateTextAcrossRegisteredWriters()
    {
        Assert.Equal(8 * 1024 * 1024, ModelFormatCatalog.MaximumRetainedTextBytes);
        var text = new string('x', ModelStaticAdmissionRule.MaximumTextLength);
        var rules = Enumerable.Range(0, 64).Select(index => new ModelStaticAdmissionRule(
            "rule/" + index.ToString(CultureInfo.InvariantCulture), text, text));
        var metadata = new ModelWriterFormatMetadata("Large metadata", rules);
        IModelWriter[] writers =
        [
            new ModelCatalogTestWriter("first", metadata), new ModelCatalogTestWriter("second", metadata),
            new ModelCatalogTestWriter("third", metadata), new ModelCatalogTestWriter("fourth", metadata)
        ];
        var readers = new ModelSourceRegistry([], TestContext.Current.CancellationToken);
        var admitted = ModelFormatCatalog.Capture(readers, new ModelWriterRegistry(writers.Take(3)),
            TestContext.Current.CancellationToken);
        Assert.Equal(3, admitted.Writers.Count);
        Assert.Throws<InvalidDataException>(() => ModelFormatCatalog.Capture(readers,
            new ModelWriterRegistry(writers), TestContext.Current.CancellationToken));
    }

    /// <summary>Empty registries remain a valid truthful catalog, while missing registries are rejected.</summary>
    [Fact]
    public void AcceptsEmptyRegistriesAndRejectsNullInputs()
    {
        var readers = new ModelSourceRegistry([], TestContext.Current.CancellationToken);
        var writers = new ModelWriterRegistry([]);
        var catalog = ModelFormatCatalog.Capture(readers, writers, TestContext.Current.CancellationToken);
        Assert.Empty(catalog.Readers);
        Assert.Empty(catalog.Writers);
        Assert.Throws<ArgumentNullException>(() =>
            ModelFormatCatalog.Capture(null!, writers, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() =>
            ModelFormatCatalog.Capture(readers, null!, TestContext.Current.CancellationToken));
    }
}
