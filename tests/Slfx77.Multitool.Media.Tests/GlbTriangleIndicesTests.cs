using SharpGLTF.Schema2;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks triangle expansion admission before result allocation and preserves unsupported draw modes.</summary>
public sealed class GlbTriangleIndicesTests
{
    /// <summary>The budget covers both copies of expanded triples, even when source indices are shorter or implicit.</summary>
    /// <param name="topology">The authored connected-triangle mode.</param>
    /// <param name="indexed">Whether six source indices are explicit.</param>
    [Theory]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, false)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, true)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, false)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, true)]
    public void BudgetIncludesEveryExpandedTriangle(PrimitiveType topology, bool indexed)
    {
        uint[]? source = indexed ? [0, 1, 2, 3, 4, 5] : null;
        Assert.Throws<InvalidDataException>(() => GlbTriangleIndices.Create(topology, source, 6,
            new GlbImportBudget(95), TestContext.Current.CancellationToken));
        var budget = new GlbImportBudget(96);
        Assert.Equal(12,
            GlbTriangleIndices.Create(topology, source, 6, budget, TestContext.Current.CancellationToken).Length);
        Assert.Throws<InvalidDataException>(() => budget.Add(1));
    }

    /// <summary>Expanded array limits are checked using wide arithmetic without allocating the claimed vertex or index domain.</summary>
    /// <param name="topology">The authored connected-triangle mode.</param>
    [Theory]
    [InlineData(PrimitiveType.TRIANGLE_STRIP)]
    [InlineData(PrimitiveType.TRIANGLE_FAN)]
    public void ExpansionBeyondTheArrayDomainIsRejected(PrimitiveType topology)
    {
        Assert.Throws<InvalidDataException>(() => GlbTriangleIndices.Create(topology, null, int.MaxValue,
            new GlbImportBudget(long.MaxValue), TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid vertex references are rejected before expansion even when they appear in a degenerate triangle.</summary>
    /// <param name="topology">The authored triangle mode.</param>
    [Theory]
    [InlineData(PrimitiveType.TRIANGLES)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP)]
    [InlineData(PrimitiveType.TRIANGLE_FAN)]
    public void InvalidIndicesAreRejectedBeforeExpansion(PrimitiveType topology)
    {
        Assert.Throws<InvalidDataException>(() => GlbTriangleIndices.Create(topology, [0, uint.MaxValue, uint.MaxValue],
            3,
            new GlbImportBudget(1024), TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => GlbTriangleIndices.Create(topology, [0, 3, 3], 3,
            new GlbImportBudget(1024), TestContext.Current.CancellationToken));
    }

    /// <summary>Incomplete connected topology cannot produce an empty or partial success.</summary>
    /// <param name="topology">The authored connected-triangle mode.</param>
    /// <param name="count">The insufficient number of source elements.</param>
    /// <param name="indexed">Whether the short sequence is an explicit index domain.</param>
    [Theory]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 0, false)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 1, false)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 2, false)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 0, true)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 1, true)]
    [InlineData(PrimitiveType.TRIANGLE_STRIP, 2, true)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 0, false)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 1, false)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 2, false)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 0, true)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 1, true)]
    [InlineData(PrimitiveType.TRIANGLE_FAN, 2, true)]
    public void TooFewVerticesAreInvalid(PrimitiveType topology, int count, bool indexed)
    {
        var indices = indexed ? new uint[count] : null;
        Assert.Throws<InvalidDataException>(() => GlbTriangleIndices.Create(topology, indices, indexed ? 3 : count,
            new GlbImportBudget(1024), TestContext.Current.CancellationToken));
    }

    /// <summary>All existing point and line draw modes remain capability failures.</summary>
    /// <param name="topology">The unsupported point or line mode.</param>
    [Theory]
    [InlineData(PrimitiveType.POINTS)]
    [InlineData(PrimitiveType.LINES)]
    [InlineData(PrimitiveType.LINE_LOOP)]
    [InlineData(PrimitiveType.LINE_STRIP)]
    public void PointAndLineModesRemainUnsupported(PrimitiveType topology)
    {
        Assert.Throws<NotSupportedException>(() => GlbTriangleIndices.Create(topology, null, 6,
            new GlbImportBudget(1024), TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation wins before size validation or allocation of a declared large expansion.</summary>
    [Fact]
    public void CanceledExpansionNeverReturnsIndices()
    {
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => GlbTriangleIndices.Create(PrimitiveType.TRIANGLE_STRIP,
            null, int.MaxValue, new GlbImportBudget(long.MaxValue), canceled.Token));
    }
}
