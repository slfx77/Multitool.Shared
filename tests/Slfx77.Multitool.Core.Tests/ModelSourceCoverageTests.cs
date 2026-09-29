using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Sources;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Tests coverage against independently declared source identities, including silent-omission adversaries.</summary>
public sealed class ModelSourceCoverageTests
{
    private static readonly string[] ExpectedSourceIdentities = ["block:0", "BLOCK:0", " block:0 "];

    /// <summary>A dropped parser row cannot shrink the source denominator or hide behind a matching total count.</summary>
    [Fact]
    public void IndependentCensusRejectsMissingRepeatedAndInventedClassifications()
    {
        ModelSourceElement[] census = [new("block:0", "NiNode"), new("block:1", "NiTriShape")];
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, [Typed("block:0")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, [Typed("block:0"), Typed("block:0")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, [Typed("block:0"), Typed("block:99")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, [Typed("block:0"), Typed("BLOCK:1")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, [Typed("block:0"), null!], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => Coverage([census[0], census[0]], [Typed("block:0"), Typed("block:1")],
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            Coverage([null!], [Typed("block:0")], TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => Coverage([], [Typed("block:0")], TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Exact identities and all dispositions survive collection mutation, repeated labels and reordered
    ///     classification.
    /// </summary>
    [Fact]
    public void CoverageSnapshotsCensusAndPreservesExactIndependentSourceIdentity()
    {
        var source = new AssetReference("archive", "models/same.nif", "entry:42;language=1033");
        List<ModelSourceElement> census =
            [new("block:0", "NiNode"), new("BLOCK:0", "NiNode"), new(" block:0 ", "NiNode")];
        List<ModelSourceClassification> rows =
        [
            new(" block:0 ", ModelSourceCoverageKind.Dropped, " corrupt strip stitch "),
            Typed("block:0"), new("BLOCK:0", ModelSourceCoverageKind.NativeOnly, "unsupported controller")
        ];
        var coverage = new ModelSourceCoverage(source, " header declares three original blocks ", census, rows,
            TestContext.Current.CancellationToken);
        census.Clear();
        rows.Clear();

        Assert.Same(source, coverage.Source);
        Assert.Equal(" header declares three original blocks ", coverage.CensusEvidence);
        Assert.Equal(3, coverage.TotalCount);
        Assert.Equal(1, coverage.TypedCount);
        Assert.Equal(1, coverage.NativeOnlyCount);
        Assert.Equal(1, coverage.DroppedCount);
        Assert.Equal(ExpectedSourceIdentities, coverage.Elements.Select(row => row.Identity));
        Assert.Equal(" corrupt strip stitch ", coverage.GetClassification(" block:0 ").Reason);
        Assert.Equal(ModelSourceCoverageKind.Typed, coverage.GetClassification("block:0").Kind);
        Assert.Equal(ModelSourceCoverageKind.NativeOnly, coverage.GetClassification("BLOCK:0").Kind);
        Assert.Throws<KeyNotFoundException>(() => coverage.GetClassification("Block:0"));
        Assert.Throws<NotSupportedException>(() => ((IList<ModelSourceElement>)coverage.Elements).Clear());
        Assert.Throws<NotSupportedException>(() =>
            ((IList<ModelSourceClassification>)coverage.Classifications).Clear());
    }

    /// <summary>Native-only and dropped classifications cannot omit, blank or silently normalize their required explanations.</summary>
    /// <param name="kind">A disposition that lacks typed semantics.</param>
    [Theory]
    [InlineData(ModelSourceCoverageKind.NativeOnly)]
    [InlineData(ModelSourceCoverageKind.Dropped)]
    public void LossClassificationsRequireNonblankReasons(ModelSourceCoverageKind kind)
    {
        Assert.Throws<ArgumentNullException>(() => new ModelSourceClassification("block:0", kind));
        Assert.Throws<ArgumentException>(() => new ModelSourceClassification("block:0", kind, " \t"));
        Assert.Equal(" exact reason ", new ModelSourceClassification("block:0", kind, " exact reason ").Reason);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelSourceClassification("block:0", kind, new string('x', 4097)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ModelSourceClassification("block:0", (ModelSourceCoverageKind)99));
    }

    /// <summary>The census is fully snapshotted before a classification producer is first consulted.</summary>
    [Fact]
    public void ClassificationEnumerationCannotDefineOrMutateTheDenominator()
    {
        List<ModelSourceElement> census = [new("block:0", "NiNode"), new("block:1", "NiNode")];
        Assert.Throws<ArgumentException>(() =>
            Coverage(census, MutatingRows(census), TestContext.Current.CancellationToken));
        Assert.Empty(census);
    }

    /// <summary>Overlong source census enumeration stops at the first excess row and disposes its producer.</summary>
    [Fact]
    public void LazyCensusBudgetIsInclusiveAndDisposesEnumerator()
    {
        var count = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => Coverage(CountedElements(
                ModelSourceCoverage.MaximumElements + 2, () => count++, () => disposed = true), [],
            TestContext.Current.CancellationToken));
        Assert.Equal(ModelSourceCoverage.MaximumElements + 1, count);
        Assert.True(disposed);
        var limit = ModelSourceCoverage.MaximumElements;
        var accepted = Coverage(Enumerable.Range(0, limit).Select(index => new ModelSourceElement($"b:{index}", "N")),
            Enumerable.Range(0, limit).Select(index => Typed($"b:{index}")), TestContext.Current.CancellationToken);
        Assert.Equal(limit, accepted.TotalCount);
    }

    /// <summary>Finite census cardinality bounds even a malicious unending classification sequence.</summary>
    [Fact]
    public void ExtraClassificationStopsAtFirstExcessAndDisposesEnumerator()
    {
        var count = 0;
        var disposed = false;
        Assert.Throws<ArgumentException>(() => Coverage([new ModelSourceElement("block:0", "NiNode")],
            CountedRows(() => count++, () => disposed = true), TestContext.Current.CancellationToken));
        Assert.Equal(2, count);
        Assert.True(disposed);
    }

    /// <summary>Large repeated text is counted per retained row and is rejected well before the element limit.</summary>
    [Fact]
    public void AggregateTextBudgetBoundsRetainedCoveragePayload()
    {
        var count = 0;
        var disposed = false;
        var rows = LargeElements(() => count++, () => disposed = true);
        Assert.Throws<ArgumentOutOfRangeException>(() => Coverage(rows, [], TestContext.Current.CancellationToken));
        Assert.InRange(count, 1, ModelSourceCoverage.MaximumElements - 1);
        Assert.True(disposed);
    }

    /// <summary>Cancellation from census or classification enumerators retains the token and closes the active producer.</summary>
    [Fact]
    public void CancellationBetweenRowsPreservesTokenAndDisposesProducers()
    {
        using var cancellation = new CancellationTokenSource();
        var disposed = false;
        var error = Assert.Throws<OperationCanceledException>(() => Coverage(
            CancelingElements(cancellation, () => disposed = true), [], cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.True(disposed);
        using var rowCancellation = new CancellationTokenSource();
        disposed = false;
        error = Assert.Throws<OperationCanceledException>(() =>
            Coverage([new ModelSourceElement("block:0", "N"), new ModelSourceElement("block:1", "N")],
                CancelingRows(rowCancellation, () => disposed = true), rowCancellation.Token));
        Assert.Equal(rowCancellation.Token, error.CancellationToken);
        Assert.True(disposed);
    }

    /// <summary>The read result keeps source coverage separate and refuses null state rather than returning partial success.</summary>
    [Fact]
    public void ReadResultOwnsIndependentModelAndCoverageReferences()
    {
        var document = new ModelDocument("test.model", "empty", [], [], []);
        var coverage = Coverage([], [], TestContext.Current.CancellationToken);
        var result = new ModelReadResult(document, coverage);
        Assert.Same(document, result.Document);
        Assert.Same(coverage, result.Coverage);
        Assert.Equal(0, coverage.TotalCount);
        Assert.Throws<ArgumentNullException>(() => new ModelReadResult(null!, coverage));
        Assert.Throws<ArgumentNullException>(() => new ModelReadResult(document, null!));
    }

    /// <summary>Constructs the independently sourced fixture census with the original cancellation token.</summary>
    private static ModelSourceCoverage Coverage(IEnumerable<ModelSourceElement> elements,
        IEnumerable<ModelSourceClassification> rows, CancellationToken cancellationToken)
    {
        return new ModelSourceCoverage(new AssetReference("source", "model.nif", "occurrence:4"), "header block table",
            elements, rows, cancellationToken);
    }

    /// <summary>Records a typed source element without an invented reason.</summary>
    private static ModelSourceClassification Typed(string identity)
    {
        return new ModelSourceClassification(identity, ModelSourceCoverageKind.Typed);
    }

    /// <summary>Attempts to hide one declaration by mutating the original census after classification starts.</summary>
    private static IEnumerable<ModelSourceClassification> MutatingRows(List<ModelSourceElement> census)
    {
        census.Clear();
        yield return Typed("block:0");
    }

    /// <summary>Exposes bounded advancement and deterministic cleanup for an excessive census.</summary>
    private static IEnumerable<ModelSourceElement> CountedElements(int count, Action onYield, Action onDispose)
    {
        try
        {
            for (var index = 0; index < count; index++)
            {
                onYield();
                yield return new ModelSourceElement($"block:{index}", "NiNode");
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Produces excess classifications with observable disposal.</summary>
    private static IEnumerable<ModelSourceClassification> CountedRows(Action onYield, Action onDispose)
    {
        try
        {
            for (var index = 0; index < 3; index++)
            {
                onYield();
                yield return Typed($"block:{index}");
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Reuses large bounded text to test aggregate admission without allocating an enormous corpus.</summary>
    private static IEnumerable<ModelSourceElement> LargeElements(Action onYield, Action onDispose)
    {
        var prefix = new string('x', 4000);
        try
        {
            for (var index = 0; index < ModelSourceCoverage.MaximumElements; index++)
            {
                onYield();
                yield return new ModelSourceElement(prefix + index, "NiNode");
            }
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Cancels after one independent census row while leaving production responsible for checking the token.</summary>
    private static IEnumerable<ModelSourceElement> CancelingElements(CancellationTokenSource cancellation,
        Action onDispose)
    {
        try
        {
            yield return new ModelSourceElement("block:0", "NiNode");
            cancellation.Cancel();
            yield return new ModelSourceElement("block:1", "NiNode");
        }
        finally
        {
            onDispose();
        }
    }

    /// <summary>Cancels after one classification row without throwing from the producer itself.</summary>
    private static IEnumerable<ModelSourceClassification> CancelingRows(CancellationTokenSource cancellation,
        Action onDispose)
    {
        try
        {
            yield return Typed("block:0");
            cancellation.Cancel();
            yield return Typed("block:1");
        }
        finally
        {
            onDispose();
        }
    }
}
