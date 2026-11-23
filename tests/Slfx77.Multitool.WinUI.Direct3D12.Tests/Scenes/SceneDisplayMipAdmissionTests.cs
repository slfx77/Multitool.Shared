using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Exercises complete-graph admission at packed staging and default allocation boundaries.</summary>
public sealed class SceneDisplayMipAdmissionTests
{
    /// <summary>Optional aliases reduce chains at the real heap cap, even with an unlimited byte budget.</summary>
    /// <param name="declaredDescriptors">Descriptors needed before optional chains.</param>
    /// <param name="expected">The fitting cheapest prefix, including exact-capacity and zero-chain cases.</param>
    [Theory]
    [InlineData(999996, 2)]
    [InlineData(999998, 1)]
    [InlineData(1000000, 0)]
    public void DescriptorCapFallsBackWithoutRefusingDeclaredGraph(int declaredDescriptors, int expected)
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0), new(1, 1, 0), new(2, 1, 0)];
        var checkedBytes = new HashSet<int>();

        var admitted = SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 1, 2], 64, ulong.MaxValue,
            count =>
            {
                checkedBytes.Add(count);
                return 64;
            }, count => declaredDescriptors + count * 2 <= 1000000);

        Assert.Equal(expected, admitted);
        Assert.True(declaredDescriptors + admitted * 2 <= 1000000);
        Assert.DoesNotContain(3, checkedBytes);
        if (admitted != 0)
        {
            Assert.Contains(admitted, checkedBytes);
        }
    }

    /// <summary>A prefix must satisfy both exact packed bytes and descriptor capacity.</summary>
    [Fact]
    public void MemoryAndDescriptorBudgetsConstrainTheSamePrefix()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0), new(1, 1, 0), new(2, 1, 0), new(3, 1, 0)];
        var admitted = SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 1, 2, 3], 10, 12,
            count => (ulong)(10 + count), count => count <= 3);
        Assert.Equal(2, admitted);
    }

    /// <summary>An invalid declared descriptor graph is refused before optional allocation probes.</summary>
    [Fact]
    public void DeclaredDescriptorFailureCannotBeReportedAsAnAdmittedEmptyGraph()
    {
        var failure = Assert.Throws<ArgumentException>(() => SceneDisplayMipAdmission.CountAdmitted([], [], 0,
            ulong.MaxValue, _ => throw new InvalidOperationException("No optional probe is valid."), _ => false));
        Assert.Equal("fitsDescriptors", failure.ParamName);
    }

    /// <summary>Conservative search never publishes a descriptor prefix that its exact predicate rejected.</summary>
    [Fact]
    public void NonmonotonicDescriptorChecksRetainOnlyAnObservedFit()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0), new(1, 1, 0), new(2, 1, 0), new(3, 1, 0)];
        bool[] fits = [true, false, true, false, false];
        var observed = new HashSet<int>();
        var admitted = SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 1, 2, 3], 16, 16, _ => 16,
            count =>
            {
                observed.Add(count);
                return fits[count];
            });
        Assert.True(fits[admitted]);
        Assert.Contains(admitted, observed);
    }

    /// <summary>Cancellation in descriptor evaluation keeps its exact original exception and token.</summary>
    [Fact]
    public void DescriptorProbeCancellationIsNotConvertedIntoBudgetFallback()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var expected = new OperationCanceledException(cancellation.Token);
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0)];
        var failure = Assert.Throws<OperationCanceledException>(() => SceneDisplayMipAdmission.CountAdmitted(candidates,
            [0], 1, 2, _ => 2, count => count == 0 ? true : throw expected));
        Assert.Same(expected, failure);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }

    /// <summary>Zero extra cost comes first; equal costs use image identity, never enumeration order.</summary>
    [Fact]
    public void OrderingUsesCostThenSourceOrdinal()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(7, 20, 10), new(4, 9, 9), new(2, 20, 10)];
        Assert.Equal([1, 2, 0], SceneDisplayMipAdmission.Order(candidates));
    }

    /// <summary>The full exact packed graph may fit even when summing individual extras would refuse it.</summary>
    [Fact]
    public void FullGraphUsesExactPackedChargeInsteadOfAdditiveEstimate()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 200, 100), new(1, 200, 100)];
        var observed = new List<int>();
        var count = SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 1], 65536, 65536,
            n =>
            {
                observed.Add(n);
                return 65536;
            });
        Assert.Equal(2, count);
        Assert.Equal([2], observed);
    }

    /// <summary>A 512-byte footprint crosses a 64-KiB staging allocation boundary without changing texture charges.</summary>
    [Fact]
    public void PackedStagingBoundaryFallsBackToTheVerifiedDeclaredGraph()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 65536, 65536)];

        // <summary>Computes the fixture's exact packed texture and staging-page charge across the 64-KiB allocation boundary.</summary>
        // <param name="count">Zero selects the declared footprints; any other value adds the 512-byte footprint increase.</param>
        // <returns>Two fixed 64-KiB texture charges plus the packed staging lengths rounded to 64-KiB pages.</returns>
        ulong Exact(int count)
        {
            var packed = SceneUploadPacking.PackTextureFootprints([32768, count == 0 ? 32768 : 33280],
                TestContext.Current.CancellationToken);
            return 2 * 65536UL + SceneUploadPacking.SumPageCharges(packed.PageLengths,
                bytes => ((ulong)bytes + 65535) / 65536 * 65536);
        }

        Assert.Equal(3 * 65536UL, Exact(0));
        Assert.Equal(4 * 65536UL, Exact(1));
        Assert.Equal(0, SceneDisplayMipAdmission.CountAdmitted(candidates, [0], Exact(0), Exact(0), Exact));
    }

    /// <summary>Nonmonotonic packing is tolerated conservatively; a returned prefix is always an exact witnessed fit.</summary>
    [Fact]
    public void NonmonotonicTotalsNeverPublishAnUnverifiedFit()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0), new(1, 1, 0), new(2, 1, 0), new(3, 1, 0)];
        ulong[] totals = [10, 30, 15, 12, 40];
        var checkedCounts = new HashSet<int>();
        var admitted = SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 1, 2, 3], 10, 16,
            count =>
            {
                checkedCounts.Add(count);
                return totals[count];
            });
        Assert.True(totals[admitted] <= 16);
        Assert.True(admitted == 0 || checkedCounts.Contains(admitted));
    }

    /// <summary>A scene already over budget is refused, independently of optional chains.</summary>
    [Fact]
    public void DeclaredFailureRemainsAnExplicitFailure()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneDisplayMipAdmission.CountAdmitted([], [], 2, 1, _ => throw new InvalidOperationException()));
    }

    /// <summary>A repeated index cannot cause one candidate to count twice.</summary>
    [Fact]
    public void InvalidOrderIsRefused()
    {
        SceneDisplayMipAdmission.Candidate[] candidates = [new(0, 1, 0), new(1, 1, 0)];
        Assert.Throws<ArgumentException>(() =>
            SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 0], 0, 10, _ => 0));
        Assert.Throws<ArgumentException>(() =>
            SceneDisplayMipAdmission.CountAdmitted(candidates, [0, 2], 0, 10, _ => 0));
    }
}
