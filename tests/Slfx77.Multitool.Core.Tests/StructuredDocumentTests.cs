using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies structured detail ownership, exact source navigation, and bounded lazy enumeration.</summary>
public sealed class StructuredDocumentTests
{
    /// <summary>All row groups are snapshots while their immutable text and occurrence markers remain shared.</summary>
    [Fact]
    public void CollectionsAreCopiedWithoutCreatingAnotherSourceOwner()
    {
        var domain = Domain();
        var target = new InspectionTarget(domain, 0);
        var fact = new DocumentProperty(DocumentText.Resource("kind"), DocumentText.Raw("script"));
        var property = new DocumentProperty(DocumentText.Raw("offset"), DocumentText.Raw("0x0010"));
        var reference = new DocumentReference(DocumentText.Raw("other"), new InspectionTarget(domain, 1));
        var facts = new List<DocumentProperty> { fact };
        var properties = new List<DocumentProperty> { property };
        var links = new List<DocumentReference> { reference };
        var incoming = new List<DocumentReference> { new(DocumentText.Raw("unresolved")) };
        var text = DocumentText.Raw("return { field: 1 };\r\n");
        var document = new StructuredDocument(domain, DocumentText.Raw("Example"), target,
            DocumentText.Raw("Caption"), facts, links, incoming, properties, text, DocumentText.Resource("note"));
        facts.Clear();
        properties.Clear();
        links.Clear();
        incoming.Clear();
        Assert.Same(domain, document.Domain);
        Assert.Same(target, document.Target);
        Assert.Same(fact, Assert.Single(document.Facts));
        Assert.Same(property, Assert.Single(document.Properties));
        Assert.Same(reference, Assert.Single(document.Links));
        Assert.Null(Assert.Single(document.Incoming).Target);
        Assert.Same(text, document.Text);
        Assert.NotNull(document.Caption);
        Assert.NotNull(document.Note);
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentProperty>)document.Facts)[0] = property);
    }

    /// <summary>Equal source fields never admit an occurrence from a different exact inspection binding.</summary>
    [Fact]
    public void CurrentAndLinkedTargetsRequireTheExactDomain()
    {
        var domain = Domain();
        var equalFields = new InspectionDomain(domain.SourceIdentity, domain.SourceGeneration, domain.CatalogIdentity,
            domain.ProviderIdentity, domain.GranularityIdentity, domain.TargetCount);
        var foreign = new InspectionTarget(equalFields, 0);
        var reference = new DocumentReference(DocumentText.Raw("foreign"), foreign);
        Assert.Throws<ArgumentException>(() => new StructuredDocument(domain, DocumentText.Raw("title"), foreign));
        Assert.Throws<ArgumentException>(() =>
            new StructuredDocument(domain, DocumentText.Raw("title"), links: [reference]));
        Assert.Throws<ArgumentException>(() =>
            new StructuredDocument(domain, DocumentText.Raw("title"), incoming: [reference]));
        var local = new DocumentReference(DocumentText.Raw("local"), new InspectionTarget(domain, 1));
        Assert.Same(local,
            Assert.Single(new StructuredDocument(domain, DocumentText.Raw("title"), links: [local]).Links));
    }

    /// <summary>Optional row groups become empty snapshots and invalid required content fails admission.</summary>
    [Fact]
    public void EmptyAndInvalidInputsRemainExplicit()
    {
        var domain = Domain();
        var document = new StructuredDocument(domain, DocumentText.Raw("title"));
        Assert.Empty(document.Facts);
        Assert.Empty(document.Links);
        Assert.Empty(document.Incoming);
        Assert.Empty(document.Properties);
        Assert.Null(document.Target);
        Assert.Null(document.Caption);
        Assert.Null(document.Text);
        Assert.Null(document.Note);
        Assert.Throws<ArgumentNullException>(() => new StructuredDocument(null!, DocumentText.Raw("title")));
        Assert.Throws<ArgumentNullException>(() => new StructuredDocument(domain, null!));
        Assert.Throws<ArgumentException>(() =>
            new StructuredDocument(domain, DocumentText.Raw("title"), facts: [null!]));
        Assert.Throws<ArgumentException>(() =>
            new StructuredDocument(domain, DocumentText.Raw("title"), links: [null!]));
        Assert.Throws<ArgumentNullException>(() => new DocumentProperty(null!, DocumentText.Raw("value")));
        Assert.Throws<ArgumentNullException>(() => new DocumentReference(null!));
    }

    /// <summary>The row limit covers all groups together instead of permitting each group to consume the full budget.</summary>
    [Fact]
    public void AggregateRowsFailWithoutSilentTruncation()
    {
        var fact = new DocumentProperty(DocumentText.Raw("name"), DocumentText.Raw("value"));
        var facts = Enumerable.Repeat(fact, StructuredDocument.MaximumRows - 1);
        var domain = Domain();
        var link = new DocumentReference(DocumentText.Raw("link"));
        var admitted = new StructuredDocument(domain, DocumentText.Raw("title"), facts: facts, links: [link]);
        Assert.Equal(StructuredDocument.MaximumRows - 1, admitted.Facts.Count);
        Assert.Single(admitted.Links);
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(domain, DocumentText.Raw("title"),
            facts: facts, links: [link], properties: [fact]));
    }

    /// <summary>An unbounded producer is stopped at the first excess row and its enumerator is disposed.</summary>
    [Fact]
    public void LazyRowsHaveBoundedEnumerationAndDeterministicDisposal()
    {
        var yielded = 0;
        var disposed = false;
        var fact = new DocumentProperty(DocumentText.Raw("name"), DocumentText.Raw("value"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(Domain(), DocumentText.Raw("title"),
            properties: RepeatingRows(fact, () => yielded++, () => disposed = true)));
        Assert.Equal(StructuredDocument.MaximumRows + 1, yielded);
        Assert.True(disposed);
    }

    /// <summary>
    ///     Produces rows indefinitely while exposing how far the bounded consumer reads and whether it releases
    ///     enumeration.
    /// </summary>
    /// <param name="row">The immutable repeated row.</param>
    /// <param name="yielded">Records one produced row.</param>
    /// <param name="disposed">Records deterministic iterator disposal after budget failure.</param>
    /// <returns>An intentionally unbounded source for admission tests.</returns>
    private static IEnumerable<DocumentProperty> RepeatingRows(DocumentProperty row, Action yielded, Action disposed)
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

    /// <summary>Creates a fresh source binding with two selectable occurrences.</summary>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), new object(), new object(), 2);
    }
}
