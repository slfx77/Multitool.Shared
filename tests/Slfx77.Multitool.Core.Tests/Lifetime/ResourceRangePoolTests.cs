// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks bounded contiguous range ownership and its integration with submission retirement.</summary>
public sealed class ResourceRangePoolTests
{
    /// <summary>Rejects nonpositive capacities and supports the full integer address range with bounded ownership metadata.</summary>
    [Fact]
    public void CapacityMustBePositive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceRangePool(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceRangePool(-1));
        using var pool = new ResourceRangePool(8);
        Assert.Equal(8, pool.Capacity);
        Assert.Equal(0, pool.AllocatedCount);
        Assert.Equal(0, pool.AllocationCount);
        Assert.Equal(0, pool.PeakAllocatedCount);

        using var large = new ResourceRangePool(int.MaxValue);
        using var prefix = large.Allocate(int.MaxValue - 1);
        using var tail = large.Allocate(1);
        Assert.Equal(int.MaxValue - 1, tail.Start);
        Assert.Equal(int.MaxValue, large.AllocatedCount);
        prefix.Dispose();
        tail.Dispose();
        using var whole = large.Allocate(int.MaxValue);
        Assert.Equal(0, whole.Start);
        Assert.Equal(int.MaxValue, whole.Count);
    }

    /// <summary>
    ///     Rejected requests leave ownership unchanged, while successful reuse advances generations and preserves peak
    ///     usage.
    /// </summary>
    [Fact]
    public void AllocationStatisticsAndGenerationsSurviveRejectedRequests()
    {
        using var pool = new ResourceRangePool(8);
        using var first = pool.Allocate(3);
        var firstGeneration = first.Generation;
        Assert.Equal(0, first.Start);
        Assert.Equal(3, first.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => pool.Allocate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => pool.Allocate(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => pool.Allocate(9));
        Assert.Throws<ArgumentOutOfRangeException>(() => pool.Allocate(int.MaxValue));
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(6));
        Assert.Equal(3, pool.AllocatedCount);
        Assert.Equal(1, pool.AllocationCount);
        Assert.Equal(3, pool.PeakAllocatedCount);
        pool.Validate(first);

        using var second = pool.Allocate(2);
        var secondGeneration = second.Generation;
        Assert.Equal(3, second.Start);
        Assert.True(secondGeneration > firstGeneration);
        Assert.Equal(5, pool.AllocatedCount);
        Assert.Equal(2, pool.AllocationCount);
        first.Dispose();
        Assert.Equal(2, pool.AllocatedCount);
        Assert.Equal(1, pool.AllocationCount);
        using var replacement = pool.Allocate(3);
        Assert.Equal(0, replacement.Start);
        Assert.True(replacement.Generation > secondGeneration);
        Assert.Equal(5, pool.AllocatedCount);
        Assert.Equal(2, pool.AllocationCount);
        second.Dispose();
        replacement.Dispose();
        Assert.Equal(0, pool.AllocatedCount);
        Assert.Equal(0, pool.AllocationCount);
        Assert.Equal(5, pool.PeakAllocatedCount);
    }

    /// <summary>
    ///     Fragmented capacity cannot satisfy a contiguous request; released neighbors coalesce and the first fitting
    ///     span wins.
    /// </summary>
    [Fact]
    public void FragmentedRangesCoalesceForCompleteReuse()
    {
        using var pool = new ResourceRangePool(12);
        using var first = pool.Allocate(2);
        using var middle = pool.Allocate(3);
        using var next = pool.Allocate(2);
        using var last = pool.Allocate(3);
        first.Dispose();
        next.Dispose();
        Assert.Equal(6, pool.AllocatedCount);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(3));
        using var earliest = pool.Allocate(2);
        using var following = pool.Allocate(2);
        Assert.Equal(0, earliest.Start);
        Assert.Equal(5, following.Start);
        middle.Dispose();
        earliest.Dispose();
        following.Dispose();
        using var merged = pool.Allocate(7);
        Assert.Equal(0, merged.Start);
        Assert.Equal(7, merged.Count);
        pool.Validate(last);
        merged.Dispose();
        last.Dispose();
        using var whole = pool.Allocate(12);
        Assert.Equal(0, whole.Start);
        Assert.Equal(12, whole.Count);
        Assert.Equal(12, pool.AllocatedCount);
        Assert.Equal(1, pool.AllocationCount);
        Assert.Equal(12, pool.PeakAllocatedCount);
    }

    /// <summary>
    ///     Only a live lease from the exact pool validates; null, foreign and released leases are rejected without
    ///     mutation.
    /// </summary>
    [Fact]
    public void ValidationRejectsNullForeignAndReleasedLeases()
    {
        using var pool = new ResourceRangePool(2);
        using var other = new ResourceRangePool(2);
        using var own = pool.Allocate(1);
        using var foreign = other.Allocate(1);
        pool.Validate(own);
        Assert.Throws<ArgumentNullException>(() => pool.Validate(null!));
        Assert.Throws<ArgumentException>(() => pool.Validate(foreign));
        Assert.Throws<ArgumentException>(() => other.Validate(own));
        Assert.Equal(1, pool.AllocatedCount);
        Assert.Equal(1, other.AllocatedCount);
        own.Dispose();
        Assert.Throws<ObjectDisposedException>(() => pool.Validate(own));
        other.Validate(foreign);
        Assert.Equal(0, pool.AllocatedCount);
        Assert.Equal(1, other.AllocatedCount);
    }

    /// <summary>A returned token cannot expose stale coordinates or free the subsequent allocation occupying the same span.</summary>
    [Fact]
    public void DoubleDisposalNeverReturnsAReplacementAllocation()
    {
        using var pool = new ResourceRangePool(4);
        using var old = pool.Allocate(4);
        var generation = old.Generation;
        old.Dispose();
        using var replacement = pool.Allocate(4);
        Assert.True(replacement.Generation > generation);
        old.Dispose();
        old.Dispose();
        Assert.Throws<ObjectDisposedException>(() => old.Start);
        Assert.Throws<ObjectDisposedException>(() => old.Count);
        Assert.Throws<ObjectDisposedException>(() => old.Generation);
        Assert.Throws<ObjectDisposedException>(() => pool.Validate(old));
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        pool.Validate(replacement);
        Assert.Equal(4, pool.AllocatedCount);
        Assert.Equal(1, pool.AllocationCount);
    }

    /// <summary>
    ///     Closing the owner invalidates every borrowed lease, retains historical statistics and tolerates later
    ///     same-thread disposal.
    /// </summary>
    [Fact]
    public void PoolDisposalInvalidatesBorrowedLeasesAndPreservesHistory()
    {
        using var pool = new ResourceRangePool(8);
        using var first = pool.Allocate(3);
        using var second = pool.Allocate(4);
        pool.Dispose();
        Assert.Equal(8, pool.Capacity);
        Assert.Equal(0, pool.AllocatedCount);
        Assert.Equal(0, pool.AllocationCount);
        Assert.Equal(7, pool.PeakAllocatedCount);
        Assert.Throws<ObjectDisposedException>(() => pool.Allocate(1));
        Assert.Throws<ObjectDisposedException>(() => pool.Validate(first));
        Assert.Throws<ObjectDisposedException>(() => first.Start);
        Assert.Throws<ObjectDisposedException>(() => first.Count);
        Assert.Throws<ObjectDisposedException>(() => first.Generation);
        Assert.Throws<ObjectDisposedException>(() => second.Start);
        Assert.Throws<ObjectDisposedException>(() => second.Count);
        Assert.Throws<ObjectDisposedException>(() => second.Generation);
        first.Dispose();
        second.Dispose();
        pool.Dispose();
        Assert.Equal(0, pool.AllocatedCount);
        Assert.Equal(0, pool.AllocationCount);
        Assert.Equal(7, pool.PeakAllocatedCount);
    }

    /// <summary>Every pool and lease access checks the owner thread even after the lease or its entire pool has closed.</summary>
    /// <param name="state">Zero leaves ownership live, one releases the lease, and two closes its pool.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void ForeignThreadCannotAccessLiveOrDisposedOwnership(int state)
    {
        using var pool = new ResourceRangePool(4);
        using var lease = pool.Allocate(2);
        if (state == 1)
        {
            lease.Dispose();
        }

        if (state == 2)
        {
            pool.Dispose();
        }

        Action[] actions =
        [
            () => { _ = pool.Capacity; },
            () => { _ = pool.AllocatedCount; },
            () => { _ = pool.AllocationCount; },
            () => { _ = pool.PeakAllocatedCount; },
            () => pool.Allocate(1),
            () => pool.Validate(lease),
            pool.Dispose,
            () => { _ = lease.Start; },
            () => { _ = lease.Count; },
            () => { _ = lease.Generation; },
            lease.Dispose
        ];
        var errors = new List<Exception?>();
        var worker = new Thread(() =>
        {
            foreach (var action in actions)
            {
                errors.Add(Record.Exception(action));
            }
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "Foreign-thread range ownership checks did not finish.");
        Assert.Equal(actions.Length, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(state == 0 ? 2 : 0, pool.AllocatedCount);
        Assert.Equal(state == 0 ? 1 : 0, pool.AllocationCount);
        Assert.Equal(2, pool.PeakAllocatedCount);
        if (state == 0)
        {
            pool.Validate(lease);
        }
    }

    /// <summary>Possibly submitted ranges remain occupied until an actual associated fence reaches completion.</summary>
    [Fact]
    public void SubmittedRangeCannotBeReusedBeforeFenceCompletion()
    {
        using var pool = new ResourceRangePool(2);
        var submitted = pool.Allocate(2);
        var generation = submitted.Generation;
        var retirement = new SubmissionResourceRetirement(1);
        retirement.BeginRecording();
        retirement.Retain(submitted, "submitted descriptor range");
        retirement.MarkSubmissionPossible();
        retirement.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        retirement.ReleaseCompleted(1000);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        pool.Validate(submitted);
        retirement.AssociateUnfenced(1001);
        retirement.ReleaseCompleted(1000);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        retirement.ReleaseCompleted(1001);
        using var replacement = pool.Allocate(2);
        Assert.Equal(0, replacement.Start);
        Assert.True(replacement.Generation > generation);
        Assert.Throws<ObjectDisposedException>(() => pool.Validate(submitted));
        Assert.False(retirement.HasPending);
    }

    /// <summary>
    ///     Definite abandonment makes a retained range releasable without a fence, but classification alone does not
    ///     return it.
    /// </summary>
    [Fact]
    public void AbandonedRangeBecomesReusableOnlyWhenRetirementDrainsIt()
    {
        using var pool = new ResourceRangePool(4);
        var recording = pool.Allocate(4);
        var retirement = new SubmissionResourceRetirement(1);
        retirement.BeginRecording();
        retirement.Retain(recording, "abandoned descriptor range");
        retirement.ReleaseCompleted(99);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        retirement.AbandonRecording();
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        retirement.ReleaseCompleted(0);
        using var replacement = pool.Allocate(4);
        Assert.Equal(0, replacement.Start);
        Assert.Equal(4, replacement.Count);
        Assert.Throws<ObjectDisposedException>(() => pool.Validate(recording));
        Assert.False(retirement.HasPending);
    }

    /// <summary>Different submission fences return only their own spans while a later recording continues to own its range.</summary>
    [Fact]
    public void IndependentBatchesReuseOnlyTheirRetiredRanges()
    {
        using var pool = new ResourceRangePool(6);
        var first = pool.Allocate(2);
        var second = pool.Allocate(2);
        var current = pool.Allocate(2);
        var retirement = new SubmissionResourceRetirement(3);
        retirement.BeginRecording();
        retirement.Retain(first, "first submission");
        retirement.MarkSubmissionPossible();
        retirement.ReportSubmission(SubmissionOutcome.Submitted);
        retirement.AssociateUnfenced(7);
        retirement.BeginRecording();
        retirement.Retain(second, "second submission");
        retirement.MarkSubmissionPossible();
        retirement.ReportSubmission(SubmissionOutcome.Submitted);
        retirement.AssociateUnfenced(11);
        retirement.BeginRecording();
        retirement.Retain(current, "active recording");
        retirement.ReleaseCompleted(7);
        using var firstReplacement = pool.Allocate(2);
        Assert.Equal(0, firstReplacement.Start);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        pool.Validate(second);
        pool.Validate(current);
        retirement.ReleaseCompleted(11);
        using var secondReplacement = pool.Allocate(2);
        Assert.Equal(2, secondReplacement.Start);
        Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        pool.Validate(current);
        retirement.AbandonRecording();
        retirement.ReleaseCompleted(11);
        Assert.False(retirement.HasPending);
        Assert.Equal(4, pool.AllocatedCount);
        Assert.Equal(2, pool.AllocationCount);
        Assert.Equal(6, pool.PeakAllocatedCount);
    }
}
