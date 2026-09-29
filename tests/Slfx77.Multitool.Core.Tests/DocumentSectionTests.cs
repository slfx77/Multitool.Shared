using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable named groups under the existing structured-document row and localization contracts.</summary>
public sealed class DocumentSectionTests
{
    /// <summary>Sections and rows snapshot collection membership without copying immutable text or adding a source owner.</summary>
    [Fact]
    public void SectionAndDocumentCollectionsAreOwned()
    {
        var title = DocumentText.Resource("section");
        var property = Property();
        var properties = new List<DocumentProperty> { property };
        var line = DocumentText.Raw("art/missing.mesh");
        var lines = new List<DocumentText> { line };
        var section = new DocumentSection(title, properties, lines);
        DocumentSection[] sections = [section];
        var domain = Domain();
        var document = new StructuredDocument(domain, DocumentText.Raw("source"), sections: sections);
        properties.Clear();
        lines.Clear();
        sections[0] = new DocumentSection(DocumentText.Raw("replacement"), []);
        Assert.Same(domain, document.Domain);
        Assert.Same(section, Assert.Single(document.Sections));
        Assert.Same(title, section.Title);
        Assert.Same(property, Assert.Single(section.Properties));
        Assert.Same(line, Assert.Single(section.Lines));
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentProperty>)section.Properties).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentText>)section.Lines).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentSection>)document.Sections).Clear());
    }

    /// <summary>Section headers share the exact row budget with all four preexisting document groups.</summary>
    [Fact]
    public void SectionHeadersPropertiesAndLinesShareTheAggregateRowLimit()
    {
        var property = Property();
        var reference = new DocumentReference(DocumentText.Raw("unresolved"));
        var section = new DocumentSection(DocumentText.Raw("group"), [property], [DocumentText.Raw("missing art")]);
        var facts = Enumerable.Repeat(property, StructuredDocument.MaximumRows - 6);
        var document = new StructuredDocument(Domain(), DocumentText.Raw("source"), facts: facts,
            links: [reference], incoming: [reference], properties: [property], sections: [section]);
        Assert.Same(section, Assert.Single(document.Sections));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(Domain(), DocumentText.Raw("source"),
            facts: facts, links: [reference], incoming: [reference], properties: [property, property],
            sections: [section]));
    }

    /// <summary>An empty section still requires its header row and cannot bypass a full existing document budget.</summary>
    [Fact]
    public void EmptySectionHeadersStillConsumeRows()
    {
        var facts = Enumerable.Repeat(Property(), StructuredDocument.MaximumRows);
        var empty = new DocumentSection(DocumentText.Raw("empty"), []);
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(Domain(), DocumentText.Raw("source"),
            facts: facts, sections: [empty]));
    }

    /// <summary>Section construction leaves exactly one aggregate row for its required header.</summary>
    [Fact]
    public void LargestSectionFitsWithItsHeader()
    {
        var section = new DocumentSection(DocumentText.Raw("group"),
            Enumerable.Repeat(Property(), StructuredDocument.MaximumRows - 1));
        var document = new StructuredDocument(Domain(), DocumentText.Raw("source"), sections: [section]);
        Assert.Equal(StructuredDocument.MaximumRows - 1, Assert.Single(document.Sections).Properties.Count);
    }

    /// <summary>Mixed section content fills the shared budget exactly and rejects one additional line before publication.</summary>
    [Fact]
    public void PropertiesAndLinesShareTheStandaloneSectionBudget()
    {
        var properties = Enumerable.Repeat(Property(), StructuredDocument.MaximumRows - 3);
        var line = DocumentText.Raw("missing art");
        var section = new DocumentSection(DocumentText.Raw("group"), properties, [line, line]);
        var document = new StructuredDocument(Domain(), DocumentText.Raw("source"), sections: [section]);
        Assert.Equal(2, Assert.Single(document.Sections).Lines.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DocumentSection(DocumentText.Raw("group"), properties, [line, line, line]));
    }

    /// <summary>An infinite sequence of empty sections stops at the first excessive header and releases its iterator.</summary>
    [Fact]
    public void InfiniteEmptySectionsHaveBoundedEnumerationAndDisposal()
    {
        var count = 0;
        var disposed = false;
        var empty = new DocumentSection(DocumentText.Raw("empty"), []);
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(Domain(), DocumentText.Raw("source"),
            sections: Repeat(empty, () => count++, () => disposed = true)));
        Assert.Equal(StructuredDocument.MaximumRows + 1, count);
        Assert.True(disposed);
    }

    /// <summary>A standalone section also bounds lazy property producers before publication.</summary>
    [Fact]
    public void InfiniteSectionPropertiesHaveBoundedEnumerationAndDisposal()
    {
        var count = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new DocumentSection(DocumentText.Raw("group"),
            Repeat(Property(), () => count++, () => disposed = true)));
        Assert.Equal(StructuredDocument.MaximumRows, count);
        Assert.True(disposed);
    }

    /// <summary>Lazy line producers consume only the remaining section budget plus one item and are always released.</summary>
    /// <param name="propertyCount">Rows already occupied by properties before line enumeration begins.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void InfiniteSectionLinesHaveBoundedEnumerationAndDisposal(int propertyCount)
    {
        var count = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new DocumentSection(DocumentText.Raw("group"),
            Enumerable.Repeat(Property(), propertyCount),
            Repeat(DocumentText.Raw("missing art"), () => count++, () => disposed = true)));
        Assert.Equal(StructuredDocument.MaximumRows - propertyCount, count);
        Assert.True(disposed);
    }

    /// <summary>Iterator failures retain their original exception after releasing each collection producer.</summary>
    [Fact]
    public void EnumerationFailuresDisposePropertyLineAndSectionProducers()
    {
        var propertiesDisposed = false;
        var propertyFailure = Assert.Throws<InvalidDataException>(() => new DocumentSection(DocumentText.Raw("group"),
            FailAfter(Property(), () => propertiesDisposed = true)));
        Assert.Equal("Synthetic row failure.", propertyFailure.Message);
        Assert.True(propertiesDisposed);
        var linesDisposed = false;
        var lineFailure = Assert.Throws<InvalidDataException>(() => new DocumentSection(DocumentText.Raw("group"), [],
            FailAfter(DocumentText.Raw("missing art"), () => linesDisposed = true)));
        Assert.Equal("Synthetic row failure.", lineFailure.Message);
        Assert.True(linesDisposed);
        var sectionsDisposed = false;
        var section = new DocumentSection(DocumentText.Raw("group"), []);
        var sectionFailure = Assert.Throws<InvalidDataException>(() => new StructuredDocument(Domain(),
            DocumentText.Raw("source"),
            sections: FailAfter(section, () => sectionsDisposed = true)));
        Assert.Equal("Synthetic row failure.", sectionFailure.Message);
        Assert.True(sectionsDisposed);
    }

    /// <summary>Missing sections preserve existing documents, while null required section content remains invalid.</summary>
    [Fact]
    public void AbsentSectionsRemainCompatibleAndNullRowsAreRejected()
    {
        Assert.Empty(new StructuredDocument(Domain(), DocumentText.Raw("source")).Sections);
        Assert.Empty(new DocumentSection(DocumentText.Raw("group"), []).Lines);
        Assert.Throws<ArgumentNullException>(() => new DocumentSection(null!, []));
        Assert.Throws<ArgumentNullException>(() => new DocumentSection(DocumentText.Raw("group"), null!));
        Assert.Throws<ArgumentException>(() => new DocumentSection(DocumentText.Raw("group"), [null!]));
        Assert.Throws<ArgumentException>(() => new DocumentSection(DocumentText.Raw("group"), [], [null!]));
        Assert.Throws<ArgumentException>(() =>
            new StructuredDocument(Domain(), DocumentText.Raw("source"), sections: [null!]));
    }

    /// <summary>
    ///     Titles, field labels and resource lines follow live catalogs while raw values and lines retain exact source
    ///     text.
    /// </summary>
    [Fact]
    public void SectionLocalizationDoesNotChangeSourceValues()
    {
        const string raw = "  event:{0}\r\n0x0000ABCD";
        var section = new DocumentSection(DocumentText.Resource("section"),
            [new DocumentProperty(DocumentText.Resource("field"), DocumentText.Raw(raw))],
            [DocumentText.Resource("field"), DocumentText.Raw(raw)]);
        var document = new StructuredDocument(Domain(), DocumentText.Raw("source"), sections: [section]);
        var retained = Assert.Single(document.Sections);
        Assert.Equal("Properties", retained.Title.Resolve(Catalog(false)));
        Assert.Equal("[Properties~~~~]", retained.Title.Resolve(Catalog(true)));
        Assert.Equal("Name", retained.Properties[0].Name.Resolve(Catalog(false)));
        Assert.Equal("[Name~~~~]", retained.Properties[0].Name.Resolve(Catalog(true)));
        Assert.Same(raw, retained.Properties[0].Value.Resolve(Catalog(false)));
        Assert.Same(raw, retained.Properties[0].Value.Resolve(Catalog(true)));
        Assert.Equal("Name", retained.Lines[0].Resolve(Catalog(false)));
        Assert.Equal("[Name~~~~]", retained.Lines[0].Resolve(Catalog(true)));
        Assert.Same(raw, retained.Lines[1].Resolve(Catalog(false)));
        Assert.Same(raw, retained.Lines[1].Resolve(Catalog(true)));
    }

    /// <summary>Creates a stable property for count and ownership tests.</summary>
    /// <returns>An immutable raw name/value row.</returns>
    private static DocumentProperty Property()
    {
        return new DocumentProperty(DocumentText.Raw("name"), DocumentText.Raw("value"));
    }

    /// <summary>Creates a fresh exact source domain without introducing another owner.</summary>
    /// <returns>A binding with two possible source occurrences.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 2);
    }

    /// <summary>Creates a real English catalog with optional pseudo-localization.</summary>
    /// <param name="pseudo">Whether display labels receive the shared expansion treatment.</param>
    /// <returns>A catalog that does not affect raw source expressions.</returns>
    private static StringCatalog Catalog(bool pseudo)
    {
        return new StringCatalog(
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en-US"] = new Dictionary<string, string> { ["section"] = "Properties", ["field"] = "Name" }
            }, CultureInfo.GetCultureInfo("en-US"), pseudo);
    }

    /// <summary>Produces immutable rows indefinitely while exposing the bounded consumer's progress and disposal.</summary>
    /// <typeparam name="T">The immutable section or property type.</typeparam>
    /// <param name="row">The repeated row.</param>
    /// <param name="yielded">Records every requested row.</param>
    /// <param name="disposed">Records enumeration cleanup.</param>
    /// <returns>An intentionally unbounded lazy source.</returns>
    private static IEnumerable<T> Repeat<T>(T row, Action yielded, Action disposed)
    {
        try
        {
            while (true)
            {
                yielded();
                yield return row;
            }
        }
        finally
        {
            disposed();
        }
    }

    /// <summary>Yields one row and then exposes an original producer failure and deterministic iterator cleanup.</summary>
    /// <typeparam name="T">The immutable row type.</typeparam>
    /// <param name="row">The first valid row.</param>
    /// <param name="disposed">Records enumeration cleanup.</param>
    /// <returns>A lazy source that fails before it can complete.</returns>
    private static IEnumerable<T> FailAfter<T>(T row, Action disposed)
    {
        try
        {
            yield return row;
            throw new InvalidDataException("Synthetic row failure.");
        }
        finally
        {
            disposed();
        }
    }
}
