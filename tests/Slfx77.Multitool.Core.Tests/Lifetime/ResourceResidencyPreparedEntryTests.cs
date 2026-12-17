// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks exact prepared borrowing and synchronous publication without fabricating GPU submission.</summary>
public sealed class ResourceResidencyPreparedEntryTests
{
    /// <summary>Prepared pins keep one charge and survive removal without exposing the candidate to key lookup.</summary>
    /// <param name="bytes">Reserved attribution, including the zero-byte metadata-only case.</param>
    [Theory]
    [InlineData(0L)]
    [InlineData(20L)]
    public void PreparedPinsRemainPrivateAndRetainRemovedResource(long bytes)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", bytes, resource);
        var first = entry.AcquirePreparedPin();
        var second = entry.AcquirePreparedPin();
        Assert.False(cache.TryAcquire("mesh", out _));
        Assert.Equal(ResourceResidencyState.Prepared, entry.State);
        Assert.Equal(bytes, cache.ReservedBytes);
        Assert.Equal(0, cache.ResidentBytes);
        Assert.Equal(bytes, cache.PinnedBytes);
        Assert.Equal(bytes, cache.TotalBytes);

        Assert.True(cache.Remove("mesh"));
        Assert.Same(resource, first.Resource);
        Assert.Same(resource, second.Resource);
        Assert.Throws<InvalidOperationException>(() => entry.AcquirePreparedPin());
        Assert.Throws<InvalidOperationException>(entry.PublishPrepared);
        Assert.Throws<InvalidOperationException>(entry.ReleaseAfterRetirement);
        Assert.Equal(bytes, cache.RetiringBytes);
        Assert.Equal(0, resource.Attempts);
        first.Dispose();
        first.Dispose();
        Assert.Equal(bytes, cache.PinnedBytes);
        Assert.Throws<InvalidOperationException>(entry.ReleaseAfterRetirement);
        second.Dispose();
        Assert.Equal(0, cache.PinnedBytes);
        Assert.Equal(bytes, cache.TotalBytes);
        entry.ReleaseAfterRetirement();
        Assert.Equal(0, cache.TotalBytes);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>Synchronous publication replaces only visibility and preserves old owners, pins and one-shot decisions.</summary>
    [Fact]
    public void SynchronousReplacementKeepsOldChargeUntilActualRelease()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var oldResource = new ResourceResidencyTestResource();
        var old = Prepare(cache, "mesh", 20, oldResource);
        old.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.True(cache.TryAcquire("mesh", out var oldPin));
        var newResource = new ResourceResidencyTestResource();
        var replacement = Prepare(cache, "mesh", 30, newResource);
        var preparedPin = replacement.AcquirePreparedPin();

