// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Checks resource ownership against explicit recording, submission and caller-proven retirement boundaries.</summary>
public sealed class SubmissionResourceRetirementTests
{
    /// <summary>Rejects nonpositive ownership capacity before a recording or resource can be retained.</summary>
    /// <param name="capacity">An invalid maximum pending resource count.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CapacityMustBePositive(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SubmissionResourceRetirement(capacity));
    }

    /// <summary>An active recording survives even a very large completed fence until it is explicitly classified as abandoned.</summary>
    [Fact]
    public void RecordingDoesNotReleaseBeforeDefiniteAbortClassification()
    {
        var owner = new SubmissionResourceRetirement(2);
        var resource = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(resource, "recording buffer");
        owner.ReleaseCompleted(ulong.MaxValue - 1);
        Assert.Equal(0, resource.Attempts);
        Assert.True(owner.HasRecording);
        Assert.True(owner.HasPending);
        Assert.Equal(1, owner.PendingResourceCount);
        owner.AbandonRecording();
        Assert.False(owner.HasRecording);
        Assert.Equal(0, resource.Attempts);
        Assert.True(owner.HasPending);
        owner.ReleaseCompleted(0);
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.False(owner.HasPending);
        Assert.Equal(0, owner.PendingResourceCount);
    }

    /// <summary>A definitely unsubmitted batch can retire without any fence, while later recordings remain retained.</summary>
    [Fact]
    public void AbandonedBatchRetiresWhileAnotherRecordingIsActive()
    {
        var owner = new SubmissionResourceRetirement(2);
        var abandoned = new SubmissionRetirementTestResource();
        var recording = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(abandoned, "abandoned");
        owner.AbandonRecording();
        owner.BeginRecording();
        owner.Retain(recording, "still recording");
        owner.ReleaseCompleted(0);
        Assert.Equal(1, abandoned.SuccessfulReleases);
        Assert.Equal(0, recording.Attempts);
        Assert.True(owner.HasRecording);
        Assert.Equal(1, owner.PendingResourceCount);
        owner.AbandonRecording();
        owner.ReleaseCompleted(0);
        Assert.Equal(1, recording.SuccessfulReleases);
        Assert.False(owner.HasPending);
    }

    /// <summary>Release occurs at the associated completion value, never one value earlier or twice on a later poll.</summary>
    [Fact]
    public void AssociatedFenceReleasesExactlyAtCompletion()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(resource, "submitted");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(17);
        Assert.False(owner.HasRecording);
        owner.ReleaseCompleted(16);
        Assert.Equal(0, resource.Attempts);
        Assert.True(owner.HasPending);
        owner.ReleaseCompleted(17);
        Assert.Equal(1, resource.SuccessfulReleases);
        owner.ReleaseCompleted(18);
        Assert.Equal(1, resource.Attempts);
        Assert.False(owner.HasPending);
    }

    /// <summary>Independent submitted batches drain in their own fence order while an unclassified recording stays live.</summary>
    [Fact]
    public void MultipleInflightBatchesRetireIndependently()
    {
        var owner = new SubmissionResourceRetirement(3);
        var first = new SubmissionRetirementTestResource();
        var second = new SubmissionRetirementTestResource();
        var current = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(first, "first fence");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(4);
        owner.BeginRecording();
        owner.Retain(second, "second fence");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(9);
        owner.BeginRecording();
        owner.Retain(current, "current recording");
        owner.ReleaseCompleted(4);
        Assert.Equal(1, first.SuccessfulReleases);
        Assert.Equal(0, second.Attempts);
        Assert.Equal(0, current.Attempts);
        Assert.Equal(2, owner.PendingResourceCount);
        owner.ReleaseCompleted(9);
        Assert.Equal(1, second.SuccessfulReleases);
        Assert.Equal(0, current.Attempts);
        Assert.Equal(1, owner.PendingResourceCount);
        owner.AbandonRecording();
        owner.ReleaseCompleted(9);
        Assert.Equal(1, current.SuccessfulReleases);
        Assert.False(owner.HasPending);
    }

    /// <summary>Unknown submissions remain owned even when ordinary fence polling reports an enormous completed value.</summary>
    /// <param name="associateFence">Whether a later real fence or explicit full retirement provides the eventual proof.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnfencedSubmissionRequiresFreshAssociationOrExplicitRetirement(bool associateFence)
    {
        const ulong observed = 1UL << 60;
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(resource, "submission whose signal failed");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.ReleaseCompleted(observed);
        Assert.Equal(0, resource.Attempts);
        Assert.True(owner.HasPending);
        Assert.False(owner.HasRecording);
        if (associateFence)
        {
            owner.AssociateUnfenced(observed + 1);
            owner.ReleaseCompleted(observed);
            Assert.Equal(0, resource.Attempts);
            owner.ReleaseCompleted(observed + 1);
        }
        else
        {
            owner.ReleaseAllAfterRetirement();
        }

        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.False(owner.HasPending);
    }

    /// <summary>
    ///     One actual queue signal can safely associate every earlier unfenced submission without creating separate
    ///     fictitious proofs.
    /// </summary>
    [Fact]
    public void OneActualFenceAssociatesAllEarlierUnfencedSubmissions()
    {
        var owner = new SubmissionResourceRetirement(2);
        var first = new SubmissionRetirementTestResource();
        var second = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(first, "first unfenced");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.BeginRecording();
        owner.Retain(second, "second unfenced");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(12);
        owner.ReleaseCompleted(11);
        Assert.Equal(0, first.Attempts);
        Assert.Equal(0, second.Attempts);
        owner.ReleaseCompleted(12);
        Assert.Equal(1, first.SuccessfulReleases);
        Assert.Equal(1, second.SuccessfulReleases);
        Assert.False(owner.HasPending);
    }

    /// <summary>The device-removal sentinel never masquerades as ordinary completion or a valid associated signal.</summary>
    [Fact]
    public void SentinelCompletionAndInvalidSignalsDoNotReleaseOwnership()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(resource, "sentinel guard");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.AssociateUnfenced(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.AssociateUnfenced(ulong.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.ReleaseCompleted(ulong.MaxValue));
        Assert.Equal(0, resource.Attempts);
        owner.AssociateUnfenced(3);
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.AssociateUnfenced(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.AssociateUnfenced(2));
        owner.ReleaseCompleted(2);
        Assert.Equal(0, resource.Attempts);
        owner.ReleaseCompleted(3);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>
    ///     A failed release retains its prerequisite while independent siblings and a separate completed batch make
    ///     progress.
    /// </summary>
    [Fact]
    public void PartialReleaseRetainsDependencyAndRetriesOnlyFailedWork()
    {
        var events = new List<string>();
        var failure = new IOException("retry child release");
        var child = new SubmissionRetirementTestResource(attempt =>
        {
            events.Add("child");
            if (attempt == 1)
            {
                throw failure;
            }
        });
        var peer = new SubmissionRetirementTestResource(_ => events.Add("peer"));
        var prerequisite = new SubmissionRetirementTestResource(_ => events.Add("prerequisite"));
        var independent = new SubmissionRetirementTestResource(_ => events.Add("independent batch"));
        var owner = new SubmissionResourceRetirement(4);
        owner.BeginRecording();
        owner.Retain(prerequisite, "prerequisite", 1);
        owner.Retain(child, "failing child");
        owner.Retain(peer, "independent peer");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(1);
        owner.BeginRecording();
        owner.Retain(independent, "independent batch");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.AssociateUnfenced(2);
        var error = Assert.Throws<AggregateException>(() => owner.ReleaseCompleted(2));
        Assert.Contains(failure, error.Flatten().InnerExceptions);
        Assert.Equal(["child", "peer", "independent batch"], events);
        Assert.Equal(0, prerequisite.Attempts);
        Assert.Equal(1, peer.SuccessfulReleases);
        Assert.Equal(1, independent.SuccessfulReleases);
        Assert.True(owner.HasPending);
        Assert.Equal(3, owner.PendingResourceCount);
        owner.ReleaseCompleted(2);
        Assert.Equal(["child", "peer", "independent batch", "child", "prerequisite"], events);
        Assert.Equal(2, child.Attempts);
        Assert.Equal(1, child.SuccessfulReleases);
        Assert.Equal(1, peer.Attempts);
        Assert.Equal(1, prerequisite.SuccessfulReleases);
        Assert.Equal(0, owner.PendingResourceCount);
    }

    /// <summary>A full ownership budget rejects transfer, leaving the unaccepted resource available to its caller.</summary>
    [Fact]
    public void CapacityRejectionDoesNotTakeCallerResource()
    {
        var owner = new SubmissionResourceRetirement(1);
        var retained = new SubmissionRetirementTestResource();
        var rejected = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(retained, "retained");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.BeginRecording();
        Assert.Throws<InvalidOperationException>(() => owner.Retain(rejected, "over capacity"));
        Assert.Equal(1, owner.PendingResourceCount);
        Assert.Equal(0, rejected.Attempts);
        owner.AbandonRecording();
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, retained.SuccessfulReleases);
        Assert.Equal(0, rejected.Attempts);
        rejected.Dispose();
        Assert.Equal(1, rejected.SuccessfulReleases);
    }

    /// <summary>Rejects invalid transfer metadata and recording transitions without losing the still-owned batch.</summary>
    [Fact]
    public void InvalidStateAndArgumentsDoNotMutateOwnership()
    {
        var owner = new SubmissionResourceRetirement(1);
        var resource = new SubmissionRetirementTestResource();
        Assert.Throws<InvalidOperationException>(() => owner.Retain(resource, "outside recording"));
        Assert.Throws<InvalidOperationException>(owner.MarkSubmissionPossible);
        Assert.Throws<InvalidOperationException>(owner.AbandonRecording);
        owner.BeginRecording();
        Assert.Throws<InvalidOperationException>(owner.BeginRecording);
        Assert.Throws<ArgumentNullException>(() => owner.Retain(null!, "null resource"));
        Assert.Throws<ArgumentNullException>(() => owner.Retain(resource, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => owner.Retain(resource, "invalid stage", -1));
        Assert.Equal(0, owner.PendingResourceCount);
        Assert.Equal(0, resource.Attempts);
        owner.Retain(resource, "valid");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        Assert.Throws<InvalidOperationException>(owner.MarkSubmissionPossible);
        Assert.Throws<InvalidOperationException>(owner.AbandonRecording);
        Assert.Equal(1, owner.PendingResourceCount);
        Assert.Equal(0, resource.Attempts);
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>Explicit full retirement safely clears unknown submissions and the current abandoned recording together.</summary>
    [Fact]
    public void ExplicitRetirementReleasesUnknownAndActiveBatches()
    {
        var owner = new SubmissionResourceRetirement(2);
        var unknown = new SubmissionRetirementTestResource();
        var current = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(unknown, "unknown submission");
        owner.MarkSubmissionPossible();
        owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
        owner.BeginRecording();
        owner.Retain(current, "current recording");
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, unknown.SuccessfulReleases);
        Assert.Equal(1, current.SuccessfulReleases);
        Assert.False(owner.HasRecording);
        Assert.False(owner.HasPending);
        Assert.Equal(0, owner.PendingResourceCount);
        owner.ReleaseAllAfterRetirement();
        Assert.Equal(1, unknown.Attempts);
        Assert.Equal(1, current.Attempts);
    }

    /// <summary>Empty recorded or possibly submitted frames do not consume retained-resource capacity over time.</summary>
    [Fact]
    public void EmptyFramesDoNotAccumulatePendingOwnership()
    {
        var owner = new SubmissionResourceRetirement(1);
        for (ulong index = 1; index <= 128; index++)
        {
            owner.BeginRecording();
            if ((index & 1) == 0)
            {
                owner.AbandonRecording();
            }
            else
            {
                owner.MarkSubmissionPossible();
                owner.ReportSubmission(SubmissionOutcome.SubmissionUncertain);
            }

            owner.AssociateUnfenced(index);
            owner.ReleaseCompleted(index);
            Assert.Equal(0, owner.PendingResourceCount);
            Assert.False(owner.HasPending);
            Assert.False(owner.HasRecording);
        }

        var resource = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(resource, "capacity still available");
        owner.AbandonRecording();
        owner.ReleaseCompleted(0);
        Assert.Equal(1, resource.SuccessfulReleases);
    }

    /// <summary>
    ///     Native-style release callbacks may inspect status but cannot recursively mutate classification or transfer
    ///     more ownership.
    /// </summary>
    [Fact]
    public void ReleaseCallbacksCannotReenterMutatingOperations()
    {
        var owner = new SubmissionResourceRetirement(2);
        var rejected = new SubmissionRetirementTestResource();
        var observed = new List<Exception?>();
        var resource = new SubmissionRetirementTestResource(_ =>
        {
            Assert.True(owner.HasPending);
            Assert.False(owner.HasRecording);
            Assert.Equal(1, owner.PendingResourceCount);
            observed.Add(Record.Exception(owner.BeginRecording));
            observed.Add(Record.Exception(() => owner.Retain(rejected, "reentrant")));
            observed.Add(Record.Exception(() => owner.Enlist(null!)));
            observed.Add(Record.Exception(owner.MarkSubmissionPossible));
            observed.Add(Record.Exception(() => owner.ReportSubmission(SubmissionOutcome.Submitted)));
            observed.Add(Record.Exception(() => owner.AssociateUnfenced(2)));
            observed.Add(Record.Exception(owner.AbandonRecording));
            observed.Add(Record.Exception(() => owner.ReleaseCompleted(1)));
            observed.Add(Record.Exception(owner.ReleaseAllAfterRetirement));
        });
        owner.BeginRecording();
        owner.Retain(resource, "callback resource");
        owner.AbandonRecording();
        owner.ReleaseCompleted(0);
        Assert.Equal(9, observed.Count);
        Assert.All(observed, error => Assert.IsType<InvalidOperationException>(error));
        Assert.Equal(1, resource.SuccessfulReleases);
        Assert.Equal(0, rejected.Attempts);
        Assert.False(owner.HasPending);
        rejected.Dispose();
    }

    /// <summary>Rejects foreign-thread status and mutation before any resource or recording state changes.</summary>
    [Fact]
    public void ForeignThreadCannotReadOrMutateOwner()
    {
        var owner = new SubmissionResourceRetirement(2);
        var retained = new SubmissionRetirementTestResource();
        var rejected = new SubmissionRetirementTestResource();
        owner.BeginRecording();
        owner.Retain(retained, "owner thread");
        var observed = new List<Exception?>();
        var worker = new Thread(() =>
        {
            observed.Add(Record.Exception(() => owner.HasPending));
            observed.Add(Record.Exception(() => owner.PendingResourceCount));
            observed.Add(Record.Exception(() => owner.HasRecording));
            observed.Add(Record.Exception(owner.BeginRecording));
            observed.Add(Record.Exception(() => owner.Retain(rejected, "foreign thread")));
            observed.Add(Record.Exception(() => owner.Enlist(null!)));
            observed.Add(Record.Exception(owner.MarkSubmissionPossible));
            observed.Add(Record.Exception(() => owner.ReportSubmission(SubmissionOutcome.Submitted)));
            observed.Add(Record.Exception(() => owner.AssociateUnfenced(1)));
            observed.Add(Record.Exception(owner.AbandonRecording));
            observed.Add(Record.Exception(() => owner.ReleaseCompleted(0)));
            observed.Add(Record.Exception(owner.ReleaseAllAfterRetirement));
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)),
            "The bounded foreign-thread ownership checks did not finish.");
        Assert.Equal(12, observed.Count);
        Assert.All(observed, error => Assert.IsType<InvalidOperationException>(error));
        Assert.True(owner.HasRecording);
        Assert.Equal(1, owner.PendingResourceCount);
        Assert.Equal(0, retained.Attempts);
        Assert.Equal(0, rejected.Attempts);
        owner.AbandonRecording();
        owner.ReleaseCompleted(0);
        Assert.Equal(1, retained.SuccessfulReleases);
        rejected.Dispose();
    }
}
