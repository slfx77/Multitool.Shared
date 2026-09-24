// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source polygons, bounded sequence ownership and topology failures without triangulation.</summary>
public sealed class SceneFaceListTests
{
    private static readonly int[] ExpectedFaceSizes = [3, 4, 5];
    private static readonly int[] ExpectedCornerIndices = [8, 2, 8, 7, 1, 5, 3, 9, 6, 4, 2, int.MaxValue];

    /// <summary>Mixed polygons preserve winding, repeated vertices and the complete caller-supplied index domain.</summary>
    [Fact]
    public void SourceTopologyIsOwnedWithoutWeldingOrTriangulation()
    {
        var sizes = (int[])ExpectedFaceSizes.Clone();
        var indices = (int[])ExpectedCornerIndices.Clone();
        var faces = new SceneFaceList(sizes, indices);
        sizes[0] = 99;
        indices[0] = -1;

        Assert.Equal(ExpectedFaceSizes, faces.FaceSizes);
        Assert.Equal(ExpectedCornerIndices, faces.CornerIndices);
        Assert.Equal(3, faces.FaceCount);
        Assert.Equal(12, faces.CornerCount);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)faces.FaceSizes)[0] = 0);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)faces.CornerIndices)[0] = 0);
    }

    /// <summary>Explicit empty topology remains empty without an invented polygon.</summary>
    [Fact]
    public void EmptyTopologyIsValid()
    {
        var faces = new SceneFaceList([], []);
        Assert.Empty(faces.FaceSizes);
        Assert.Empty(faces.CornerIndices);
        Assert.Equal(0, faces.FaceCount);
        Assert.Equal(0, faces.CornerCount);
    }

    /// <summary>Both input sequences and positive caller budgets are required.</summary>
    [Fact]
    public void NullSourcesAndInvalidBudgetsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new SceneFaceList(null!, []));
        Assert.Throws<ArgumentNullException>(() => new SceneFaceList([], null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([], [], maximumFaces: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([], [], maximumFaces: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([], [], maximumCorners: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([], [], maximumCorners: -1));
    }

    /// <summary>Point and line declarations cannot masquerade as polygons.</summary>
    /// <param name="size">An invalid source polygon size.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EachFaceNeedsAtLeastThreeCorners(int size) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([size], []));

    /// <summary>The corner domain has exact length and nonnegative indices, with upper bounds left to its primitive.</summary>
    [Fact]
    public void CornerLengthAndLowerBoundAreChecked()
    {
        Assert.Throws<ArgumentException>(() => new SceneFaceList([3], [0, 1]));
        Assert.Throws<ArgumentException>(() => new SceneFaceList([3], [0, 1, 2, 3]));
        Assert.Throws<ArgumentException>(() => new SceneFaceList([], [0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([3], [0, -1, 2]));
    }

    /// <summary>Both limits admit their exact boundary without rounding or an extra reserved element.</summary>
    [Fact]
    public void ExactBudgetsAreAccepted()
    {
        var faces = new SceneFaceList([3, 4], [0, 1, 2, 3, 4, 5, 6], maximumFaces: 2, maximumCorners: 7);
        Assert.Equal(2, faces.FaceCount);
        Assert.Equal(7, faces.CornerCount);
    }

    /// <summary>Large declarations cannot wrap their sum or allocate corner storage before budget validation.</summary>
    [Fact]
    public void CornerSumIsCheckedBeforeCornerEnumeration()
    {
        var enumerated = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([int.MaxValue, 3],
            Observe([0], onRead: () => enumerated = true),
            maximumCorners: int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList([4],
            Observe([0], onRead: () => enumerated = true), maximumCorners: 3));
        Assert.False(enumerated);
    }

    /// <summary>An oversized lazy face source stops after one over-limit value and releases its enumerator.</summary>
    [Fact]
    public void FaceBudgetStopsAndDisposesLazyProducer()
    {
        var produced = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneFaceList(
            Observe(Enumerable.Repeat(3, int.MaxValue), () => produced++, () => disposed = true),
            [], maximumFaces: 2));
        Assert.Equal(3, produced);
        Assert.True(disposed);
    }

    /// <summary>An oversized lazy corner source stops after the declared domain and releases its enumerator.</summary>
    [Fact]
    public void CornerLengthStopsAndDisposesLazyProducer()
    {
        var produced = 0;
        var disposed = false;
        Assert.Throws<ArgumentException>(() => new SceneFaceList([3],
            Observe(Enumerable.Repeat(0, int.MaxValue), () => produced++, () => disposed = true)));
        Assert.Equal(4, produced);
        Assert.True(disposed);
    }

    /// <summary>Failure inside a reader's iterator propagates unchanged while its cleanup executes.</summary>
    [Fact]
    public void ReaderFailuresPreserveExceptionAndDisposeProducer()
    {
        var failure = new InvalidDataException("Truncated source polygon indices.");
        var disposed = false;

        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => new SceneFaceList([3],
            Observe([0], onDispose: () => disposed = true, terminalFailure: failure))));
        Assert.True(disposed);
    }

    /// <summary>Observes a lazy source's yielded values and disposal, optionally raising a reader failure at its end.</summary>
    /// <param name="values">Values to yield without materializing the sequence.</param>
    /// <param name="onRead">An optional callback invoked immediately before each yielded value.</param>
    /// <param name="onDispose">An optional callback invoked when enumeration ends or is disposed early.</param>
    /// <param name="terminalFailure">An optional reader exception propagated after the last value.</param>
    /// <returns>The original sequence values, with observable enumeration ownership.</returns>
    private static IEnumerable<int> Observe(IEnumerable<int> values, Action? onRead = null,
        Action? onDispose = null, Exception? terminalFailure = null)
    {
        try
        {
            foreach (var value in values)
            {
                onRead?.Invoke();
                yield return value;
            }
            if (terminalFailure is not null)
                throw terminalFailure;
        }
        finally { onDispose?.Invoke(); }
    }
}