        replacement.PublishPrepared();
        Assert.Equal(ResourceResidencyState.Resident, replacement.State);
        Assert.Equal(ResourceResidencyState.Retiring, old.State);
        Assert.Equal(0, cache.ReservedBytes);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(50, cache.PinnedBytes);
        Assert.Equal(50, cache.TotalBytes);
        Assert.Same(newResource, preparedPin.Resource);
        Assert.Same(oldResource, oldPin!.Resource);
        Assert.True(cache.TryAcquire("mesh", out var residentPin));
        Assert.Same(newResource, residentPin!.Resource);
        residentPin.Dispose();
        Assert.Throws<InvalidOperationException>(replacement.PublishPrepared);
        Assert.Throws<InvalidOperationException>(() => replacement.AcquirePreparedPin());
        Assert.Throws<InvalidOperationException>(() => replacement.OnSubmissionOutcome(SubmissionOutcome.Submitted));
        Assert.Throws<InvalidOperationException>(() =>
            replacement.OnSubmissionOutcome(SubmissionOutcome.DefinitelyAbandoned));
        Assert.Throws<InvalidOperationException>(() =>
            replacement.OnSubmissionOutcome(SubmissionOutcome.SubmissionUncertain));
        Assert.Equal(0, newResource.Attempts);
        Assert.Equal(0, oldResource.Attempts);
        Assert.Throws<InvalidOperationException>(old.ReleaseAfterRetirement);
        oldPin.Dispose();
        old.ReleaseAfterRetirement();
        Assert.Equal(30, cache.TotalBytes);
        Assert.Equal(30, cache.PinnedBytes);
        Assert.Equal(1, oldResource.SuccessfulReleases);
        preparedPin.Dispose();
    }

    /// <summary>Both publication alternatives reject unprepared entries without consuming their later valid transition.</summary>
    [Fact]
    public void RejectedUnpreparedOperationsLeaveCandidateUsable()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var entry = cache.Reserve("mesh", 20);
        Assert.Throws<InvalidOperationException>(() => entry.AcquirePreparedPin());
        Assert.Throws<InvalidOperationException>(entry.PublishPrepared);
        entry.Attach(new ResourceResidencyTestResource());
        Assert.Throws<InvalidOperationException>(() => entry.AcquirePreparedPin());
        Assert.Throws<InvalidOperationException>(entry.PublishPrepared);
        Assert.Equal(ResourceResidencyState.Reserved, entry.State);
        Assert.Equal(20, cache.ReservedBytes);
        Assert.Equal(0, cache.PinnedBytes);
        entry.MarkPrepared();
        entry.PublishPrepared();
        Assert.True(cache.TryAcquire("mesh", out var pin));
        pin!.Dispose();
        entry.ReleaseAfterRetirement();
        Assert.Throws<ObjectDisposedException>(() => entry.AcquirePreparedPin());
        Assert.Throws<ObjectDisposedException>(entry.PublishPrepared);
    }

    /// <summary>A superseded or removed exact candidate cannot borrow anew or publish over the same key's replacement.</summary>
    /// <param name="removeFirst">Whether the replacement recreates a removed slot rather than reusing its current slot.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StaleCandidateCannotPublishOrAcquireAcrossKeyReuse(bool removeFirst)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var oldResource = new ResourceResidencyTestResource();
        var old = Prepare(cache, "mesh", 20, oldResource);
        var oldPin = old.AcquirePreparedPin();
        if (removeFirst)
        {
            Assert.True(cache.Remove("mesh"));
        }

        var newResource = new ResourceResidencyTestResource();
        var current = Prepare(cache, "mesh", 30, newResource);
        Assert.Throws<InvalidOperationException>(old.PublishPrepared);
        Assert.Throws<InvalidOperationException>(() => old.AcquirePreparedPin());
        Assert.Equal(ResourceResidencyState.Retiring, old.State);
        Assert.Equal(30, cache.ReservedBytes);
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Same(oldResource, oldPin.Resource);
        current.PublishPrepared();
        old.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        oldPin.Dispose();
        old.ReleaseAfterRetirement();
        Assert.True(cache.TryAcquire("mesh", out var currentPin));
        Assert.Same(newResource, currentPin!.Resource);
        Assert.Equal(30, cache.TotalBytes);
        currentPin.Dispose();
    }

    /// <summary>Actual outcomes keep prepared pins alive but make a later synchronous publication inadmissible.</summary>
    /// <param name="outcome">Submission classification delivered by the existing recorder.</param>
    [Theory]
    [InlineData(SubmissionOutcome.Submitted)]
    [InlineData(SubmissionOutcome.DefinitelyAbandoned)]
    [InlineData(SubmissionOutcome.SubmissionUncertain)]
    public void OutcomeResolvesPreparedPublicationExactlyOnce(SubmissionOutcome outcome)
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 20, resource);
        var preparedPin = entry.AcquirePreparedPin();
        entry.OnSubmissionOutcome(outcome);
        var published = outcome == SubmissionOutcome.Submitted;
        Assert.Equal(published ? ResourceResidencyState.Resident : ResourceResidencyState.Retiring, entry.State);
        Assert.Equal(published ? 20 : 0, cache.ResidentBytes);
        Assert.Equal(published ? 0 : 20, cache.RetiringBytes);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(published, cache.TryAcquire("mesh", out var residentPin));
        residentPin?.Dispose();
        Assert.Throws<InvalidOperationException>(entry.PublishPrepared);
        Assert.Throws<InvalidOperationException>(() => entry.AcquirePreparedPin());
        Assert.Throws<InvalidOperationException>(() => entry.OnSubmissionOutcome(outcome));
        Assert.Same(resource, preparedPin.Resource);
        Assert.Throws<InvalidOperationException>(entry.ReleaseAfterRetirement);
        Assert.Equal(0, resource.Attempts);
        preparedPin.Dispose();
        entry.ReleaseAfterRetirement();
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>Closing prevents new prepared use while an existing pin and its full charge survive for retirement retry.</summary>
    [Fact]
    public void ClosedCacheKeepsPreparedPinButRejectsNewPublication()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 20, resource);
        var pin = entry.AcquirePreparedPin();
        Assert.Throws<AggregateException>(cache.Dispose);
        Assert.Throws<ObjectDisposedException>(() => entry.AcquirePreparedPin());
        Assert.Throws<ObjectDisposedException>(entry.PublishPrepared);
        Assert.Same(resource, pin.Resource);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(20, cache.TotalBytes);
        entry.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.Equal(ResourceResidencyState.Retiring, entry.State);
        Assert.Equal(0, resource.Attempts);
        pin.Dispose();
        cache.Dispose();
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal(0, cache.TotalBytes);
    }

    /// <summary>Exact prepared operations avoid key callbacks and do not dispose the previous resident during publication.</summary>
    [Fact]
    public void PreparedOperationsDoNotInvokeComparersOrResourceDisposal()
    {
        var rejectComparisons = false;
        var comparer = EqualityComparer<string>.Create((left, right) =>
        {
            Assert.False(rejectComparisons, "Prepared operation called key equality.");
            return StringComparer.Ordinal.Equals(left, right);
        }, value =>
        {
            Assert.False(rejectComparisons, "Prepared operation called key hashing.");
            return StringComparer.Ordinal.GetHashCode(value);
        });
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3, comparer);
        var oldResource = new ResourceResidencyTestResource();
        Prepare(cache, "mesh", 20, oldResource).PublishPrepared();
        var resource = new ResourceResidencyTestResource();
        var entry = Prepare(cache, "mesh", 30, resource);
        ResourceResidencyPin<ResourceResidencyTestResource>? pin = null;
        rejectComparisons = true;
        try
        {
            pin = entry.AcquirePreparedPin();
            entry.PublishPrepared();
            pin.Dispose();
        }
        finally
        {
            rejectComparisons = false;
            pin?.Dispose();
        }

        Assert.Equal(0, oldResource.Attempts);
        Assert.Equal(0, resource.Attempts);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(0, cache.PinnedBytes);
    }

    /// <summary>Resource callbacks cannot publish or acquire another prepared candidate during ownership mutation.</summary>
    [Fact]
    public void DisposerCannotReenterPreparedOperations()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var pending = Prepare(cache, "pending", 20, new ResourceResidencyTestResource());
        var errors = new List<Exception?>();
        var retiring = new ResourceResidencyTestResource(attempt =>
        {
            Assert.Equal(1, attempt);
            errors.Add(Record.Exception(() => { _ = pending.AcquirePreparedPin(); }));
            errors.Add(Record.Exception(pending.PublishPrepared));
        });
        var entry = Prepare(cache, "retiring", 30, retiring);
        entry.PublishPrepared();
        entry.ReleaseAfterRetirement();
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(ResourceResidencyState.Prepared, pending.State);
        Assert.Equal(20, cache.ReservedBytes);
        Assert.Equal(0, cache.PinnedBytes);
        pending.PublishPrepared();
    }

    /// <summary>Foreign threads cannot acquire or publish a prepared owner, and rejected access preserves admission.</summary>
    [Fact]
    public void PreparedOperationsRejectForeignThreadWithoutChangingState()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var entry = Prepare(cache, "mesh", 20, new ResourceResidencyTestResource());
        var errors = new List<Exception?>();
        var worker = new Thread(() =>
        {
            errors.Add(Record.Exception(() => { _ = entry.AcquirePreparedPin(); }));
            errors.Add(Record.Exception(entry.PublishPrepared));
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)), "The bounded prepared-entry thread checks did not finish.");
        Assert.Equal(2, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(ResourceResidencyState.Prepared, entry.State);
        Assert.Equal(20, cache.ReservedBytes);
        Assert.Equal(0, cache.PinnedBytes);
        var pin = entry.AcquirePreparedPin();
        entry.PublishPrepared();
        pin.Dispose();
    }

    /// <summary>Reserves and prepares a resource without choosing either publication path.</summary>
    /// <param name="cache">Sole owner of the reservation and attached resource.</param>
    /// <param name="key">Complete synthetic resource identity.</param>
    /// <param name="bytes">Attribution retained until release actually succeeds.</param>
    /// <param name="resource">Caller-owned resource transferred by successful attachment.</param>
    /// <returns>An exact current prepared entry that has not been published.</returns>
    private static ResourceResidencyEntry<string, ResourceResidencyTestResource> Prepare(
        ResourceResidencyCache<string, ResourceResidencyTestResource> cache, string key, long bytes,
        ResourceResidencyTestResource resource)
    {
        var entry = cache.Reserve(key, bytes);
        entry.Attach(resource);
        entry.MarkPrepared();
        return entry;
    }
}
