// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks exact-entry publication separately from allocation admission, borrowed pins and proven retirement.</summary>
public sealed class ResourceResidencyCacheTests
{
    /// <summary>Rejected replacement admission preserves the existing pending candidate and resident resource.</summary>
    [Fact]
    public void RejectedReplacementDoesNotSupersedeAdmittedWork()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 4);
        var oldResource = new ResourceResidencyTestResource();
        var old = Publish(cache, "mesh", 30, oldResource);
        var pending = cache.Reserve("mesh", 60);
        Assert.Throws<InvalidOperationException>(() => cache.Reserve("mesh", 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => cache.Reserve("mesh", -1));
        Assert.Equal(2, cache.EntryCount);
        Assert.Equal(60, cache.ReservedBytes);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.Equal(0, cache.RetiringBytes);
        Assert.Equal(90, cache.TotalBytes);
        Assert.True(cache.TryAcquire("mesh", out var pin));
        Assert.Same(oldResource, pin!.Resource);
        pin.Dispose();
        var newResource = new ResourceResidencyTestResource();
        pending.Attach(newResource);
        pending.MarkPrepared();
        pending.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.True(cache.TryAcquire("mesh", out var replacement));
        Assert.Same(newResource, replacement!.Resource);
        replacement.Dispose();
        Assert.Equal(0, oldResource.Attempts);
        old.ReleaseAfterRetirement();
        Assert.Equal(60, cache.TotalBytes);
        Assert.Equal(1, oldResource.SuccessfulReleases);
    }

    /// <summary>Zero-byte pending and retiring entries consume bounded metadata slots until actual release.</summary>
    [Fact]
    public void EntryLimitIncludesZeroByteReservationsAndRetiringEntries()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 2);
        var first = cache.Reserve("first", 0);
        var second = cache.Reserve("second", 0);
        Assert.Throws<InvalidOperationException>(() => cache.Reserve("third", 0));
        Assert.Throws<InvalidOperationException>(() => cache.Reserve("first", 0));
        Assert.Equal(2, cache.EntryCount);
        Assert.Equal(0, cache.TotalBytes);
        Assert.True(cache.Remove("first"));
        Assert.Equal(2, cache.EntryCount);
        Assert.Throws<InvalidOperationException>(() => cache.Reserve("third", 0));
        first.ReleaseAfterRetirement();
        var third = cache.Reserve("third", 0);
        Assert.True(third.Generation > second.Generation);
        Assert.Equal(2, cache.EntryCount);
    }

    /// <summary>Replacing a visible entry preserves old borrowers and charges both owners until separate retirement succeeds.</summary>
    [Fact]
    public void SubmittedReplacementPreservesPinnedOldResourceUntilRetirement()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var oldResource = new ResourceResidencyTestResource();
        var old = Publish(cache, "mesh", 30, oldResource);
        Assert.True(cache.TryAcquire("mesh", out var oldPin));
        var newResource = new ResourceResidencyTestResource();
        var replacement = cache.Reserve("mesh", 40);
        replacement.Attach(newResource);
        replacement.MarkPrepared();
        Assert.True(cache.TryAcquire("mesh", out var before));
        Assert.Same(oldResource, before!.Resource);
        before.Dispose();
        replacement.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.True(cache.TryAcquire("mesh", out var current));
        Assert.Same(newResource, current!.Resource);
        current.Dispose();
        Assert.Same(oldResource, oldPin!.Resource);
        Assert.Equal(40, cache.ResidentBytes);
        Assert.Equal(30, cache.RetiringBytes);
        Assert.Equal(70, cache.TotalBytes);
        Assert.Equal(30, cache.PinnedBytes);
        Assert.Throws<InvalidOperationException>(old.ReleaseAfterRetirement);
        Assert.Equal(0, oldResource.Attempts);
        oldPin.Dispose();
        Assert.Equal(0, cache.PinnedBytes);
        Assert.Equal(70, cache.TotalBytes);
        old.ReleaseAfterRetirement();
        old.ReleaseAfterRetirement();
        Assert.Equal(1, oldResource.Attempts);
        Assert.Equal(40, cache.TotalBytes);
        Assert.Equal(1, cache.EntryCount);
    }

    /// <summary>An abandoned replacement releases only its own candidate and never the resident's possible earlier GPU uses.</summary>
    [Fact]
    public void AbandonedReplacementCannotRetireTheOldResident()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var oldResource = new ResourceResidencyTestResource();
        Publish(cache, "mesh", 30, oldResource);
        var candidateResource = new ResourceResidencyTestResource();
        var candidate = cache.Reserve("mesh", 40);
        candidate.Attach(candidateResource);
        candidate.MarkPrepared();
        var retirement = new SubmissionResourceRetirement(1);
        retirement.BeginRecording();
        retirement.Retain(new SubmissionRetirementTestResource(_ => candidate.ReleaseAfterRetirement()),
            "abandoned candidate");
        retirement.Enlist(candidate);
        retirement.AbandonRecording();
        Assert.Equal(0, candidateResource.Attempts);
        Assert.Equal(0, oldResource.Attempts);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.Equal(40, cache.RetiringBytes);
        retirement.ReleaseCompleted(0);
        Assert.Equal(1, candidateResource.SuccessfulReleases);
        Assert.Equal(0, oldResource.Attempts);
        Assert.True(cache.TryAcquire("mesh", out var current));
        Assert.Same(oldResource, current!.Resource);
        current.Dispose();
        Assert.Equal(30, cache.TotalBytes);
        Assert.False(retirement.HasPending);
    }

    /// <summary>An ambiguous submission retains its unpublished candidate until the caller's actual completion proof.</summary>
    [Fact]
    public void UncertainCandidateRequiresCompletionBeforeRelease()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var oldResource = new ResourceResidencyTestResource();
        Publish(cache, "mesh", 30, oldResource);
        var candidateResource = new ResourceResidencyTestResource();
        var candidate = cache.Reserve("mesh", 40);
        candidate.Attach(candidateResource);
        candidate.MarkPrepared();
        var retirement = new SubmissionResourceRetirement(1);
        retirement.BeginRecording();
        retirement.Retain(new SubmissionRetirementTestResource(_ => candidate.ReleaseAfterRetirement()),
            "uncertain candidate");
        retirement.Enlist(candidate);
        retirement.MarkSubmissionPossible();
        retirement.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        retirement.ReleaseCompleted(1000);
        Assert.Equal(0, candidateResource.Attempts);
        Assert.Equal(70, cache.TotalBytes);
        Assert.Equal(40, cache.RetiringBytes);
        Assert.True(cache.TryAcquire("mesh", out var current));
        Assert.Same(oldResource, current!.Resource);
        current.Dispose();
        retirement.AssociateUnfenced(1001);
        retirement.ReleaseCompleted(1000);
        Assert.Equal(0, candidateResource.Attempts);
        retirement.ReleaseCompleted(1001);
        Assert.Equal(1, candidateResource.SuccessfulReleases);
        Assert.Equal(0, oldResource.Attempts);
        Assert.Equal(30, cache.TotalBytes);
    }

    /// <summary>
    ///     Late asynchronous attachment cannot resurrect a superseded reservation or transfer the rejected result's
    ///     ownership.
    /// </summary>
    [Fact]
    public void SupersededReservationRejectsLateAttachmentWithoutOwningResult()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var stale = cache.Reserve("mesh", 20);
        var current = cache.Reserve("mesh", 30);
        var lateResource = new ResourceResidencyTestResource();
        Assert.Throws<InvalidOperationException>(() => stale.Attach(lateResource));
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(30, cache.ReservedBytes);
        Assert.Equal(0, lateResource.Attempts);
        stale.ReleaseAfterRetirement();
        Assert.Equal(30, cache.TotalBytes);
        Assert.Equal(0, lateResource.Attempts);
        lateResource.Dispose();
        var accepted = new ResourceResidencyTestResource();
        current.Attach(accepted);
        current.MarkPrepared();
        current.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.True(cache.TryAcquire("mesh", out var pin));
        Assert.Same(accepted, pin!.Resource);
        pin.Dispose();
    }

    /// <summary>A prepared entry removed under one key identity cannot overwrite a new resident inserted with the same key.</summary>
    [Fact]
    public void StaleSubmittedEntryCannotPublishIntoRecreatedKey()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var staleResource = new ResourceResidencyTestResource();
        var stale = cache.Reserve("mesh", 20);
        stale.Attach(staleResource);
        stale.MarkPrepared();
        Assert.True(cache.Remove("mesh"));
        var newResource = new ResourceResidencyTestResource();
        var current = Publish(cache, "mesh", 30, newResource);
        Assert.True(current.Generation > stale.Generation);
        stale.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.Equal(0, staleResource.Attempts);
        Assert.Equal(20, cache.RetiringBytes);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.True(cache.TryAcquire("mesh", out var pin));
        Assert.Same(newResource, pin!.Resource);
        pin.Dispose();
        stale.ReleaseAfterRetirement();
        Assert.Equal(1, staleResource.SuccessfulReleases);
        Assert.Equal(0, newResource.Attempts);
    }

    /// <summary>Repeated outcomes cannot reinterpret a resident or remove its byte charge after successful publication.</summary>
    [Fact]
    public void PreparationAndOutcomeTransitionsPreserveExactOwnership()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var entry = cache.Reserve("mesh", 20);
        Assert.Throws<InvalidOperationException>(() => entry.Resource);
        Assert.Throws<InvalidOperationException>(entry.MarkPrepared);
        var resource = new ResourceResidencyTestResource();
        entry.Attach(resource);
        Assert.Same(resource, entry.Resource);
        entry.MarkPrepared();
        entry.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        Assert.Throws<InvalidOperationException>(() =>
            entry.OnSubmissionOutcome(SubmissionOutcome.DefinitelyAbandoned));
        Assert.Equal(20, cache.ResidentBytes);
        Assert.Equal(0, cache.RetiringBytes);
        Assert.Equal(0, resource.Attempts);
        Assert.True(cache.Remove("mesh"));
        Assert.Throws<ObjectDisposedException>(() => entry.Resource);
        entry.ReleaseAfterRetirement();
        Assert.Throws<ObjectDisposedException>(() => entry.Resource);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>The same native-style owner cannot be attached to two concurrently charged entries.</summary>
    [Fact]
    public void DuplicateResourceIdentityIsNotTransferredTwice()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var resource = new ResourceResidencyTestResource();
        var first = cache.Reserve("first", 20);
        first.Attach(resource);
        var second = cache.Reserve("second", 20);
        Assert.Throws<InvalidOperationException>(() => second.Attach(resource));
        Assert.Same(resource, first.Resource);
        var other = new ResourceResidencyTestResource();
        second.Attach(other);
        cache.Dispose();
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal(1, other.SuccessfulReleases);
    }

    /// <summary>Failed native-style release retains its full byte charge and identity until an explicit retry succeeds.</summary>
    [Fact]
    public void FailedReleaseRemainsChargedAndBlocksAdmission()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(40, 2);
        var releaseFailure = new IOException("native release must be retried");
        var resource = new ResourceResidencyTestResource(attempt =>
        {
            if (attempt == 1)
            {
                throw releaseFailure;
            }
        });
        var entry = Publish(cache, "mesh", 40, resource);
        cache.Remove("mesh");
        Assert.Throws<IOException>(entry.ReleaseAfterRetirement);
        Assert.Equal(40, cache.RetiringBytes);
        Assert.Equal(40, cache.TotalBytes);
        Assert.Equal(1, cache.EntryCount);
        Assert.Throws<InvalidOperationException>(() => cache.Reserve("other", 1));
        entry.ReleaseAfterRetirement();
        Assert.Equal(2, resource.Attempts);
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal(0, cache.EntryCount);
        Assert.Equal(0, cache.TotalBytes);
        var replacement = cache.Reserve("other", 40);
        Assert.True(replacement.Generation > entry.Generation);
    }

    /// <summary>Closing publication attempts independent releases, preserves pinned ownership and retries only failures.</summary>
    [Fact]
    public void ClosingCachePreservesPinsAndRetriesIndependentFailures()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 4);
        var pinnedResource = new ResourceResidencyTestResource();
        Publish(cache, "pinned", 20, pinnedResource);
        Assert.True(cache.TryAcquire("pinned", out var firstPin));
        Assert.True(cache.TryAcquire("pinned", out var secondPin));
        Assert.Equal(20, cache.PinnedBytes);
        var failure = new IOException("retry independent resource");
        var retrying = new ResourceResidencyTestResource(attempt =>
        {
            if (attempt == 1)
            {
                throw failure;
            }
        });
        Publish(cache, "retry", 30, retrying);
        var independent = new ResourceResidencyTestResource();
        Publish(cache, "independent", 10, independent);
        var error = Assert.Throws<AggregateException>(cache.Dispose);
        Assert.Contains(failure, error.Flatten().InnerExceptions);
        Assert.Equal(1, independent.SuccessfulReleases);
        Assert.Equal(0, pinnedResource.Attempts);
        Assert.Equal(1, retrying.Attempts);
        Assert.Equal(50, cache.TotalBytes);
        Assert.Equal(50, cache.RetiringBytes);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Throws<ObjectDisposedException>(() => cache.Reserve("closed", 1));
        Assert.Throws<ObjectDisposedException>(() => cache.TryAcquire("pinned", out _));
        Assert.Throws<ObjectDisposedException>(() => cache.Remove("pinned"));
        Assert.Same(pinnedResource, firstPin!.Resource);
        Assert.Same(pinnedResource, secondPin!.Resource);
        firstPin.Dispose();
        firstPin.Dispose();
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Throws<ObjectDisposedException>(() => firstPin.Resource);
        secondPin.Dispose();
        Assert.Equal(0, cache.PinnedBytes);
        Assert.Equal(50, cache.TotalBytes);
        cache.Dispose();
        Assert.Equal(1, pinnedResource.SuccessfulReleases);
        Assert.Equal(2, retrying.Attempts);
        Assert.Equal(1, independent.Attempts);
        Assert.Equal(0, cache.TotalBytes);
        Assert.Equal(0, cache.EntryCount);
    }

    /// <summary>Submission publication uses preexisting exact identities without invoking comparers or disposing resources.</summary>
    [Fact]
    public void OutcomeDoesNotInvokeKeyComparerOrResourceDisposal()
    {
        var rejectComparisons = false;
        var comparer = EqualityComparer<string>.Create((left, right) =>
        {
            Assert.False(rejectComparisons, "Publication called key equality.");
            return StringComparer.Ordinal.Equals(left, right);
        }, value =>
        {
            Assert.False(rejectComparisons, "Publication called key hashing.");
            return StringComparer.Ordinal.GetHashCode(value);
        });
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3, comparer);
        var oldResource = new ResourceResidencyTestResource();
        Publish(cache, "mesh", 20, oldResource);
        var newResource = new ResourceResidencyTestResource();
        var candidate = cache.Reserve("mesh", 30);
        candidate.Attach(newResource);
        candidate.MarkPrepared();
        rejectComparisons = true;
        try
        {
            candidate.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        }
        finally
        {
            rejectComparisons = false;
        }

        Assert.Equal(0, oldResource.Attempts);
        Assert.Equal(0, newResource.Attempts);
        Assert.Equal(30, cache.ResidentBytes);
        Assert.Equal(20, cache.RetiringBytes);
    }

    /// <summary>A resource disposer cannot reenter cache mutation or return someone else's pin during release accounting.</summary>
    [Fact]
    public void ResourceDisposalRejectsReentrantOwnershipChanges()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 4);
        var pinnedResource = new ResourceResidencyTestResource();
        Publish(cache, "pinned", 20, pinnedResource);
        Assert.True(cache.TryAcquire("pinned", out var pin));
        var pending = cache.Reserve("pending", 10);
        var rejected = new ResourceResidencyTestResource();
        var errors = new List<Exception?>();
        var retiring = new ResourceResidencyTestResource(attempt =>
        {
            Assert.Equal(1, attempt);
            Assert.Same(pinnedResource, pin!.Resource);
            errors.Add(Record.Exception(() => cache.Reserve("reentrant", 1)));
            errors.Add(Record.Exception(() => cache.TryAcquire("pinned", out _)));
            errors.Add(Record.Exception(() => cache.Remove("pinned")));
            errors.Add(Record.Exception(cache.Dispose));
            errors.Add(Record.Exception(() => pending.Attach(rejected)));
            errors.Add(Record.Exception(pending.MarkPrepared));
            errors.Add(Record.Exception(() => pending.OnSubmissionOutcome(SubmissionOutcome.Submitted)));
            errors.Add(Record.Exception(pending.ReleaseAfterRetirement));
            errors.Add(Record.Exception(() => pin!.Dispose()));
        });
        var entry = Publish(cache, "retiring", 30, retiring);
        Assert.True(cache.Remove("retiring"));
        entry.ReleaseAfterRetirement();
        Assert.Equal(9, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(1, retiring.SuccessfulReleases);
        Assert.Equal(0, pinnedResource.Attempts);
        Assert.Equal(0, rejected.Attempts);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(30, cache.TotalBytes);
        pin!.Dispose();
        rejected.Dispose();
    }

    /// <summary>Foreign threads cannot alter the candidate, release a pin, close publication or claim retirement.</summary>
    [Fact]
    public void ForeignThreadCannotMutateResidencyOwnership()
    {
        using var cache = new ResourceResidencyCache<string, ResourceResidencyTestResource>(100, 3);
        var resource = new ResourceResidencyTestResource();
        var resident = Publish(cache, "mesh", 20, resource);
        Assert.True(cache.TryAcquire("mesh", out var pin));
        var pending = cache.Reserve("other", 10);
        var rejected = new ResourceResidencyTestResource();
        Action[] actions =
        [
            () => { _ = cache.TotalBytes; },
            () => cache.Reserve("foreign", 1),
            () => cache.TryAcquire("mesh", out _),
            () => cache.Remove("mesh"),
            cache.Dispose,
            () => pending.Attach(rejected),
            pending.MarkPrepared,
            () => pending.OnSubmissionOutcome(SubmissionOutcome.Submitted),
            resident.ReleaseAfterRetirement,
            () => { _ = resident.Resource; },
            () => { _ = pin!.Resource; },
            () => pin!.Dispose()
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
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)),
            "The bounded foreign-thread residency checks did not finish.");
        Assert.Equal(actions.Length, errors.Count);
        Assert.All(errors, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(20, cache.ResidentBytes);
        Assert.Equal(10, cache.ReservedBytes);
        Assert.Equal(20, cache.PinnedBytes);
        Assert.Equal(0, rejected.Attempts);
        Assert.Equal(0, resource.Attempts);
        pin!.Dispose();
        rejected.Dispose();
    }

    /// <summary>Attaches a synthetic resource and supplies a known submission outcome without supplying completion proof.</summary>
    /// <param name="cache">Owner receiving the new exact resource identity.</param>
    /// <param name="key">Application-defined cache identity.</param>
    /// <param name="bytes">Declared allocation cost reserved before ownership transfers.</param>
    /// <param name="resource">Caller-owned resource transferred on successful attachment.</param>
    /// <returns>The now-resident entry, still charged and requiring explicit retirement before release.</returns>
    private static ResourceResidencyEntry<string, ResourceResidencyTestResource> Publish(
        ResourceResidencyCache<string, ResourceResidencyTestResource> cache, string key, long bytes,
        ResourceResidencyTestResource resource)
    {
        var entry = cache.Reserve(key, bytes);
        entry.Attach(resource);
        entry.MarkPrepared();
        entry.OnSubmissionOutcome(SubmissionOutcome.Submitted);
        return entry;
    }
}
